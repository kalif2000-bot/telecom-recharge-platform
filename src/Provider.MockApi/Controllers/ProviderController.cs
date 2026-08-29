using Microsoft.AspNetCore.Mvc;
using Provider.MockApi.Models;
using Provider.MockApi.Services;

namespace Provider.MockApi.Controllers;

[ApiController]
[Route("api/provider")]
public sealed class ProviderController(ProviderSimulator simulator)
    : ControllerBase
{
    [HttpPost("recharge")]
    public async Task<IActionResult> Recharge([FromBody] ProviderRechargeRequest request, CancellationToken ct)
    {
        try
        {
            var result = await simulator.RechargeAsync(request, ct);
            return Ok(result);
        }
        catch (ProviderSimulator.ProviderServerSimulationException)
        {
            return StatusCode(500, new { error = "Simulated provider server error." });
        }
    }

    [HttpGet("status/{referenceId}")]
    public IActionResult Status(string referenceId)
    {
        var result = simulator.GetStatus(referenceId);
        return result is null ? NotFound(new { error = "Reference not found." }) : Ok(result);
    }
}
