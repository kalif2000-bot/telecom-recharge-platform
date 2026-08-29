using System.Net;
using System.Net.Http.Json;
using Recharge.Api.Models;

namespace Recharge.Api.Services;

public sealed class ProviderClient(HttpClient httpClient, ILogger<ProviderClient> logger)
{
    public async Task<ProviderRechargeResponse?> RechargeAsync(ProviderRechargeRequest request, CancellationToken cancellationToken)
    {
        logger.LogInformation("Provider request {ReferenceId}", request.ReferenceId);
        using var response = await httpClient.PostAsJsonAsync("api/provider/recharge", request, CancellationToken.None);
        if (response.StatusCode == HttpStatusCode.Unauthorized) throw new ProviderAuthenticationException();
        if ((int)response.StatusCode >= 500) throw new ProviderServerException(response.StatusCode);
        if (!response.IsSuccessStatusCode) throw new ProviderRejectedException(response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ProviderRechargeResponse>(cancellationToken: cancellationToken);
        if (result is null) throw new InvalidDataException("Provider returned an empty response.");
        logger.LogInformation("Provider response {ReferenceId}: {Status}", request.ReferenceId, result.Status);
        return result;
    }

    public async Task<ProviderStatusResponse?> StatusAsync(string referenceId, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync($"api/provider/status/{Uri.EscapeDataString(referenceId)}", CancellationToken.None);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (response.StatusCode == HttpStatusCode.Unauthorized) throw new ProviderAuthenticationException();
        if ((int)response.StatusCode >= 500) throw new ProviderServerException(response.StatusCode);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<ProviderStatusResponse>(cancellationToken: cancellationToken);
        logger.LogInformation("Provider status enquiry {ReferenceId}: {Status}", referenceId, result?.Status);
        return result;
    }
}

public sealed class ProviderAuthenticationException : Exception { }
public sealed class ProviderServerException(HttpStatusCode statusCode) : Exception($"Provider returned {(int)statusCode}.") { public HttpStatusCode StatusCode { get; } = statusCode; }
public sealed class ProviderRejectedException(HttpStatusCode statusCode) : Exception($"Provider returned {(int)statusCode}.") { public HttpStatusCode StatusCode { get; } = statusCode; }
