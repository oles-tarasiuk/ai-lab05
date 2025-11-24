namespace OrderService.DTOs;

public class CreateOrderDto
{
    public string Description { get; set; } = string.Empty;

    public DateTime StartDateUtc { get; set; }

    public DateTime EndDateUtc { get; set; }

    public int CustomerId { get; set; }
}