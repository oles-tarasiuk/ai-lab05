using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderService.DTOs;
using OrderService.Services;

namespace OrderService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class ComparisonController(
    IRabbitMqProducer rabbitMqProducer,
    IWarehouseHttpClient warehouseHttpClient,
    ProcessingTracker processingTracker,
    ProcessingCompletionConsumer completionConsumer,
    ILogger<ComparisonController> logger) : ControllerBase
{
    /// <summary>
    /// Compare both REST API and RabbitMQ approaches including delivery + processing time
    /// </summary>
    [HttpPost("test")]
    public async Task<ActionResult> CompareApproaches([FromQuery] int orderId = 1)
    {
        var testEvent = new OrderCompletedEvent
        {
            OrderId = orderId,
            UsedParts = [1, 2, 3]
        };

        // Test REST API (synchronous - includes delivery + processing)
        var restApi = await TestRestApi(testEvent);

        // Test RabbitMQ (asynchronous - need to wait for processing)
        var rabbitMq = await TestRabbitMq(testEvent);

        return Ok(new
        {
            Message = "Comparison completed. Check logs for detailed timing information.",
            Results = new
            {
                rabbitMq,
                restApi
            },
            Summary = new
            {
                RestApi = new
                {
                    restApi.DeliveryTime,
                },
                RabbitMq = new
                {
                    rabbitMq.DeliveryTime,
                },
                FasterApproach = restApi.DeliveryTime < rabbitMq.DeliveryTime ? "REST API" : "RabbitMQ",
                TimeDifference = Math.Abs(restApi.DeliveryTime - rabbitMq.DeliveryTime),
                TimeDifferencePercent = Math.Abs(restApi.DeliveryTime - rabbitMq.DeliveryTime) /
                    Math.Max(restApi.DeliveryTime, rabbitMq.DeliveryTime) * 100
            }
        });
    }

    private async Task<TestResult> TestRestApi(OrderCompletedEvent testEvent)
    {
        logger.LogInformation("[Comparison] Testing REST API for Order {OrderId}", testEvent.OrderId);

        // Use the warehouse HTTP client which already has proper setup
        var success = await warehouseHttpClient.NotifyOrderCompletedAsync(testEvent);

        // For REST API, we need to get processing time from the response
        // Since we can't easily get it from the current client, we'll make a direct call
        double deliveryTime;

        try
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };
            var httpClient = new HttpClient(handler);
            httpClient.BaseAddress = new Uri("http://warehouse-service:8080");
            httpClient.Timeout = TimeSpan.FromSeconds(30);

            var json = System.Text.Json.JsonSerializer.Serialize(testEvent);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var startedAt = DateTime.UtcNow;
            var response = await httpClient.PostAsync("/api/orders/completed", content);

            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync();
                logger.LogInformation(responseBody);
                var responseObj =
                    System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(responseBody);
                if (responseObj.TryGetProperty("receivedAt", out var receivedAt))
                {
                    deliveryTime = (receivedAt.GetDateTimeOffset() - startedAt).TotalMilliseconds;
                }
                else
                {
                    throw new InvalidOperationException("Unable to deserialize response body");
                }
            }
            else
            {
                var reasonPhrase = response.ReasonPhrase ?? "Unknown error";
                throw new HttpRequestException($"HTTP request failed with status {response.StatusCode}: {reasonPhrase}");
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[Comparison] Failed to get detailed timing for REST API");
            return new TestResult
            (
                "REST API",
                false,
                -1,
                "Delivery time is network round-trip. Processing time from response."
            );
        }

        logger.LogInformation(
            "[Comparison] REST API completed in {TotalMs}ms",
            deliveryTime);

        return new TestResult
        (
            "REST API",
            success,
            deliveryTime,
            "Delivery time is network round-trip. Processing time from response."
        );
    }

    private async Task<TestResult> TestRabbitMq(OrderCompletedEvent testEvent)
    {
        logger.LogInformation("[Comparison] Testing RabbitMQ for Order {OrderId}", testEvent.OrderId);
        
        // Start listening for completion events
        completionConsumer.StartListening();

        // Mark that we're starting processing
        processingTracker.StartProcessing(testEvent.OrderId);

        var startedAt = DateTime.UtcNow;
        // Publish message (delivery time)
        rabbitMqProducer.Publish("order.completed", testEvent);

        logger.LogInformation("[Comparison] RabbitMQ publish completed, waiting for processing...");

        if (!processingTracker.WaitForCompletion(testEvent.OrderId, timeoutMs: 10000))
        {
            return new TestResult("RabbitMQ",
                false,
                -1,
                "Delivery time is publish time. Processing is asynchronous.");
        }

        var deliveryTime = 0d;
        var info = processingTracker.GetProcessingInfo(testEvent.OrderId);
        if (info != null)
        {
            deliveryTime = (info.ReceivedAt - startedAt)!.Value.TotalMilliseconds;
        }

        // Cleanup
        processingTracker.RemoveProcessingInfo(testEvent.OrderId);

        logger.LogInformation("[Comparison] RabbitMQ completed. Processing: {ProcessingMs}ms, Total: {DeliveryMs}ms", 
            deliveryTime, deliveryTime);

        return new TestResult
        (
            "RabbitMQ",
            true,
            deliveryTime,
            "Delivery time is publish time. Processing is asynchronous."
        );
    }
}

public record TestResult(
    string Approach,
    bool Success,
    double DeliveryTime,
    string Note);