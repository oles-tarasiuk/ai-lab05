using System.Net.Http.Json;
using System.Text.Json;
using FeedbackService.DTOs;

namespace FeedbackService.Services;

public interface IOrderServiceHttpClient
{
    Task<List<CompletedOrderDto>> GetCompletedOrdersByCustomerIdAsync(int customerId, string? authorizationHeader, CancellationToken cancellationToken = default);
    Task<CompletedOrderDto?> GetOrderWithWorkersAsync(int orderId, string? authorizationHeader, CancellationToken cancellationToken = default);
}

public class OrderServiceHttpClient : IOrderServiceHttpClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<OrderServiceHttpClient> _logger;

    public OrderServiceHttpClient(HttpClient httpClient, ILogger<OrderServiceHttpClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string uri, string? authorizationHeader)
    {
        var request = new HttpRequestMessage(method, uri);
        if (!string.IsNullOrEmpty(authorizationHeader))
        {
            request.Headers.Add("Authorization", authorizationHeader);
        }
        return request;
    }

    public async Task<List<CompletedOrderDto>> GetCompletedOrdersByCustomerIdAsync(int customerId, string? authorizationHeader, CancellationToken cancellationToken = default)
    {
        try
        {
            // Call OrderService to get all orders for this customer
            // Filter for completed orders only
            var request = CreateRequest(HttpMethod.Get, "/api/orders", authorizationHeader);
            var response = await _httpClient.SendAsync(request, cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to get orders for customer {CustomerId}. Status: {Status}", 
                    customerId, response.StatusCode);
                return [];
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var ordersJson = JsonSerializer.Deserialize<JsonElement>(json);
            
            var completedOrders = new List<CompletedOrderDto>();
            
            if (ordersJson.ValueKind == JsonValueKind.Array)
            {
                foreach (var orderJson in ordersJson.EnumerateArray())
                {
                    // Filter for completed orders only
                    var status = orderJson.TryGetProperty("status", out var statusProp) 
                        ? statusProp.GetInt32() 
                        : 0;
                    
                    // OrderStatus.Completed = 5
                    if (status == 5)
                    {
                        var orderId = orderJson.GetProperty("id").GetInt32();
                        
                        // Get workers from operations
                        var workers = await GetWorkersForOrderAsync(orderId, authorizationHeader, cancellationToken);
                        
                        // Construct CompletedOrderDto from the orderJson we already have
                        completedOrders.Add(new CompletedOrderDto
                        {
                            Id = orderId,
                            Description = orderJson.TryGetProperty("description", out var descProp) ? descProp.GetString() ?? "" : "",
                            StartDateUtc = orderJson.TryGetProperty("startDateUtc", out var startProp) 
                                ? DateTime.Parse(startProp.GetString() ?? DateTime.UtcNow.ToString())
                                : DateTime.UtcNow,
                            EndDateUtc = orderJson.TryGetProperty("endDateUtc", out var endProp) 
                                ? DateTime.Parse(endProp.GetString() ?? DateTime.UtcNow.ToString())
                                : DateTime.UtcNow,
                            Workers = workers
                        });
                    }
                }
            }

            return completedOrders;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting completed orders for customer {CustomerId}", customerId);
            return [];
        }
    }

    private async Task<List<WorkerInfoDto>> GetWorkersForOrderAsync(int orderId, string? authorizationHeader, CancellationToken cancellationToken = default)
    {
        var workers = new List<WorkerInfoDto>();
        
        try
        {
            // Get operations for this order to find workers
            var operationsRequest = CreateRequest(HttpMethod.Get, $"/api/orders/{orderId}/operations", authorizationHeader);
            var operationsResponse = await _httpClient.SendAsync(operationsRequest, cancellationToken);
            
            if (operationsResponse.IsSuccessStatusCode)
            {
                var operationsJson = await operationsResponse.Content.ReadAsStringAsync(cancellationToken);
                var operations = JsonSerializer.Deserialize<JsonElement>(operationsJson);
                
                if (operations.ValueKind == JsonValueKind.Array)
                {
                    var workerIds = new HashSet<int>();
                    foreach (var operation in operations.EnumerateArray())
                    {
                        if (operation.TryGetProperty("employee", out var employee))
                        {
                            var workerId = employee.TryGetProperty("id", out var idProp) ? idProp.GetInt32() : 0;
                            if (workerId > 0 && workerIds.Add(workerId))
                            {
                                var username = employee.TryGetProperty("username", out var usernameProp) 
                                    ? usernameProp.GetString() ?? $"Worker {workerId}" 
                                    : $"Worker {workerId}";
                                
                                workers.Add(new WorkerInfoDto
                                {
                                    Id = workerId,
                                    Username = username
                                });
                            }
                        }
                    }
                }
            }
            else
            {
                _logger.LogWarning("Failed to get operations for order {OrderId}. Status: {Status}", orderId, operationsResponse.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error getting workers for order {OrderId}", orderId);
        }
        
        return workers;
    }

    public async Task<CompletedOrderDto?> GetOrderWithWorkersAsync(int orderId, string? authorizationHeader, CancellationToken cancellationToken = default)
    {
        try
        {
            // Get all orders and find the one we need
            var request = CreateRequest(HttpMethod.Get, "/api/orders", authorizationHeader);
            var response = await _httpClient.SendAsync(request, cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to get orders. Status: {Status}", response.StatusCode);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var ordersJson = JsonSerializer.Deserialize<JsonElement>(json);
            
            if (ordersJson.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            // Find the specific order
            JsonElement? orderJson = null;
            foreach (var order in ordersJson.EnumerateArray())
            {
                if (order.TryGetProperty("id", out var idProp) && idProp.GetInt32() == orderId)
                {
                    orderJson = order;
                    break;
                }
            }

            if (!orderJson.HasValue)
            {
                _logger.LogWarning("Order {OrderId} not found", orderId);
                return null;
            }

            // Get workers from operations
            var workers = await GetWorkersForOrderAsync(orderId, authorizationHeader, cancellationToken);
            
            var order1 = orderJson.Value;
            return new CompletedOrderDto
            {
                Id = orderId,
                Description = order1.TryGetProperty("description", out var descProp) ? descProp.GetString() ?? "" : "",
                StartDateUtc = order1.TryGetProperty("startDateUtc", out var startProp) 
                    ? DateTime.Parse(startProp.GetString() ?? DateTime.UtcNow.ToString())
                    : DateTime.UtcNow,
                EndDateUtc = order1.TryGetProperty("endDateUtc", out var endProp) 
                    ? DateTime.Parse(endProp.GetString() ?? DateTime.UtcNow.ToString())
                    : DateTime.UtcNow,
                Workers = workers
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting order {OrderId} with workers", orderId);
            return null;
        }
    }
}

