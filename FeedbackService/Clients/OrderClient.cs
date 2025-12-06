using System.Net.Http.Headers;
using System.Text.Json;

namespace FeedbackService.Clients;

public interface IOrderClient
{
    Task<List<OrderSummary>> GetOrdersAsync(string bearerToken, CancellationToken ct);
    Task<OrderOperations?> GetOrderOperationsAsync(int orderId, string bearerToken, CancellationToken ct);
}

public class OrderClient(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<OrderClient> logger) : IOrderClient
{
    private readonly string _baseUrl = configuration["OrderServiceUrl"] ?? Environment.GetEnvironmentVariable("OrderUrl") ?? "http://order-service:8080";

    public async Task<List<OrderSummary>> GetOrdersAsync(string bearerToken, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient();
        client.BaseAddress = new Uri(_baseUrl);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        using var resp = await client.GetAsync("/api/orders", ct);
        if (!resp.IsSuccessStatusCode)
        {
            logger.LogWarning("OrderService /api/orders responded {Status}", resp.StatusCode);
            return new List<OrderSummary>();
        }
        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        var orders = await JsonSerializer.DeserializeAsync<List<OrderSummary>>(stream, _jsonOptions, ct) ?? new List<OrderSummary>();
        Console.WriteLine(JsonSerializer.Serialize(orders, _jsonOptions));
        
        return orders;
    }

    public async Task<OrderOperations?> GetOrderOperationsAsync(int orderId, string bearerToken, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient();
        client.BaseAddress = new Uri(_baseUrl);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        using var resp = await client.GetAsync($"/api/orders/{orderId}/operations", ct);
        if (!resp.IsSuccessStatusCode)
        {
            logger.LogWarning("OrderService /api/orders/{OrderId}/operations responded {Status}", orderId, resp.StatusCode);
            return null;
        }
        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        var ops = await JsonSerializer.DeserializeAsync<List<OperationDto>>(stream, _jsonOptions, ct) ?? new();
        if (ops.Count == 0) return new OrderOperations { Order = null, Operations = ops };
        return new OrderOperations { Order = ops.First().Order, Operations = ops };
    }

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };
}

public record OrderSummary
{
    public int Id { get; init; }
    public DateTime StartDateUtc { get; init; }
    public DateTime EndDateUtc { get; init; }
    public OrderStatus Status { get; init; }
    public string Description { get; init; } = string.Empty;
}

public enum OrderStatus
{
    Created = 1,
    InProgress = 2,
    Pending = 3,
    Canceled = 4,
    Completed = 5
}

public record OperationDto
{
    public int Id { get; init; }
    public string Description { get; init; } = string.Empty;
    public float TimeSpent { get; init; }
    public UserDto Employee { get; init; } = null!;
    public OrderSummary Order { get; init; } = null!;
}

public record UserDto
{
    public int Id { get; init; }
    public string Username { get; init; } = string.Empty;
}

public class OrderOperations
{
    public OrderSummary? Order { get; init; }
    public List<OperationDto> Operations { get; init; } = new();
}
