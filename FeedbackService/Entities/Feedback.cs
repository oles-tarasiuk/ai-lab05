namespace FeedbackService.Entities;

public class Feedback
{
    public int Id { get; set; }
    
    public int OrderId { get; set; }
    
    public int CustomerId { get; set; }
    
    public int Rating { get; set; } // 1-5 stars
    
    public string? Comment { get; set; }
    
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    
    public ICollection<WorkerRating> WorkerRatings { get; set; } = [];
}

