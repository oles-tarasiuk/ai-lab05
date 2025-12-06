namespace FeedbackService.DTOs;

public record FeedbackDto
{
    public int Id { get; set; }
    
    public int OrderId { get; set; }
    
    public int CustomerId { get; set; }
    
    public int Rating { get; set; }
    
    public string? Comment { get; set; }
    
    public DateTime CreatedAtUtc { get; set; }
    
    public List<WorkerRatingDto> WorkerRatings { get; set; } = [];
}

