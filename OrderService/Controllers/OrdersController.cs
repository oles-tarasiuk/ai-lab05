using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Database;
using OrderService.DTOs;
using OrderService.Extensions;
using OrderService.Mappers;
using OrderService.Services;

namespace OrderService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController(WorkOrderService workOrderService, OrderDbContext context, ILogger<OrdersController> logger) : BaseController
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
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            if (ValidateUserId(out var userId) is { } unauthorizedResult)
            {
                return unauthorizedResult;
            }

            // Customers can only create orders for themselves
            var userRole = GetUserRole();
            if (userRole == "Customer" && orderDto.CustomerId != userId)
            {
                return Forbid("Customers can only create orders for themselves");
            }

            // Get user information from JWT claims
            var (_, username, email, _) = GetUserInfo(orderDto.CustomerId); // userId and role discarded as not needed

            var order = await workOrderService.CreateOrderAsync(orderDto, username, email, cancellationToken);
            return CreatedAtAction(nameof(GetOrders), new { id = order.Id }, order);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogError(ex, "Order could not be created: {Error}", ex.Message);
            return NotFound(ex.Message);
        }
        catch (ArgumentException ex)
        {
            logger.LogError(ex, "Invalid argument when creating order: {Error}", ex.Message);
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error creating order");
            return BadRequest("An error occurred while creating the order");
        }
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<OrderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOrders([FromQuery] bool forOperations = false, CancellationToken cancellationToken = default)
    {
        if (ValidateUserId(out var userId) is { } unauthorizedResult)
        {
            return unauthorizedResult;
        }

        var userRole = GetUserRole();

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
            if (ValidateUserId(out var userId) is { } unauthorizedResult)
            {
                return unauthorizedResult;
            }

            var userRole = GetUserRole();
            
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
        catch (InvalidOperationException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogError(ex, "Could not update order: {Error}", ex.Message);
            return NotFound(ex.Message);
        }
        catch (ArgumentException ex)
        {
            logger.LogError(ex, "Invalid argument when updating order: {Error}", ex.Message);
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error updating order");
            return BadRequest("An error occurred while updating the order");
        }
    }

    [HttpGet("{orderId:int}/operations")]
    [ProducesResponseType(typeof(List<OperationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrderOperations(int orderId, CancellationToken cancellationToken)
    {
        if (ValidateUserId(out var userId) is { } unauthorizedResult)
        {
            return unauthorizedResult;
        }

        var userRole = GetUserRole();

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