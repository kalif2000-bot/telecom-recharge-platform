using System.Data;
using Dapper;
using Recharge.Api.Models;

namespace Recharge.Api.Data;

public sealed class RechargeRepository(SqlConnectionFactory factory, ILogger<RechargeRepository> logger)
{
    public async Task<TransactionDetails?> GetByTransactionIdAsync(string transactionId, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        return await connection.QuerySingleOrDefaultAsync<TransactionDetails>(new CommandDefinition(
            "dbo.GetTransactionByTransactionId", new { TransactionId = transactionId },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task<TransactionDetails?> GetByProviderReferenceAsync(string providerReference, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        return await connection.QuerySingleOrDefaultAsync<TransactionDetails>(new CommandDefinition(
            "dbo.GetTransactionByProviderReference", new { ProviderReference = providerReference },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task<int?> GetOperatorIdAsync(string name, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        return await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT Id FROM dbo.TelecomOperators WHERE Name=@Name AND IsActive=1",
            new { Name = name.Trim() }, cancellationToken: ct));
    }

    public async Task<(bool Created, TransactionDetails Transaction)> CreateRechargeTransactionAsync(
        RechargeRequest request, int operatorId, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        var row = await connection.QuerySingleAsync<CreateResult>(new CommandDefinition(
            "dbo.CreateRechargeTransaction",
            new { request.TransactionId, request.MobileNumber, OperatorId = operatorId, request.Amount },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));

        logger.LogInformation("Transaction {TransactionId} created={Created}", request.TransactionId, row.IsNew);
        return (row.IsNew, row.ToTransaction());
    }

    public async Task UpdateStatusAsync(string transactionId, string status, string? providerReference, string? errorMessage, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        await connection.ExecuteAsync(new CommandDefinition(
            "dbo.UpdateRechargeStatus",
            new { TransactionId = transactionId, Status = status, ProviderReference = providerReference, ErrorMessage = errorMessage },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task InsertProviderRequestAsync(string transactionId, string referenceId, string payload, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        await connection.ExecuteAsync(new CommandDefinition(
            "dbo.InsertProviderRequest",
            new { TransactionId = transactionId, ReferenceId = referenceId, RequestPayload = payload },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task InsertProviderResponseAsync(string transactionId, string? providerReference, string status, string? message, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        await connection.ExecuteAsync(new CommandDefinition(
            "dbo.InsertProviderResponse",
            new { TransactionId = transactionId, ProviderReference = providerReference, Status = status, Message = message },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<PendingTransaction>> GetPendingTransactionsAsync(int batchSize, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        var rows = await connection.QueryAsync<PendingTransaction>(new CommandDefinition(
            "dbo.GetPendingTransactions", new { BatchSize = batchSize },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task FinalizeCardForTransactionAsync(string transactionId, bool success, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        await connection.ExecuteAsync(new CommandDefinition(
            success ? "dbo.UseReservedCardForTransaction" : "dbo.ReleaseReservedCardForTransaction",
            new { TransactionId = transactionId }, commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task<CardDetails?> GetCardAsync(string cardNumber, CancellationToken ct = default)
    {
        await using var connection = factory.Create();
        return await connection.QuerySingleOrDefaultAsync<CardDetails>(new CommandDefinition(
            "dbo.GetCardByNumber", new { CardNumber = cardNumber },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    private sealed record CreateResult(bool IsNew, long Id, string TransactionId, string MobileNumber, string Operator,
        decimal Amount, string Status, string? ProviderReference, DateTime CreatedDate, DateTime UpdatedDate, string? ErrorMessage)
    {
        public TransactionDetails ToTransaction() => new(TransactionId, MobileNumber, Operator, Amount, Status, ProviderReference, CreatedDate, UpdatedDate, ErrorMessage);
    }

    public sealed record PendingTransaction(string TransactionId, string? ProviderReference, string MobileNumber, string Operator, decimal Amount);
}
