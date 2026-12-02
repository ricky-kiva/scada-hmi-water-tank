using System.Globalization;
using ScadaHmiWaterTank.Controls;
using ScadaHmiWaterTank.ViewModels;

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

    [Theory]
    [InlineData("en-US", "45,5", 45.5)]
    [InlineData("de-DE", "45.5", 45.5)]
    [InlineData("en-US", "140,2%", 100.0)]
    public void TryParseClampedPercent_SupportsDotAndCommaAcrossCultures(
        string cultureName,
        string input,
        double expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
        try
        {
            var ok = PercentCommandChannel.TryParseClampedPercent(input, out var parsed);
            Assert.True(ok);
            Assert.Equal(expected, parsed);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
