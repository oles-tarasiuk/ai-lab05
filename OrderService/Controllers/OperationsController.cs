using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderService.DTOs;
using OrderService.Services;

namespace OrderService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OperationsController(OperationsService operationsService, ILogger<OperationsController> logger) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "Worker,Admin")]
    [ProducesResponseType(typeof(OperationDto),StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddOperation(
        [FromBody] CreateOperationDto operationDto,
        CancellationToken cancellationToken)
    {
        try
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userIdClaim == null || !int.TryParse(userIdClaim, out var userId))
            {
                return Unauthorized("Invalid user token");
            }

            // Workers can only add operations for themselves
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole == "Worker" && operationDto.EmployeeId != userId)
            {
                return Forbid("Workers can only add operations for themselves");
            }

            // Get user information from JWT claims
            var username = User.FindFirst(ClaimTypes.Name)?.Value ?? $"User {operationDto.EmployeeId}";
            var email = User.FindFirst(ClaimTypes.Email)?.Value ?? $"user{operationDto.EmployeeId}@example.com";

            var result = await operationsService.AddOperationAsync(operationDto, username, email, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex) when (ex.Message.Contains("not found"))
        {
            logger.LogError(ex, ex.Message);
            return NotFound(ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, ex.Message);
            return BadRequest(ex.Message);
        }
    }
}