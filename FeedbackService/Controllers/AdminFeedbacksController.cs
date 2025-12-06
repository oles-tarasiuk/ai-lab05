using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FeedbackService.DTOs;
using FeedbackService.Extensions;
using FeedbackService.Services;

namespace FeedbackService.Controllers;

[ApiController]
[Route("api/admin/feedbacks")]
[Authorize(Roles = "Admin")]
public class AdminFeedbacksController : BaseController
{
    private readonly IFeedbackService _feedbackService;
    private readonly ILogger<AdminFeedbacksController> _logger;

    public AdminFeedbacksController(IFeedbackService feedbackService, ILogger<AdminFeedbacksController> logger)
    {
        _feedbackService = feedbackService;
        _logger = logger;
    }

    [HttpGet("orders")]
    [ProducesResponseType(typeof(List<FeedbackDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllFeedbacks(CancellationToken cancellationToken)
    {
        try
        {
            var feedbacks = await _feedbackService.GetAllFeedbacksAsync(cancellationToken);
            return Ok(feedbacks);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all feedbacks");
            return StatusCode(500, "Error retrieving feedbacks");
        }
    }

    [HttpGet("workers/average-ratings")]
    [ProducesResponseType(typeof(List<WorkerAverageRatingDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWorkerAverageRatings(CancellationToken cancellationToken)
    {
        try
        {
            var ratings = await _feedbackService.GetWorkerAverageRatingsAsync(cancellationToken);
            return Ok(ratings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting worker average ratings");
            return StatusCode(500, "Error retrieving worker average ratings");
        }
    }
}

