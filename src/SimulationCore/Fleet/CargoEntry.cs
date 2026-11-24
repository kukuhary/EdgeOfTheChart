namespace EdgeOfTheChart.SimulationCore.Fleet;

public sealed class CargoEntry
{
    public string GoodId { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int AverageBuyPrice { get; set; }
}
