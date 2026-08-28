using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using ProductCrud.Blazor.Configuration;

namespace ProductCrud.Blazor.Services;

public class Auth0LoginService
{
    private readonly HttpClient _httpClient;
    private readonly Auth0Options _auth0;
    private readonly ILogger<Auth0LoginService> _logger;

    public Auth0LoginService(
        HttpClient httpClient,
        IOptions<Auth0Options> auth0,
        ILogger<Auth0LoginService> logger)
    {
        _httpClient = httpClient;
        _auth0 = auth0.Value;
        _logger = logger;
    }

    public async Task<Auth0LoginResult> LoginAsync(string email, string password)
    {
        var tokenEndpoint = $"https://{_auth0.Domain}/oauth/token";

        var payload = new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["username"] = email,
            ["password"] = password,
            ["client_id"] = _auth0.ClientId,
            ["client_secret"] = _auth0.ClientSecret,
            ["audience"] = _auth0.Audience,
            ["scope"] = "openid profile email permissions",
            ["connection"] = _auth0.Connection
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, tokenEndpoint)
            {
                Content = new FormUrlEncodedContent(payload)
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await _httpClient.SendAsync(request);
            var body = await response.Content.ReadFromJsonAsync<Auth0TokenResponse>();

            if (!response.IsSuccessStatusCode || body is null)
            {
                var message = body?.ErrorDescription
                    ?? body?.Error
                    ?? "Invalid email or password.";
                _logger.LogWarning("Auth0 login failed for {Email}: {Message}", email, message);
                return Auth0LoginResult.Failed(message);
            }

            if (string.IsNullOrWhiteSpace(body.AccessToken))
                return Auth0LoginResult.Failed("Auth0 did not return an access token.");

            return Auth0LoginResult.Succeeded(body);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling Auth0 token endpoint.");
            return Auth0LoginResult.Failed("Unable to sign in right now. Please try again.");
        }
    }
}
