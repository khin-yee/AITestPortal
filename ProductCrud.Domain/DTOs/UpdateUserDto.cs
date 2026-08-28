using System.ComponentModel.DataAnnotations;

namespace ProductCrud.Domain.DTOs;

public class UpdateUserDto
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Role to assign: "Admin" or "Staff".</summary>
    [Required]
    public string Role { get; set; } = "Staff";

    public bool Blocked { get; set; }

    /// <summary>
    /// Optional. If provided, Auth0 will update the user's password.
    /// Leave null or empty to keep the current password unchanged.
    /// </summary>
    [MinLength(8)]
    public string? NewPassword { get; set; }
}
