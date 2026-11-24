using EdgeOfTheChart.SimulationCore.Data;
using EdgeOfTheChart.SimulationCore.Fleet;
using EdgeOfTheChart.SimulationCore.Officers;
using EdgeOfTheChart.SimulationCore.World;

namespace EdgeOfTheChart.SimulationCore.Economy;

public sealed record CannonSpec(
    string Id,
    string NameKo,
    int Price,
    int DamageBonus,
    int RangeTiles,
    int MinIndustryDev);

public sealed record ShipPurchaseResult(
    bool Success,
    bool RequiresReplacement,
    string Message,
    Ship? PurchasedShip);

public static class ShipyardEngine
{
    public static IReadOnlyList<CannonSpec> Cannons { get; } = new[]
    {
        new CannonSpec("cannon_pedrero", "페드레로 소형포", 0, 0, 3, 0),
        new CannonSpec("cannon_culverin", "컬버린 장포", 600, 12, 5, 40),
        new CannonSpec("cannon_demicannon", "데미캐논 중포", 1200, 22, 4, 55),
        new CannonSpec("cannon_carronade", "캐로네이드 근접포", 1600, 32, 2, 65),
        new CannonSpec("cannon_chongtong", "천자총통", 2100, 38, 5, 70)
    };

    public static CannonSpec? FindCannon(string cannonId) =>
        Cannons.FirstOrDefault(c => string.Equals(c.Id, cannonId, StringComparison.Ordinal));

    public static IReadOnlyList<ShipTemplateData> GetAvailableShipTemplates(
        PortState port,
        MasterDataCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(port);
        ArgumentNullException.ThrowIfNull(catalog);

        return catalog.Ships
            .Where(s =>
                string.Equals(s.Id, "ship_caravel_latina", StringComparison.Ordinal) ||
                string.Equals(s.CultureOrigin, port.Culture, StringComparison.Ordinal) ||
                (s.BasePrice <= 9000 && port.IndustryDev >= 55) ||
                port.IndustryDev >= 75)
            .ToList();
    }

    public static ShipPurchaseResult BuyShip(
        WorldState state,
        MasterDataCatalog catalog,
        string portId,
        string templateId,
        string? customName = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        PortState? port = state.Ports.FirstOrDefault(p => string.Equals(p.Id, portId, StringComparison.Ordinal));
        if (port is null || !port.Facilities.Contains("shipyard", StringComparer.Ordinal))
        {
            return new ShipPurchaseResult(false, false, "이 항구에는 조선소가 없습니다.", null);
        }

        ShipTemplateData? template = catalog.FindShip(templateId);
        if (template is null)
        {
            return new ShipPurchaseResult(false, false, "선박 설계도를 찾을 수 없습니다.", null);
        }

        if (state.PlayerFleet.Ships.Count >= Fleet.Fleet.MaxShips)
        {
            return new ShipPurchaseResult(
                false,
                true,
                $"함대가 최대 {Fleet.Fleet.MaxShips}척으로 가득 찼습니다. 기존 선박과 교체하거나 구매를 취소해 주세요.",
                null);
        }

        if (state.Gold < template.BasePrice)
        {
            return new ShipPurchaseResult(
                false,
                false,
                $"선박 건조 자금이 부족합니다 (필요: {template.BasePrice:N0} G / 보유: {state.Gold:N0} G).",
                null);
        }

        state.Gold -= template.BasePrice;
        string instanceId = GenerateUniqueShipId(state);
        Ship newShip = Ship.FromTemplate(template, instanceId, customName ?? template.NameKo);
        newShip.CrewCount = template.MinCrew;
        state.PlayerFleet.AddShip(newShip);

        string msg = $"{port.NameKo} 조선소에서 '{newShip.Name}'({template.NameKo})을(를) 건조했습니다 (-{template.BasePrice:N0} G).";
        state.AddVoyageLog(msg);
        return new ShipPurchaseResult(true, false, msg, newShip);
    }

    public static ShipPurchaseResult BuyShipReplacing(
        WorldState state,
        MasterDataCatalog catalog,
        string portId,
        string templateId,
        string replaceShipId,
        string? customName = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        PortState? port = state.Ports.FirstOrDefault(p => string.Equals(p.Id, portId, StringComparison.Ordinal));
        if (port is null || !port.Facilities.Contains("shipyard", StringComparer.Ordinal))
        {
            return new ShipPurchaseResult(false, false, "이 항구에는 조선소가 없습니다.", null);
        }

        ShipTemplateData? newTemplate = catalog.FindShip(templateId);
        if (newTemplate is null)
        {
            return new ShipPurchaseResult(false, false, "새 선박 설계도를 찾을 수 없습니다.", null);
        }

        int replaceIndex = state.PlayerFleet.Ships.FindIndex(
            s => string.Equals(s.Id, replaceShipId, StringComparison.Ordinal));
        if (replaceIndex < 0)
        {
            return new ShipPurchaseResult(false, false, "교체할 기존 선박을 찾을 수 없습니다.", null);
        }

        Ship oldShip = state.PlayerFleet.Ships[replaceIndex];
        ShipTemplateData? oldTemplate = catalog.FindShip(oldShip.TemplateId);
        int refund = (int)Math.Round((oldTemplate?.BasePrice ?? 4000) * 0.60);
        int netCost = newTemplate.BasePrice - refund;

        if (netCost > state.Gold)
        {
            return new ShipPurchaseResult(
                false,
                false,
                $"교체 건조 차액이 부족합니다 (차액: {netCost:N0} G / 보유: {state.Gold:N0} G).",
                null);
        }

        int cargoAfterReplace = state.PlayerFleet.TotalCargoCapacity - oldShip.CabinCargoSlots + newTemplate.DefaultCabins.Cargo;
        if (state.PlayerFleet.UsedCargoSpace > cargoAfterReplace)
        {
            return new ShipPurchaseResult(
                false,
                false,
                $"적재 화물({state.PlayerFleet.UsedCargoSpace})이 교체 후 총 적재창({cargoAfterReplace})을 초과합니다.",
                null);
        }

        ReturnShipGearToInventory(state, oldShip);

        string instanceId = GenerateUniqueShipId(state);
        Ship newShip = Ship.FromTemplate(newTemplate, instanceId, customName ?? newTemplate.NameKo);
        newShip.CrewCount = newTemplate.MinCrew;

        TransferOrClearOfficersOnRemovedShip(state, oldShip, replacementShip: newShip, isFlagshipSlot: replaceIndex == 0);

        state.PlayerFleet.Ships[replaceIndex] = newShip;
        state.Gold -= netCost;

        string costNote = netCost >= 0 ? $"-{netCost:N0} G" : $"+{-netCost:N0} G";
        string msg = $"'{oldShip.Name}' 매각({refund:N0} G) 후 '{newShip.Name}'({newTemplate.NameKo}) 교체 건조 완료 ({costNote}).";
        state.AddVoyageLog(msg);
        return new ShipPurchaseResult(true, false, msg, newShip);
    }

    public static (bool Success, string Message) SellShip(
        WorldState state,
        MasterDataCatalog catalog,
        string shipId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        if (state.PlayerFleet.Ships.Count <= 1)
        {
            return (false, "최소 1척의 함선은 보유해야 하므로 마지막 선박은 매각할 수 없습니다.");
        }

        int index = state.PlayerFleet.Ships.FindIndex(s => string.Equals(s.Id, shipId, StringComparison.Ordinal));
        if (index < 0)
        {
            return (false, "매각할 선박을 찾을 수 없습니다.");
        }

        Ship target = state.PlayerFleet.Ships[index];
        int remainingCargoCapacity = state.PlayerFleet.TotalCargoCapacity - target.CabinCargoSlots;
        if (state.PlayerFleet.UsedCargoSpace > remainingCargoCapacity)
        {
            return (false, $"적재 화물({state.PlayerFleet.UsedCargoSpace})을 먼저 처분해야 이 선박을 매각할 수 있습니다.");
        }

        ShipTemplateData? template = catalog.FindShip(target.TemplateId);
        int refund = (int)Math.Round((template?.BasePrice ?? 4000) * 0.60);

        ReturnShipGearToInventory(state, target);
        TransferOrClearOfficersOnRemovedShip(state, target, replacementShip: null, isFlagshipSlot: index == 0);

        state.PlayerFleet.Ships.RemoveAt(index);
        state.Gold += refund;

        if (index == 0 && state.PlayerFleet.Flagship is { } newFlagship)
        {
            Officer? captain = state.Officers.FirstOrDefault(o => o.AssignedRole == OfficerRole.FirstMate);
            if (captain is not null)
            {
                newFlagship.CaptainOfficerId = captain.Id;
                captain.AssignedShipId = newFlagship.Id;
            }
        }

        string msg = $"'{target.Name}' 매각 완료 (+{refund:N0} G).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) RefitCabins(
        WorldState state,
        MasterDataCatalog catalog,
        string shipId,
        int crewSlots,
        int gunSlots,
        int cargoSlots)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        Ship? ship = state.PlayerFleet.Ships.FirstOrDefault(s => string.Equals(s.Id, shipId, StringComparison.Ordinal));
        if (ship is null)
        {
            return (false, "개조할 선박을 찾을 수 없습니다.");
        }

        ShipTemplateData? template = catalog.FindShip(ship.TemplateId);
        if (template is null)
        {
            return (false, "선박 원형 데이터를 찾을 수 없습니다.");
        }

        if (crewSlots < 0 || gunSlots < 0 || cargoSlots < 0)
        {
            return (false, "선실 수치는 음수일 수 없습니다.");
        }

        if (crewSlots < ship.MinCrew)
        {
            return (false, $"선원실은 최소 선원 수({ship.MinCrew}) 이상이어야 합니다.");
        }

        if (crewSlots < ship.CrewCount)
        {
            return (false, $"현재 탑승 선원({ship.CrewCount}명)보다 작게 줄일 수 없습니다.");
        }

        if (gunSlots > template.MaxGunSlots)
        {
            return (false, $"포실은 최대 허용량({template.MaxGunSlots})을 초과할 수 없습니다.");
        }

        if (crewSlots + gunSlots + cargoSlots > ship.TotalCapacity)
        {
            return (false, $"선실 합계({crewSlots + gunSlots + cargoSlots})가 총 용적({ship.TotalCapacity})을 초과했습니다.");
        }

        int newFleetCargo = state.PlayerFleet.TotalCargoCapacity - ship.CabinCargoSlots + cargoSlots;
        if (state.PlayerFleet.UsedCargoSpace > newFleetCargo)
        {
            return (false, $"적재 중인 화물({state.PlayerFleet.UsedCargoSpace})보다 적재창을 줄일 수 없습니다.");
        }

        int diff = Math.Abs(crewSlots - ship.CabinCrewSlots)
                 + Math.Abs(gunSlots - ship.CabinGunSlots)
                 + Math.Abs(cargoSlots - ship.CabinCargoSlots);
        if (diff == 0)
        {
            return (false, "변경된 선실 배분이 없습니다.");
        }

        int cost = Math.Max(100, diff * 10);
        if (cost > state.Gold)
        {
            return (false, $"개조 비용이 부족합니다 (필요: {cost:N0} G / 보유: {state.Gold:N0} G).");
        }

        state.Gold -= cost;
        ship.SetCabins(crewSlots, gunSlots, cargoSlots);

        string msg = $"'{ship.Name}' 선실 개조 완료 (-{cost:N0} G | 선원실 {crewSlots} / 포실 {gunSlots} / 적재창 {cargoSlots}).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) EquipFigurehead(
        WorldState state,
        MasterDataCatalog catalog,
        string shipId,
        string? figureheadId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        Ship? ship = state.PlayerFleet.Ships.FirstOrDefault(s => string.Equals(s.Id, shipId, StringComparison.Ordinal));
        if (ship is null)
        {
            return (false, "대상 선박을 찾을 수 없습니다.");
        }

        if (string.IsNullOrWhiteSpace(figureheadId))
        {
            if (string.IsNullOrWhiteSpace(ship.FigureheadId))
            {
                return (false, "장착된 선수상이 없습니다.");
            }

            if (!state.OwnedFigureheadIds.Contains(ship.FigureheadId, StringComparer.Ordinal))
            {
                state.OwnedFigureheadIds.Add(ship.FigureheadId);
            }
            ship.FigureheadId = null;
            return (true, $"'{ship.Name}'의 선수상을 해제했습니다.");
        }

        RelicOrFigureheadData? item = catalog.FindRelicOrFigurehead(figureheadId);
        if (item is null || !string.Equals(item.SlotType, "figurehead", StringComparison.Ordinal))
        {
            return (false, "유효한 선수상이 아닙니다.");
        }

        if (!state.OwnedFigureheadIds.Remove(figureheadId))
        {
            return (false, $"'{item.NameKo}'을(를) 보유하고 있지 않습니다.");
        }

        if (!string.IsNullOrWhiteSpace(ship.FigureheadId) &&
            !state.OwnedFigureheadIds.Contains(ship.FigureheadId, StringComparer.Ordinal))
        {
            state.OwnedFigureheadIds.Add(ship.FigureheadId);
        }

        ship.FigureheadId = figureheadId;
        string msg = $"'{ship.Name}'에 선수상 '{item.NameKo}'을(를) 장착했습니다.";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) EquipCannon(
        WorldState state,
        string portId,
        string shipId,
        string cannonTypeId)
    {
        ArgumentNullException.ThrowIfNull(state);

        Ship? ship = state.PlayerFleet.Ships.FirstOrDefault(s => string.Equals(s.Id, shipId, StringComparison.Ordinal));
        if (ship is null)
        {
            return (false, "대상 선박을 찾을 수 없습니다.");
        }

        CannonSpec? spec = FindCannon(cannonTypeId);
        if (spec is null)
        {
            return (false, "존재하지 않는 대포 종류입니다.");
        }

        if (string.Equals(ship.CannonTypeId, cannonTypeId, StringComparison.Ordinal))
        {
            return (false, $"이미 '{spec.NameKo}'이(가) 장착되어 있습니다.");
        }

        PortState? port = state.Ports.FirstOrDefault(p => string.Equals(p.Id, portId, StringComparison.Ordinal));
        if (port is not null && port.IndustryDev < spec.MinIndustryDev)
        {
            return (false, $"항구 공업도({port.IndustryDev})가 부족해 '{spec.NameKo}'(필요 {spec.MinIndustryDev})을(를) 주조할 수 없습니다.");
        }

        if (spec.Price > state.Gold)
        {
            return (false, $"대포 교체 자금이 부족합니다 (필요: {spec.Price:N0} G).");
        }

        state.Gold -= spec.Price;
        ship.CannonTypeId = spec.Id;

        string msg = $"'{ship.Name}'에 '{spec.NameKo}' 장착 완료 (-{spec.Price:N0} G).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) EquipRelic(
        WorldState state,
        MasterDataCatalog catalog,
        string shipId,
        string relicId)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        int shipIndex = state.PlayerFleet.Ships.FindIndex(s => string.Equals(s.Id, shipId, StringComparison.Ordinal));
        if (shipIndex < 0)
        {
            return (false, "대상 선박을 찾을 수 없습니다.");
        }

        Ship ship = state.PlayerFleet.Ships[shipIndex];
        int maxSlots = shipIndex == 0 ? 2 : 1;
        if (ship.RelicIds.Count >= maxSlots)
        {
            return (false, $"'{ship.Name}'의 유물 슬롯({maxSlots}개)이 가득 찼습니다.");
        }

        RelicOrFigureheadData? relic = catalog.FindRelicOrFigurehead(relicId);
        if (relic is null || !string.Equals(relic.SlotType, "relic", StringComparison.Ordinal))
        {
            return (false, "유효한 유물이 아닙니다.");
        }

        if (!state.OwnedRelicIds.Remove(relicId))
        {
            return (false, $"유물 '{relic.NameKo}'을(를) 보유하고 있지 않습니다.");
        }

        ship.RelicIds.Add(relicId);
        if (string.Equals(relic.Category, "cursed", StringComparison.OrdinalIgnoreCase))
        {
            OfficerEngine.ApplyLoyaltyEvent(state, OfficerLoyaltyEvent.CursedRelicEquipped);
        }

        string msg = $"'{ship.Name}'에 유물 '{relic.NameKo}'을(를) 탑재했습니다.";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) UnequipRelic(
        WorldState state,
        string shipId,
        string relicId)
    {
        ArgumentNullException.ThrowIfNull(state);

        Ship? ship = state.PlayerFleet.Ships.FirstOrDefault(s => string.Equals(s.Id, shipId, StringComparison.Ordinal));
        if (ship is null || !ship.RelicIds.Remove(relicId))
        {
            return (false, "해당 선박에 장착된 유물이 아닙니다.");
        }

        state.OwnedRelicIds.Add(relicId);
        return (true, $"'{ship.Name}'에서 유물을 보관함으로 내렸습니다.");
    }

    private static string GenerateUniqueShipId(WorldState state)
    {
        int seq = state.PlayerFleet.Ships.Count + 1;
        string candidate;
        do
        {
            candidate = $"ship_{state.Clock.DayStamp}_{seq}_{Guid.NewGuid().ToString("N")[..4]}";
            seq++;
        }
        while (state.PlayerFleet.Ships.Any(s => string.Equals(s.Id, candidate, StringComparison.Ordinal)));

        return candidate;
    }

    private static void ReturnShipGearToInventory(WorldState state, Ship ship)
    {
        if (!string.IsNullOrWhiteSpace(ship.FigureheadId))
        {
            state.OwnedFigureheadIds.Add(ship.FigureheadId);
            ship.FigureheadId = null;
        }

        foreach (string relicId in ship.RelicIds)
        {
            state.OwnedRelicIds.Add(relicId);
        }
        ship.RelicIds.Clear();
    }

    private static void TransferOrClearOfficersOnRemovedShip(
        WorldState state,
        Ship removedShip,
        Ship? replacementShip,
        bool isFlagshipSlot)
    {
        foreach (Officer officer in state.Officers)
        {
            if (!string.Equals(officer.AssignedShipId, removedShip.Id, StringComparison.Ordinal))
            {
                continue;
            }

            if (isFlagshipSlot && replacementShip is not null)
            {
                officer.AssignedShipId = replacementShip.Id;
                if (string.Equals(removedShip.CaptainOfficerId, officer.Id, StringComparison.Ordinal))
                {
                    replacementShip.CaptainOfficerId = officer.Id;
                }
            }
            else if (officer.AssignedRole == OfficerRole.EscortCaptain)
            {
                officer.AssignedRole = OfficerRole.None;
                officer.AssignedShipId = null;
            }
            else
            {
                officer.AssignedShipId = null;
            }
        }
    }
}
