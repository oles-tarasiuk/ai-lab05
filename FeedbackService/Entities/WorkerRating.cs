namespace FeedbackService.Entities;

public class WorkerRating
{
    public int Id { get; set; }
    
    public int FeedbackId { get; set; }
    
    public int WorkerId { get; set; }
    
    public int Rating { get; set; } // 1-5 stars
    
    public Feedback Feedback { get; set; } = null!;
}

