using System.Net.Http.Headers;

namespace ProductCrud.Blazor.Services;

public class AccessTokenHandler : DelegatingHandler
{
    private readonly IAccessTokenProvider _tokenProvider;
    private readonly ILogger<AccessTokenHandler> _logger;

    public AccessTokenHandler(IAccessTokenProvider tokenProvider, ILogger<AccessTokenHandler> logger)
    {
        _tokenProvider = tokenProvider;
        _logger = logger;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var accessToken = await _tokenProvider.GetAccessTokenAsync();
        if (!string.IsNullOrEmpty(accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }
        else
        {
            _logger.LogWarning("No access token available for API request to {Url}.", request.RequestUri);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
