using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Database;
using OrderService.DTOs;
using OrderService.Mappers;
using OrderService.Services;

namespace OrderService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController(WorkOrderService workOrderService, OrderDbContext context, ILogger<OrdersController> logger) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "Customer,Admin")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateOrder(
        [FromBody] CreateOrderDto orderDto,
        CancellationToken cancellationToken)
    {
        try
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim == null || !int.TryParse(userIdClaim, out var userId))
            {
                return Unauthorized("Invalid user token");
            }

            // Customers can only create orders for themselves
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole == "Customer" && orderDto.CustomerId != userId)
            {
                return Forbid("Customers can only create orders for themselves");
            }

            // Get user information from JWT claims
            var username = User.FindFirst(ClaimTypes.Name)?.Value ?? $"User {orderDto.CustomerId}";
            var email = User.FindFirst(ClaimTypes.Email)?.Value ?? $"user{orderDto.CustomerId}@example.com";

            var order = await workOrderService.CreateOrderAsync(orderDto, username, email, cancellationToken);
            return CreatedAtAction(nameof(GetOrders), new { id = order.Id }, order);
        }
        catch (Exception ex) when (ex.Message.Contains("not found"))
        {
            logger.LogError(ex, "Order could not be created");
            return NotFound(ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Order could not be created");
            return BadRequest(ex.Message);
        }
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<OrderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOrders([FromQuery] bool forOperations = false, CancellationToken cancellationToken = default)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userIdClaim == null || !int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized("Invalid user token");
        }

        var userRole = User.FindFirst(ClaimTypes.Role)?.Value;

        // If forOperations is true and user is Worker, return all orders (for creating operations)
        if (forOperations && userRole == "Worker")
        {
            var allOrders = await workOrderService.GetOrdersAsync(cancellationToken);
            return Ok(allOrders);
        }

        var orders = userRole switch
        {
            "Admin" => await workOrderService.GetOrdersAsync(cancellationToken),
            "Customer" => await workOrderService.GetOrdersByCustomerIdAsync(userId, cancellationToken),
            "Worker" => await workOrderService.GetOrdersByWorkerIdAsync(userId, cancellationToken),
            _ => throw new UnauthorizedAccessException("Invalid role")
        };

        return Ok(orders);
    }

    [HttpPatch("{orderId:int}/status")]
    [Authorize(Roles = "Admin,Worker")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateOrderStatus(
        int orderId,
        [FromBody] UpdateOrderStatusDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim == null || !int.TryParse(userIdClaim, out var userId))
            {
                return Unauthorized("Invalid user token");
            }

            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            
            // Workers can only update orders they've worked on
            if (userRole == "Worker")
            {
                var hasWorkedOnOrder = await context.Operations
                    .AnyAsync(o => o.OrderId == orderId && o.EmployeeId == userId, cancellationToken);
                
                if (!hasWorkedOnOrder)
                {
                    return Forbid("Workers can only update orders they have worked on");
                }
            }

            var order = await workOrderService.UpdateOrderStatusAsync(
                orderId, 
                request.Status, 
                cancellationToken);
            
            return Ok(order);
        }
        catch (Exception ex) when (ex.Message.Contains("not found"))
        {
            logger.LogError(ex, "Could not update order");
            return NotFound(ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not update order");
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("{orderId:int}/operations")]
    [ProducesResponseType(typeof(List<OperationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrderOperations(int orderId, CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userIdClaim == null || !int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized("Invalid user token");
        }

        var userRole = User.FindFirst(ClaimTypes.Role)?.Value;

        // Check if user has access to this order
        var order = await context.Orders
            .Include(o => o.Customer)
            .Include(o => o.Operations)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order == null)
        {
            return NotFound("Order not found");
        }

        // Admin can see all, Customer can see their own, Worker can see orders they worked on
        var hasAccess = userRole switch
        {
            "Admin" => true,
            "Customer" => order.CustomerId == userId,
            "Worker" => order.Operations.Any(op => op.EmployeeId == userId),
            _ => false
        };

        if (!hasAccess)
        {
            return Forbid("You don't have access to this order");
        }

        var operations = await context.Operations
            .Where(o => o.OrderId == orderId)
            .Include(o => o.Employee)
            .Include(o => o.Order)
            .ThenInclude(o => o.Customer)
            .ToListAsync(cancellationToken);

        var operationDtos = operations.Select(o => o.ToDto()).ToList();
        return Ok(operationDtos);
    }
}