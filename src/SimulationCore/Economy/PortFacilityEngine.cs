using EdgeOfTheChart.SimulationCore.Data;
using EdgeOfTheChart.SimulationCore.Factions;
using EdgeOfTheChart.SimulationCore.Fleet;
using EdgeOfTheChart.SimulationCore.Officers;
using EdgeOfTheChart.SimulationCore.Port;
using EdgeOfTheChart.SimulationCore.World;

namespace EdgeOfTheChart.SimulationCore.Economy;

public sealed record ShopItemOffer(
    string Id,
    string NameKo,
    string ItemType,
    int Price,
    string Description);

public sealed record ResupplyEstimate(
    int Days,
    int AddFood,
    int AddWater,
    int EstimatedCost,
    int DailyFoodNeed,
    int DailyWaterNeed);

public sealed record DepartureCheckResult(
    IReadOnlyList<string> Blockers,
    IReadOnlyList<string> Warnings)
{
    public bool HasBlockers => Blockers.Count > 0;
    public bool HasWarnings => Warnings.Count > 0;
}

public static class PortFacilityEngine
{
    public const int MaxBankLoan = 5000;
    public const int MaxActiveContracts = 3;

    public static (int DailyFoodNeed, int DailyWaterNeed) CalculateDailySupplyNeed(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        int totalCrew = Math.Max(1, state.PlayerFleet.Ships.Sum(s => s.CrewCount));
        int baseNeed = Math.Max(1, (int)Math.Ceiling(totalCrew * 0.25 * (state.PlayerFleet.RationPercent / 100.0)));
        double purserFoodMult = OfficerEngine.CalculatePurserFoodMultiplier(state);
        int foodNeed = purserFoodMult < 0.999
            ? Math.Max(1, (int)Math.Round(baseNeed * purserFoodMult, MidpointRounding.AwayFromZero))
            : baseNeed;

        return (foodNeed, baseNeed);
    }

    public static ResupplyEstimate EstimateResupplyForDays(WorldState state, int days)
    {
        ArgumentNullException.ThrowIfNull(state);

        int targetDays = Math.Max(1, days);
        (int dailyFood, int dailyWater) = CalculateDailySupplyNeed(state);
        int addFood = Math.Max(0, dailyFood * targetDays - state.PlayerFleet.Food);
        int addWater = Math.Max(0, dailyWater * targetDays - state.PlayerFleet.Water);

        int rawCost = addFood * 2 + addWater * 1;
        double discount = OfficerEngine.CalculatePurserBuyDiscount(state);
        int finalCost = rawCost <= 0 ? 0 : Math.Max(1, (int)Math.Round(rawCost * (1.0 - discount)));

        return new ResupplyEstimate(targetDays, addFood, addWater, finalCost, dailyFood, dailyWater);
    }

    public static (bool Success, string Message) ResupplyForDays(WorldState state, int days)
    {
        ArgumentNullException.ThrowIfNull(state);

        ResupplyEstimate est = EstimateResupplyForDays(state, days);
        if (est.AddFood == 0 && est.AddWater == 0)
        {
            return (false, $"이미 {est.Days}일치 이상의 식량과 식수가 적재되어 있습니다.");
        }

        return ResupplyAtHarbor(state, est.AddFood, est.AddWater, 0, 0, 0);
    }

    public static DepartureCheckResult EvaluateDepartureReadiness(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var blockers = new List<string>();
        var warnings = new List<string>();

        if (state.PlayerFleet.Ships.Count == 0)
        {
            blockers.Add("출항할 함선이 없습니다.");
        }
        else
        {
            foreach (Ship ship in state.PlayerFleet.Ships)
            {
                if (ship.CrewCount < ship.MinCrew)
                {
                    blockers.Add($"'{ship.Name}' 선원이 최소 운항 인원보다 부족합니다 ({ship.CrewCount}/{ship.MinCrew}명). 술집에서 선원을 모집하세요.");
                }
            }
        }

        (int dailyFood, int dailyWater) = CalculateDailySupplyNeed(state);
        int foodDays = state.PlayerFleet.Food / Math.Max(1, dailyFood);
        int waterDays = state.PlayerFleet.Water / Math.Max(1, dailyWater);

        if (state.PlayerFleet.Food == 0 || foodDays < 5)
        {
            warnings.Add($"식량이 부족합니다 (현재 {state.PlayerFleet.Food}, 약 {foodDays}일치).");
        }

        if (state.PlayerFleet.Water == 0 || waterDays < 5)
        {
            warnings.Add($"식수가 부족합니다 (현재 {state.PlayerFleet.Water}, 약 {waterDays}일치).");
        }

        for (int i = 1; i < state.PlayerFleet.Ships.Count; i++)
        {
            Ship escort = state.PlayerFleet.Ships[i];
            bool hasCaptain = state.Officers.Any(
                o => o.AssignedRole == OfficerRole.EscortCaptain &&
                     string.Equals(o.AssignedShipId, escort.Id, StringComparison.Ordinal));
            if (!hasCaptain)
            {
                warnings.Add($"요함 '{escort.Name}'에 요함 선장이 배정되지 않았습니다 (항해 속도 -8%).");
            }
        }

        return new DepartureCheckResult(blockers, warnings);
    }

    public static (bool Success, string Message) ResupplyAtHarbor(
        WorldState state,
        int addFood,
        int addWater,
        int addWood,
        int addLime,
        int addNormalAmmo = 0)
    {
        ArgumentNullException.ThrowIfNull(state);

        int rawCost = addFood * 2 + addWater * 1 + addWood * 12 + addLime * 35 + addNormalAmmo * 6;
        if (rawCost <= 0)
        {
            return (false, "구매할 보급품을 선택해 주세요.");
        }

        double discount = OfficerEngine.CalculatePurserBuyDiscount(state);
        int finalCost = Math.Max(1, (int)Math.Round(rawCost * (1.0 - discount)));
        if (finalCost > state.Gold)
        {
            return (false, $"보급 자금이 부족합니다 (필요: {finalCost:N0} G / 보유: {state.Gold:N0} G).");
        }

        state.Gold -= finalCost;
        state.PlayerFleet.Food += addFood;
        state.PlayerFleet.Water += addWater;
        state.PlayerFleet.RepairWood += addWood;
        state.PlayerFleet.LimeJuice += addLime;
        state.PlayerFleet.AmmoNormal += addNormalAmmo;
        state.PlayerFleet.DaysAtSea = 0;
        state.PlayerFleet.HasScurvy = false;
        state.Flags.SetFlag("mutiny_suppressed_this_voyage", false);

        string discountTag = discount > 0 ? $" (회계사 -{discount * 100:0}%)" : string.Empty;
        string msg = $"부두 보급 완료 (-{finalCost:N0} G{discountTag}): 식량+{addFood} 식수+{addWater} 목재+{addWood} 라임+{addLime} 포탄+{addNormalAmmo}";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) RecruitCrewForShip(
        WorldState state,
        string shipId,
        int count)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (count <= 0)
        {
            return (false, "모집 인원은 1명 이상이어야 합니다.");
        }

        Ship? ship = state.PlayerFleet.Ships.FirstOrDefault(s => string.Equals(s.Id, shipId, StringComparison.Ordinal));
        if (ship is null)
        {
            return (false, "선원을 배치할 선박을 찾을 수 없습니다.");
        }

        int space = ship.CabinCrewSlots - ship.CrewCount;
        if (space <= 0)
        {
            return (false, $"'{ship.Name}' 선원실이 가득 찼습니다 ({ship.CrewCount}/{ship.CabinCrewSlots}).");
        }

        int recruitCount = Math.Min(count, space);
        int cost = recruitCount * 10;
        if (cost > state.Gold)
        {
            return (false, $"선원 모집 비용이 부족합니다 (필요: {cost:N0} G).");
        }

        state.Gold -= cost;
        ship.CrewCount += recruitCount;

        string msg = $"'{ship.Name}'에 선원 {recruitCount}명 모집 완료 (-{cost:N0} G, {ship.CrewCount}/{ship.CabinCrewSlots}명).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) HostTavernFeast(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        const int cost = 200;
        if (state.Gold < cost)
        {
            return (false, $"선원 회식 비용이 부족합니다 (필요: {cost:N0} G).");
        }

        state.Gold -= cost;
        state.PlayerFleet.Morale = Math.Clamp(state.PlayerFleet.Morale + 15, 0, 100);
        state.PlayerFleet.MutinyRisk = Math.Max(0, state.PlayerFleet.MutinyRisk - 25);
        OfficerEngine.ApplyLoyaltyEvent(state, OfficerLoyaltyEvent.TavernFeast);

        string msg = $"술집 대연회 (-{cost:N0} G): 선원 사기 {state.PlayerFleet.Morale}, 항해사 전원 충성도 상승!";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static IReadOnlyList<string> GetTavernRumors(WorldState state, string portId)
    {
        ArgumentNullException.ThrowIfNull(state);

        PortState? port = state.Ports.FirstOrDefault(p => string.Equals(p.Id, portId, StringComparison.Ordinal));
        bool isNight = PortTimeRules.IsNight(state.Clock.Hour);

        var rumors = new List<string>();
        if (port is not null)
        {
            rumors.Add($"• {port.NameKo} 상인들 사이에서는 타 문화권 항구로 특산품을 실어나르면 막대한 차익을 남긴다는 이야기가 돌고 있습니다.");
        }

        if (isNight)
        {
            rumors.Add("• [심야 정보] 자정이 가까워질수록 뒷골목 암시장에서 은포탄과 금지된 유물이 거래된다는 소문이 들립니다.");
            rumors.Add("• [심야 정보] 지브롤터 해협 인근에서 붉은 돛을 단 스페인 카라벨이 목격되었다고 합니다.");
        }
        else
        {
            rumors.Add("• [주간 소문] 해가 진 뒤(20시 이후) 뒷골목에 수상한 상인이 나타난다는 이야기가 있습니다.");
            rumors.Add("• [주간 소문] 정예 항해사를 측량사나 회계사로 임명하면 항해 속도와 교역 단가가 크게 개선됩니다.");
        }

        return rumors;
    }

    public static (bool Success, string Message) RestUntilMorning(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        const int cost = 100;
        int actualCost = state.Gold >= cost ? cost : 0;
        state.Gold -= actualCost;

        int hoursToMorning = state.Clock.Hour < 8
            ? 8 - state.Clock.Hour
            : (24 - state.Clock.Hour) + 8;
        state.Clock.AdvanceHours(hoursToMorning);
        IReadOnlyList<string> timeEvents = WorldTimeSettlement.ProcessPendingEvents(state);

        Fleet.Fleet fleet = state.PlayerFleet;
        fleet.Morale = Math.Max(fleet.Morale, 85);
        fleet.MutinyRisk = 0;
        fleet.HasScurvy = false;
        fleet.DaysAtSea = 0;
        fleet.ConsecutiveLowRationDays = 0;
        state.Flags.SetFlag("mutiny_suppressed_this_voyage", false);

        string msg = $"여관에서 아침(08:00)까지 휴식 (-{actualCost:N0} G): 사기 {fleet.Morale}, 피로와 괴혈병 회복.";
        if (timeEvents.Count > 0)
        {
            msg = $"{msg} | {string.Join(" | ", timeEvents)}";
        }
        state.AddVoyageLog($"여관에서 아침(08:00)까지 휴식 (-{actualCost:N0} G): 사기 {fleet.Morale}, 피로와 괴혈병 회복.");
        return (true, msg);
    }

    public static (bool Success, string Message) AdvanceToOppositeTimeOfDay(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        bool currentlyNight = PortTimeRules.IsNight(state.Clock.Hour);
        int hoursToAdvance;
        string label;

        if (currentlyNight)
        {
            hoursToAdvance = state.Clock.Hour < 8
                ? 8 - state.Clock.Hour
                : (24 - state.Clock.Hour) + 8;
            label = "낮(08:00)";
        }
        else
        {
            hoursToAdvance = 21 - state.Clock.Hour;
            if (hoursToAdvance <= 0)
            {
                hoursToAdvance += 24;
            }
            label = "밤(21:00)";
        }

        state.Clock.AdvanceHours(hoursToAdvance);
        IReadOnlyList<string> timeEvents = WorldTimeSettlement.ProcessPendingEvents(state);
        string msg = $"여관에서 시간을 보내 {label}이 되었습니다 ({state.Clock.FormattedDate}).";
        state.AddVoyageLog(msg);
        if (timeEvents.Count > 0)
        {
            msg = $"{msg} | {string.Join(" | ", timeEvents)}";
        }
        return (true, msg);
    }

    public static (bool Success, string Message) DepositGold(WorldState state, int amount)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (amount <= 0) return (false, "예치 금액은 1 G 이상이어야 합니다.");
        int actual = Math.Min(amount, state.Gold);
        if (actual <= 0) return (false, "예치할 소지금이 없습니다.");

        state.Gold -= actual;
        state.BankDeposit += actual;
        return (true, $"은행 예금 완료: +{actual:N0} G (총 예금: {state.BankDeposit:N0} G).");
    }

    public static (bool Success, string Message) WithdrawGold(WorldState state, int amount)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (amount <= 0) return (false, "출금 금액은 1 G 이상이어야 합니다.");
        int actual = Math.Min(amount, state.BankDeposit);
        if (actual <= 0) return (false, "인출할 예금이 없습니다.");

        state.BankDeposit -= actual;
        state.Gold += actual;
        return (true, $"은행 출금 완료: +{actual:N0} G (남은 예금: {state.BankDeposit:N0} G).");
    }

    public static (bool Success, string Message) TakeLoan(WorldState state, int amount)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (amount <= 0) return (false, "대출 금액은 1 G 이상이어야 합니다.");

        int remainingLimit = Math.Max(0, MaxBankLoan - state.Debt);
        if (remainingLimit <= 0)
        {
            return (false, $"대출 한도({MaxBankLoan:N0} G)를 이미 초과했습니다.");
        }

        int actual = Math.Min(amount, remainingLimit);
        state.Debt += actual;
        state.Gold += actual;
        string msg = $"은행 대출 실행: +{actual:N0} G (누적 채무: {state.Debt:N0} G).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) RepayDebt(WorldState state, int amount)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Debt <= 0) return (false, "상환할 채무가 없습니다.");
        if (amount <= 0) return (false, "상환 금액은 1 G 이상이어야 합니다.");

        int pay = Math.Min(state.Gold, Math.Min(state.Debt, amount));
        if (pay <= 0) return (false, "상환할 소지금이 부족합니다.");

        state.Gold -= pay;
        state.Debt -= pay;
        string msg = $"은행 채무 상환: -{pay:N0} G (남은 채무: {state.Debt:N0} G).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static IReadOnlyList<GuildContract> GeneratePortContracts(
        WorldState state,
        MasterDataCatalog catalog,
        string originPortId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        PortState? origin = state.Ports.FirstOrDefault(p => string.Equals(p.Id, originPortId, StringComparison.Ordinal));
        if (origin is null || origin.Specialties.Count == 0)
        {
            return Array.Empty<GuildContract>();
        }

        List<PortState> candidates = state.Ports
            .Where(p => !string.Equals(p.Id, originPortId, StringComparison.Ordinal) &&
                        p.Phase1X.HasValue && p.Phase1Y.HasValue &&
                        p.Facilities.Contains("guild", StringComparer.Ordinal))
            .ToList();

        if (candidates.Count == 0)
        {
            candidates = state.Ports
                .Where(p => !string.Equals(p.Id, originPortId, StringComparison.Ordinal) && p.Phase1X.HasValue)
                .ToList();
        }

        var contracts = new List<GuildContract>();
        int seed = Math.Abs(ComputeStableHash(originPortId)) + state.Clock.DayStamp / 7;

        for (int i = 0; i < Math.Min(3, candidates.Count); i++)
        {
            PortState target = candidates[(seed + i * 2) % candidates.Count];
            string goodId = origin.Specialties[i % origin.Specialties.Count];
            TradeGoodData? good = catalog.FindTradeGood(goodId);
            int basePrice = good?.BasePrice ?? 60;
            int qty = 5 + (i * 3);
            int rewardGold = Math.Max(450, basePrice * qty * 2);
            int rewardExp = 65 + i * 25;

            string contractId = $"contract_{origin.Id}_{target.Id}_{goodId}_{state.Clock.DayStamp / 7}";
            contracts.Add(new GuildContract
            {
                ContractId = contractId,
                TitleKo = $"[{target.NameKo}] {good?.NameKo ?? goodId} {qty}개 수송",
                OriginPortId = origin.Id,
                TargetPortId = target.Id,
                RequiredGoodId = goodId,
                RequiredQuantity = qty,
                RewardGold = rewardGold,
                RewardNavExp = rewardExp,
                DeadlineDayStamp = state.Clock.DayStamp + 30
            });
        }

        return contracts;
    }

    public static (bool Success, string Message) AcceptContract(WorldState state, GuildContract contract)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(contract);

        if (state.ActiveContracts.Count >= MaxActiveContracts)
        {
            return (false, $"길드 의뢰는 동시에 최대 {MaxActiveContracts}건까지만 수주할 수 있습니다.");
        }

        if (state.ActiveContracts.Any(c => string.Equals(c.ContractId, contract.ContractId, StringComparison.Ordinal)))
        {
            return (false, "이미 수주한 의뢰입니다.");
        }

        state.ActiveContracts.Add(contract);
        string msg = $"길드 의뢰 수주: {contract.TitleKo} (보수 {contract.RewardGold:N0} G)";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) CompleteContract(
        WorldState state,
        string currentPortId,
        string contractId)
    {
        ArgumentNullException.ThrowIfNull(state);

        GuildContract? contract = state.ActiveContracts.FirstOrDefault(
            c => string.Equals(c.ContractId, contractId, StringComparison.Ordinal));
        if (contract is null)
        {
            return (false, "해당 의뢰를 찾을 수 없습니다.");
        }

        if (!string.Equals(contract.TargetPortId, currentPortId, StringComparison.Ordinal))
        {
            PortState? targetPort = state.Ports.FirstOrDefault(p => string.Equals(p.Id, contract.TargetPortId, StringComparison.Ordinal));
            return (false, $"이 의뢰는 {targetPort?.NameKo ?? contract.TargetPortId} 길드에서 보고해야 합니다.");
        }

        int owned = state.PlayerFleet.GetCargoQuantity(contract.RequiredGoodId);
        if (owned < contract.RequiredQuantity)
        {
            return (false, $"납품 화물이 부족합니다 (보유: {owned} / 필요: {contract.RequiredQuantity}).");
        }

        state.PlayerFleet.RemoveCargo(contract.RequiredGoodId, contract.RequiredQuantity);
        state.ActiveContracts.Remove(contract);
        state.Gold += contract.RewardGold;

        foreach (Officer officer in state.Officers)
        {
            officer.GainNavExp(contract.RewardNavExp);
        }

        string msg = $"길드 의뢰 완수! +{contract.RewardGold:N0} G 및 전원 항해 경험치 +{contract.RewardNavExp}.";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) ReportChartExploration(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        int newTiles = state.ExploredTileIndices.Count - state.LastReportedExploredTiles;
        if (newTiles <= 0)
        {
            return (false, "아직 길드에 새로 보고할 미탐험 해역 기록이 없습니다.");
        }

        int rewardGold = newTiles * 3;
        int rewardExp = Math.Max(15, newTiles / 4);
        state.LastReportedExploredTiles = state.ExploredTileIndices.Count;
        state.Gold += rewardGold;

        foreach (Officer officer in state.Officers)
        {
            officer.GainNavExp(rewardExp);
        }

        string msg = $"신규 해역 {newTiles}타일 항해도 보고 완료: +{rewardGold:N0} G (항해 경험치 +{rewardExp}).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) InvestInPort(
        WorldState state,
        string portId,
        bool investCommerce)
    {
        ArgumentNullException.ThrowIfNull(state);

        const int cost = 500;
        PortState? port = state.Ports.FirstOrDefault(p => string.Equals(p.Id, portId, StringComparison.Ordinal));
        if (port is null)
        {
            return (false, "투자할 항구를 찾을 수 없습니다.");
        }

        if (state.Gold < cost)
        {
            return (false, $"투자 자금이 부족합니다 (필요: {cost:N0} G).");
        }

        state.Gold -= cost;
        string fieldLabel;
        if (investCommerce)
        {
            port.CommerceDev = Math.Min(100, port.CommerceDev + 3);
            fieldLabel = $"상업도({port.CommerceDev})";
        }
        else
        {
            port.IndustryDev = Math.Min(100, port.IndustryDev + 3);
            fieldLabel = $"공업도({port.IndustryDev})";
        }

        FactionState? owner = state.Factions.FirstOrDefault(
            f => string.Equals(f.Id, port.OwnerFactionId, StringComparison.Ordinal));
        if (owner is not null)
        {
            owner.RelationScore = Math.Clamp(owner.RelationScore + 4, -100, 100);
        }

        OfficerEngine.ApplyLoyaltyEvent(state, OfficerLoyaltyEvent.PortInvestment);

        string msg = $"{port.NameKo} 왕궁/총독부 투자 완료 (-{cost:N0} G): {fieldLabel} +3, 우호도 +4.";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static IReadOnlyList<ShopItemOffer> GetShopOffers(
        WorldState state,
        MasterDataCatalog catalog,
        bool isBlackMarket)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        var offers = new List<ShopItemOffer>();

        if (!isBlackMarket)
        {
            offers.Add(new ShopItemOffer("tool_quadrant", "사분의", "nav_tool", 500, "위도 측정 정밀도 향상"));
            offers.Add(new ShopItemOffer("tool_astrolabe", "아스트롤라베", "nav_tool", 900, "안개 시야 반경 +1타일 상시 증가"));
        }
        else
        {
            offers.Add(new ShopItemOffer("ammo_silver_10", "은포탄 10발", "ammo_silver", 250, "유령선 70% 물리 내성 관통 특수탄"));
            offers.Add(new ShopItemOffer("ammo_fire_arrow_10", "화전 10발", "ammo_fire_arrow", 300, "목선·유령선 화염 피해 특화 탄약"));
            offers.Add(new ShopItemOffer("ammo_harpoon_10", "작살 10발", "ammo_harpoon", 400, "거대 괴수 부위 파괴 특화 작살"));
        }

        foreach (RelicOrFigureheadData item in catalog.RelicsAndFigureheads
            .Where(r => r.BlackMarketOnly == isBlackMarket))
        {
            string desc = item.SlotType == "figurehead" ? "선수상(조선소 장착)" : "유물(선장실/보물고 탑재)";
            offers.Add(new ShopItemOffer(item.Id, item.NameKo, item.SlotType, item.Price, desc));
        }

        return offers;
    }

    public static (bool Success, string Message) BuyShopItem(
        WorldState state,
        MasterDataCatalog catalog,
        string itemId,
        bool isBlackMarket)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        ShopItemOffer? offer = GetShopOffers(state, catalog, isBlackMarket)
            .FirstOrDefault(o => string.Equals(o.Id, itemId, StringComparison.Ordinal));
        if (offer is null)
        {
            return (false, "이 상점에서 취급하지 않는 상품입니다.");
        }

        if (offer.Price > state.Gold)
        {
            return (false, $"자금이 부족합니다 (필요: {offer.Price:N0} G / 보유: {state.Gold:N0} G).");
        }

        switch (offer.ItemType)
        {
            case "nav_tool":
                if (state.OwnedNavigationTools.Contains(offer.Id, StringComparer.Ordinal))
                {
                    return (false, $"이미 '{offer.NameKo}'을(를) 보유하고 있습니다.");
                }
                state.Gold -= offer.Price;
                state.OwnedNavigationTools.Add(offer.Id);
                break;

            case "ammo_silver":
                state.Gold -= offer.Price;
                state.PlayerFleet.AmmoSilver += 10;
                break;

            case "ammo_fire_arrow":
                state.Gold -= offer.Price;
                state.PlayerFleet.AmmoFireArrow += 10;
                break;

            case "ammo_harpoon":
                state.Gold -= offer.Price;
                state.PlayerFleet.AmmoHarpoon += 10;
                break;

            case "figurehead":
                if (state.OwnedFigureheadIds.Contains(offer.Id, StringComparer.Ordinal) ||
                    state.PlayerFleet.Ships.Any(s => string.Equals(s.FigureheadId, offer.Id, StringComparison.Ordinal)))
                {
                    return (false, $"이미 '{offer.NameKo}' 선수상을 보유 중입니다.");
                }
                state.Gold -= offer.Price;
                state.OwnedFigureheadIds.Add(offer.Id);
                break;

            case "relic":
                if (state.OwnedRelicIds.Contains(offer.Id, StringComparer.Ordinal) ||
                    state.PlayerFleet.Ships.Any(s => s.RelicIds.Contains(offer.Id, StringComparer.Ordinal)))
                {
                    return (false, $"이미 '{offer.NameKo}' 유물을 보유 중입니다.");
                }
                state.Gold -= offer.Price;
                state.OwnedRelicIds.Add(offer.Id);
                break;

            default:
                return (false, "알 수 없는 상품 유형입니다.");
        }

        string shopName = isBlackMarket ? "야간 암시장" : "아이템점";
        string msg = $"{shopName}에서 '{offer.NameKo}' 구매 완료 (-{offer.Price:N0} G).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    private static int ComputeStableHash(string input)
    {
        unchecked
        {
            int hash = 23;
            foreach (char ch in input)
            {
                hash = hash * 31 + ch;
            }
            return hash;
        }
    }
}
