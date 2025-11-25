namespace WarehouseService.DTOs;

public class OrderCompletedEvent
{
    public int OrderId { get; set; }
    
    public List<int> UsedParts { get; set; } = [];
}