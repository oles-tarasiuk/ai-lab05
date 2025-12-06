using System.ComponentModel.DataAnnotations;

namespace OrderService.DTOs;

public class CreateOperationDto
{
    [Required]
    [StringLength(500, MinimumLength = 1, ErrorMessage = "Description must be between 1 and 500 characters")]
    public string Description { get; set; } = string.Empty;

    public DateTime StartDateUtc { get; set; } = DateTime.UtcNow;

    [Required]
    [Range(0.1f, float.MaxValue, ErrorMessage = "TimeSpent must be greater than 0")]
    public float TimeSpent { get; set; }
    
    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "EmployeeId must be greater than 0")]
    public int EmployeeId { get; set; }

    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "OrderId must be greater than 0")]
    public int OrderId { get; set; }

    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "DetailId must be greater than 0")]
    public int DetailId { get; set; }
}