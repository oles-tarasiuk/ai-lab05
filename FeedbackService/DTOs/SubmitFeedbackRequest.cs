namespace FeedbackService.DTOs;

public record SubmitFeedbackRequest
{
    public int OrderId { get; init; }
    public int Rating { get; init; }
    public string? Comment { get; init; }
}
