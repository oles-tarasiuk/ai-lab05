using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace OrderService.Extensions;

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

    /// <summary>
    /// Gets user information from JWT claims with fallback defaults
    /// </summary>
    protected (int userId, string username, string email, string role) GetUserInfo(int? fallbackUserId = null)
    {
        var userId = GetUserId() ?? fallbackUserId ?? 0;
        var username = GetUsername() ?? $"User {userId}";
        var email = GetUserEmail() ?? $"user{userId}@example.com";
        var role = GetUserRole() ?? "Unknown";
        return (userId, username, email, role);
    }

    /// <summary>
    /// Checks if the current user has the specified role
    /// </summary>
    protected bool HasRole(string role)
    {
        return GetUserRole() == role;
    }

    /// <summary>
    /// Checks if the current user has any of the specified roles
    /// </summary>
    protected bool HasAnyRole(params string[] roles)
    {
        var userRole = GetUserRole();
        return userRole != null && roles.Contains(userRole);
    }
}

