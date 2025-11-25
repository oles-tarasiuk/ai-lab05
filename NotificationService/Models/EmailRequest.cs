namespace NotificationService.Models;

public class EmailRequest
{
    public string To { get; set; } = string.Empty;
    
    public string? Cc { get; set; }
    
    public string? Bcc { get; set; }
    
    public string Subject { get; set; } = string.Empty;
    
    public string Body { get; set; } = string.Empty;
    
    public bool IsHtml { get; set; }
    
    public List<string>? Attachments { get; set; }
}