using EdgeOfTheChart.SimulationCore.Data;
using EdgeOfTheChart.SimulationCore.Fleet;
using EdgeOfTheChart.SimulationCore.World;

namespace EdgeOfTheChart.SimulationCore.Officers;

public enum OfficerLoyaltyEvent
{
    SalaryPaid,
    SalaryUnpaid,
    TavernFeast,
    TradeProfit,
    CursedRelicEquipped,
    LowRationDay,
    PortInvestment
}

public static class OfficerEngine
{
    public static IReadOnlyList<OfficerData> GetRecruitableOfficersAtPort(
        WorldState state,
        MasterDataCatalog catalog,
        string portId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        PortState? port = state.Ports.FirstOrDefault(p => string.Equals(p.Id, portId, StringComparison.Ordinal));
        var hiredIds = new HashSet<string>(state.Officers.Select(o => o.Id), StringComparer.Ordinal);

        List<OfficerData> candidates = catalog.Officers
            .Where(o => o.RecruitCost > 0 && !hiredIds.Contains(o.Id))
            .ToList();

        List<OfficerData> homeMatches = candidates
            .Where(o => o.HomePorts.Contains(portId, StringComparer.Ordinal))
            .ToList();

        if (homeMatches.Count > 0)
        {
            return homeMatches;
        }

        if (port is not null)
        {
            List<OfficerData> factionMatches = candidates
                .Where(o => string.Equals(o.Nationality, port.OwnerFactionId, StringComparison.Ordinal))
                .ToList();
            if (factionMatches.Count > 0)
            {
                return factionMatches;
            }
        }

        return candidates.Take(2).ToList();
    }

    public static (bool Success, string Message) RecruitOfficer(
        WorldState state,
        MasterDataCatalog catalog,
        string officerId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        if (state.Officers.Any(o => string.Equals(o.Id, officerId, StringComparison.Ordinal)))
        {
            return (false, "이미 선단에 합류한 항해사입니다.");
        }

        OfficerData? data = catalog.FindOfficer(officerId);
        if (data is null || data.RecruitCost <= 0)
        {
            return (false, "영입할 수 있는 항해사 정보를 찾을 수 없습니다.");
        }

        if (state.Gold < data.RecruitCost)
        {
            return (false, $"계약금이 부족합니다 (필요: {data.RecruitCost:N0} G / 보유: {state.Gold:N0} G).");
        }

        state.Gold -= data.RecruitCost;
        Officer officer = Officer.FromData(data);
        officer.AssignedRole = OfficerRole.None;
        state.Officers.Add(officer);

        string msg = $"술집에서 항해사 {officer.Name}을(를) 영입했습니다 (-{data.RecruitCost:N0} G, 월급 {officer.MonthlySalary} G).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) AssignRole(
        WorldState state,
        string officerId,
        OfficerRole role,
        string? targetShipId = null,
        string? targetPortId = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        Officer? officer = state.Officers.FirstOrDefault(o => string.Equals(o.Id, officerId, StringComparison.Ordinal));
        if (officer is null)
        {
            return (false, "해당 항해사를 찾을 수 없습니다.");
        }

        if (role == OfficerRole.None)
        {
            ClearOfficerAssignments(state, officer);
            officer.AssignedRole = OfficerRole.None;
            string clearMsg = $"{officer.Name}의 직책을 해제하고 대기 상태로 전환했습니다.";
            state.AddVoyageLog(clearMsg);
            return (true, clearMsg);
        }

        if (role == OfficerRole.EscortCaptain)
        {
            if (state.PlayerFleet.Ships.Count < 2)
            {
                return (false, "요함 선장을 배정하려면 2번 이상의 요함이 필요합니다.");
            }

            if (string.IsNullOrWhiteSpace(targetShipId))
            {
                return (false, "요함 선장을 배정할 선박을 선택해 주세요.");
            }

            int shipIndex = state.PlayerFleet.Ships.FindIndex(s => string.Equals(s.Id, targetShipId, StringComparison.Ordinal));
            if (shipIndex <= 0)
            {
                return (false, "요함 선장은 기함이 아닌 2·3번 요함에만 배정할 수 있습니다.");
            }

            Ship escortShip = state.PlayerFleet.Ships[shipIndex];

            foreach (Officer other in state.Officers)
            {
                if (other != officer &&
                    other.AssignedRole == OfficerRole.EscortCaptain &&
                    string.Equals(other.AssignedShipId, escortShip.Id, StringComparison.Ordinal))
                {
                    other.AssignedRole = OfficerRole.None;
                    other.AssignedShipId = null;
                }
            }

            ClearOfficerAssignments(state, officer);
            officer.AssignedRole = OfficerRole.EscortCaptain;
            officer.AssignedShipId = escortShip.Id;
            escortShip.CaptainOfficerId = officer.Id;

            string escortMsg = $"{officer.Name}을(를) 요함 '{escortShip.Name}'의 선장으로 배정했습니다.";
            state.AddVoyageLog(escortMsg);
            return (true, escortMsg);
        }

        if (role == OfficerRole.PortGovernor)
        {
            if (string.IsNullOrWhiteSpace(targetPortId))
            {
                return (false, "총독으로 임명할 독립 세력 거점 항구가 필요합니다.");
            }

            PortState? port = state.Ports.FirstOrDefault(p => string.Equals(p.Id, targetPortId, StringComparison.Ordinal));
            if (port is null || !string.Equals(port.OwnerFactionId, "faction_player_independent", StringComparison.Ordinal))
            {
                return (false, "독립 세력 거점 항구에만 총독을 임명할 수 있습니다.");
            }

            foreach (Officer other in state.Officers)
            {
                if (other != officer &&
                    other.AssignedRole == OfficerRole.PortGovernor &&
                    string.Equals(other.GovernedPortId, port.Id, StringComparison.Ordinal))
                {
                    other.AssignedRole = OfficerRole.None;
                    other.GovernedPortId = null;
                }
            }

            ClearOfficerAssignments(state, officer);
            officer.AssignedRole = OfficerRole.PortGovernor;
            officer.GovernedPortId = port.Id;
            port.GovernorOfficerId = officer.Id;

            string govMsg = $"{officer.Name}을(를) {port.NameKo} 항구 총독으로 임명했습니다.";
            state.AddVoyageLog(govMsg);
            return (true, govMsg);
        }

        foreach (Officer other in state.Officers)
        {
            if (other != officer && other.AssignedRole == role)
            {
                other.AssignedRole = OfficerRole.None;
            }
        }

        ClearOfficerAssignments(state, officer, keepFlagshipCaptainLink: true);
        officer.AssignedRole = role;

        string roleLabel = Officer.GetRoleLabelKo(role);
        string msg = $"{officer.Name}에게 '{roleLabel}' 직책을 배정했습니다.";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static double CalculateSailingSpeedBonus(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        double bonus = 0.0;

        Officer? navigator = state.Officers.FirstOrDefault(o => o.AssignedRole == OfficerRole.Navigator);
        if (navigator is not null)
        {
            double navBonus = 0.05 + navigator.NavLevel * 0.006 + navigator.Stats.Helm * 0.0008;
            bonus += Math.Min(0.18, navBonus);
        }

        Officer? firstMate = state.Officers.FirstOrDefault(o => o.AssignedRole == OfficerRole.FirstMate);
        if (firstMate is not null)
        {
            double mateBonus = 0.02 + firstMate.Stats.Leadership * 0.0004;
            bonus += Math.Min(0.06, mateBonus);
        }

        for (int i = 1; i < state.PlayerFleet.Ships.Count; i++)
        {
            Ship escort = state.PlayerFleet.Ships[i];
            bool hasCaptain = state.Officers.Any(
                o => o.AssignedRole == OfficerRole.EscortCaptain &&
                     string.Equals(o.AssignedShipId, escort.Id, StringComparison.Ordinal));
            if (!hasCaptain)
            {
                bonus -= 0.08;
            }
        }

        return Math.Clamp(bonus, -0.20, 0.25);
    }

    public static int CalculateFogRadiusBonus(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        Officer? navigator = state.Officers.FirstOrDefault(o => o.AssignedRole == OfficerRole.Navigator);
        if (navigator is null)
        {
            return 0;
        }

        return navigator.Stats.Survey >= 75 || navigator.NavLevel >= 6 ? 2 : 1;
    }

    public static double CalculatePurserBuyDiscount(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        Officer? purser = state.Officers.FirstOrDefault(o => o.AssignedRole == OfficerRole.Purser);
        if (purser is null)
        {
            return 0.0;
        }

        double discount = 0.05 + purser.Stats.Negotiate * 0.0008 + purser.NavLevel * 0.005;
        return Math.Clamp(discount, 0.05, 0.15);
    }

    public static double CalculatePurserSellBonus(WorldState state) =>
        CalculatePurserBuyDiscount(state);

    public static double CalculatePurserFoodMultiplier(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        Officer? purser = state.Officers.FirstOrDefault(o => o.AssignedRole == OfficerRole.Purser);
        if (purser is null)
        {
            return 1.0;
        }

        double reduction = 0.08 + purser.Stats.Negotiate * 0.001;
        return Math.Clamp(1.0 - reduction, 0.80, 0.92);
    }

    public static double CalculateGunneryBonus(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        Officer? gunner = state.Officers.FirstOrDefault(o => o.AssignedRole == OfficerRole.MasterGunner);
        if (gunner is null)
        {
            return 0.0;
        }

        return Math.Clamp(0.05 + gunner.Stats.Gunnery * 0.0015 + gunner.CombatLevel * 0.01, 0.05, 0.30);
    }

    public static void ApplyLoyaltyEvent(WorldState state, OfficerLoyaltyEvent evt)
    {
        ArgumentNullException.ThrowIfNull(state);

        foreach (Officer officer in state.Officers)
        {
            int delta = ComputeLoyaltyDelta(officer, evt);
            if (delta != 0)
            {
                officer.AdjustLoyalty(delta);
            }
        }
    }

    public static string? ProcessMonthlyPayroll(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (state.Officers.Count == 0)
        {
            return null;
        }

        int totalSalary = state.Officers.Sum(o => Math.Max(0, o.MonthlySalary));
        string? paymentMessage = null;

        if (totalSalary > 0)
        {
            long available = (long)state.BankDeposit + state.Gold;
            if (available >= totalSalary)
            {
                int fromBank = Math.Min(state.BankDeposit, totalSalary);
                state.BankDeposit -= fromBank;
                int remaining = totalSalary - fromBank;
                state.Gold -= remaining;

                ApplyLoyaltyEvent(state, OfficerLoyaltyEvent.SalaryPaid);
                paymentMessage = $"월말 항해사 급여 {totalSalary:N0} G 지급 완료 (전원 충성도 상승).";
            }
            else
            {
                ApplyLoyaltyEvent(state, OfficerLoyaltyEvent.SalaryUnpaid);
                paymentMessage = $"월말 항해사 급여 {totalSalary:N0} G 체불! 항해사들의 충성도가 하락했습니다.";
            }

            state.AddVoyageLog(paymentMessage);
        }

        var deserted = new List<Officer>();
        foreach (Officer officer in state.Officers)
        {
            if (!officer.IsStarter && officer.Loyalty <= 10)
            {
                deserted.Add(officer);
            }
        }

        foreach (Officer officer in deserted)
        {
            ClearOfficerAssignments(state, officer);
            state.Officers.Remove(officer);
            string desertMsg = $"{officer.Name}이(가) 충성도 하락으로 선단을 이탈했습니다!";
            state.AddVoyageLog(desertMsg);
            paymentMessage = paymentMessage is null ? desertMsg : $"{paymentMessage} {desertMsg}";
        }

        return paymentMessage;
    }

    private static int ComputeLoyaltyDelta(Officer officer, OfficerLoyaltyEvent evt)
    {
        bool isGreedy = HasPersonality(officer, "greedy");
        bool isLoyal = HasPersonality(officer, "loyal") || HasPersonality(officer, "steadfast");
        bool isCautious = HasPersonality(officer, "cautious") || HasPersonality(officer, "righteous");
        bool isScholarly = HasPersonality(officer, "scholarly") || HasPersonality(officer, "clever");
        bool isBold = HasPersonality(officer, "bold") || HasPersonality(officer, "aggressive");
        bool isCynical = HasPersonality(officer, "cynical");

        return evt switch
        {
            OfficerLoyaltyEvent.SalaryPaid => isGreedy ? 4 : (isLoyal ? 3 : 2),
            OfficerLoyaltyEvent.SalaryUnpaid => isGreedy ? -18 : (isCynical ? -14 : (isLoyal ? -6 : -10)),
            OfficerLoyaltyEvent.TavernFeast => isGreedy || isBold ? 6 : 5,
            OfficerLoyaltyEvent.TradeProfit => isGreedy || HasPersonality(officer, "clever") ? 5 : 2,
            OfficerLoyaltyEvent.CursedRelicEquipped =>
                isCautious || isLoyal ? -8 : (isBold || isGreedy ? -1 : (isScholarly ? -3 : -4)),
            OfficerLoyaltyEvent.LowRationDay => isGreedy || isCynical ? -4 : (isLoyal ? -1 : -2),
            OfficerLoyaltyEvent.PortInvestment => isLoyal || isScholarly ? 4 : 3,
            _ => 0
        };
    }

    private static bool HasPersonality(Officer officer, string tag) =>
        officer.Personalities.Any(p => string.Equals(p, tag, StringComparison.OrdinalIgnoreCase));

    private static void ClearOfficerAssignments(WorldState state, Officer officer, bool keepFlagshipCaptainLink = false)
    {
        if (!string.IsNullOrWhiteSpace(officer.AssignedShipId))
        {
            Ship? flagship = state.PlayerFleet.Flagship;
            Ship? assignedShip = state.PlayerFleet.Ships.FirstOrDefault(
                s => string.Equals(s.Id, officer.AssignedShipId, StringComparison.Ordinal));
            if (assignedShip is not null && !(keepFlagshipCaptainLink && assignedShip == flagship))
            {
                if (string.Equals(assignedShip.CaptainOfficerId, officer.Id, StringComparison.Ordinal))
                {
                    assignedShip.CaptainOfficerId = null;
                }
                officer.AssignedShipId = null;
            }
        }

        if (!string.IsNullOrWhiteSpace(officer.GovernedPortId))
        {
            PortState? governed = state.Ports.FirstOrDefault(
                p => string.Equals(p.Id, officer.GovernedPortId, StringComparison.Ordinal));
            if (governed is not null && string.Equals(governed.GovernorOfficerId, officer.Id, StringComparison.Ordinal))
            {
                governed.GovernorOfficerId = null;
            }
            officer.GovernedPortId = null;
        }
    }
}
