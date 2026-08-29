using Microsoft.AspNetCore.Mvc;
using Recharge.Api.Data;
using Recharge.Api.Models;
using Recharge.Api.Services;

namespace Recharge.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class RechargeController(
    RechargeService rechargeService,
    CardService cardService,
    RechargeRepository repository,
    ILogger<RechargeController> logger) : ControllerBase
{
    [HttpPost("recharge")]
    public async Task<IActionResult> Recharge([FromBody] RechargeRequest request, CancellationToken ct)
    {
        logger.LogInformation("Incoming recharge request {TransactionId}", request.TransactionId);
        var result = await rechargeService.RechargeAsync(request, ct);
        return StatusCode(result.StatusCode, result.Response);
    }

    [HttpGet("recharge/{transactionId}")]
    public async Task<IActionResult> GetRecharge(string transactionId, CancellationToken ct)
    {
        var transaction = await repository.GetByTransactionIdAsync(transactionId, ct);
        return transaction is null ? NotFound(new { message = "Transaction not found." }) : Ok(transaction);
    }

    [HttpGet("recharge/provider/{providerReference}")]
    public async Task<IActionResult> GetByProviderReference(string providerReference, CancellationToken ct)
    {
        var transaction = await repository.GetByProviderReferenceAsync(providerReference, ct);
        return transaction is null ? NotFound(new { message = "Transaction not found." }) : Ok(transaction);
    }

    [HttpPost("cards/import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(50_000_000)]
    public async Task<IActionResult> ImportCards(IFormFile? file, CancellationToken ct)
    {
        if (file is null) return BadRequest(new { error = "CSV file is required." });
        return Ok(await cardService.ImportAsync(file, "api-key-user", ct));
    }

    [HttpPost("cards/redeem")]
    public async Task<IActionResult> RedeemCard([FromBody] CardRedeemRequest request, CancellationToken ct)
    {
        var validationError = RechargeValidator.ValidateCard(request);
        if (validationError is not null) return BadRequest(new { error = validationError });

        var existing = await repository.GetByTransactionIdAsync(request.TransactionId, ct);
        if (existing is not null)
            return Ok(new CardRedeemResponse(request.TransactionId, request.CardNumber, existing.Status, existing.ErrorMessage ?? "Existing transaction.", existing.ProviderReference));

        var card = await repository.GetCardAsync(request.CardNumber, ct);
        if (card is null) return NotFound(new { error = "Card not found." });
        if (!string.Equals(card.Status, "AVAILABLE", StringComparison.OrdinalIgnoreCase)) return Conflict(new { error = $"Card is {card.Status}." });
        if (card.ExpiryDate.Date < DateTime.UtcNow.Date) return Conflict(new { error = "Card is expired." });

        var operatorId = await repository.GetOperatorIdAsync(card.Operator, ct);
        if (operatorId is null) return BadRequest(new { error = "Card has an unsupported operator." });

        var rechargeRequest = new RechargeRequest(request.TransactionId, request.MobileNumber, card.Operator, card.Denomination);
        var (created, _) = await repository.CreateRechargeTransactionAsync(rechargeRequest, operatorId.Value, ct);
        if (!created)
        {
            var duplicate = await repository.GetByTransactionIdAsync(request.TransactionId, ct);
            return Ok(new CardRedeemResponse(request.TransactionId, request.CardNumber, duplicate?.Status ?? "UNKNOWN", duplicate?.ErrorMessage ?? "Existing transaction.", duplicate?.ProviderReference));
        }

        var reservation = await cardService.ReserveAsync(request, ct);
        if (!reservation.Success)
        {
            await repository.UpdateStatusAsync(request.TransactionId, "FAILED", null, reservation.Message, ct);
            return Conflict(new CardRedeemResponse(request.TransactionId, request.CardNumber, "FAILED", reservation.Message, null));
        }

        var result = await rechargeService.ProcessExistingAsync(rechargeRequest, ct);
        if (result.Response.Status == "SUCCESS") await cardService.CompleteAsync(request.CardNumber, request.TransactionId, true, ct);
        else if (result.Response.Status == "FAILED") await cardService.CompleteAsync(request.CardNumber, request.TransactionId, false, ct);

        return StatusCode(result.StatusCode, new CardRedeemResponse(request.TransactionId, request.CardNumber,
            result.Response.Status, result.Response.Message ?? string.Empty, result.Response.ProviderReference));
    }
}
