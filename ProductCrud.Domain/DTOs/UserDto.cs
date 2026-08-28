namespace ProductCrud.Domain.DTOs;

public class UserDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = [];
    public bool Blocked { get; set; }
    public DateTime CreatedAt { get; set; }
}
