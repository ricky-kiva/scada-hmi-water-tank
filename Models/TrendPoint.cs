namespace ScadaHmiWaterTank.Models
{
    /// <summary>
    /// One point in the tank-level trend window.
    /// </summary>
    public sealed record TrendPoint(DateTimeOffset Timestamp, double TankLevel);
}
