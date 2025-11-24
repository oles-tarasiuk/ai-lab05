namespace OrderService.DTOs;

public class CreateOperationDto
{
    public string Description { get; set; } = string.Empty;

    public DateTime StartDateUtc { get; set; } = DateTime.UtcNow;

    public float TimeSpent { get; set; }
    
    public int EmployeeId { get; set; }

    public int OrderId { get; set; }

    public int Detailid { get; set; }
}