namespace FeedbackService.DTOs;

public record WorkerAverageRatingDto
{
    public int WorkerId { get; set; }
    
    public string WorkerUsername { get; set; } = string.Empty;
    
    public double AverageRating { get; set; }
    
    public int TotalRatings { get; set; }
}

