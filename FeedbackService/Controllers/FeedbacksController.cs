using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FeedbackService.DTOs;
using FeedbackService.Extensions;
using FeedbackService.Services;

namespace FeedbackService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FeedbacksController : BaseController
{
    private readonly IFeedbackService _feedbackService;
    private readonly IOrderServiceHttpClient _orderServiceHttpClient;
    private readonly ILogger<FeedbacksController> _logger;

    public FeedbacksController(
        IFeedbackService feedbackService,
        IOrderServiceHttpClient orderServiceHttpClient,
        ILogger<FeedbacksController> logger)
    {
        _feedbackService = feedbackService;
        _orderServiceHttpClient = orderServiceHttpClient;
        _logger = logger;
    }

    [HttpGet("completed-orders")]
    [Authorize(Roles = "Customer")]
    [ProducesResponseType(typeof(List<CompletedOrderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCompletedOrders(CancellationToken cancellationToken)
    {
        if (ValidateUserId(out var customerId) is { } unauthorizedResult)
        {
            return unauthorizedResult;
        }

        try
        {
            var authHeader = Request.Headers["Authorization"].ToString();
            var orders = await _orderServiceHttpClient.GetCompletedOrdersByCustomerIdAsync(customerId, authHeader, cancellationToken);
            
            // Check which orders already have feedback
            foreach (var order in orders)
            {
                order.HasFeedback = await _feedbackService.OrderHasFeedbackAsync(order.Id, customerId, cancellationToken);
            }

            return Ok(orders);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting completed orders for customer {CustomerId}", customerId);
            return StatusCode(500, "Error retrieving completed orders");
        }
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ProducesResponseType(typeof(FeedbackDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateFeedback([FromBody] CreateFeedbackDto dto, CancellationToken cancellationToken)
    {
        if (ValidateUserId(out var customerId) is { } unauthorizedResult)
        {
            return unauthorizedResult;
        }

        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var authHeader = Request.Headers["Authorization"].ToString();
            
            // Validate that the order exists and is completed
            var order = await _orderServiceHttpClient.GetOrderWithWorkersAsync(dto.OrderId, authHeader, cancellationToken);
            if (order == null)
            {
                return NotFound($"Order {dto.OrderId} not found");
            }

            var feedback = await _feedbackService.CreateFeedbackAsync(customerId, dto, cancellationToken);
            return CreatedAtAction(nameof(GetFeedbackForOrder), new { orderId = dto.OrderId }, feedback);
        }
        catch (Exception ex)
        {
            return this.HandleException(ex, _logger, $"creating feedback for order {dto.OrderId}");
        }
    }

    [HttpGet("order/{orderId:int}")]
    [Authorize(Roles = "Customer")]
    [ProducesResponseType(typeof(FeedbackDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFeedbackForOrder(int orderId, CancellationToken cancellationToken)
    {
        if (ValidateUserId(out var customerId) is { } unauthorizedResult)
        {
            return unauthorizedResult;
        }

        var feedback = await _feedbackService.GetFeedbackByOrderIdAsync(orderId, customerId, cancellationToken);
        
        if (feedback == null)
        {
            return NotFound($"Feedback not found for order {orderId}");
        }

        return Ok(feedback);
    }
}

