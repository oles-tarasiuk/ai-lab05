using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using WarehouseService.Database;
using WarehouseService.DTOs;

namespace WarehouseService.Services;

public class OrderCompletedConsumer : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;
    private IConnection _connection;
    private IModel _channel;
    private const string ExchangeName = "notifications"; 
    private const string QueueName = "warehouse_stock_update_queue";

    public OrderCompletedConsumer(IConfiguration configuration, IServiceProvider serviceProvider)
    {
        _configuration = configuration;
        _serviceProvider = serviceProvider;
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
            var body = ea.Body.ToArray();
            var message = Encoding.UTF8.GetString(body);
            
            Console.WriteLine($"[Warehouse] Received event: {message}");

            try
            {
                var eventData = JsonSerializer.Deserialize<OrderCompletedEvent>(message);
                
                if (eventData != null && eventData.UsedParts.Any())
                {
                    await UpdateStockAsync(eventData.UsedParts);
                }

                _channel.BasicAck(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Warehouse] Error processing message: {ex.Message}");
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
                Console.WriteLine($"[Warehouse] Decreased stock for Part #{detail.Id}. New Quantity: {detail.Quantity}");
            }
            else
            {
                Console.WriteLine($"[Warehouse] Part #{partId} not found during stock update.");
            }
        }

        await dbContext.SaveChangesAsync();
    }
    
    public override void Dispose()
    {
        _channel?.Close();
        _connection?.Close();
        base.Dispose();
    }
}