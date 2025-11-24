using Microsoft.AspNetCore.Mvc;
using OrderService.DTOs;
using OrderService.Services;

namespace OrderService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OperationsController(OperationsService operationsService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(OperationDto),StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddOperation(
        [FromBody] CreateOperationDto operationDto,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await operationsService.AddOperationAsync(operationDto, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex) when (ex.Message.Contains("not found"))
        {
            return NotFound(ex.Message);
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }
}