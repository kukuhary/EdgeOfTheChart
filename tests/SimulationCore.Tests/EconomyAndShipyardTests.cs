using EdgeOfTheChart.SimulationCore.Data;
using EdgeOfTheChart.SimulationCore.Economy;
using EdgeOfTheChart.SimulationCore.Fleet;
using EdgeOfTheChart.SimulationCore.Port;
using EdgeOfTheChart.SimulationCore.World;
using Xunit;

namespace EdgeOfTheChart.SimulationCore.Tests;

public sealed class EconomyAndShipyardTests
{
    [Fact]
    public void Shipyard_EnforcesMaxThreeShipsAndSupportsReplacementBranch()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        WorldState state = WorldState.CreateNewGameSample(catalog, "hero_diego");
        state.Gold = 50000;

        // 시작 1척 -> 2척 -> 3척 구매 성공
        ShipPurchaseResult buy2 = ShipyardEngine.BuyShip(state, catalog, "port_lisbon", "ship_caravel_latina", "요함2호");
        ShipPurchaseResult buy3 = ShipyardEngine.BuyShip(state, catalog, "port_lisbon", "ship_armed_caravel", "요함3호");
        Assert.True(buy2.Success);
        Assert.True(buy3.Success);
        Assert.Equal(3, state.PlayerFleet.Ships.Count);

        // 4척째 구매 시도 시 교체 분기 요구
        ShipPurchaseResult buy4 = ShipyardEngine.BuyShip(state, catalog, "port_lisbon", "ship_early_galleon", "신규 갤리온");
        Assert.False(buy4.Success);
        Assert.True(buy4.RequiresReplacement);
        Assert.Equal(3, state.PlayerFleet.Ships.Count);

        // 2번 함선과 교체 건조 실행 (60% 매각 환급 반영)
        int goldBeforeReplace = state.Gold;
        string replaceTargetId = state.PlayerFleet.Ships[1].Id;
        ShipPurchaseResult replaced = ShipyardEngine.BuyShipReplacing(
            state, catalog, "port_lisbon", "ship_early_galleon", replaceTargetId, "교체 갤리온");

        Assert.True(replaced.Success);
        Assert.Equal(3, state.PlayerFleet.Ships.Count);
        Assert.Equal("교체 갤리온", state.PlayerFleet.Ships[1].Name);

        int expectedRefund = (int)Math.Round(catalog.FindShip("ship_caravel_latina")!.BasePrice * 0.60);
        int expectedCost = catalog.FindShip("ship_early_galleon")!.BasePrice - expectedRefund;
        Assert.Equal(goldBeforeReplace - expectedCost, state.Gold);

        // 마지막 1척까지 내려간 뒤에는 매각 불가 검증
        Assert.True(ShipyardEngine.SellShip(state, catalog, state.PlayerFleet.Ships[2].Id).Success);
        Assert.True(ShipyardEngine.SellShip(state, catalog, state.PlayerFleet.Ships[1].Id).Success);
        Assert.False(ShipyardEngine.SellShip(state, catalog, state.PlayerFleet.Ships[0].Id).Success);
    }

    [Fact]
    public void Shipyard_RefitCabins_ValidatesCapacityAndMinCrew()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        WorldState state = WorldState.CreateNewGameSample(catalog, "hero_diego");
        Ship flagship = state.PlayerFleet.Flagship!;

        (bool overCap, _) = ShipyardEngine.RefitCabins(state, catalog, flagship.Id, 80, 20, 80);
        Assert.False(overCap);

        (bool underCrew, _) = ShipyardEngine.RefitCabins(state, catalog, flagship.Id, flagship.CrewCount - 5, 10, 100);
        Assert.False(underCrew);

        (bool ok, _) = ShipyardEngine.RefitCabins(state, catalog, flagship.Id, 45, 20, 95);
        Assert.True(ok);
        Assert.Equal(20, flagship.CabinGunSlots);
        Assert.Equal(95, flagship.CabinCargoSlots);
    }

    [Fact]
    public void Market_SpecialtyArbitrageAndCargoLimitWorkProperly()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        WorldState state = WorldState.CreateNewGameSample(catalog, "hero_diego");
        state.Gold = 10000;

        MarketQuote lisbonWine = MarketEngine.GetPortMarketQuotes(state, catalog, "port_lisbon")
            .First(q => q.GoodId == "good_port_wine");
        Assert.True(lisbonWine.IsSpecialty);

        (bool bought, _) = MarketEngine.BuyGood(state, catalog, "port_lisbon", "good_port_wine", 20);
        Assert.True(bought);
        Assert.Equal(20, state.PlayerFleet.UsedCargoSpace);

        // 적재창 초과 구매 차단
        (bool overBuy, _) = MarketEngine.BuyGood(state, catalog, "port_lisbon", "good_port_wine", 200);
        Assert.False(overBuy);

        // 지중해 항구(제노바) 매각 시 특산품 시세 차익 발생
        int goldBeforeSell = state.Gold;
        (bool sold, _) = MarketEngine.SellGood(state, catalog, "port_genoa", "good_port_wine", 20);
        Assert.True(sold);
        int revenue = state.Gold - goldBeforeSell;
        Assert.True(revenue > lisbonWine.BuyPrice * 20);
        Assert.Equal(0, state.PlayerFleet.UsedCargoSpace);
    }

    [Fact]
    public void AllOtherPortFacilities_OperateAndMutateWorldState()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        WorldState state = WorldState.CreateNewGameSample(catalog, "hero_diego");
        state.Gold = 8000;
        state.Clock.Hour = 10;

        // 여관 낮 -> 밤 전환
        Assert.False(PortTimeRules.IsNight(state.Clock.Hour));
        Assert.True(PortFacilityEngine.AdvanceToOppositeTimeOfDay(state).Success);
        Assert.True(PortTimeRules.IsNight(state.Clock.Hour));

        // 야간 암시장 특수탄 & 유물 구매
        Assert.True(PortFacilityEngine.BuyShopItem(state, catalog, "ammo_silver_10", isBlackMarket: true).Success);
        Assert.Equal(20, state.PlayerFleet.AmmoSilver);
        Assert.True(PortFacilityEngine.BuyShopItem(state, catalog, "relic_aztec_sun_disc", isBlackMarket: true).Success);
        Assert.Contains("relic_aztec_sun_disc", state.OwnedRelicIds);

        // 은행 예금/출금/대출/상환
        Assert.True(PortFacilityEngine.DepositGold(state, 1000).Success);
        Assert.Equal(1000, state.BankDeposit);
        Assert.True(PortFacilityEngine.WithdrawGold(state, 400).Success);
        Assert.Equal(600, state.BankDeposit);
        Assert.True(PortFacilityEngine.RepayDebt(state, 1200).Success);
        Assert.Equal(0, state.Debt);

        // 왕궁 투자 (상업도/공업도/우호도 상승)
        PortState lisbon = state.Ports.First(p => p.Id == "port_lisbon");
        int commBefore = lisbon.CommerceDev;
        int relBefore = state.Factions.First(f => f.Id == "faction_portugal").RelationScore;
        Assert.True(PortFacilityEngine.InvestInPort(state, "port_lisbon", investCommerce: true).Success);
        Assert.Equal(commBefore + 3, lisbon.CommerceDev);
        Assert.Equal(relBefore + 4, state.Factions.First(f => f.Id == "faction_portugal").RelationScore);

        // 길드 의뢰 수주 -> 화물 확보 -> 목적지 보고 완수
        GuildContract contract = PortFacilityEngine.GeneratePortContracts(state, catalog, "port_lisbon").First();
        Assert.True(PortFacilityEngine.AcceptContract(state, contract).Success);
        Assert.True(MarketEngine.BuyGood(state, catalog, "port_lisbon", contract.RequiredGoodId, contract.RequiredQuantity).Success);
        int goldBeforeReward = state.Gold;
        Assert.True(PortFacilityEngine.CompleteContract(state, contract.TargetPortId, contract.ContractId).Success);
        Assert.Equal(goldBeforeReward + contract.RewardGold, state.Gold);
    }
}
