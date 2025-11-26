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
    IConfiguration configuration,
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

        // Calculate totals
        var restApiTotal = restApi.DeliveryTime + restApi.ProcessingTime;
        var rabbitMqTotal = rabbitMq.DeliveryTime + rabbitMq.ProcessingTime;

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
                    DeliveryTime = restApi.DeliveryTime,
                    ProcessingTime = restApi.ProcessingTime,
                    TotalTime = restApiTotal
                },
                RabbitMq = new
                {
                    DeliveryTime = rabbitMq.DeliveryTime,
                    ProcessingTime = rabbitMq.ProcessingTime,
                    TotalTime = rabbitMqTotal
                },
                FasterApproach = restApiTotal < rabbitMqTotal ? "REST API" : "RabbitMQ",
                TimeDifference = Math.Abs(restApiTotal - rabbitMqTotal),
                TimeDifferencePercent = Math.Abs(restApiTotal - rabbitMqTotal) / Math.Max(restApiTotal, rabbitMqTotal) * 100
            }
        });
    }

    private async Task<TestResult> TestRestApi(OrderCompletedEvent testEvent)
    {
        var totalStartTime = DateTime.UtcNow;
        logger.LogInformation("[Comparison] Testing REST API for Order {OrderId}", testEvent.OrderId);
        
        // Use the warehouse HTTP client which already has proper setup
        var requestStartTime = DateTime.UtcNow;
        var success = await warehouseHttpClient.NotifyOrderCompletedAsync(testEvent);
        var totalTime = (DateTime.UtcNow - totalStartTime).TotalMilliseconds;
        
        // For REST API, we need to get processing time from the response
        // Since we can't easily get it from the current client, we'll make a direct call
        double deliveryTime = 0;
        double processingTime = 0;
        
        try
        {
            var httpClient = new HttpClient();
            httpClient.BaseAddress = new Uri("http://warehouse-service:8080");
            httpClient.Timeout = TimeSpan.FromSeconds(30);
            
            var json = System.Text.Json.JsonSerializer.Serialize(testEvent);
            var content = new System.Net.Http.StringContent(json, System.Text.Encoding.UTF8, "application/json");
            
            var callStartTime = DateTime.UtcNow;
            var response = await httpClient.PostAsync("/api/orders/completed", content);
            var responseTime = (DateTime.UtcNow - callStartTime).TotalMilliseconds;
            
            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync();
                try
                {
                    var responseObj = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(responseBody);
                    if (responseObj.TryGetProperty("ProcessingDurationMs", out var processingTimeProp))
                    {
                        processingTime = processingTimeProp.GetDouble();
                        // Delivery time is total time minus processing time (network overhead)
                        deliveryTime = responseTime - processingTime;
                        if (deliveryTime < 0) deliveryTime = responseTime * 0.1; // Fallback estimate
                    }
                    else
                    {
                        // Estimate: 20% network, 80% processing
                        deliveryTime = responseTime * 0.2;
                        processingTime = responseTime * 0.8;
                    }
                }
                catch
                {
                    deliveryTime = responseTime * 0.2;
                    processingTime = responseTime * 0.8;
                }
            }
            else
            {
                deliveryTime = responseTime;
                processingTime = 0;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[Comparison] Failed to get detailed timing for REST API");
            deliveryTime = totalTime * 0.2;
            processingTime = totalTime * 0.8;
        }
        
        logger.LogInformation("[Comparison] REST API completed in {TotalMs}ms (delivery: {DeliveryMs}ms, processing: {ProcessingMs}ms)", 
            totalTime, deliveryTime, processingTime);
        
        return new TestResult
        (
            "REST API",
            success,
            deliveryTime,
            processingTime,
            totalTime,
            "Delivery time is network round-trip. Processing time from response."
        );
    }

    private async Task<TestResult> TestRabbitMq(OrderCompletedEvent testEvent)
    {
        var totalStartTime = DateTime.UtcNow;
        logger.LogInformation("[Comparison] Testing RabbitMQ for Order {OrderId}", testEvent.OrderId);
        
        // Start listening for completion events
        completionConsumer.StartListening();
        
        // Mark that we're starting processing
        processingTracker.StartProcessing(testEvent.OrderId);
        
        // Publish message (delivery time)
        var publishStartTime = DateTime.UtcNow;
        rabbitMqProducer.Publish("order.completed", testEvent);
        var deliveryTime = (DateTime.UtcNow - publishStartTime).TotalMilliseconds;
        
        logger.LogInformation("[Comparison] RabbitMQ publish completed in {Duration}ms, waiting for processing...", deliveryTime);
        
        // Wait for processing to complete (with timeout)
        var processingCompleted = processingTracker.WaitForCompletion(testEvent.OrderId, timeoutMs: 10000);
        
        double processingTime = 0;
        double totalTime = (DateTime.UtcNow - totalStartTime).TotalMilliseconds;
        
        if (processingCompleted)
        {
            var info = processingTracker.GetProcessingInfo(testEvent.OrderId);
            if (info != null)
            {
                processingTime = info.ProcessingDurationMs;
                logger.LogInformation("[Comparison] RabbitMQ processing completed in {ProcessingMs}ms", processingTime);
            }
        }
        else
        {
            logger.LogWarning("[Comparison] RabbitMQ processing timeout - using total time as estimate");
            processingTime = totalTime - deliveryTime;
        }
        
        // Cleanup
        processingTracker.RemoveProcessingInfo(testEvent.OrderId);
        
        logger.LogInformation("[Comparison] RabbitMQ total time: {TotalMs}ms (delivery: {DeliveryMs}ms, processing: {ProcessingMs}ms)", 
            totalTime, deliveryTime, processingTime);
        
        return new TestResult
        (
            "RabbitMQ",
            processingCompleted,
            deliveryTime,
            processingTime,
            totalTime,
            "Delivery time is publish time. Processing is asynchronous."
        );
    }
}

public record TestResult(
    string Approach, 
    bool Success, 
    double DeliveryTime, 
    double ProcessingTime,
    double TotalTime,
    string Note);

