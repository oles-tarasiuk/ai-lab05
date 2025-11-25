namespace NotificationService.Models;

public record User
{
    public int Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
    
    public string Telephone { get; set; } = string.Empty;
}