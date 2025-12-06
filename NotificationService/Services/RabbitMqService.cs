using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using NotificationService.Helpers;
using NotificationService.Models;
using OpenTelemetry.Context.Propagation;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace NotificationService.Services;

public class RabbitMqBackgroundService(
    IOptions<RabbitMqSettings> settings,
    EmailService emailService,
    ILogger<RabbitMqBackgroundService> logger)
    : BackgroundService
{
    private readonly RabbitMqSettings _settings = settings.Value;
    private IConnection? _connection;
    private IModel? _channel;
    
    private static readonly ActivitySource ActivitySource = new("SAD.Messaging");

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory()
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            UserName = _settings.UserName,
            Password = _settings.Password,
            VirtualHost = _settings.VirtualHost,
            DispatchConsumersAsync = true
        };

        try 
        {
            _connection = factory.CreateConnection();
            _channel = _connection.CreateModel();
            
            InitializeQueues();
            logger.LogInformation("RabbitMQ connection established.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to connect to RabbitMQ.");
        }

        return base.StartAsync(cancellationToken);
    }

    private void InitializeQueues()
    {
        if (_channel == null) return;

        _channel.ExchangeDeclare("notifications", ExchangeType.Topic, true);

        _channel.QueueDeclare("order_queue", true, false, false);
        _channel.QueueBind("order_queue", "notifications", "notification.email.order.#");

        _channel.QueueDeclare("operation_queue", true, false, false);
        _channel.QueueBind("operation_queue", "notifications", "notification.email.operation.#");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_channel == null) return Task.CompletedTask;

        stoppingToken.ThrowIfCancellationRequested();

        var consumer = new AsyncEventingBasicConsumer(_channel);
        
        consumer.Received += async (model, ea) => 
        {
            var parentContext = Propagators.DefaultTextMapPropagator.Extract(default, ea.BasicProperties, ExtractTraceContextFromBasicProperties);

            using var activity = ActivitySource.StartActivity($"Process {ea.RoutingKey}", ActivityKind.Consumer, parentContext.ActivityContext);

            activity?.SetTag("messaging.system", "rabbitmq");
            activity?.SetTag("messaging.destination_kind", "topic");
            activity?.SetTag("messaging.rabbitmq.routing_key", ea.RoutingKey);
            
            var routingKey = ea.RoutingKey;
            
            if (routingKey.Contains("order"))
            {
                await ProcessOrderUpdate(ea);
            }
            else if (routingKey.Contains("operation"))
            {
                await ProcessOperationUpdate(ea);
            }
        };

        _channel.BasicConsume("order_queue", false, consumer);
        _channel.BasicConsume("operation_queue", false, consumer);

        return Task.CompletedTask;
    }

    private async Task ProcessOrderUpdate(BasicDeliverEventArgs ea)
    {
        logger.LogInformation("Processing order update");
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            
            var order = JsonSerializer.Deserialize<Order>(json);
            if (order == null)
            {
                throw new InvalidOperationException("Invalid Order message: deserialization returned null");
            }

            var isCustomer = ea.RoutingKey.Contains(".customer.");
            var toEmail = order.Customer?.Email; 
            
            if (!string.IsNullOrEmpty(toEmail))
            {
                var subject = $"Оновлення замовлення #{order.Id}: {order.Status}";
                var body = EmailTemplateHelper.GetOrderEmailTemplate(order, isCustomer);
                var email = new EmailRequest { To = toEmail, Subject = subject, Body = body, IsHtml = true };
                
                await emailService.SendAsync(email);
                logger.LogInformation("Email sent to {Email}", toEmail);
            }
            else
            {
                logger.LogWarning("Email not sent: Customer email is missing.");
            }

            _channel.BasicAck(ea.DeliveryTag, false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing order update");
            _channel.BasicNack(ea.DeliveryTag, false, false); // false = не повертати в чергу, щоб уникнути циклу
        }
    }
    
    private async Task ProcessOperationUpdate(BasicDeliverEventArgs ea)
    {
        logger.LogInformation("Processing operation update");
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            var operation = JsonSerializer.Deserialize<Operation>(json);
            if (operation == null)
            {
                throw new InvalidOperationException("Invalid Operation message: deserialization returned null");
            }

            var toEmail = operation.Employee?.Email;
            
            if (!string.IsNullOrEmpty(toEmail))
            {
                var subject = $"Оновлення операції #{operation.Id} в замовленні #{operation.Order?.Id}";
                var body = EmailTemplateHelper.GetOperationEmailTemplate(operation);
                var email = new EmailRequest { To = toEmail, Subject = subject, Body = body, IsHtml = true };
                
                await emailService.SendAsync(email);
                logger.LogInformation("Email sent to {Email}", toEmail);
            }

            _channel.BasicAck(ea.DeliveryTag, false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing operation update");
            _channel.BasicNack(ea.DeliveryTag, false, false);
        }
    }

    private IEnumerable<string> ExtractTraceContextFromBasicProperties(IBasicProperties props, string key)
    {
        try
        {
            if (props.Headers != null && props.Headers.TryGetValue(key, out var value))
            {
                var bytes = value as byte[];
                return new[] { bytes != null ? Encoding.UTF8.GetString(bytes) : value.ToString() };
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to extract trace context: {Key}", key);
        }

        return Enumerable.Empty<string>();
    }
    
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _channel?.Close();
        _connection?.Close();
        return base.StopAsync(cancellationToken);
    }
}