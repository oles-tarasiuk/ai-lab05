namespace OrderService.Entities;

public class Order
{
    public int Id { get; set; }

    public string Description { get; set; } = string.Empty;

    public DateTime StartDateUtc { get; set; } = DateTime.UtcNow;

    public DateTime EndDateUtc { get; set; }

    public OrderStatus Status { get; set; }

    public int CustomerId { get; set; }

    public User Customer { get; set; } = null!;

    public ICollection<Operation> Operations { get; set; } = [];
}