using System.Diagnostics;
using System.Text;
using System.Text.Json;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using RabbitMQ.Client;

namespace OrderService.Services;

public interface IRabbitMqProducer
{
    void Publish(string routingKey, object message);
}

public class RabbitMqProducer(IConfiguration configuration) : IRabbitMqProducer
{
    private static readonly ActivitySource ActivitySource = new("SAD.Messaging");
    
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
        
        using var activity = ActivitySource.StartActivity($"Publish {routingKey}", ActivityKind.Producer);

        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);
        
        var properties = channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.Headers = new Dictionary<string, object>();

        var contextToInject = activity?.Context ?? Activity.Current?.Context ?? default;
        
        Propagators.DefaultTextMapPropagator.Inject(new PropagationContext(contextToInject, Baggage.Current), properties, (props, key, value) =>
        {
            props.Headers[key] = value;
        });
        
        activity?.SetTag("messaging.system", "rabbitmq");
        activity?.SetTag("messaging.destination_kind", "topic");
        activity?.SetTag("messaging.rabbitmq.routing_key", routingKey);

        channel.BasicPublish(
            exchange: "notifications",
            routingKey: routingKey,
            basicProperties: properties,
            body: body);
    }
}