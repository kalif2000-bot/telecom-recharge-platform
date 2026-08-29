using System.Text.RegularExpressions;
using Recharge.Api.Models;

namespace Recharge.Api.Services;

public static partial class RechargeValidator
{
    [GeneratedRegex("^[6-9]\\d{9}$")]
    private static partial Regex MobileRegex();

    public static string? Validate(RechargeRequest request)
    {
        if (request is null) return "Request body is required.";
        if (string.IsNullOrWhiteSpace(request.TransactionId) || request.TransactionId.Length > 50)
            return "TransactionId is required and must be 1-50 characters.";
        if (!MobileRegex().IsMatch(request.MobileNumber ?? string.Empty))
            return "MobileNumber must be a valid 10-digit Indian mobile number.";
        if (request.Amount <= 0 || request.Amount > 10000 || decimal.Round(request.Amount, 2) != request.Amount)
            return "Amount must be greater than 0 and at most 10000 with up to 2 decimals.";
        if (string.IsNullOrWhiteSpace(request.Operator)) return "Operator is required.";
        return null;
    }

    public static string? ValidateCard(CardRedeemRequest request)
    {
        if (request is null) return "Request body is required.";
        if (string.IsNullOrWhiteSpace(request.TransactionId) || request.TransactionId.Length > 50) return "TransactionId is required.";
        if (string.IsNullOrWhiteSpace(request.CardNumber) || request.CardNumber.Length > 30) return "CardNumber is required.";
        if (!MobileRegex().IsMatch(request.MobileNumber ?? string.Empty)) return "MobileNumber must be a valid 10-digit Indian mobile number.";
        return null;
    }
}
