using System.Text.Json;
using Recharge.Api.Data;
using Recharge.Api.Models;

namespace Recharge.Api.Services;

public sealed class RechargeService(RechargeRepository repository, ProviderClient providerClient, ILogger<RechargeService> logger)
{
    private static readonly HashSet<string> ValidStatuses = ["SUCCESS", "FAILED"];

    public async Task<(int StatusCode, RechargeResponse Response)> RechargeAsync(RechargeRequest request, CancellationToken cancellationToken)
    {
        var validationError = RechargeValidator.Validate(request);
        if (validationError is not null)
            return (StatusCodes.Status400BadRequest, new(request.TransactionId, "FAILED", null, validationError));

        var operatorId = await repository.GetOperatorIdAsync(request.Operator, cancellationToken);
        if (operatorId is null)
            return (StatusCodes.Status400BadRequest, new(request.TransactionId, "FAILED", null, "Unsupported operator."));

        request = request with { Operator = request.Operator.Trim() };
        var (created, transaction) = await repository.CreateRechargeTransactionAsync(request, operatorId.Value, cancellationToken);
        if (!created)
            return (StatusCodes.Status200OK, ToResponse(transaction));

        return await ProcessExistingAsync(request, cancellationToken);
    }

    public async Task<(int StatusCode, RechargeResponse Response)> ProcessExistingAsync(RechargeRequest request, CancellationToken cancellationToken)
    {
        await repository.UpdateStatusAsync(request.TransactionId, "PROCESSING", null, null, cancellationToken);

        var providerRequest = new ProviderRechargeRequest(request.TransactionId, request.MobileNumber, request.Operator, request.Amount);
        await repository.InsertProviderRequestAsync(request.TransactionId, request.TransactionId, JsonSerializer.Serialize(providerRequest), cancellationToken);

        try
        {
            var providerResponse = await providerClient.RechargeAsync(providerRequest, cancellationToken);
            if (providerResponse is null)
                throw new InvalidDataException("Provider returned an empty response.");
            if (!ValidStatuses.Contains(providerResponse.Status))
                throw new InvalidDataException("Provider returned an invalid status.");

            await repository.InsertProviderResponseAsync(request.TransactionId, providerResponse.ProviderReference, providerResponse.Status, providerResponse.Message, cancellationToken);
            await repository.UpdateStatusAsync(request.TransactionId, providerResponse.Status, providerResponse.ProviderReference,
                providerResponse.Status == "FAILED" ? providerResponse.Message : null, cancellationToken);

            return (StatusCodes.Status200OK,
                new(request.TransactionId, providerResponse.Status, providerResponse.ProviderReference, providerResponse.Message));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            await repository.UpdateStatusAsync(request.TransactionId, "PENDING", null, "Provider timeout; reconciliation required.", CancellationToken.None);
            logger.LogWarning("Provider timeout for {TransactionId}; marked PENDING.", request.TransactionId);
            return (StatusCodes.Status202Accepted,
                new(request.TransactionId, "PENDING", null, "Provider response timed out. The transaction will be reconciled."));
        }
        catch (ProviderAuthenticationException ex)
        {
            logger.LogError(ex, "Provider authentication failed for {TransactionId}", request.TransactionId);
            await repository.UpdateStatusAsync(request.TransactionId, "FAILED", null, "Provider authentication failure.", cancellationToken);
            return (StatusCodes.Status502BadGateway, new(request.TransactionId, "FAILED", null, "Provider authentication failure."));
        }
        catch (ProviderServerException ex)
        {
            logger.LogError(ex, "Provider server error for {TransactionId}", request.TransactionId);
            await repository.UpdateStatusAsync(request.TransactionId, "FAILED", null, "Provider server error.", cancellationToken);
            return (StatusCodes.Status502BadGateway, new(request.TransactionId, "FAILED", null, "Provider service error."));
        }
        catch (InvalidDataException ex)
        {
            logger.LogError(ex, "Invalid provider response for {TransactionId}", request.TransactionId);
            await repository.UpdateStatusAsync(request.TransactionId, "FAILED", null, ex.Message, cancellationToken);
            return (StatusCodes.Status502BadGateway, new(request.TransactionId, "FAILED", null, "Invalid provider response."));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected recharge failure for {TransactionId}", request.TransactionId);
            await repository.UpdateStatusAsync(request.TransactionId, "FAILED", null, "Unexpected provider error.", cancellationToken);
            return (StatusCodes.Status500InternalServerError, new(request.TransactionId, "FAILED", null, "Unexpected provider error."));
        }
    }

    public async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        var pending = await repository.GetPendingTransactionsAsync(100, cancellationToken);
        foreach (var transaction in pending)
        {
            try
            {
                var status = await providerClient.StatusAsync(transaction.TransactionId, cancellationToken);
                if (status is null || !ValidStatuses.Contains(status.Status)) continue;

                await repository.InsertProviderResponseAsync(transaction.TransactionId, status.ProviderReference, status.Status, status.Message, cancellationToken);
                await repository.UpdateStatusAsync(transaction.TransactionId, status.Status, status.ProviderReference,
                    status.Status == "FAILED" ? status.Message : null, cancellationToken);
                await repository.FinalizeCardForTransactionAsync(transaction.TransactionId, status.Status == "SUCCESS", cancellationToken);
                logger.LogInformation("Reconciled {TransactionId} to {Status}", transaction.TransactionId, status.Status);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Reconciliation failed for {TransactionId}", transaction.TransactionId);
            }
        }
    }

    private static RechargeResponse ToResponse(TransactionDetails transaction) =>
        new(transaction.TransactionId, transaction.Status, transaction.ProviderReference, transaction.ErrorMessage);
}
