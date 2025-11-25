using OrderService.Entities;

namespace NotificationService.Models;

public record Order
{
    public int Id { get; set; }

    public string Description { get; set; } = string.Empty;

    public DateTime StartDateUtc { get; set; }

    public DateTime EndDateUtc { get; set; }

    public OrderStatus Status { get; set; }

    public User Customer { get; set; } = null!;
}