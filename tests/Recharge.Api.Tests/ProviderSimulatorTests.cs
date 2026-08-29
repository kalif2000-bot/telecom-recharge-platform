using Xunit;
using Recharge.Api.Models;
using Recharge.Api.Services;

namespace Recharge.Api.Tests;

public sealed class ProviderScenarioTests
{
    [Fact]
    public void SuccessScenario_UsesSupportedRechargeRequest()
    {
        var request = new RechargeRequest("TXN100", "9876543210", "Airtel", 100);
        Assert.Null(RechargeValidator.Validate(request));
    }

    [Fact]
    public void FailedScenario_UsesSupportedRechargeRequest()
    {
        var request = new RechargeRequest("TXN200", "9876543210", "Airtel", 200);
        Assert.Null(RechargeValidator.Validate(request));
    }

    [Fact]
    public void TimeoutScenario_UsesSupportedRechargeRequest()
    {
        var request = new RechargeRequest("TXN300", "9876543210", "Airtel", 300);
        Assert.Null(RechargeValidator.Validate(request));
    }

    [Fact]
    public void LostResponseScenario_UsesSupportedRechargeRequest()
    {
        var request = new RechargeRequest("TXN400", "9876543210", "Airtel", 400);
        Assert.Null(RechargeValidator.Validate(request));
    }

    [Fact]
    public void ProviderErrorScenario_UsesSupportedRechargeRequest()
    {
        var request = new RechargeRequest("TXN500", "9876543210", "Airtel", 500);
        Assert.Null(RechargeValidator.Validate(request));
    }
}
