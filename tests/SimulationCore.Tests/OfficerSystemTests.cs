using EdgeOfTheChart.SimulationCore.Data;
using EdgeOfTheChart.SimulationCore.Economy;
using EdgeOfTheChart.SimulationCore.Officers;
using EdgeOfTheChart.SimulationCore.Sailing;
using EdgeOfTheChart.SimulationCore.Survival;
using EdgeOfTheChart.SimulationCore.World;
using Xunit;

namespace EdgeOfTheChart.SimulationCore.Tests;

public sealed class OfficerSystemTests
{
    [Fact]
    public void TavernRecruit_TwoAxisLevelUp_AndSixRoleAssignmentWork()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        WorldState state = WorldState.CreateNewGameSample(catalog, "hero_diego");
        state.Gold = 10000;

        IReadOnlyList<OfficerData> lisbonPool = OfficerEngine.GetRecruitableOfficersAtPort(state, catalog, "port_lisbon");
        Assert.Contains(lisbonPool, o => o.Id == "off_duarte_silva");
        Assert.Contains(lisbonPool, o => o.Id == "off_ines_ferreira");

        Assert.True(OfficerEngine.RecruitOfficer(state, catalog, "off_duarte_silva").Success);
        Officer duarte = state.Officers.First(o => o.Id == "off_duarte_silva");
        Assert.Equal(OfficerRole.None, duarte.AssignedRole);

        // 2축 레벨업 검증
        int helmBefore = duarte.Stats.Helm;
        int navLvBefore = duarte.NavLevel;
        int gained = duarte.GainNavExp(navLvBefore * 100 + 20);
        Assert.Equal(1, gained);
        Assert.Equal(navLvBefore + 1, duarte.NavLevel);
        Assert.True(duarte.Stats.Helm > helmBefore);

        // 독립 거점이 없는 상태에서 총독 임명 차단 검증
        (bool govOk, _) = OfficerEngine.AssignRole(state, duarte.Id, OfficerRole.PortGovernor, targetPortId: "port_lisbon");
        Assert.False(govOk);

        // 요함 선장 배정 검증
        Assert.True(ShipyardEngine.BuyShip(state, catalog, "port_lisbon", "ship_caravel_latina", "요함2").Success);
        string escortId = state.PlayerFleet.Ships[1].Id;
        Assert.True(OfficerEngine.AssignRole(state, duarte.Id, OfficerRole.EscortCaptain, targetShipId: escortId).Success);
        Assert.Equal(OfficerRole.EscortCaptain, duarte.AssignedRole);
        Assert.Equal(escortId, duarte.AssignedShipId);
        Assert.Equal(duarte.Id, state.PlayerFleet.Ships[1].CaptainOfficerId);
    }

    [Fact]
    public void NavigatorRole_IncreasesActualSailingSpeedAndFogRadius()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        SeaMapGrid map = IberiaMedMapBuilder.Build(catalog.Ports);
        var field = new WindAndCurrentField(new List<StormCell>());
        var rng = new StubRandomProvider();

        WorldState withoutNav = WorldState.CreateNewGameSample(catalog, "hero_diego");
        withoutNav.Gold = 5000;
        withoutNav.ShipX = 16.0;
        withoutNav.ShipY = 31.5;
        var fogWithout = new FogOfWarGrid(map.Width, map.Height);

        MovementStepResult stepWithout = SailingPhysics.StepMovement(
            withoutNav, catalog, map, field, fogWithout, -1.0, 0.0, 24.0, rng);
        double pctWithout = fogWithout.CalculateExplorationPercent(map);

        WorldState withNav = WorldState.CreateNewGameSample(catalog, "hero_diego");
        withNav.Gold = 5000;
        withNav.ShipX = 16.0;
        withNav.ShipY = 31.5;
        var fogWith = new FogOfWarGrid(map.Width, map.Height);
        OfficerEngine.RecruitOfficer(withNav, catalog, "off_duarte_silva");
        OfficerEngine.AssignRole(withNav, "off_duarte_silva", OfficerRole.Navigator);

        MovementStepResult stepWith = SailingPhysics.StepMovement(
            withNav, catalog, map, field, fogWith, -1.0, 0.0, 24.0, rng);
        double pctWith = fogWith.CalculateExplorationPercent(map);

        Assert.True(stepWith.Velocity.EffectiveTilesPerDay > stepWithout.Velocity.EffectiveTilesPerDay);
        Assert.True(pctWith > pctWithout);
    }

    [Fact]
    public void PurserRole_ImprovesMarketPricesAndReducesDailyFoodConsumption()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        SeaMapGrid map = IberiaMedMapBuilder.Build(catalog.Ports);
        var field = new WindAndCurrentField(new List<StormCell>());
        var rng = new StubRandomProvider(nextDouble: 0.99);

        WorldState baseState = WorldState.CreateNewGameSample(catalog, "hero_diego");
        MarketQuote baseLisbonWine = MarketEngine.GetPortMarketQuotes(baseState, catalog, "port_lisbon")
            .First(q => q.GoodId == "good_port_wine");
        DailySurvivalReport baseDay = SurvivalEngine.ProcessDay(baseState, map, field, rng, catalog);

        WorldState purserState = WorldState.CreateNewGameSample(catalog, "hero_diego");
        purserState.Gold = 5000;
        OfficerEngine.RecruitOfficer(purserState, catalog, "off_ines_ferreira");
        OfficerEngine.AssignRole(purserState, "off_ines_ferreira", OfficerRole.Purser);

        MarketQuote purserLisbonWine = MarketEngine.GetPortMarketQuotes(purserState, catalog, "port_lisbon")
            .First(q => q.GoodId == "good_port_wine");
        DailySurvivalReport purserDay = SurvivalEngine.ProcessDay(purserState, map, field, rng, catalog);

        Assert.True(purserLisbonWine.BuyPrice < baseLisbonWine.BuyPrice);
        Assert.True(purserLisbonWine.SellPrice > baseLisbonWine.SellPrice);
        Assert.True(purserDay.FoodConsumed < baseDay.FoodConsumed);
    }

    [Fact]
    public void PersonalityLoyaltyAndMonthlyPayroll_ReactAndDesertWhenTooLow()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        WorldState state = WorldState.CreateNewGameSample(catalog, "hero_diego");
        state.Gold = 5000;

        OfficerEngine.RecruitOfficer(state, catalog, "off_duarte_silva"); // scholarly, cautious (loyalty 76)
        OfficerEngine.RecruitOfficer(state, catalog, "off_ines_ferreira"); // clever, greedy (loyalty 72)

        Officer goncalo = state.Officers.First(o => o.Id == "off_goncalo_alves"); // loyal, cautious
        Officer duarte = state.Officers.First(o => o.Id == "off_duarte_silva");
        Officer ines = state.Officers.First(o => o.Id == "off_ines_ferreira");

        int goncaloBefore = goncalo.Loyalty;
        int inesBefore = ines.Loyalty;

        OfficerEngine.ApplyLoyaltyEvent(state, OfficerLoyaltyEvent.CursedRelicEquipped);
        Assert.Equal(goncaloBefore - 8, goncalo.Loyalty);
        Assert.Equal(inesBefore - 1, ines.Loyalty);

        OfficerEngine.ApplyLoyaltyEvent(state, OfficerLoyaltyEvent.TradeProfit);
        Assert.True(ines.Loyalty > inesBefore - 1);

        // 월급 체불로 충성도 10 이하 시 비초기 항해사 탈영 검증
        duarte.Loyalty = 15;
        state.Gold = 0;
        state.BankDeposit = 0;
        OfficerEngine.ProcessMonthlyPayroll(state);

        Assert.DoesNotContain(state.Officers, o => o.Id == "off_duarte_silva");
        Assert.Contains(state.Officers, o => o.Id == "off_goncalo_alves"); // 초기 동료는 이탈하지 않음
        Assert.Equal("충직, 신중, 탐욕", Officer.FormatPersonalitiesKo(new[] { "loyal", "cautious", "greedy" }));
    }
}
