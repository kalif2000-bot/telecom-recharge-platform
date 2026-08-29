using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using Dapper;
using Microsoft.Data.SqlClient;
using Recharge.Api.Data;
using Recharge.Api.Models;

namespace Recharge.Api.Services;

public sealed class CardService(SqlConnectionFactory factory, ILogger<CardService> logger)
{
    private static readonly string[] RequiredColumns = ["CardNumber", "SerialNumber", "Operator", "Denomination", "ExpiryDate"];
    private static readonly HashSet<string> Operators = new(StringComparer.OrdinalIgnoreCase) { "Jio", "Airtel", "Vi", "BSNL" };

    public async Task<CardImportSummary> ImportAsync(IFormFile file, string importedBy, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new InvalidDataException("CSV file is empty.");
        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Only CSV files are supported.");

        var batchId = Guid.NewGuid();
        var failures = new List<ImportFailure>();
        var rows = new List<CardRow>();
        var seenCards = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenSerials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var totalRows = 0;
        var inputDuplicates = 0;

        using var stream = file.OpenReadStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            TrimOptions = TrimOptions.Trim,
            HeaderValidated = null,
            MissingFieldFound = null,
            BadDataFound = null
        });

        if (!await csv.ReadAsync()) throw new InvalidDataException("CSV has no data.");
        csv.ReadHeader();
        var headers = csv.HeaderRecord ?? [];
        foreach (var required in RequiredColumns)
            if (!headers.Any(h => h.Equals(required, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"Missing required column: {required}");

        while (await csv.ReadAsync())
        {
            totalRows++;
            var rowNumber = totalRows + 1;
            string Field(string name) => csv.GetField(name)?.Trim() ?? string.Empty;

            var cardNumber = Field("CardNumber");
            var serialNumber = Field("SerialNumber");
            var operatorName = Field("Operator");
            var denominationText = Field("Denomination");
            var expiryText = Field("ExpiryDate");

            string? reason = null;
            decimal denomination = 0;
            DateTime expiry = default;

            if (string.IsNullOrWhiteSpace(cardNumber)) reason = "Missing CardNumber";
            else if (string.IsNullOrWhiteSpace(serialNumber)) reason = "Missing SerialNumber";
            else if (!Operators.Contains(operatorName)) reason = "Invalid Operator";
            else if (!decimal.TryParse(denominationText, NumberStyles.Number, CultureInfo.InvariantCulture, out denomination) || denomination <= 0 || decimal.Round(denomination, 2) != denomination) reason = "Invalid Denomination";
            else if (!DateTime.TryParseExact(expiryText, ["yyyy-MM-dd", "dd-MM-yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out expiry)) reason = "Invalid ExpiryDate";
            else if (!seenCards.Add(cardNumber)) { reason = "Duplicate CardNumber in file"; inputDuplicates++; }
            else if (!seenSerials.Add(serialNumber)) { reason = "Duplicate SerialNumber in file"; inputDuplicates++; }

            if (reason is null) rows.Add(new(rowNumber, cardNumber, serialNumber, operatorName, denomination, expiry.Date));
            else failures.Add(new(rowNumber, reason));
        }

        // Re-open the file for hashing because the CSV reader has consumed it.
        var hash = await ComputeSha256Async(file, ct);
        await using var connection = factory.Create();
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        try
        {
            var existingBatch = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
                "SELECT TOP 1 BatchId FROM dbo.CardImportBatches WHERE FileHash=@FileHash",
                new { FileHash = hash }, transaction: transaction, cancellationToken: ct));
            if (existingBatch.HasValue) throw new DuplicateCardImportException(existingBatch.Value);

            await connection.ExecuteAsync(new CommandDefinition(
                "dbo.CreateCardImportBatch",
                new { BatchId = batchId, FileName = file.FileName, TotalRows = totalRows, FailedRows = failures.Count, ImportedBy = importedBy, FileHash = hash },
                transaction: transaction, commandType: CommandType.StoredProcedure, cancellationToken: ct));

            if (rows.Count > 0)
            {
                var table = new DataTable();
                foreach (var column in new[] { "BatchId", "RowNumber", "CardNumber", "SerialNumber", "Operator", "Denomination", "ExpiryDate" })
                    table.Columns.Add(column, column == "BatchId" ? typeof(Guid) : column == "RowNumber" ? typeof(int) : column == "Denomination" ? typeof(decimal) : column == "ExpiryDate" ? typeof(DateTime) : typeof(string));

                foreach (var row in rows) table.Rows.Add(batchId, row.RowNumber, row.CardNumber, row.SerialNumber, row.Operator, row.Denomination, row.ExpiryDate);

                using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, (SqlTransaction)transaction)
                {
                    DestinationTableName = "dbo.CardImportStaging",
                    BatchSize = 2000,
                    BulkCopyTimeout = 120
                };
                foreach (var column in new[] { "BatchId", "RowNumber", "CardNumber", "SerialNumber", "Operator", "Denomination", "ExpiryDate" }) bulk.ColumnMappings.Add(column, column);
                await bulk.WriteToServerAsync(table, ct);
            }

            var result = await connection.QuerySingleAsync<ImportDbResult>(new CommandDefinition(
                "dbo.ProcessCardImportBatch", new { BatchId = batchId }, transaction: transaction,
                commandType: CommandType.StoredProcedure, cancellationToken: ct));

            foreach (var failure in failures)
                await connection.ExecuteAsync(new CommandDefinition(
                    "INSERT dbo.CardImportFailures(BatchId,RowNumber,Reason) VALUES(@BatchId,@RowNumber,@Reason)",
                    new { BatchId = batchId, failure.RowNumber, failure.Reason }, transaction: transaction, cancellationToken: ct));

            var duplicateCount = inputDuplicates + result.DuplicateRows;
            var failed = failures.Count + result.DuplicateRows;
            await connection.ExecuteAsync(new CommandDefinition(
                "dbo.CompleteCardImportBatch", new { BatchId = batchId, Imported = result.ImportedRows, Failed = failed },
                transaction: transaction, commandType: CommandType.StoredProcedure, cancellationToken: ct));

            await transaction.CommitAsync(ct);
            logger.LogInformation("Card import {BatchId}: total={Total}, imported={Imported}, failed={Failed}, duplicates={Duplicates}", batchId, totalRows, result.ImportedRows, failed, duplicateCount);
            return new(totalRows, result.ImportedRows, failed, duplicateCount, batchId);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<(bool Success, string Message, string? Operator, decimal Denomination)> ReserveAsync(CardRedeemRequest request, CancellationToken ct)
    {
        await using var connection = factory.Create();
        try
        {
            var result = await connection.QuerySingleAsync<CardReservationResult>(new CommandDefinition(
                "dbo.ReserveCard", new { request.TransactionId, request.CardNumber },
                commandType: CommandType.StoredProcedure, cancellationToken: ct));
            return (result.Status is "RESERVED" or "ALREADY_RESERVED", result.Message, result.Operator, result.Denomination);
        }
        catch (SqlException ex) when (ex.Number is 50010 or 50011 or 50012)
        {
            logger.LogWarning("Card reservation rejected for {CardNumber}: {Message}", request.CardNumber, ex.Message);
            return (false, ex.Message, null, 0);
        }
    }

    public async Task CompleteAsync(string cardNumber, string transactionId, bool success, CancellationToken ct)
    {
        await using var connection = factory.Create();
        await connection.ExecuteAsync(new CommandDefinition(
            success ? "dbo.UseReservedCard" : "dbo.ReleaseReservedCard",
            new { CardNumber = cardNumber, TransactionId = transactionId },
            commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    private static async Task<string> ComputeSha256Async(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        using var sha = SHA256.Create();
        var hash = await sha.ComputeHashAsync(stream, ct);
        return Convert.ToHexString(hash);
    }

    private sealed record CardRow(int RowNumber, string CardNumber, string SerialNumber, string Operator, decimal Denomination, DateTime ExpiryDate);
    private sealed record ImportDbResult(int ImportedRows, int DuplicateRows);
    private sealed record CardReservationResult(string Status, string Message, string Operator, decimal Denomination);
}

public sealed class DuplicateCardImportException(Guid batchId) : Exception($"This exact CSV file was already imported. Existing BatchId: {batchId}.");
