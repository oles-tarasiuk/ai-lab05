using System.ComponentModel.DataAnnotations;

namespace FeedbackService.DTOs;

public record CreateFeedbackDto
{
    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "OrderId must be greater than 0")]
    public int OrderId { get; set; }
    
    [Required]
    [Range(1, 5, ErrorMessage = "Rating must be between 1 and 5")]
    public int Rating { get; set; } // 1-5 stars
    
    [MaxLength(1000, ErrorMessage = "Comment cannot exceed 1000 characters")]
    public string? Comment { get; set; }
    
    public List<WorkerRatingDto> WorkerRatings { get; set; } = [];
}

public record WorkerRatingDto
{
    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "WorkerId must be greater than 0")]
    public int WorkerId { get; set; }
    
    [Required]
    [Range(1, 5, ErrorMessage = "Rating must be between 1 and 5")]
    public int Rating { get; set; } // 1-5 stars
}

