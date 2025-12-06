using System.Text;
using System.Text.Json;
using OrderService.DTOs;

namespace OrderService.Services;

public interface IWarehouseHttpClient
{
    Task<bool> NotifyOrderCompletedAsync(OrderCompletedEvent orderEvent, CancellationToken cancellationToken = default);
    Task<bool> DetailExistsAsync(int detailId, CancellationToken cancellationToken = default);
}

/// <summary>
/// REST API client for communicating with WarehouseService (alternative to RabbitMQ)
/// </summary>
public class WarehouseHttpClient : IWarehouseHttpClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<WarehouseHttpClient> _logger;
    private readonly string _warehouseUrl;

    public WarehouseHttpClient(
        HttpClient httpClient,
        ILogger<WarehouseHttpClient> logger)
    {
        _httpClient = httpClient;
        _warehouseUrl = httpClient.BaseAddress?.ToString() ?? "http://warehouse-service:8080";
        _logger = logger;
    }

    public async Task<bool> NotifyOrderCompletedAsync(OrderCompletedEvent orderEvent, CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;
        _logger.LogInformation("[REST API] Sending order completion notification for Order {OrderId}", orderEvent.OrderId);

        try
        {
            var json = JsonSerializer.Serialize(orderEvent);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("/api/orders/completed", content, cancellationToken);
            var duration = (DateTime.UtcNow - startTime).TotalMilliseconds;

            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogInformation("[REST API] Order {OrderId} completed in {Duration}ms", orderEvent.OrderId, duration);
                
                // Try to parse processing time from response
                try
                {
                    var responseObj = JsonSerializer.Deserialize<JsonElement>(responseBody);
                    if (responseObj.TryGetProperty("ProcessingDurationMs", out var processingTime))
                    {
                        return true; // Processing time will be extracted by caller
                    }
                }
                catch { }
                
                return true;
            }
            else
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("[REST API] Failed for Order {OrderId}. Status: {Status}", orderEvent.OrderId, response.StatusCode);
                return false;
            }
        }
        catch (Exception ex)
        {
            var duration = (DateTime.UtcNow - startTime).TotalMilliseconds;
            _logger.LogError(ex, "[REST API] Error for Order {OrderId} after {Duration}ms", orderEvent.OrderId, duration);
            return false;
        }
    }

    public async Task<bool> DetailExistsAsync(int detailId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/details/internal/{detailId}", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error checking if detail {DetailId} exists", detailId);
            return false;
        }
    }
}

