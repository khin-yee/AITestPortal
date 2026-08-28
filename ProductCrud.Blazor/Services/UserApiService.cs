using System.Net.Http.Json;
using ProductCrud.Domain.DTOs;

namespace ProductCrud.Blazor.Services;

public class UserApiService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<UserApiService> _logger;

    public UserApiService(HttpClient httpClient, ILogger<UserApiService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<List<UserDto>> GetUsersAsync()
    {
        try
        {
            var httpResponse = await _httpClient.GetAsync("api/users");
            if (httpResponse.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                throw new UnauthorizedAccessException("Session may have expired — please sign in again.");

            if (!httpResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning("API returned {StatusCode} when fetching users.", httpResponse.StatusCode);
                return [];
            }

            var response = await httpResponse.Content.ReadFromJsonAsync<ApiResponse<List<UserDto>>>();
            return response?.Data ?? [];
        }
        catch (UnauthorizedAccessException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching users.");
            return [];
        }
    }

    public async Task<UserDto?> GetUserAsync(string id)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<UserDto>>($"api/users/{Uri.EscapeDataString(id)}");
            return response?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching user {Id}.", id);
            return null;
        }
    }

    public async Task<(UserDto? User, string? Error)> CreateUserAsync(CreateUserDto dto)
    {
        try
        {
            var httpResponse = await _httpClient.PostAsJsonAsync("api/users", dto);
            if (!httpResponse.IsSuccessStatusCode)
            {
                var error = await TryReadErrorAsync(httpResponse);
                return (null, error);
            }

            var response = await httpResponse.Content.ReadFromJsonAsync<ApiResponse<UserDto>>();
            return (response?.Data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating user.");
            return (null, "An unexpected error occurred.");
        }
    }

    public async Task<(UserDto? User, string? Error)> UpdateUserAsync(string id, UpdateUserDto dto)
    {
        try
        {
            var httpResponse = await _httpClient.PutAsJsonAsync($"api/users/{Uri.EscapeDataString(id)}", dto);
            if (!httpResponse.IsSuccessStatusCode)
            {
                var error = await TryReadErrorAsync(httpResponse);
                return (null, error);
            }

            var response = await httpResponse.Content.ReadFromJsonAsync<ApiResponse<UserDto>>();
            return (response?.Data, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user {Id}.", id);
            return (null, "An unexpected error occurred.");
        }
    }

    public async Task<bool> DeleteUserAsync(string id)
    {
        try
        {
            var httpResponse = await _httpClient.DeleteAsync($"api/users/{Uri.EscapeDataString(id)}");
            return httpResponse.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting user {Id}.", id);
            return false;
        }
    }

    private static async Task<string> TryReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
            return body?.Message ?? $"Request failed ({(int)response.StatusCode}).";
        }
        catch
        {
            return $"Request failed ({(int)response.StatusCode}).";
        }
    }

    private sealed class ApiResponse<T>
    {
        public bool Success { get; set; }
        public T? Data { get; set; }
        public string? Message { get; set; }
    }
}
