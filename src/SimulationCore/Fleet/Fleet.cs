namespace EdgeOfTheChart.SimulationCore.Fleet;

public sealed class Fleet
{
    public const int MaxShips = 3;

    public List<Ship> Ships { get; set; } = new();
    public int Food { get; set; }
    public int Water { get; set; }
    public int RepairWood { get; set; }
    public int AmmoNormal { get; set; }
    public int AmmoSilver { get; set; }
    public int AmmoFireArrow { get; set; }
    public int AmmoHarpoon { get; set; }
    public int RationPercent { get; set; } = 100;
    public int Morale { get; set; } = 80;
    public int CurseGauge { get; set; } = 0;
    public int LimeJuice { get; set; } = 5;
    public bool SailsReefed { get; set; } = false;
    public bool HasScurvy { get; set; } = false;
    public int DaysAtSea { get; set; } = 0;
    public int ConsecutiveLowRationDays { get; set; } = 0;
    public int MutinyRisk { get; set; } = 0;
    public int LastForageDayStamp { get; set; } = -10;
    public List<CargoEntry> Cargo { get; set; } = new();

    public Ship? Flagship => Ships.Count > 0 ? Ships[0] : null;
    public int TotalCargoCapacity => Ships.Sum(s => s.CabinCargoSlots);
    public int UsedCargoSpace => Cargo.Sum(c => c.Quantity);
    public int FreeCargoSpace => Math.Max(0, TotalCargoCapacity - UsedCargoSpace);

    public int GetCargoQuantity(string goodId)
    {
        CargoEntry? entry = Cargo.FirstOrDefault(c => string.Equals(c.GoodId, goodId, StringComparison.Ordinal));
        return entry?.Quantity ?? 0;
    }

    public void AddCargo(string goodId, int quantity, int unitBuyPrice)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "화물 추가 수량은 1 이상이어야 합니다.");
        }

        if (quantity > FreeCargoSpace)
        {
            throw new InvalidOperationException($"적재 공간이 부족합니다 (필요: {quantity}, 여유: {FreeCargoSpace}).");
        }

        CargoEntry? existing = Cargo.FirstOrDefault(c => string.Equals(c.GoodId, goodId, StringComparison.Ordinal));
        if (existing is null)
        {
            Cargo.Add(new CargoEntry
            {
                GoodId = goodId,
                Quantity = quantity,
                AverageBuyPrice = Math.Max(0, unitBuyPrice)
            });
            return;
        }

        long totalValue = (long)existing.Quantity * existing.AverageBuyPrice + (long)quantity * Math.Max(0, unitBuyPrice);
        int newQuantity = existing.Quantity + quantity;
        existing.Quantity = newQuantity;
        existing.AverageBuyPrice = (int)Math.Round(totalValue / (double)newQuantity);
    }

    public int RemoveCargo(string goodId, int quantity)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "화물 반출 수량은 1 이상이어야 합니다.");
        }

        CargoEntry? existing = Cargo.FirstOrDefault(c => string.Equals(c.GoodId, goodId, StringComparison.Ordinal));
        if (existing is null || existing.Quantity < quantity)
        {
            throw new InvalidOperationException($"보유 화물 '{goodId}' 수량이 부족합니다.");
        }

        int averagePrice = existing.AverageBuyPrice;
        existing.Quantity -= quantity;
        if (existing.Quantity <= 0)
        {
            Cargo.Remove(existing);
        }

        return averagePrice;
    }

    public bool TryAddShip(Ship ship)
    {
        ArgumentNullException.ThrowIfNull(ship);

        if (Ships.Count >= MaxShips)
        {
            return false;
        }

        if (Ships.Any(s => string.Equals(s.Id, ship.Id, StringComparison.Ordinal)))
        {
            return false;
        }

        ship.ValidateCabins();
        Ships.Add(ship);
        return true;
    }

    public void AddShip(Ship ship)
    {
        if (!TryAddShip(ship))
        {
            if (Ships.Count >= MaxShips)
            {
                throw new InvalidOperationException($"함대는 최대 {MaxShips}척까지만 편성할 수 있습니다.");
            }

            throw new InvalidOperationException($"중복된 선박 ID '{ship.Id}'는 추가할 수 없습니다.");
        }
    }

    public void AssignFlagship(int index)
    {
        if (index < 0 || index >= Ships.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "유효하지 않은 선박 인덱스입니다.");
        }

        if (index == 0)
        {
            return;
        }

        Ship target = Ships[index];
        Ships.RemoveAt(index);
        Ships.Insert(0, target);
    }

    public bool RemoveShip(string shipId)
    {
        int idx = Ships.FindIndex(s => string.Equals(s.Id, shipId, StringComparison.Ordinal));
        if (idx < 0)
        {
            return false;
        }

        Ships.RemoveAt(idx);
        return true;
    }

    public void SetRationPercent(int percent)
    {
        if (percent is not (50 or 75 or 100))
        {
            throw new ArgumentOutOfRangeException(
                nameof(percent),
                percent,
                "배급률은 50, 75, 100(%)만 허용됩니다.");
        }

        RationPercent = percent;
    }
}
