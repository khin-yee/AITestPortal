using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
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

        // Also parse permissions and roles from the access token (Auth0 RBAC lives there)
        if (!string.IsNullOrEmpty(tokens.AccessToken))
        {
            var handler = new JwtSecurityTokenHandler();
            if (handler.CanReadToken(tokens.AccessToken))
            {
                foreach (var claim in handler.ReadJwtToken(tokens.AccessToken).Claims)
                {
                    if (claim.Type is "permissions" or "permission")
                    {
                        foreach (var permission in SplitClaimValues(claim.Value))
                        {
                            if (!allClaims.Any(existing => existing.Type == "permissions" && existing.Value == permission))
                                allClaims.Add(new Claim("permissions", permission));
                        }
                    }
                    else if (IsRoleClaim(claim.Type))
                    {
                        foreach (var role in SplitClaimValues(claim.Value))
                        {
                            allClaims.Add(new Claim(ClaimTypes.Role, role));
                            if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase)
                                && !allClaims.Any(c => c.Type == "permissions" && c.Value == "admin:access"))
                            {
                                allClaims.Add(new Claim("permissions", "admin:access"));
                            }
                        }
                    }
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

    private static bool IsRoleClaim(string type) =>
        type is "roles" or "role"
        || type == ClaimTypes.Role
        || type.EndsWith("/roles", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> SplitClaimValues(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            yield break;

        var trimmed = value.Trim();
        if (trimmed.StartsWith('['))
        {
            string[]? items = null;
            try
            {
                items = JsonSerializer.Deserialize<string[]>(trimmed);
            }
            catch (JsonException)
            {
                // fall through to treating the raw value as a single claim
            }

            if (items is not null)
            {
                foreach (var item in items.Where(v => !string.IsNullOrWhiteSpace(v)))
                    yield return item;
                yield break;
            }
        }

        yield return value;
    }
}
