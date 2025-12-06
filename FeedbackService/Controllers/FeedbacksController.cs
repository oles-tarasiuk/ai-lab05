using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FeedbackService.DTOs;
using FeedbackService.Services;

namespace FeedbackService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FeedbacksController : ControllerBase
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
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userIdClaim == null || !int.TryParse(userIdClaim, out var customerId))
        {
            return Unauthorized("Invalid user token");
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
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userIdClaim == null || !int.TryParse(userIdClaim, out var customerId))
        {
            return Unauthorized("Invalid user token");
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

            // Validate rating
            if (dto.Rating < 1 || dto.Rating > 5)
            {
                return BadRequest("Rating must be between 1 and 5");
            }

            // Validate worker ratings
            if (dto.WorkerRatings.Any(wr => wr.Rating < 1 || wr.Rating > 5))
            {
                return BadRequest("Worker ratings must be between 1 and 5");
            }

            var feedback = await _feedbackService.CreateFeedbackAsync(customerId, dto, cancellationToken);
            return CreatedAtAction(nameof(GetFeedbackForOrder), new { orderId = dto.OrderId }, feedback);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already exists"))
        {
            return Conflict(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating feedback for order {OrderId}", dto.OrderId);
            return StatusCode(500, "Error creating feedback");
        }
    }

    [HttpGet("order/{orderId:int}")]
    [Authorize(Roles = "Customer")]
    [ProducesResponseType(typeof(FeedbackDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFeedbackForOrder(int orderId, CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userIdClaim == null || !int.TryParse(userIdClaim, out var customerId))
        {
            return Unauthorized("Invalid user token");
        }

        var feedback = await _feedbackService.GetFeedbackByOrderIdAsync(orderId, customerId, cancellationToken);
        
        if (feedback == null)
        {
            return NotFound($"Feedback not found for order {orderId}");
        }

        return Ok(feedback);
    }
}

