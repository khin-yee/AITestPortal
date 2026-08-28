using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductCrud.API.Models;
using ProductCrud.Domain.DTOs;
using ProductCrud.Domain.Interfaces;

namespace ProductCrud.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "AdminOnly")]
public class UsersController : ControllerBase
{
    private readonly IUserManagementService _service;
    private readonly ILogger<UsersController> _logger;

    public UsersController(IUserManagementService service, ILogger<UsersController> logger)
    {
        _service = service;
        _logger = logger;
    }

    /// <summary>Get all Auth0 users.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IEnumerable<UserDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll()
    {
        var users = await _service.GetAllUsersAsync();
        return Ok(ApiResponse<IEnumerable<UserDto>>.Ok(users));
    }

    /// <summary>Get user by Auth0 user ID.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id)
    {
        var user = await _service.GetUserByIdAsync(id);
        if (user is null)
            return NotFound(ApiResponse.Fail($"User with ID '{id}' not found."));

        return Ok(ApiResponse<UserDto>.Ok(user));
    }

    /// <summary>Create a new Auth0 user. Admin sets the initial password.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateUserDto dto)
    {
        var created = await _service.CreateUserAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id },
            ApiResponse<UserDto>.Ok(created));
    }

    /// <summary>Update an existing Auth0 user. Optionally changes the password.</summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(ApiResponse<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateUserDto dto)
    {
        var updated = await _service.UpdateUserAsync(id, dto);
        if (updated is null)
            return NotFound(ApiResponse.Fail($"User with ID '{id}' not found."));

        return Ok(ApiResponse<UserDto>.Ok(updated));
    }

    /// <summary>Delete an Auth0 user.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var deleted = await _service.DeleteUserAsync(id);
        if (!deleted)
            return NotFound(ApiResponse.Fail($"User with ID '{id}' not found."));

        return NoContent();
    }
}
