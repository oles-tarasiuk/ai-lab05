using System.Text;
using System.Text.Json;
using OrderService.DTOs;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace OrderService.Services;

/// <summary>
/// Temporary consumer for tracking RabbitMQ processing completion during comparison tests
/// </summary>
public class ProcessingCompletionConsumer : IDisposable
{
    private readonly ProcessingTracker _tracker;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ProcessingCompletionConsumer> _logger;
    private IConnection? _connection;
    private IModel? _channel;
    private const string ExchangeName = "notifications";
    private const string QueueName = "processing_completion_queue";

    public ProcessingCompletionConsumer(
        ProcessingTracker tracker,
        IConfiguration configuration,
        ILogger<ProcessingCompletionConsumer> logger)
    {
        _tracker = tracker;
        _configuration = configuration;
        _logger = logger;
    }

    public void StartListening()
    {
        try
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
            _channel.QueueDeclare(QueueName, durable: false, exclusive: true, autoDelete: true);
            _channel.QueueBind(QueueName, ExchangeName, "order.processing.completed");

            var consumer = new EventingBasicConsumer(_channel);
            consumer.Received += (model, ea) =>
            {
                try
                {
                    var body = ea.Body.ToArray();
                    var message = Encoding.UTF8.GetString(body);
                    var completionEvent = JsonSerializer.Deserialize<ProcessingCompleteEvent>(message);

                    if (completionEvent != null)
                    {
                        _tracker.CompleteProcessing(
                            completionEvent.OrderId,
                            completionEvent.ProcessingDurationMs);
                        
                        _logger.LogInformation("[ProcessingTracker] Received completion for Order {OrderId}, processing: {Duration}ms",
                            completionEvent.OrderId, completionEvent.ProcessingDurationMs);
                    }

                    _channel?.BasicAck(ea.DeliveryTag, false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[ProcessingTracker] Error processing completion event");
                    _channel?.BasicNack(ea.DeliveryTag, false, false);
                }
            };

            _channel.BasicConsume(queue: QueueName, autoAck: false, consumer: consumer);
            _logger.LogInformation("[ProcessingTracker] Started listening for processing completion events");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ProcessingTracker] Failed to start listening");
        }
    }

    public void Dispose()
    {
        _channel?.Close();
        _connection?.Close();
    }
}

