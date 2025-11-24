using BusinessLogic.DTOs;
using OrderService.Entities;

namespace OrderService.DTOs;

public record OrderDto
{
    public int Id { get; set; }

    public string Description { get; set; } = string.Empty;

    public DateTime StartDateUtc { get; set; }

    public DateTime EndDateUtc { get; set; }

    public OrderStatus Status { get; set; }

    public UserDto Customer { get; set; } = null!;
}