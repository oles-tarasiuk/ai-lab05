namespace FeedbackService.Entities;

public class Feedback
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int CustomerId { get; set; }
    public string? Comment { get; set; }
    public int Rating { get; set; } // 1-5
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
