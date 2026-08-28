using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using ProductCrud.Blazor.Models;

namespace ProductCrud.Blazor.Services;

public class LoginService
{
    private readonly Auth0LoginService _auth0Login;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAccessTokenProvider _accessTokenProvider;
    private readonly ILogger<LoginService> _logger;

    public LoginService(
        Auth0LoginService auth0Login,
        IHttpContextAccessor httpContextAccessor,
        IAccessTokenProvider accessTokenProvider,
        ILogger<LoginService> logger)
    {
        _auth0Login = auth0Login;
        _httpContextAccessor = httpContextAccessor;
        _accessTokenProvider = accessTokenProvider;
        _logger = logger;
    }

    public async Task<(bool Success, string? ErrorMessage)> SignInAsync(LoginModel model, string? returnUrl)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext is null)
            return (false, "Unable to sign in. Please refresh and try again.");

        var result = await _auth0Login.LoginAsync(model.Email, model.Password);
        if (!result.Success || result.Tokens is null)
            return (false, result.ErrorMessage ?? "Sign in failed.");

        var tokens = result.Tokens;
        var claims = BuildClaims(tokens);
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = true,
            RedirectUri = string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl
        };

        var storedTokens = new List<AuthenticationToken>
        {
            new() { Name = "access_token", Value = tokens.AccessToken },
            new() { Name = "token_type", Value = tokens.TokenType }
        };

        if (!string.IsNullOrEmpty(tokens.IdToken))
            storedTokens.Add(new AuthenticationToken { Name = "id_token", Value = tokens.IdToken });

        if (tokens.ExpiresIn > 0)
        {
            storedTokens.Add(new AuthenticationToken
            {
                Name = "expires_at",
                Value = DateTimeOffset.UtcNow.AddSeconds(tokens.ExpiresIn).ToString("o")
            });
        }

        authProperties.StoreTokens(storedTokens);

        try
        {
            await httpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                authProperties);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to sign in user.");
            return (false, "Unable to complete sign in. Please try again.");
        }

        _accessTokenProvider.SetAccessToken(tokens.AccessToken);

        return (true, null);
    }

    private static List<Claim> BuildClaims(Auth0TokenResponse tokens)
    {
        // Collect all claims. For most types we keep last-wins, but
        // 'permissions' is multi-value — each value must be a separate Claim
        // so that RequireClaim("permissions", "admin:access") works correctly.
        var claimsByType = new Dictionary<string, Claim>();
        var allClaims = new List<Claim>();

        void AddClaim(Claim claim)
        {
            if (claim.Type == "permissions")
            {
                // Always add permissions claims — they can be multi-value
                allClaims.Add(claim);
            }
            else
            {
                claimsByType[claim.Type] = claim;
            }
        }

        if (!string.IsNullOrEmpty(tokens.IdToken))
        {
            var handler = new JwtSecurityTokenHandler();
            if (handler.CanReadToken(tokens.IdToken))
            {
                foreach (var claim in handler.ReadJwtToken(tokens.IdToken).Claims)
                    AddClaim(claim);
            }
        }

        // Also parse permissions from access token (Auth0 returns them there)
        if (!string.IsNullOrEmpty(tokens.AccessToken))
        {
            var handler = new JwtSecurityTokenHandler();
            if (handler.CanReadToken(tokens.AccessToken))
            {
                foreach (var claim in handler.ReadJwtToken(tokens.AccessToken).Claims
                             .Where(c => c.Type == "permissions"))
                {
                    if (!allClaims.Any(existing => existing.Type == "permissions" && existing.Value == claim.Value))
                        allClaims.Add(claim);
                }
            }
        }

        if (!claimsByType.ContainsKey(ClaimTypes.NameIdentifier) && !claimsByType.ContainsKey("sub"))
        {
            var email = claimsByType.TryGetValue("email", out var emailClaim) ? emailClaim.Value : "user";
            claimsByType[ClaimTypes.NameIdentifier] = new Claim(ClaimTypes.NameIdentifier, email);
        }

        if (!claimsByType.ContainsKey(ClaimTypes.Name) && !claimsByType.ContainsKey("name"))
        {
            var name = claimsByType.TryGetValue("name", out var nameClaim) ? nameClaim.Value
                : claimsByType.TryGetValue("email", out var emailClaim) ? emailClaim.Value
                : "User";
            claimsByType[ClaimTypes.Name] = new Claim(ClaimTypes.Name, name);
        }

        // Merge: typed claims + all permissions
        return [.. claimsByType.Values, .. allClaims];
    }
}
