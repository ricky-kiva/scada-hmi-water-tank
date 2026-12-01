namespace ScadaHmiWaterTank.Tests;

public sealed class ProjectReferenceTests
{
    [Fact]
    public void ProductionAssemblyIsReferenced()
    {
        Assert.Equal("ScadaHmiWaterTank", typeof(global::ScadaHmiWaterTank.App).Assembly.GetName().Name);
    }
}
