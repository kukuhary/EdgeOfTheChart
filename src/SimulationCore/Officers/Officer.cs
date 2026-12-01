using EdgeOfTheChart.SimulationCore.Data;

namespace EdgeOfTheChart.SimulationCore.Officers;

public enum OfficerRole
{
    None,
    FirstMate,
    Navigator,
    Purser,
    MasterGunner,
    EscortCaptain,
    PortGovernor
}

public sealed class OfficerStats
{
    public int Helm { get; set; } = 50;
    public int Survey { get; set; } = 50;
    public int Negotiate { get; set; } = 50;
    public int Gunnery { get; set; } = 50;
    public int Leadership { get; set; } = 50;
}

public sealed class Officer
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Nationality { get; set; } = string.Empty;
    public int NavLevel { get; set; } = 1;
    public int CombatLevel { get; set; } = 1;
    public int NavExp { get; set; }
    public int CombatExp { get; set; }
    public OfficerStats Stats { get; set; } = new();
    public OfficerRole AssignedRole { get; set; } = OfficerRole.None;
    public OfficerRole RecommendedRole { get; set; } = OfficerRole.None;
    public int Loyalty { get; set; } = 70;
    public int MonthlySalary { get; set; } = 80;
    public bool IsStarter { get; set; }
    public List<string> Personalities { get; set; } = new();
    public string? AssignedShipId { get; set; }
    public string? GovernedPortId { get; set; }
    public string? PersonalQuestId { get; set; }
    public string? PortraitId { get; set; }

    public void AdjustLoyalty(int delta)
    {
        Loyalty = Math.Clamp(Loyalty + delta, 0, 100);
    }

    public int GainNavExp(int amount)
    {
        if (amount <= 0)
        {
            return 0;
        }

        NavExp += amount;
        int levelsGained = 0;
        while (NavExp >= Math.Max(1, NavLevel) * 100)
        {
            NavExp -= Math.Max(1, NavLevel) * 100;
            NavLevel++;
            Stats.Helm = Math.Min(100, Stats.Helm + 3);
            Stats.Survey = Math.Min(100, Stats.Survey + 3);
            Stats.Negotiate = Math.Min(100, Stats.Negotiate + 2);
            levelsGained++;
        }

        return levelsGained;
    }

    public int GainCombatExp(int amount)
    {
        if (amount <= 0)
        {
            return 0;
        }

        CombatExp += amount;
        int levelsGained = 0;
        while (CombatExp >= Math.Max(1, CombatLevel) * 100)
        {
            CombatExp -= Math.Max(1, CombatLevel) * 100;
            CombatLevel++;
            Stats.Gunnery = Math.Min(100, Stats.Gunnery + 3);
            Stats.Leadership = Math.Min(100, Stats.Leadership + 3);
            levelsGained++;
        }

        return levelsGained;
    }

    public static Officer FromData(OfficerData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        OfficerRole recommended = ParseRole(data.RecommendedRole);
        return new Officer
        {
            Id = data.Id,
            Name = data.NameKo,
            Nationality = data.Nationality,
            NavLevel = data.NavLevel,
            CombatLevel = data.CombatLevel,
            Stats = new OfficerStats
            {
                Helm = data.Stats.Helm,
                Survey = data.Stats.Survey,
                Negotiate = data.Stats.Negotiate,
                Gunnery = data.Stats.Gunnery,
                Leadership = data.Stats.Leadership
            },
            AssignedRole = recommended,
            RecommendedRole = recommended,
            Loyalty = Math.Clamp(data.InitialLoyalty, 0, 100),
            MonthlySalary = data.MonthlySalary > 0 ? data.MonthlySalary : 80,
            IsStarter = data.RecruitCost <= 0,
            Personalities = new List<string>(data.Personalities),
            PersonalQuestId = data.PersonalQuestId,
            PortraitId = data.PortraitId
        };
    }

    public static OfficerRole ParseRole(string? roleText)
    {
        return roleText?.ToLowerInvariant() switch
        {
            "first_mate" => OfficerRole.FirstMate,
            "navigator" => OfficerRole.Navigator,
            "purser" => OfficerRole.Purser,
            "master_gunner" => OfficerRole.MasterGunner,
            "escort_captain" => OfficerRole.EscortCaptain,
            "port_governor" => OfficerRole.PortGovernor,
            _ => OfficerRole.None
        };
    }

    public static string GetRoleLabelKo(OfficerRole role) => role switch
    {
        OfficerRole.FirstMate => "1등 부관",
        OfficerRole.Navigator => "측량사",
        OfficerRole.Purser => "회계사",
        OfficerRole.MasterGunner => "포술장",
        OfficerRole.EscortCaptain => "요함 선장",
        OfficerRole.PortGovernor => "항구 총독",
        _ => "대기"
    };

    public static string GetPersonalityLabelKo(string tag) => tag.ToLowerInvariant() switch
    {
        "loyal" => "충직",
        "cautious" => "신중",
        "greedy" => "탐욕",
        "clever" => "영리",
        "aggressive" => "호전",
        "bold" => "대담",
        "cynical" => "냉소",
        "scholarly" => "학구",
        "steadfast" => "강직",
        "righteous" => "의리",
        "craftsman" => "장인",
        _ => tag
    };

    public static string FormatPersonalitiesKo(IEnumerable<string>? tags)
    {
        if (tags is null)
        {
            return "평범";
        }

        List<string> labels = tags.Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(GetPersonalityLabelKo)
            .ToList();
        return labels.Count > 0 ? string.Join(", ", labels) : "평범";
    }
}
