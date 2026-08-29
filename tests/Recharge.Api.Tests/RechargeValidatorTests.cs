using Xunit;
using Recharge.Api.Models;
using Recharge.Api.Services;

namespace Recharge.Api.Tests;

public class RechargeValidatorTests
{
    [Fact]
    public void ValidRecharge_IsAccepted() => Assert.Null(RechargeValidator.Validate(new RechargeRequest("TXN1", "9876543210", "Airtel", 299)));

    [Theory]
    [InlineData("1234567890")]
    [InlineData("98765432")]
    [InlineData("abcdefghij")]
    public void InvalidMobile_IsRejected(string mobile) => Assert.NotNull(RechargeValidator.Validate(new RechargeRequest("TXN1", mobile, "Airtel", 100)));

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(10000.123)]
    public void InvalidAmount_IsRejected(decimal amount) => Assert.NotNull(RechargeValidator.Validate(new RechargeRequest("TXN1", "9876543210", "Airtel", amount)));
}
