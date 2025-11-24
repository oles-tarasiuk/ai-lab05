namespace BusinessLogic.DTOs;

public record UserDto
{
    public int Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
    
    public string Telephone { get; set; } = string.Empty;
}