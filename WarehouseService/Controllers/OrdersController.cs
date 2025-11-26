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
    [HttpPost("completed")]
    [AllowAnonymous]
    public async Task<ActionResult> HandleOrderCompleted([FromBody] OrderCompletedEvent orderEvent)
    {
        logger.LogInformation("[REST API] Received order completion for Order {OrderId}", orderEvent.OrderId);

        var receivedAt = DateTime.UtcNow;
        try
        {
            if (orderEvent.UsedParts == null || !orderEvent.UsedParts.Any())
            {
                logger.LogWarning("[REST API] Order {OrderId} has no used parts", orderEvent.OrderId);
                return Ok(new { Message = "No parts to update", OrderId = orderEvent.OrderId });
            }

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
            
            return Ok(new 
            { 
                Message = "Stock updated successfully", 
                OrderId = orderEvent.OrderId,
                ReceivedAt = receivedAt
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[REST API] Error processing Order {OrderId}", orderEvent.OrderId);
            return StatusCode(500, new { Message = "Error processing order completion", Error = ex.Message });
        }
    }
}

