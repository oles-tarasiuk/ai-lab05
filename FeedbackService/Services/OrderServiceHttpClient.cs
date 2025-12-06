using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using FeedbackService.Constants;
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
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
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
                    
                    if (status == FeedbackConstants.OrderStatusCompleted)
                    {
                        var orderId = orderJson.GetProperty("id").GetInt32();
                        
                        // Get workers from operations
                        var workers = await GetWorkersForOrderAsync(orderId, authorizationHeader, cancellationToken);
                        
                        // Construct CompletedOrderDto from the orderJson we already have
                        var completedOrder = BuildCompletedOrderDto(orderId, orderJson, workers);
                        completedOrders.Add(completedOrder);
                    }
                }
            }

            return completedOrders;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error getting completed orders for customer {CustomerId}", customerId);
            return [];
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "JSON deserialization error getting completed orders for customer {CustomerId}", customerId);
            return [];
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting completed orders for customer {CustomerId}", customerId);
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
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "HTTP error getting workers for order {OrderId}", orderId);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "JSON deserialization error getting workers for order {OrderId}", orderId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unexpected error getting workers for order {OrderId}", orderId);
        }
        
        return workers;
    }

    public async Task<CompletedOrderDto?> GetOrderWithWorkersAsync(int orderId, string? authorizationHeader, CancellationToken cancellationToken = default)
    {
        try
        {
            var orderJson = await FindOrderByIdAsync(orderId, authorizationHeader, cancellationToken);
            if (!orderJson.HasValue)
            {
                return null;
            }

            var workers = await GetWorkersForOrderAsync(orderId, authorizationHeader, cancellationToken);
            return BuildCompletedOrderDto(orderId, orderJson.Value, workers);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error getting order {OrderId} with workers", orderId);
            return null;
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "JSON deserialization error getting order {OrderId} with workers", orderId);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting order {OrderId} with workers", orderId);
            return null;
        }
    }

    private async Task<JsonElement?> FindOrderByIdAsync(int orderId, string? authorizationHeader, CancellationToken cancellationToken)
    {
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

        foreach (var order in ordersJson.EnumerateArray())
        {
            if (order.TryGetProperty("id", out var idProp) && idProp.GetInt32() == orderId)
            {
                return order;
            }
        }

        _logger.LogWarning("Order {OrderId} not found", orderId);
        return null;
    }

    private CompletedOrderDto BuildCompletedOrderDto(int orderId, JsonElement orderElement, List<WorkerInfoDto> workers)
    {
        var description = ExtractStringProperty(orderElement, "description") ?? string.Empty;
        var startDate = ParseDateTime(orderElement, "startDateUtc");
        var endDate = ParseDateTime(orderElement, "endDateUtc");

        return new CompletedOrderDto
        {
            Id = orderId,
            Description = description,
            StartDateUtc = startDate,
            EndDateUtc = endDate,
            Workers = workers
        };
    }

    private static string? ExtractStringProperty(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var prop) ? prop.GetString() : null;
    }

    private static DateTime ParseDateTime(JsonElement element, string propertyName)
    {
        var dateStr = ExtractStringProperty(element, propertyName);
        if (string.IsNullOrEmpty(dateStr))
        {
            return DateTime.UtcNow;
        }

        return DateTime.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsedDate)
            ? parsedDate
            : DateTime.UtcNow;
    }
}

