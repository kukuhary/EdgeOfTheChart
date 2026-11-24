namespace EdgeOfTheChart.SimulationCore.Port;

public enum DayPhase
{
    Dawn,
    Day,
    Dusk,
    Night
}

public static class PortTimeRules
{
    public static DayPhase GetPhase(int hour)
    {
        int normalized = ((hour % 24) + 24) % 24;
        return normalized switch
        {
            >= 5 and <= 6 => DayPhase.Dawn,
            >= 7 and <= 16 => DayPhase.Day,
            >= 17 and <= 19 => DayPhase.Dusk,
            _ => DayPhase.Night
        };
    }

    public static bool IsNight(int hour) => GetPhase(hour) == DayPhase.Night;

    public static string GetPhaseLabelKo(int hour) => GetPhase(hour) switch
    {
        DayPhase.Dawn => "새벽",
        DayPhase.Day => "낮",
        DayPhase.Dusk => "황혼",
        DayPhase.Night => "밤",
        _ => "낮"
    };

    public static bool IsFacilityOpen(string facilityId, int hour)
    {
        bool night = IsNight(hour);
        return facilityId switch
        {
            "harbor" or "inn" or "tavern" => true,
            "black_market" => night,
            "shipyard" or "market" or "guild" or "palace" or "item_shop" or "bank" => !night,
            _ => false
        };
    }

    public static string GetFacilityNameKo(string facilityId) => facilityId switch
    {
        "harbor" => "부두",
        "shipyard" => "조선소",
        "market" => "교역소",
        "tavern" => "술집",
        "guild" => "길드",
        "palace" => "왕궁/총독부",
        "inn" => "여관",
        "item_shop" => "아이템점",
        "bank" => "은행/상회",
        "black_market" => "야간 암시장",
        _ => facilityId
    };
}
