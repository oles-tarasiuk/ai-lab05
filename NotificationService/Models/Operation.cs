namespace NotificationService.Models;

public record Operation
{
    public int Id { get; set; }
    
    public string Description { get; set; } = string.Empty;

    public DateTime StartDateUtc { get; set; }

    public float TimeSpent { get; set; }
    
    public User Employee { get; set; } = null!;

    public Order Order { get; set; } = null!;
}