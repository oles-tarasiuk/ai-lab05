using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderService.DTOs;
using OrderService.Extensions;
using OrderService.Services;

namespace OrderService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OperationsController(OperationsService operationsService, ILogger<OperationsController> logger) : BaseController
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
            if (ValidateUserId(out var userId) is { } unauthorizedResult)
            {
                return unauthorizedResult;
            }

            // Workers can only add operations for themselves
            var userRole = GetUserRole();
            if (userRole == "Worker" && operationDto.EmployeeId != userId)
            {
                return Forbid("Workers can only add operations for themselves");
            }

            // Get user information from JWT claims
            var (_, username, email, _) = GetUserInfo(operationDto.EmployeeId);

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