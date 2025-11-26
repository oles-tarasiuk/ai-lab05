using System.Diagnostics;
using System.Text;
using System.Text.Json;
using OpenTelemetry.Context.Propagation;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using WarehouseService.Database;
using WarehouseService.DTOs;

namespace WarehouseService.Services;

public class OrderCompletedConsumer : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OrderCompletedConsumer> _logger;
    private IConnection _connection;
    private IModel _channel;
    private const string ExchangeName = "notifications"; 
    private const string QueueName = "warehouse_stock_update_queue";
    
    private static readonly ActivitySource ActivitySource = new("SAD.Messaging");

    public OrderCompletedConsumer(
        IConfiguration configuration, 
        IServiceProvider serviceProvider,
        ILogger<OrderCompletedConsumer> logger)
    {
        _configuration = configuration;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    private void InitializeRabbitMq()
    {
        var factory = new ConnectionFactory()
        {
            HostName = _configuration["RabbitMqSettings:HostName"] ?? "rabbitmq",
            Port = int.Parse(_configuration["RabbitMqSettings:Port"] ?? "5672"),
            UserName = _configuration["RabbitMqSettings:UserName"] ?? "guest",
            Password = _configuration["RabbitMqSettings:Password"] ?? "guest"
        };

        _connection = factory.CreateConnection();
        _channel = _connection.CreateModel();

        _channel.ExchangeDeclare(ExchangeName, ExchangeType.Topic, durable: true);
        
        _channel.QueueDeclare(QueueName, durable: true, exclusive: false, autoDelete: false);
        
        _channel.QueueBind(QueueName, ExchangeName, "order.completed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        InitializeRabbitMq();
        
        var consumer = new EventingBasicConsumer(_channel);

        consumer.Received += async (model, ea) =>
        {
            var receivedAt = DateTime.UtcNow;
            var parentContext = Propagators.DefaultTextMapPropagator.Extract(default, ea.BasicProperties, ExtractTraceContextFromBasicProperties);

            using var activity = ActivitySource.StartActivity($"Process {ea.RoutingKey}", ActivityKind.Consumer, parentContext.ActivityContext);

            activity?.SetTag("messaging.system", "rabbitmq");
            activity?.SetTag("messaging.destination_kind", "topic");
            activity?.SetTag("messaging.rabbitmq.routing_key", ea.RoutingKey);
            
            var body = ea.Body.ToArray();
            var message = Encoding.UTF8.GetString(body);
            
            _logger.LogInformation("[RabbitMQ] Received event: {Message}", message);

            try
            {
                var eventData = JsonSerializer.Deserialize<OrderCompletedEvent>(message);
                
                if (eventData != null && eventData.UsedParts.Any())
                {
                    await UpdateStockAsync(eventData.UsedParts);
                    
                    try
                    {
                        var completionEvent = new
                        {
                            OrderId = eventData.OrderId,
                            ReceivedAt = receivedAt
                        };
                        
                        var completionJson = JsonSerializer.Serialize(completionEvent);
                        var completionBody = Encoding.UTF8.GetBytes(completionJson);
                        
                        _channel.BasicPublish(
                            exchange: ExchangeName,
                            routingKey: "order.processing.completed",
                            basicProperties: null,
                            body: completionBody);
                        
                        _logger.LogInformation("[RabbitMQ] Published completion event for Order {OrderId}", eventData.OrderId);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "[RabbitMQ] Failed to publish completion event for Order {OrderId}", eventData.OrderId);
                    }
                }

                _channel.BasicAck(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[RabbitMQ] Error processing message: {Message}", ex.Message);
                _channel.BasicNack(ea.DeliveryTag, multiple: false, requeue: false);
            }
        };

        _channel.BasicConsume(queue: QueueName, autoAck: false, consumer: consumer);

        return Task.CompletedTask;
    }

    private async Task UpdateStockAsync(List<int> partIds)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();

        foreach (var partId in partIds)
        {
            var detail = await dbContext.Details.FindAsync(partId);
            if (detail != null)
            {
                detail.Quantity -= 1;
                _logger.LogInformation("[RabbitMQ] Decreased stock for Part #{PartId}. New Quantity: {Quantity}", 
                    detail.Id, detail.Quantity);
            }
            else
            {
                _logger.LogWarning("[RabbitMQ] Part #{PartId} not found", partId);
            }
        }

        await dbContext.SaveChangesAsync();
    }
    
    private string?[] ExtractTraceContextFromBasicProperties(IBasicProperties props, string key)
    {
        try
        {
            if (props.Headers != null && props.Headers.TryGetValue(key, out var value))
            {
                return [value is byte[] bytes ? Encoding.UTF8.GetString(bytes) : value.ToString()];
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to extract trace context: {Key}", key);
        }

        return [];
    }
    
    public override void Dispose()
    {
        _channel?.Close();
        _connection?.Close();
        base.Dispose();
    }
}