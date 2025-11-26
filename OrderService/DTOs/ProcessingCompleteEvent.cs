namespace OrderService.DTOs;

public class ProcessingCompleteEvent
{
    public int OrderId { get; set; }
    
    public DateTime ReceivedAt { get; set; }
}

