using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace WarehouseService.Extensions;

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
    /// Gets the current user role from JWT claims
    /// </summary>
    protected string? GetUserRole()
    {
        return User.FindFirst(ClaimTypes.Role)?.Value;
    }
}

