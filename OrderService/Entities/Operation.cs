namespace OrderService.Entities;

public class Operation
{
    public int Id { get; set; }

    public string Description { get; set; } = string.Empty;

    public DateTime StartDateUtc { get; set; } = DateTime.UtcNow;

    public float TimeSpent { get; set; }

    public int EmployeeId { get; set; }

    public int OrderId { get; set; }

    public int DetailId { get; set; }
    
    public User Employee { get; set; } = null!;

    public Order Order { get; set; } = null!;
}