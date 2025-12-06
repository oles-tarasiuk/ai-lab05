using Microsoft.AspNetCore.Mvc;

namespace FeedbackService.Extensions;

/// <summary>
/// Extension methods for standardizing exception handling in controllers
/// </summary>
public static class ExceptionHandlingExtensions
{
    /// <summary>
    /// Handles exceptions and returns appropriate HTTP status codes
    /// </summary>
    public static IActionResult HandleException(this ControllerBase controller, Exception ex, ILogger logger, string context)
    {
        logger.LogError(ex, "Error in {Context}", context);
        
        return ex switch
        {
            ArgumentException argEx => controller.BadRequest(argEx.Message),
            InvalidOperationException opEx when opEx.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase) 
                => controller.Conflict(opEx.Message),
            InvalidOperationException opEx when opEx.Message.Contains("not found", StringComparison.OrdinalIgnoreCase) 
                => controller.NotFound(opEx.Message),
            UnauthorizedAccessException => controller.Forbid(),
            _ => controller.StatusCode(500, new { Message = "An error occurred while processing your request", Error = ex.Message })
        };
    }
}

