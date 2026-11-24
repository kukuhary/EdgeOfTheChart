namespace EdgeOfTheChart.SimulationCore.Port;

public sealed record PortFacilityPortal(
    string FacilityId,
    string LabelKo,
    int DoorX,
    int DoorY,
    string BuildingStyle);

public sealed record PortNpcDefinition(
    string Id,
    string NameKo,
    string RoleTag,
    int TileX,
    int TileY,
    bool DayVisible,
    bool NightVisible,
    string? FacilityId,
    string Dialogue)
{
    public bool IsVisibleAt(int hour) =>
        PortTimeRules.IsNight(hour) ? NightVisible : DayVisible;
}

public sealed record PortLandmark(int TileX, int TileY, string LabelKo);

public sealed record PortInteractionTarget(
    bool IsNpc,
    string LabelKo,
    string? FacilityId,
    bool IsFacilityOpen,
    PortNpcDefinition? Npc,
    PortFacilityPortal? Portal);

public sealed class PortMapGrid
{
    private const double PlayerRadius = 0.28;

    public string PortId { get; }
    public string Culture { get; }
    public string LayoutStyle { get; }
    public int Width { get; }
    public int Height { get; }
    public PortTileType[] Tiles { get; }
    public double SpawnX { get; init; }
    public double SpawnY { get; init; }
    public List<PortFacilityPortal> Portals { get; } = new();
    public List<PortNpcDefinition> Npcs { get; } = new();
    public List<(int X, int Y)> LampPositions { get; } = new();
    public List<PortLandmark> Landmarks { get; } = new();

    public PortMapGrid(string portId, string culture, string layoutStyle, int width, int height)
    {
        PortId = portId;
        Culture = culture;
        LayoutStyle = layoutStyle;
        Width = width;
        Height = height;
        Tiles = new PortTileType[width * height];
    }

    public PortTileType GetTile(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return PortTileType.Water;
        }

        return Tiles[y * Width + x];
    }

    public void SetTile(int x, int y, PortTileType tile)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return;
        }

        Tiles[y * Width + x] = tile;
    }

    public static bool IsTileWalkable(PortTileType tile) => tile switch
    {
        PortTileType.DockWood => true,
        PortTileType.CobbleRoad => true,
        PortTileType.Plaza => true,
        PortTileType.Grass => true,
        PortTileType.AlleyFloor => true,
        PortTileType.DoorTrigger => true,
        _ => false
    };

    public bool IsWalkable(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return false;
        }

        return IsTileWalkable(Tiles[y * Width + x]);
    }

    public bool CanOccupy(double centerX, double centerY)
    {
        int minX = (int)Math.Floor(centerX - PlayerRadius);
        int maxX = (int)Math.Floor(centerX + PlayerRadius);
        int minY = (int)Math.Floor(centerY - PlayerRadius);
        int maxY = (int)Math.Floor(centerY + PlayerRadius);

        for (int ty = minY; ty <= maxY; ty++)
        {
            for (int tx = minX; tx <= maxX; tx++)
            {
                if (!IsWalkable(tx, ty))
                {
                    return false;
                }
            }
        }

        return true;
    }

    public bool TryMovePlayer(
        double curX,
        double curY,
        double deltaX,
        double deltaY,
        out double newX,
        out double newY)
    {
        newX = curX;
        newY = curY;

        double targetX = curX + deltaX;
        if (CanOccupy(targetX, newY))
        {
            newX = targetX;
        }

        double targetY = curY + deltaY;
        if (CanOccupy(newX, targetY))
        {
            newY = targetY;
        }

        return Math.Abs(newX - curX) > 1e-6 || Math.Abs(newY - curY) > 1e-6;
    }

    public PortInteractionTarget? FindNearbyInteraction(double playerX, double playerY, int hour)
    {
        double bestDistSq = double.MaxValue;
        PortInteractionTarget? best = null;

        foreach (PortNpcDefinition npc in Npcs)
        {
            if (!npc.IsVisibleAt(hour))
            {
                continue;
            }

            double dx = playerX - (npc.TileX + 0.5);
            double dy = playerY - (npc.TileY + 0.5);
            double distSq = dx * dx + dy * dy;
            if (distSq <= 1.55 * 1.55 && distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bool open = string.IsNullOrWhiteSpace(npc.FacilityId) ||
                            PortTimeRules.IsFacilityOpen(npc.FacilityId, hour);
                best = new PortInteractionTarget(
                    IsNpc: true,
                    LabelKo: npc.NameKo,
                    FacilityId: npc.FacilityId,
                    IsFacilityOpen: open,
                    Npc: npc,
                    Portal: null);
            }
        }

        foreach (PortFacilityPortal portal in Portals)
        {
            double dx = playerX - (portal.DoorX + 0.5);
            double dy = playerY - (portal.DoorY + 0.5);
            double distSq = dx * dx + dy * dy;
            if (distSq <= 1.45 * 1.45 && distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bool open = PortTimeRules.IsFacilityOpen(portal.FacilityId, hour);
                best = new PortInteractionTarget(
                    IsNpc: false,
                    LabelKo: portal.LabelKo,
                    FacilityId: portal.FacilityId,
                    IsFacilityOpen: open,
                    Npc: null,
                    Portal: portal);
            }
        }

        return best;
    }
}
