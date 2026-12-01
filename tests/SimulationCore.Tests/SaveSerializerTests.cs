using EdgeOfTheChart.SimulationCore.Data;
using EdgeOfTheChart.SimulationCore.Economy;
using EdgeOfTheChart.SimulationCore.Officers;
using EdgeOfTheChart.SimulationCore.Routing;
using EdgeOfTheChart.SimulationCore.Serialization;
using EdgeOfTheChart.SimulationCore.World;
using Xunit;

namespace EdgeOfTheChart.SimulationCore.Tests;

public sealed class SaveSerializerTests
{
    [Fact]
    public void SerializeAndDeserialize_PreservesWorldStateRoundTrip()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        WorldState original = WorldState.CreateNewGameSample(catalog, "hero_diego");
        original.Gold = 30000;

        original.Clock.AdvanceHours(48);
        original.Flags.SetFlag("isabel_helped_gibraltar");
        original.Flags.AdjustCameoAffinity("hero_isabel", 30);
        original.Officers[0].AdjustLoyalty(-15);
        original.CurrentScene = GameSceneId.Port;
        original.CurrentPortId = "port_lisbon";

        // 3척 함대 + 선실 개조 + 선수상 + 유물 + 화물 + 은행 예금 + 항해사 영입
        Assert.True(ShipyardEngine.BuyShip(original, catalog, "port_lisbon", "ship_caravel_latina", "산타 마리아").Success);
        Assert.True(ShipyardEngine.BuyShip(original, catalog, "port_lisbon", "ship_armed_caravel", "바스쿠").Success);
        Assert.True(PortFacilityEngine.BuyShopItem(original, catalog, "fig_wooden_madonna", isBlackMarket: false).Success);
        Assert.True(PortFacilityEngine.BuyShopItem(original, catalog, "tool_astrolabe", isBlackMarket: false).Success);
        Assert.True(ShipyardEngine.EquipFigurehead(original, catalog, original.PlayerFleet.Flagship!.Id, "fig_wooden_madonna").Success);
        Assert.True(ShipyardEngine.EquipCannon(original, catalog, "port_lisbon", original.PlayerFleet.Flagship!.Id, "cannon_culverin").Success);
        Assert.True(MarketEngine.BuyGood(original, catalog, "port_lisbon", "good_port_wine", 12).Success);
        Assert.True(PortFacilityEngine.DepositGold(original, 1500).Success);
        Assert.True(OfficerEngine.RecruitOfficer(original, catalog, "off_duarte_silva").Success);
        Assert.True(OfficerEngine.AssignRole(original, "off_duarte_silva", OfficerRole.Navigator).Success);

        string json = SaveSerializer.Serialize(original);
        WorldState restored = SaveSerializer.Deserialize(json);

        Assert.Equal(original.ProtagonistId, restored.ProtagonistId);
        Assert.Equal(GameSceneId.Port, restored.CurrentScene);
        Assert.Equal("port_lisbon", restored.CurrentPortId);
        Assert.Equal(original.Clock.FormattedDate, restored.Clock.FormattedDate);
        Assert.Equal(original.Gold, restored.Gold);
        Assert.Equal(1500, restored.BankDeposit);
        Assert.Equal(3, restored.PlayerFleet.Ships.Count);
        Assert.Equal("에스페란사", restored.PlayerFleet.Flagship?.Name);
        Assert.Equal("fig_wooden_madonna", restored.PlayerFleet.Flagship?.FigureheadId);
        Assert.Equal("cannon_culverin", restored.PlayerFleet.Flagship?.CannonTypeId);
        Assert.Equal(12, restored.PlayerFleet.GetCargoQuantity("good_port_wine"));
        Assert.Contains("tool_astrolabe", restored.OwnedNavigationTools);

        Assert.Equal(2, restored.Officers.Count);
        Assert.Equal(75, restored.Officers[0].Loyalty);
        Assert.Equal(OfficerRole.FirstMate, restored.Officers[0].AssignedRole);
        Officer restoredDuarte = restored.Officers.First(o => o.Id == "off_duarte_silva");
        Assert.Equal(OfficerRole.Navigator, restoredDuarte.AssignedRole);
        Assert.Equal(82, restoredDuarte.Stats.Helm);
        Assert.True(restored.Flags.GetFlag("isabel_helped_gibraltar"));
        Assert.Equal(30, restored.Flags.GetCameoAffinity("hero_isabel"));
    }

    [Fact]
    public void Deserialize_ThrowsWhenSaveVersionUnsupported()
    {
        const string badJson = """
        {
          "SaveVersion": 999,
          "SavedAtUtc": "2026-11-23T00:00:00Z",
          "World": {}
        }
        """;

        Assert.Throws<InvalidDataException>(() => SaveSerializer.Deserialize(badJson));
    }
}
