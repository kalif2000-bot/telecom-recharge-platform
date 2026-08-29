using System.Collections.Concurrent;
using Provider.MockApi.Models;

namespace Provider.MockApi.Services;

public sealed class ProviderSimulator(ILogger<ProviderSimulator> logger)
{
    private readonly ConcurrentDictionary<string, ProviderRechargeResponse> store = new();

    public async Task<ProviderRechargeResponse> RechargeAsync(ProviderRechargeRequest request, CancellationToken requestAborted)
    {
        if (store.TryGetValue(request.ReferenceId, out var existing)) return existing;

        var prefix = request.Operator.ToUpperInvariant() switch
        {
            "JIO" => "JIO",
            "AIRTEL" => "AIR",
            "VI" => "VI",
            "BSNL" => "BSN",
            _ => "TEL"
        };

        if (request.Amount == 500)
        {
            logger.LogWarning("Simulating provider HTTP 500 for {ReferenceId}", request.ReferenceId);
            throw new ProviderServerSimulationException();
        }

        if (request.Amount == 300)
        {
            // Simulates a provider that processes the recharge even though the caller times out.
            await Task.Delay(TimeSpan.FromSeconds(15), CancellationToken.None);
        }

        var status = request.Amount == 200 ? "FAILED" : "SUCCESS";
        var providerReference = $"{prefix}{Random.Shared.Next(100000, 999999)}";
        var result = new ProviderRechargeResponse(
            request.ReferenceId,
            providerReference,
            status,
            status == "SUCCESS" ? "Recharge successful" : "Recharge failed by provider");

        store.TryAdd(request.ReferenceId, result);

        if (request.Amount == 400)
        {
            // Persist the success first, then delay the response so the caller can time out.
            await Task.Delay(TimeSpan.FromSeconds(10), CancellationToken.None);
        }

        return result;
    }

    public ProviderStatusResponse? GetStatus(string referenceId)
    {
        return store.TryGetValue(referenceId, out var result)
            ? new(referenceId, result.ProviderReference, result.Status, result.Message)
            : null;
    }

    public sealed class ProviderServerSimulationException : Exception { }
}
