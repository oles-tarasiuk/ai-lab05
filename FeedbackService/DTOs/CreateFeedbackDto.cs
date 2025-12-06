namespace FeedbackService.DTOs;

public record CreateFeedbackDto
{
    public int OrderId { get; set; }
    
    public int Rating { get; set; } // 1-5 stars
    
    public string? Comment { get; set; }
    
    public List<WorkerRatingDto> WorkerRatings { get; set; } = [];
}

public record WorkerRatingDto
{
    public int WorkerId { get; set; }
    
    public int Rating { get; set; } // 1-5 stars
}

