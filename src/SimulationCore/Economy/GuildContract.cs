namespace EdgeOfTheChart.SimulationCore.Economy;

public sealed class GuildContract
{
    public string ContractId { get; set; } = string.Empty;
    public string TitleKo { get; set; } = string.Empty;
    public string OriginPortId { get; set; } = string.Empty;
    public string TargetPortId { get; set; } = string.Empty;
    public string RequiredGoodId { get; set; } = string.Empty;
    public int RequiredQuantity { get; set; }
    public int RewardGold { get; set; }
    public int RewardNavExp { get; set; }
    public int DeadlineDayStamp { get; set; }
}
