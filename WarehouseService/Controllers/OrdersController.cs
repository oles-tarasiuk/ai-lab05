using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WarehouseService.Database;
using WarehouseService.DTOs;

namespace WarehouseService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController(WarehouseDbContext context, ILogger<OrdersController> logger) : ControllerBase
{
    /// <summary>
    /// REST API endpoint for order completion (alternative to RabbitMQ event-driven approach)
    /// This endpoint updates stock when an order is completed
    /// </summary>
    [HttpPost("completed")]
    [AllowAnonymous] // Internal service-to-service call
    public async Task<ActionResult> HandleOrderCompleted([FromBody] OrderCompletedEvent orderEvent)
    {
        var startTime = DateTime.UtcNow;
        logger.LogInformation("[REST API] Received order completion for Order {OrderId}", orderEvent.OrderId);

        try
        {
            if (orderEvent.UsedParts == null || !orderEvent.UsedParts.Any())
            {
                logger.LogWarning("[REST API] Order {OrderId} has no used parts", orderEvent.OrderId);
                return Ok(new { Message = "No parts to update", OrderId = orderEvent.OrderId });
            }

            var processingStart = DateTime.UtcNow;
            
            foreach (var partId in orderEvent.UsedParts)
            {
                var detail = await context.Details.FindAsync(partId);
                if (detail != null)
                {
                    detail.Quantity -= 1;
                    logger.LogInformation("[REST API] Decreased stock for Part #{PartId}. New Quantity: {Quantity}", 
                        detail.Id, detail.Quantity);
                }
                else
                {
                    logger.LogWarning("[REST API] Part #{PartId} not found", partId);
                }
            }

            await context.SaveChangesAsync();
            
            var processingDuration = (DateTime.UtcNow - processingStart).TotalMilliseconds;
            var totalDuration = (DateTime.UtcNow - startTime).TotalMilliseconds;
            
            logger.LogInformation("[REST API] Order {OrderId} processed in {TotalMs}ms (processing: {ProcessingMs}ms)", 
                orderEvent.OrderId, totalDuration, processingDuration);

            return Ok(new 
            { 
                Message = "Stock updated successfully", 
                OrderId = orderEvent.OrderId,
                TotalDurationMs = totalDuration,
                ProcessingDurationMs = processingDuration
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[REST API] Error processing Order {OrderId}", orderEvent.OrderId);
            return StatusCode(500, new { Message = "Error processing order completion", Error = ex.Message });
        }
    }
}

