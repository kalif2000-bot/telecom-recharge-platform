namespace Recharge.Api.Models;

public sealed record RechargeRequest(string TransactionId, string MobileNumber, string Operator, decimal Amount);
public sealed record RechargeResponse(string TransactionId, string Status, string? ProviderReference, string? Message);
public sealed record TransactionDetails(string TransactionId, string MobileNumber, string Operator, decimal Amount, string Status, string? ProviderReference, DateTime CreatedDate, DateTime UpdatedDate, string? ErrorMessage);
public sealed record ProviderRechargeRequest(string ReferenceId, string MobileNumber, string Operator, decimal Amount);
public sealed record ProviderRechargeResponse(string ReferenceId, string? ProviderReference, string Status, string Message);
public sealed record ProviderStatusResponse(string ReferenceId, string? ProviderReference, string Status, string Message);
public sealed record CardImportSummary(int TotalRows, int Imported, int Failed, int Duplicates, Guid BatchId);
public sealed record CardRedeemRequest(string TransactionId, string CardNumber, string MobileNumber);
public sealed record CardRedeemResponse(string TransactionId, string CardNumber, string Status, string Message, string? ProviderReference);
public sealed record CardDetails(string CardNumber, string SerialNumber, string Operator, decimal Denomination, string Status, DateTime ExpiryDate);
public sealed record ImportFailure(int RowNumber, string Reason);
