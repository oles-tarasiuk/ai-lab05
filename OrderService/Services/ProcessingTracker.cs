namespace OrderService.Services;

/// <summary>
/// Simple in-memory tracker for RabbitMQ processing completion times
/// </summary>
public class ProcessingTracker
{
    private readonly Dictionary<int, ProcessingInfo> _processingInfo = new();
    private readonly object _lock = new();

    public void StartProcessing(int orderId)
    {
        lock (_lock)
        {
            _processingInfo[orderId] = new ProcessingInfo
            {
                OrderId = orderId,
                StartTime = DateTime.UtcNow,
                IsCompleted = false
            };
        }
    }

    public void CompleteProcessing(int orderId, double processingDurationMs)
    {
        lock (_lock)
        {
            if (_processingInfo.TryGetValue(orderId, out var info))
            {
                info.IsCompleted = true;
                info.ProcessingDurationMs = processingDurationMs;
                info.CompletionTime = DateTime.UtcNow;
            }
        }
    }

    public ProcessingInfo? GetProcessingInfo(int orderId)
    {
        lock (_lock)
        {
            return _processingInfo.TryGetValue(orderId, out var info) ? info : null;
        }
    }

    public void RemoveProcessingInfo(int orderId)
    {
        lock (_lock)
        {
            _processingInfo.Remove(orderId);
        }
    }

    public bool WaitForCompletion(int orderId, int timeoutMs = 10000)
    {
        var startWait = DateTime.UtcNow;
        while ((DateTime.UtcNow - startWait).TotalMilliseconds < timeoutMs)
        {
            var info = GetProcessingInfo(orderId);
            if (info?.IsCompleted == true)
            {
                return true;
            }
            Thread.Sleep(50); // Poll every 50ms
        }
        return false;
    }
}

public class ProcessingInfo
{
    public int OrderId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? CompletionTime { get; set; }
    public bool IsCompleted { get; set; }
    public double ProcessingDurationMs { get; set; }
}

