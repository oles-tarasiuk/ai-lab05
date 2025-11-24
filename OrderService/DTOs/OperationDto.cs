using BusinessLogic.DTOs;

namespace OrderService.DTOs;

public record OperationDto
{
    public int Id { get; set; }
    
    public string Description { get; set; } = string.Empty;

    public DateTime StartDateUtc { get; set; }

    public float TimeSpent { get; set; }
    
    public UserDto Employee { get; set; } = null!;

    public OrderDto Order { get; set; } = null!;
}