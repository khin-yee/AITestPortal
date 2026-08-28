namespace ProductCrud.API.Configuration;

public class Auth0Options
{
    public const string SectionName = "Auth0";

    public string Domain { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;

    /// <summary>Client ID of the M2M application used to call the Auth0 Management API.</summary>
    public string ManagementApiClientId { get; set; } = string.Empty;

    /// <summary>Client Secret of the M2M application used to call the Auth0 Management API.</summary>
    public string ManagementApiClientSecret { get; set; } = string.Empty;

    public string Authority => $"https://{Domain}/";
    public string ManagementApiAudience => $"https://{Domain}/api/v2/";
}
