using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace FeedbackService.Extensions;

/// <summary>
/// Base controller with common functionality for extracting user information from JWT claims
/// </summary>
public abstract class BaseController : ControllerBase
{
    /// <summary>
    /// Gets the current user ID from JWT claims
    /// </summary>
    protected int? GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(userIdClaim, out var userId) ? userId : null;
    }

    /// <summary>
    /// Gets the current user ID from JWT claims, returns unauthorized result if not found
    /// </summary>
    protected IActionResult? ValidateUserId(out int userId)
    {
        userId = 0; // Initialize out parameter
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userIdClaim == null || !int.TryParse(userIdClaim, out userId))
        {
            return Unauthorized("Invalid user token");
        }
        return null;
    }

    /// <summary>
    /// Gets the current user role from JWT claims
    /// </summary>
    protected string? GetUserRole()
    {
        return User.FindFirst(ClaimTypes.Role)?.Value;
    }

    /// <summary>
    /// Gets the current username from JWT claims
    /// </summary>
    protected string? GetUsername()
    {
        return User.FindFirst(ClaimTypes.Name)?.Value;
    }

    /// <summary>
    /// Gets the current user email from JWT claims
    /// </summary>
    protected string? GetUserEmail()
    {
        return User.FindFirst(ClaimTypes.Email)?.Value;
    }
}

