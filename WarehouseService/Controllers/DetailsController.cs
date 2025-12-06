using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WarehouseService.Database;
using WarehouseService.DTOs;
using WarehouseService.Entities;
using WarehouseService.Extensions;

namespace WarehouseService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DetailsController(WarehouseDbContext context) : BaseController
{
    [HttpGet]
    [Authorize(Roles = "Admin,Worker")]
    public async Task<ActionResult<IEnumerable<Detail>>> GetDetails()
    {
        return await context.Details.ToListAsync();
    }

    [HttpGet("{id}")]
    [Authorize(Roles = "Admin,Worker")]
    public async Task<ActionResult<Detail>> GetPart(int id)
    {
        var part = await context.Details.FindAsync(id);

        if (part == null)
        {
            return NotFound(new { Message = $"Part with ID {id} not found" });
        }

        return Ok(part);
    }

    // Internal endpoint for service-to-service calls (no auth required)
    [HttpGet("internal/{id}")]
    [AllowAnonymous]
    public async Task<ActionResult<Detail>> GetPartInternal(int id)
    {
        var part = await context.Details.FindAsync(id);

        if (part == null)
        {
            return NotFound(new { Message = $"Part with ID {id} not found" });
        }

        return Ok(part);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<Detail>> CreatePart([FromBody] CreateDetailDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var part = new Detail
        {
            Name = dto.Name,
            Price = dto.Price,
            Quantity = dto.Quantity
        };

        context.Details.Add(part);
        await context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetPart), new { id = part.Id }, part);
    }
}