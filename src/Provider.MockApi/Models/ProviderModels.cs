namespace Provider.MockApi.Models;

public sealed record ProviderRechargeRequest(string ReferenceId, string MobileNumber, string Operator, decimal Amount);
public sealed record ProviderRechargeResponse(string ReferenceId, string? ProviderReference, string Status, string Message);
public sealed record ProviderStatusResponse(string ReferenceId, string? ProviderReference, string Status, string Message);
