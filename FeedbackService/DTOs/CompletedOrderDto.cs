namespace FeedbackService.DTOs;

public record CompletedOrderDto
{
    public int Id { get; set; }
    
    public string Description { get; set; } = string.Empty;
    
    public DateTime StartDateUtc { get; set; }
    
    public DateTime EndDateUtc { get; set; }
    
    public List<WorkerInfoDto> Workers { get; set; } = [];
    
    public bool HasFeedback { get; set; }
}

public record WorkerInfoDto
{
    public int Id { get; set; }
    
    public string Username { get; set; } = string.Empty;
}

