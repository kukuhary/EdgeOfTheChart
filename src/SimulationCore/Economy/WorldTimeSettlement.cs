using EdgeOfTheChart.SimulationCore.Factions;
using EdgeOfTheChart.SimulationCore.Officers;
using EdgeOfTheChart.SimulationCore.World;

namespace EdgeOfTheChart.SimulationCore.Economy;

public static class WorldTimeSettlement
{
    public static IReadOnlyList<string> ProcessPendingEvents(WorldState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var events = new List<string>();

        int currentMonthStamp = state.Clock.Year * 12 + state.Clock.Month;
        while (state.LastSalaryPaidMonthStamp < currentMonthStamp)
        {
            state.LastSalaryPaidMonthStamp++;

            if (state.BankDeposit > 0)
            {
                int interest = Math.Max(1, (int)Math.Floor(state.BankDeposit * 0.01));
                state.BankDeposit += interest;
                string interestMsg = $"은행 예금 월 이자 +{interest:N0} G (예금: {state.BankDeposit:N0} G)";
                state.AddVoyageLog(interestMsg);
                events.Add(interestMsg);
            }

            string? payrollMsg = OfficerEngine.ProcessMonthlyPayroll(state);
            if (!string.IsNullOrWhiteSpace(payrollMsg))
            {
                events.Add(payrollMsg);
            }
        }

        List<GuildContract> expiredContracts = state.ActiveContracts
            .Where(c => state.Clock.DayStamp > c.DeadlineDayStamp)
            .ToList();

        foreach (GuildContract contract in expiredContracts)
        {
            state.ActiveContracts.Remove(contract);

            PortState? originPort = state.Ports.FirstOrDefault(
                p => string.Equals(p.Id, contract.OriginPortId, StringComparison.Ordinal));
            FactionState? faction = originPort is null
                ? null
                : state.Factions.FirstOrDefault(f => string.Equals(f.Id, originPort.OwnerFactionId, StringComparison.Ordinal));

            if (faction is not null)
            {
                faction.RelationScore = Math.Clamp(faction.RelationScore - 3, -100, 100);
            }

            string factionLabel = faction?.NameKo ?? "의뢰 세력";
            string expMsg = $"길드 의뢰 기한 초과 실패: {contract.TitleKo} ({factionLabel} 우호도 -3).";
            state.AddVoyageLog(expMsg);
            events.Add(expMsg);
        }

        return events;
    }
}
