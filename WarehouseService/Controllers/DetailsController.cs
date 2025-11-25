using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WarehouseService.Database;
using WarehouseService.Entities;

namespace WarehouseService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DetailsController : ControllerBase
{
    private readonly WarehouseDbContext _context;

    public DetailsController(WarehouseDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Worker")]
    public async Task<ActionResult<IEnumerable<Detail>>> GetDetails()
    {
        return await _context.Details.ToListAsync();
    }

    [HttpGet("{id}")]
    [Authorize(Roles = "Admin,Worker")]
    public async Task<ActionResult<Detail>> GetPart(int id)
    {
        var part = await _context.Details.FindAsync(id);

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
        var part = await _context.Details.FindAsync(id);

        if (part == null)
        {
            return NotFound(new { Message = $"Part with ID {id} not found" });
        }

        return Ok(part);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<Detail>> CreatePart(Detail part)
    {
        _context.Details.Add(part);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetPart), new { id = part.Id }, part);
    }
}