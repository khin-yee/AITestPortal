using Microsoft.AspNetCore.Authentication;

namespace ProductCrud.Blazor.Services;

public interface IAccessTokenProvider
{
    Task<string?> GetAccessTokenAsync();
    void SetAccessToken(string? token);
}

public class AccessTokenProvider : IAccessTokenProvider
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private string? _cachedToken;

    public AccessTokenProvider(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// Only sets the token if the provided value is non-empty.
    /// This prevents the Blazor interactive (SignalR) re-render phase
    /// from overwriting a valid cached token with null.
    /// </summary>
    public void SetAccessToken(string? token)
    {
        if (!string.IsNullOrEmpty(token))
            _cachedToken = token;
    }

    public async Task<string?> GetAccessTokenAsync()
    {
        if (!string.IsNullOrEmpty(_cachedToken))
            return _cachedToken;

        // Fallback: read from cookie during pre-render (HttpContext is available then)
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext?.User.Identity?.IsAuthenticated == true)
        {
            var token = await httpContext.GetTokenAsync("access_token");
            if (!string.IsNullOrEmpty(token))
                _cachedToken = token;
        }

        return _cachedToken;
    }
}
