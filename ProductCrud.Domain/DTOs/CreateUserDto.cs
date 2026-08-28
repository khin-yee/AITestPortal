using System.ComponentModel.DataAnnotations;

namespace ProductCrud.Domain.DTOs;

public class CreateUserDto
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Initial password set by admin.</summary>
    [Required]
    [MinLength(8)]
    public string Password { get; set; } = string.Empty;

    /// <summary>Role to assign: "Admin" or "Staff".</summary>
    [Required]
    public string Role { get; set; } = "Staff";
}
