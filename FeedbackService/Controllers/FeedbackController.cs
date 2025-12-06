using System.Security.Claims;
using FeedbackService.Clients;
using FeedbackService.Database;
using FeedbackService.DTOs;
using FeedbackService.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FeedbackService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FeedbackController(FeedbackDbContext db, IOrderClient orderClient, ILogger<FeedbackController> logger) : ControllerBase
{
    [HttpGet("orders/completed")]
    [Authorize(Roles = "Customer,Admin")]
    public async Task<IActionResult> GetCompletedOrders(CancellationToken ct)
    {
        var token = HttpContext.Request.Headers.Authorization.ToString().Replace("Bearer ", "");
        var orders = await orderClient.GetOrdersAsync(token, ct);
        var completed = orders.Where(o => o.Status == OrderStatus.Completed).ToList();
        return Ok(completed);
    }

    [HttpPost]
    [Authorize(Roles = "Customer,Admin")]
    public async Task<IActionResult> Submit([FromBody] SubmitFeedbackRequest request, CancellationToken ct)
    {
        if (request.Rating is < 1 or > 5)
        {
            return BadRequest("Rating must be between 1 and 5");
        }

        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userIdClaim == null || !int.TryParse(userIdClaim, out var userId))
            return Unauthorized("Invalid user token");

        // Ensure order is completed and belongs to customer if customer role
        var token = HttpContext.Request.Headers.Authorization.ToString().Replace("Bearer ", "");
        var orders = await orderClient.GetOrdersAsync(token, ct);
        var order = orders.FirstOrDefault(o => o.Id == request.OrderId);
        if (order == null) return NotFound("Order not found or not accessible");
        if (order.Status != OrderStatus.Completed) return BadRequest("Feedback allowed only for completed orders");

        var role = User.FindFirst(ClaimTypes.Role)?.Value;
        if (role == "Customer")
        {
            // Orders endpoint already returns only user's orders for customer role
        }

        var existing = await db.Feedbacks.FirstOrDefaultAsync(f => f.OrderId == request.OrderId && f.CustomerId == userId, ct);
        if (existing != null) return Conflict("Feedback already submitted for this order by you");

        var feedback = new Feedback
        {
            OrderId = request.OrderId,
            CustomerId = userId,
            Rating = request.Rating,
            Comment = request.Comment?.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Feedbacks.Add(feedback);
        await db.SaveChangesAsync(ct);

        // Create worker ratings based on operations’ employees
        var ops = await orderClient.GetOrderOperationsAsync(request.OrderId, token, ct);
        if (ops?.Operations != null)
        {
            var workerIds = ops.Operations.Select(o => o.Employee.Id).Distinct();
            foreach (var wid in workerIds)
            {
                db.WorkerRatings.Add(new WorkerRating
                {
                    FeedbackId = feedback.Id,
                    WorkerId = wid,
                    Rating = request.Rating
                });
            }
            await db.SaveChangesAsync(ct);
        }

        return CreatedAtAction(nameof(GetByOrder), new { orderId = request.OrderId }, feedback);
    }

    [HttpGet("order/{orderId:int}")]
    [Authorize(Roles = "Customer,Admin,Worker")]
    public async Task<IActionResult> GetByOrder(int orderId, CancellationToken ct)
    {
        var fb = await db.Feedbacks.FirstOrDefaultAsync(f => f.OrderId == orderId, ct);
        if (fb == null) return NotFound();
        return Ok(fb);
    }

    [HttpGet("worker/{workerId:int}/average")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetWorkerAverage(int workerId, CancellationToken ct)
    {
        var ratings = await db.WorkerRatings.Where(w => w.WorkerId == workerId).Select(w => w.Rating).ToListAsync(ct);
        if (ratings.Count == 0) return Ok(new { workerId, average = 0.0, count = 0 });
        var avg = ratings.Average(r => r);
        return Ok(new { workerId, average = Math.Round(avg, 2), count = ratings.Count });
    }

    [HttpGet("worker/{workerId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetWorkerFeedbacks(int workerId, CancellationToken ct)
    {
        var query = from wr in db.WorkerRatings
                    join f in db.Feedbacks on wr.FeedbackId equals f.Id
                    where wr.WorkerId == workerId
                    select new
                    {
                        f.Id,
                        f.OrderId,
                        f.CustomerId,
                        f.Rating,
                        f.Comment,
                        f.CreatedAtUtc,
                        WorkerRating = wr.Rating
                    };
        var list = await query.ToListAsync(ct);
        return Ok(list);
    }
}
