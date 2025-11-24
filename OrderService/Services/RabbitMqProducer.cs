using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace OrderService.Services;

public interface IRabbitMqProducer
{
    void Publish(string routingKey, object message);
}

public class RabbitMqProducer(IConfiguration configuration) : IRabbitMqProducer
{
    public void Publish(string routingKey, object message)
    {
        var factory = new ConnectionFactory()
        {
            HostName = configuration["RabbitMqSettings:HostName"] ?? "rabbitmq",
            Port = int.Parse(configuration["RabbitMqSettings:Port"] ?? "5672"),
            UserName = configuration["RabbitMqSettings:UserName"] ?? "guest",
            Password = configuration["RabbitMqSettings:Password"] ?? "guest"
        };

        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.ExchangeDeclare("notifications", ExchangeType.Topic, durable: true);

        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        channel.BasicPublish(
            exchange: "notifications",
            routingKey: routingKey,
            basicProperties: null,
            body: body);
    }
}