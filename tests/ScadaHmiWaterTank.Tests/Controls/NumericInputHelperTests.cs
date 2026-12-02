using ScadaHmiWaterTank.Controls;

namespace ScadaHmiWaterTank.Tests.Controls;

public sealed class NumericInputHelperTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("0", true)]
    [InlineData("45", true)]
    [InlineData("45.5", true)]
    [InlineData("45,5", true)]
    [InlineData("100", true)]
    [InlineData("100.0", true)]
    [InlineData(".", true)]
    [InlineData("100.1", false)]
    [InlineData("101", false)]
    [InlineData("-1", false)]
    [InlineData("abc", false)]
    [InlineData("12.3.4", false)]
    [InlineData("12 3", false)]
    [InlineData("1e2", false)]
    public void IsValidPartialPercent_EnforcesNumericRangeZeroToHundred(string candidate, bool expected)
    {
        Assert.Equal(expected, NumericInputHelper.IsValidPartialPercent(candidate));
    }

    [Fact]
    public void BuildCandidateText_ReplacesSelectedRangeAtCaret()
    {
        var result = NumericInputHelper.BuildCandidateText("12.5", 0, 2, "99");

        Assert.Equal("99.5", result);
    }
}
