using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using ProductCrud.API.Configuration;
using ProductCrud.Domain.DTOs;
using ProductCrud.Domain.Interfaces;

namespace ProductCrud.API.Services;

/// <summary>
/// Implements IUserManagementService by calling the Auth0 Management API.
/// Uses a cached Machine-to-Machine access token obtained via client_credentials grant.
/// </summary>
public class Auth0UserManagementService : IUserManagementService
{
    public const string AdminRoleName = "Admin";
    public const string AdminPermission = "admin:access";

    private readonly HttpClient _httpClient;
    private readonly Auth0Options _auth0;
    private readonly ILogger<Auth0UserManagementService> _logger;

    // Cached M2M token
    private string? _managementToken;
    private DateTime _tokenExpiry = DateTime.MinValue;

    public Auth0UserManagementService(
        IHttpClientFactory httpClientFactory,
        IOptions<Auth0Options> auth0,
        ILogger<Auth0UserManagementService> logger)
    {
        _httpClient = httpClientFactory.CreateClient("Auth0Management");
        _auth0 = auth0.Value;
        _logger = logger;
    }

    // ─── Public API ───────────────────────────────────────────────────────────

    public async Task<IEnumerable<UserDto>> GetAllUsersAsync()
    {
        var token = await GetManagementTokenAsync();
        var request = BuildRequest(HttpMethod.Get,
            $"api/v2/users?fields=user_id,email,name,blocked,created_at&include_fields=true&per_page=100",
            token);

        var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var users = await response.Content.ReadFromJsonAsync<List<Auth0UserJson>>()
                    ?? [];

        // Fetch roles for each user in parallel (batch of 10 to avoid rate limits)
        var tasks = users.Select(u => AttachRolesAsync(u, token));
        var usersWithRoles = await Task.WhenAll(tasks);
        return usersWithRoles.Select(MapToDto);
    }

    public async Task<UserDto?> GetUserByIdAsync(string id)
    {
        var token = await GetManagementTokenAsync();
        var response = await _httpClient.SendAsync(
            BuildRequest(HttpMethod.Get, $"api/v2/users/{Uri.EscapeDataString(id)}", token));

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();

        var user = await response.Content.ReadFromJsonAsync<Auth0UserJson>();
        if (user is null) return null;

        var userWithRoles = await AttachRolesAsync(user, token);
        return MapToDto(userWithRoles);
    }

    public async Task<UserDto> CreateUserAsync(CreateUserDto dto)
    {
        var token = await GetManagementTokenAsync();

        // 1. Create the user
        var body = new
        {
            email = dto.Email,
            name = dto.Name,
            password = dto.Password,
            connection = "Username-Password-Authentication",
            email_verified = false
        };

        var request = BuildRequest(HttpMethod.Post, "api/v2/users", token);
        request.Content = JsonContent.Create(body);

        var response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var created = await response.Content.ReadFromJsonAsync<Auth0UserJson>()
                      ?? throw new InvalidOperationException("Auth0 did not return the created user.");

        await ApplyRoleAndPermissionsAsync(created.UserId!, dto.Role, token);

        created.Roles = string.IsNullOrWhiteSpace(dto.Role) ? [] : [dto.Role];
        return MapToDto(created);
    }

    public async Task<UserDto?> UpdateUserAsync(string id, UpdateUserDto dto)
    {
        var token = await GetManagementTokenAsync();
        var encodedId = Uri.EscapeDataString(id);

        // 1. Build update body
        var updateBody = new Dictionary<string, object>
        {
            ["name"] = dto.Name,
            ["blocked"] = dto.Blocked
        };

        if (!string.IsNullOrWhiteSpace(dto.NewPassword))
            updateBody["password"] = dto.NewPassword;

        var request = BuildRequest(HttpMethod.Patch, $"api/v2/users/{encodedId}", token);
        request.Content = JsonContent.Create(updateBody);

        var response = await _httpClient.SendAsync(request);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();

        var updated = await response.Content.ReadFromJsonAsync<Auth0UserJson>()
                      ?? throw new InvalidOperationException("Auth0 did not return the updated user.");

        await ReplaceUserRoleAsync(id, dto.Role, token);

        updated.Roles = string.IsNullOrWhiteSpace(dto.Role) ? [] : [dto.Role];
        return MapToDto(updated);
    }

    public async Task<bool> DeleteUserAsync(string id)
    {
        var token = await GetManagementTokenAsync();
        var response = await _httpClient.SendAsync(
            BuildRequest(HttpMethod.Delete, $"api/v2/users/{Uri.EscapeDataString(id)}", token));

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return false;
        return response.IsSuccessStatusCode;
    }

    // ─── Private Helpers ──────────────────────────────────────────────────────

    private async Task<string> GetManagementTokenAsync()
    {
        if (!string.IsNullOrEmpty(_managementToken) && DateTime.UtcNow < _tokenExpiry)
            return _managementToken;

        var payload = new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = _auth0.ManagementApiClientId,
            ["client_secret"] = _auth0.ManagementApiClientSecret,
            ["audience"] = _auth0.ManagementApiAudience,           
        };
        
        var tokenUrl = $"https://{_auth0.Domain}/oauth/token";
        var response = await _httpClient.PostAsync(tokenUrl, new FormUrlEncodedContent(payload));
        response.EnsureSuccessStatusCode();
       
        var tokenResponse = await response.Content.ReadFromJsonAsync<M2MTokenResponse>()
                            ?? throw new InvalidOperationException("Failed to obtain Auth0 Management API token.");

        _managementToken = tokenResponse.AccessToken;
        _tokenExpiry = DateTime.UtcNow.AddSeconds(tokenResponse.ExpiresIn - 60); // 60s buffer
        return _managementToken;
    }

    private HttpRequestMessage BuildRequest(HttpMethod method, string relativeUrl, string token)
    {
        var request = new HttpRequestMessage(method,
            new Uri($"https://{_auth0.Domain}/{relativeUrl}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    private async Task<Auth0UserJson> AttachRolesAsync(Auth0UserJson user, string token)
    {
        if (string.IsNullOrEmpty(user.UserId)) return user;
        try
        {
            var response = await _httpClient.SendAsync(
                BuildRequest(HttpMethod.Get, $"api/v2/users/{Uri.EscapeDataString(user.UserId)}/roles", token));

            if (response.IsSuccessStatusCode)
            {
                var roles = await response.Content.ReadFromJsonAsync<List<Auth0RoleJson>>() ?? [];
                user.Roles = roles.Select(r => r.Name ?? string.Empty).ToList();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch roles for user {UserId}", user.UserId);
        }
        return user;
    }

    private async Task ApplyRoleAndPermissionsAsync(string userId, string roleName, string token)
    {
        if (string.IsNullOrWhiteSpace(roleName))
        {
            await SetUserAdminPermissionAsync(userId, grant: false, token);
            return;
        }

        var roleId = await GetOrCreateRoleIdAsync(roleName, token);
        await AssignRoleAsync(userId, roleId, token);

        var isAdmin = string.Equals(roleName, AdminRoleName, StringComparison.OrdinalIgnoreCase);
        if (isAdmin)
            await EnsureAdminPermissionOnRoleAsync(roleId, token);

        await SetUserAdminPermissionAsync(userId, grant: isAdmin, token);
    }

    private async Task<string?> GetRoleIdAsync(string roleName, string token)
    {
        var response = await _httpClient.SendAsync(
            BuildRequest(HttpMethod.Get, "api/v2/roles?per_page=100", token));
        if (!response.IsSuccessStatusCode) return null;

        var roles = await response.Content.ReadFromJsonAsync<List<Auth0RoleJson>>() ?? [];
        return roles.FirstOrDefault(r => string.Equals(r.Name, roleName, StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private async Task<string> GetOrCreateRoleIdAsync(string roleName, string token)
    {
        var existing = await GetRoleIdAsync(roleName, token);
        if (!string.IsNullOrEmpty(existing))
            return existing;

        var request = BuildRequest(HttpMethod.Post, "api/v2/roles", token);
        request.Content = JsonContent.Create(new
        {
            name = roleName,
            description = string.Equals(roleName, AdminRoleName, StringComparison.OrdinalIgnoreCase)
                ? "Portal administrator"
                : $"{roleName} portal user"
        });

        var response = await _httpClient.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Could not create Auth0 role '{roleName}' ({(int)response.StatusCode}): {body}");
        }

        var created = await response.Content.ReadFromJsonAsync<Auth0RoleJson>();
        if (string.IsNullOrEmpty(created?.Id))
            throw new InvalidOperationException($"Auth0 did not return an id for role '{roleName}'.");

        return created.Id;
    }

    private async Task AssignRoleAsync(string userId, string roleId, string token)
    {
        var request = BuildRequest(HttpMethod.Post,
            $"api/v2/users/{Uri.EscapeDataString(userId)}/roles", token);
        request.Content = JsonContent.Create(new { roles = new[] { roleId } });
        var response = await _httpClient.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Failed to assign Auth0 role to user ({(int)response.StatusCode}): {body}");
        }
    }

    private async Task EnsureAdminPermissionOnRoleAsync(string roleId, string token)
    {
        var request = BuildRequest(HttpMethod.Post,
            $"api/v2/roles/{Uri.EscapeDataString(roleId)}/permissions", token);
        request.Content = JsonContent.Create(AdminPermissionPayload());
        var response = await _httpClient.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            _logger.LogWarning(
                "Could not attach {Permission} to Admin role ({Status}): {Body}",
                AdminPermission, (int)response.StatusCode, body);
        }
    }

    private async Task SetUserAdminPermissionAsync(string userId, bool grant, string token)
    {
        var request = BuildRequest(
            grant ? HttpMethod.Post : HttpMethod.Delete,
            $"api/v2/users/{Uri.EscapeDataString(userId)}/permissions",
            token);
        request.Content = JsonContent.Create(AdminPermissionPayload());
        var response = await _httpClient.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            var action = grant ? "grant" : "revoke";
            if (grant)
            {
                throw new InvalidOperationException(
                    $"Failed to {action} {AdminPermission} for the new admin ({(int)response.StatusCode}): {body}");
            }

            _logger.LogWarning(
                "Could not {Action} {Permission} for user {UserId} ({Status}): {Body}",
                action, AdminPermission, userId, (int)response.StatusCode, body);
        }
    }

    private object AdminPermissionPayload() => new
    {
        permissions = new[]
        {
            new
            {
                resource_server_identifier = _auth0.Audience,
                permission_name = AdminPermission
            }
        }
    };

    private async Task ReplaceUserRoleAsync(string userId, string newRoleName, string token)
    {
        var encodedId = Uri.EscapeDataString(userId);

        var currentResponse = await _httpClient.SendAsync(
            BuildRequest(HttpMethod.Get, $"api/v2/users/{encodedId}/roles", token));

        if (currentResponse.IsSuccessStatusCode)
        {
            var currentRoles = await currentResponse.Content.ReadFromJsonAsync<List<Auth0RoleJson>>() ?? [];
            if (currentRoles.Count > 0)
            {
                var removeRequest = BuildRequest(HttpMethod.Delete,
                    $"api/v2/users/{encodedId}/roles", token);
                removeRequest.Content = JsonContent.Create(
                    new { roles = currentRoles.Select(r => r.Id).ToArray() });
                await _httpClient.SendAsync(removeRequest);
            }
        }

        await ApplyRoleAndPermissionsAsync(userId, newRoleName, token);
    }

    private static UserDto MapToDto(Auth0UserJson user) => new()
    {
        Id = user.UserId ?? string.Empty,
        Email = user.Email ?? string.Empty,
        Name = user.Name ?? string.Empty,
        Roles = user.Roles,
        Blocked = user.Blocked,
        CreatedAt = user.CreatedAt
    };

    // ─── Internal JSON models ─────────────────────────────────────────────────

    private sealed class Auth0UserJson
    {
        [JsonPropertyName("user_id")]   public string? UserId { get; set; }
        [JsonPropertyName("email")]     public string? Email { get; set; }
        [JsonPropertyName("name")]      public string? Name { get; set; }
        [JsonPropertyName("blocked")]   public bool Blocked { get; set; }
        [JsonPropertyName("created_at")]public DateTime CreatedAt { get; set; }
        public List<string> Roles { get; set; } = [];
    }

    private sealed class Auth0RoleJson
    {
        [JsonPropertyName("id")]   public string? Id { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
    }

    private sealed class M2MTokenResponse
    {
        [JsonPropertyName("access_token")] public string AccessToken { get; set; } = string.Empty;
        [JsonPropertyName("expires_in")]   public int ExpiresIn { get; set; }
    }
}
