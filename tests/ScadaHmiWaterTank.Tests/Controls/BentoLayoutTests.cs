using ScadaHmiWaterTank.Controls;

namespace ScadaHmiWaterTank.Tests.Controls;

public sealed class BentoLayoutTests
{
    [Fact]
    public void Calculate_AtDesktopWidth_UsesFourSquareColumnsAndFitsTwoRows()
    {
        var spans = new[] { 1, 1, 1, 1, 1, 2 };

        var (bounds, totalHeight) = BentoLayout.Calculate(1117.6, spans);

        var columnWidth = (1117.6 - 3 * BentoLayout.Gap) / 4;
        Assert.Equal(6, bounds.Count);
        Assert.All(bounds, bound => Assert.Equal(columnWidth, bound.Height, precision: 3));
        Assert.Equal(4, bounds.Count(bound => bound.Y == 0));
        Assert.Equal(columnWidth * 2 + BentoLayout.Gap, bounds[5].Width, precision: 3);
        Assert.True(totalHeight < 600);
    }

    [Fact]
    public void Calculate_AtNarrowWidth_UsesThreeColumns()
    {
        var spans = new[] { 1, 1, 1, 1 };

        var (bounds, _) = BentoLayout.Calculate(850, spans);

        Assert.Equal(3, bounds.Count(bound => bound.Y == 0));
        Assert.Equal(0, bounds[3].X);
        Assert.True(bounds[3].Y > 0);
    }

    [Fact]
    public void Calculate_WhenWideTileWouldOverflow_StartsNextRow()
    {
        var spans = new[] { 1, 1, 1, 2 };

        var (bounds, _) = BentoLayout.Calculate(1117.6, spans);

        Assert.Equal(0, bounds[2].Y);
        Assert.True(bounds[3].Y > 0);
        Assert.Equal(0, bounds[3].X);
    }

    [Fact]
    public void Calculate_BalancedEightUnitGrid_FillsTwoRowsWithZeroGaps()
    {
        var spans = new[] { 1, 1, 2, 1, 1, 2 };

        var (bounds, totalHeight) = BentoLayout.Calculate(1117.6, spans);

        var columnWidth = (1117.6 - 3 * BentoLayout.Gap) / 4;
        Assert.Equal(3, bounds.Count(bound => bound.Y == 0));
        Assert.Equal(3, bounds.Count(bound => bound.Y > 0));
        Assert.Equal(columnWidth * 2 + BentoLayout.Gap, totalHeight, precision: 3);
    }

    [Fact]
    public void Calculate_AtMinimumWidth_MaintainsTwoColumnGrid()
    {
        var spans = new[] { 1, 1, 1, 1, 2 };

        var (bounds, _) = BentoLayout.Calculate(540, spans);

        var columnWidth = (540 - BentoLayout.Gap) / 2;
        Assert.Equal(2, bounds.Count(bound => bound.Y == 0));
        Assert.Equal(2, bounds.Count(bound => bound.Y > 0 && bound.Width < 300));
        Assert.Equal(0, bounds[4].X);
        Assert.Equal(columnWidth * 2 + BentoLayout.Gap, bounds[4].Width, precision: 3);
    }
}
