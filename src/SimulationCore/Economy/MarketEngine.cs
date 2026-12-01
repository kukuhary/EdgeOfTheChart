using EdgeOfTheChart.SimulationCore.Data;
using EdgeOfTheChart.SimulationCore.Officers;
using EdgeOfTheChart.SimulationCore.World;

namespace EdgeOfTheChart.SimulationCore.Economy;

public sealed record MarketQuote(
    string GoodId,
    string NameKo,
    string Category,
    int BuyPrice,
    int SellPrice,
    int PriceTrendPercent,
    bool IsSpecialty,
    bool IsContraband,
    int OwnedQuantity,
    int AverageBuyPrice);

public static class MarketEngine
{
    public static int CalculateMaxBuyQuantity(WorldState state, MarketQuote quote)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(quote);

        if (quote.BuyPrice <= 0)
        {
            return 0;
        }

        return Math.Max(0, Math.Min(state.PlayerFleet.FreeCargoSpace, state.Gold / quote.BuyPrice));
    }

    public static IReadOnlyList<MarketQuote> GetPortMarketQuotes(
        WorldState state,
        MasterDataCatalog catalog,
        string portId,
        bool includeContraband = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        PortState? port = state.Ports.FirstOrDefault(p => string.Equals(p.Id, portId, StringComparison.Ordinal));
        if (port is null)
        {
            return Array.Empty<MarketQuote>();
        }

        var selectedIds = new HashSet<string>(StringComparer.Ordinal);
        var orderedGoods = new List<TradeGoodData>();

        void TryAddGood(TradeGoodData? good)
        {
            if (good is null || !selectedIds.Add(good.Id))
            {
                return;
            }
            orderedGoods.Add(good);
        }

        if (includeContraband)
        {
            foreach (TradeGoodData good in catalog.TradeGoods.Where(g => g.IsContraband))
            {
                TryAddGood(good);
            }
        }

        // 1. 항구 특산품 우선 배치
        foreach (string specId in port.Specialties)
        {
            TradeGoodData? good = catalog.FindTradeGood(specId);
            if (good is not null && (!good.IsContraband || includeContraband))
            {
                TryAddGood(good);
            }
        }

        // 2. 동일 문화권 및 상업도 기반 일반 교역품 추가
        int targetCount = Math.Clamp(5 + port.CommerceDev / 15, 6, 10);
        foreach (TradeGoodData good in catalog.TradeGoods.Where(
            g => !g.IsContraband && g.OriginCultures.Contains(port.Culture, StringComparer.Ordinal)))
        {
            if (orderedGoods.Count >= targetCount)
            {
                break;
            }
            TryAddGood(good);
        }

        foreach (TradeGoodData good in catalog.TradeGoods.Where(g => !g.IsContraband))
        {
            if (orderedGoods.Count >= targetCount)
            {
                break;
            }
            TryAddGood(good);
        }

        // 3. 플레이어가 현재 적재 중인 화물은 타 항구 특산품이라도 매도 가능하도록 포함
        foreach (var cargo in state.PlayerFleet.Cargo)
        {
            TradeGoodData? good = catalog.FindTradeGood(cargo.GoodId);
            if (good is not null && (!good.IsContraband || includeContraband))
            {
                TryAddGood(good);
            }
        }

        double purserBuyDiscount = OfficerEngine.CalculatePurserBuyDiscount(state);
        double purserSellBonus = OfficerEngine.CalculatePurserSellBonus(state);
        int dayBucket = state.Clock.DayStamp / 3;

        var quotes = new List<MarketQuote>(orderedGoods.Count);
        foreach (TradeGoodData good in orderedGoods)
        {
            bool isSpecialty = port.Specialties.Contains(good.Id, StringComparer.Ordinal);
            bool isSameCulture = good.OriginCultures.Contains(port.Culture, StringComparer.Ordinal);

            double regionMult = ComputeRegionMultiplier(port, good, isSpecialty, isSameCulture);
            int hash = ComputeStableHash($"{port.Id}:{good.Id}:{dayBucket}");
            int trendPercent = (Math.Abs(hash) % 31) - 14; // -14% ~ +16%
            double waveMult = 1.0 + trendPercent / 100.0;

            double rawMarket = good.BasePrice * regionMult * waveMult;
            int buyPrice = Math.Max(5, (int)Math.Round(rawMarket * 1.10 * (1.0 - purserBuyDiscount)));
            int sellPrice = Math.Max(4, (int)Math.Round(rawMarket * 0.78 * (1.0 + purserSellBonus)));

            if (sellPrice >= buyPrice)
            {
                sellPrice = Math.Max(1, buyPrice - 1);
            }

            var cargoEntry = state.PlayerFleet.Cargo.FirstOrDefault(
                c => string.Equals(c.GoodId, good.Id, StringComparison.Ordinal));

            quotes.Add(new MarketQuote(
                GoodId: good.Id,
                NameKo: good.NameKo,
                Category: good.Category,
                BuyPrice: buyPrice,
                SellPrice: sellPrice,
                PriceTrendPercent: trendPercent,
                IsSpecialty: isSpecialty,
                IsContraband: good.IsContraband,
                OwnedQuantity: cargoEntry?.Quantity ?? 0,
                AverageBuyPrice: cargoEntry?.AverageBuyPrice ?? 0));
        }

        return quotes;
    }

    public static (bool Success, string Message) BuyGood(
        WorldState state,
        MasterDataCatalog catalog,
        string portId,
        string goodId,
        int quantity,
        bool isBlackMarket = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        if (quantity <= 0)
        {
            return (false, "구매 수량은 1 이상이어야 합니다.");
        }

        MarketQuote? quote = GetPortMarketQuotes(state, catalog, portId, isBlackMarket)
            .FirstOrDefault(q => string.Equals(q.GoodId, goodId, StringComparison.Ordinal));
        if (quote is null)
        {
            return (false, "이 항구에서 취급하지 않는 품목입니다.");
        }

        if (quote.IsContraband && !isBlackMarket)
        {
            return (false, "밀수품은 야간 암시장에서만 거래할 수 있습니다.");
        }

        int freeSpace = state.PlayerFleet.FreeCargoSpace;
        if (quantity > freeSpace)
        {
            return (false, $"적재창 여유 공간이 부족합니다 (필요: {quantity}, 여유: {freeSpace}).");
        }

        int totalCost = quote.BuyPrice * quantity;
        if (totalCost > state.Gold)
        {
            return (false, $"자금이 부족합니다 (필요: {totalCost:N0} G / 보유: {state.Gold:N0} G).");
        }

        state.Gold -= totalCost;
        state.PlayerFleet.AddCargo(goodId, quantity, quote.BuyPrice);

        string msg = $"{quote.NameKo} {quantity}개 매수 완료 (-{totalCost:N0} G, 개당 {quote.BuyPrice:N0} G).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    public static (bool Success, string Message) SellGood(
        WorldState state,
        MasterDataCatalog catalog,
        string portId,
        string goodId,
        int quantity,
        bool isBlackMarket = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(catalog);

        if (quantity <= 0)
        {
            return (false, "판매 수량은 1 이상이어야 합니다.");
        }

        int owned = state.PlayerFleet.GetCargoQuantity(goodId);
        if (owned < quantity)
        {
            return (false, $"보유 수량이 부족합니다 (보유: {owned}개).");
        }

        MarketQuote? quote = GetPortMarketQuotes(state, catalog, portId, isBlackMarket)
            .FirstOrDefault(q => string.Equals(q.GoodId, goodId, StringComparison.Ordinal));
        if (quote is null)
        {
            return (false, "이 항구에서 매각할 수 없는 품목입니다.");
        }

        int avgBuy = state.PlayerFleet.RemoveCargo(goodId, quantity);
        int revenue = quote.SellPrice * quantity;
        int profit = (quote.SellPrice - avgBuy) * quantity;
        state.Gold += revenue;

        if (profit > 0)
        {
            int expGain = Math.Clamp(profit / 15, 5, 60);
            foreach (Officer officer in state.Officers)
            {
                officer.GainNavExp(expGain);
            }

            if (profit >= 100)
            {
                OfficerEngine.ApplyLoyaltyEvent(state, OfficerLoyaltyEvent.TradeProfit);
            }
        }

        string profitSign = profit >= 0 ? $"+{profit:N0}" : $"{profit:N0}";
        string msg = $"{quote.NameKo} {quantity}개 매도 (+{revenue:N0} G, 순손익 {profitSign} G).";
        state.AddVoyageLog(msg);
        return (true, msg);
    }

    private static double ComputeRegionMultiplier(
        PortState port,
        TradeGoodData good,
        bool isSpecialty,
        bool isSameCulture)
    {
        if (good.IsContraband)
        {
            int demandHash = Math.Abs(ComputeStableHash($"contraband:{port.Id}:{good.Id}")) % 71; // 0..70
            return 0.78 + demandHash / 100.0; // 0.78 ~ 1.48 항구별 밀수 시세 차등
        }

        if (isSpecialty)
        {
            return 0.65;
        }

        if (isSameCulture)
        {
            return 0.88;
        }

        if (good.OriginCultures.Contains("east_asia", StringComparer.Ordinal) ||
            good.OriginCultures.Contains("islamic", StringComparer.Ordinal))
        {
            return string.Equals(port.Culture, "iberia", StringComparison.Ordinal) ||
                   string.Equals(port.Culture, "mediterranean", StringComparison.Ordinal)
                ? 1.42
                : 1.32;
        }

        return 1.30;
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
