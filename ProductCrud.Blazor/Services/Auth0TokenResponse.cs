using System.Text.Json.Serialization;

namespace ProductCrud.Blazor.Services;

public sealed class Auth0TokenResponse
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("id_token")]
    public string? IdToken { get; set; }

    [JsonPropertyName("token_type")]
    public string TokenType { get; set; } = "Bearer";

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }

    [JsonPropertyName("error_description")]
    public string? ErrorDescription { get; set; }
}

public sealed class Auth0LoginResult
{
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }
    public Auth0TokenResponse? Tokens { get; init; }

    public static Auth0LoginResult Succeeded(Auth0TokenResponse tokens) =>
        new() { Success = true, Tokens = tokens };

    public static Auth0LoginResult Failed(string message) =>
        new() { Success = false, ErrorMessage = message };
}
