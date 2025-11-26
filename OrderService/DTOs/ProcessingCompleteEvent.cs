namespace OrderService.DTOs;

public class ProcessingCompleteEvent
{
    public int OrderId { get; set; }
    public double ProcessingDurationMs { get; set; }
    public DateTime CompletedAt { get; set; }
}

