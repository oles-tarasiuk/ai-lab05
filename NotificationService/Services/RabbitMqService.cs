using System.Text;
using System.Text.Json;
using BusinessLogic.DTOs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotificationManager.Helpers;
using NotificationManager.Models;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace NotificationManager.Services;

public class RabbitMqService
{
    private readonly IModel _channel;
    private readonly EmailService _emailService;
    private readonly ILogger<RabbitMqService> _logger;

    public RabbitMqService(
        IOptions<RabbitMqSettings> settings,
        EmailService emailService,
        ILogger<RabbitMqService> logger)
    {
        var settings1 = settings.Value;
        _emailService = emailService;
        _logger = logger;

        var factory = new ConnectionFactory()
        {
            HostName = settings1.HostName,
            Port = settings1.Port,
            UserName = settings1.UserName,
            Password = settings1.Password,
            VirtualHost = settings1.VirtualHost
        };

        var connection = factory.CreateConnection();
        _channel = connection.CreateModel();

        InitializeQueues();
    }

    private void InitializeQueues()
    {
        _channel.ExchangeDeclare("notifications", ExchangeType.Topic, true);

        _channel.QueueDeclare("order_queue", true, false, false);
        _channel.QueueBind("order_queue", "notifications", "notification.email.order.#");

        _channel.QueueDeclare("operation_queue", true, false, false);
        _channel.QueueBind("operation_queue", "notifications", "notification.email.operation.#");
    }

    public void StartConsuming()
    {
        var orderConsumer = new EventingBasicConsumer(_channel);
        orderConsumer.Received += (model, ea) => _ = ProcessOrderUpdate(ea);
        _channel.BasicConsume("order_queue", false, orderConsumer);

        var operationConsumer = new EventingBasicConsumer(_channel);
        operationConsumer.Received += (model, ea) => _ = ProcessOperationUpdate(ea);
        _channel.BasicConsume("operation_queue", false, operationConsumer);
    }

    private async Task ProcessOrderUpdate(BasicDeliverEventArgs ea)
    {
        _logger.LogInformation("Processing order update");
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            var orderDto = JsonSerializer.Deserialize<OrderDto>(json);
            if (orderDto == null) throw new Exception("Invalid OrderDto message");

            var isCustomer = ea.RoutingKey.Contains(".customer.");
            var toEmail = orderDto.Customer.Email;
            var subject = $"Оновлення замовлення #{orderDto.Id}: {orderDto.Status}";

            var body = EmailTemplateHelper.GetOrderEmailTemplate(orderDto, isCustomer);

            var email = new EmailRequest { To = toEmail, Subject = subject, Body = body, IsHtml = true };
            await _emailService.SendAsync(email);

            _channel.BasicAck(ea.DeliveryTag, false);
            _logger.LogInformation("Order update processed and email sent to {Email}", toEmail);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing order update");
            _channel.BasicNack(ea.DeliveryTag, false, true);
        }
    }
    
    private async Task ProcessOperationUpdate(BasicDeliverEventArgs ea)
    {
        _logger.LogInformation("Processing operation update");
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            var operationDto = JsonSerializer.Deserialize<OperationDto>(json);
            if (operationDto == null) throw new Exception("Invalid OperationDto message");

            var toEmail = operationDto.Employee.Email;
            var subject = $"Оновлення операції #{operationDto.Id} в замовленні #{operationDto.Order.Id}";

            var body = EmailTemplateHelper.GetOperationEmailTemplate(operationDto);

            var email = new EmailRequest { To = toEmail, Subject = subject, Body = body, IsHtml = true };
            await _emailService.SendAsync(email);

            _channel.BasicAck(ea.DeliveryTag, false);
            _logger.LogInformation("Operation update processed and email sent to {Email}", toEmail);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing operation update");
            _channel.BasicNack(ea.DeliveryTag, false, true);
        }
    }
}