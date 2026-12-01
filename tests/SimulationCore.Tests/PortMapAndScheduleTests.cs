using EdgeOfTheChart.SimulationCore.Data;
using EdgeOfTheChart.SimulationCore.Port;
using EdgeOfTheChart.SimulationCore.World;
using Xunit;

namespace EdgeOfTheChart.SimulationCore.Tests;

public sealed class PortMapAndScheduleTests
{
    [Fact]
    public void Build_CreatesCustomMapsForLisbonAndSevilleWithReachablePortalsAndBlackMarket()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        WorldState state = WorldState.CreateNewGameSample(catalog, "hero_diego");

        foreach (string portId in new[] { "port_lisbon", "port_seville" })
        {
            PortState port = state.Ports.First(p => p.Id == portId);
            PortMapGrid map = PortMapBuilder.Build(port);

            Assert.Equal(portId == "port_lisbon" ? "custom_lisbon" : "custom_seville", map.LayoutStyle);
            Assert.Equal(9, map.Portals.Count);
            Assert.True(map.CanOccupy(map.SpawnX, map.SpawnY));

            HashSet<(int X, int Y)> reachable = ComputeReachableTiles(map, (int)Math.Floor(map.SpawnX), (int)Math.Floor(map.SpawnY));
            foreach (PortFacilityPortal portal in map.Portals)
            {
                Assert.Contains((portal.DoorX, portal.DoorY), reachable);
            }

            PortNpcDefinition blackMarketNpc = Assert.Single(map.Npcs, n => n.FacilityId == "black_market");
            Assert.Contains((blackMarketNpc.TileX, blackMarketNpc.TileY), reachable);
        }
    }

    [Fact]
    public void Build_UsesModularTemplatesMatchingPortSizeAndFacilities()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        WorldState state = WorldState.CreateNewGameSample(catalog, "hero_diego");

        PortState madeira = state.Ports.First(p => p.Id == "port_madeira");
        PortMapGrid madeiraMap = PortMapBuilder.Build(madeira);
        Assert.Equal("template_supply", madeiraMap.LayoutStyle);
        Assert.Equal(4, madeiraMap.Portals.Count);
        Assert.DoesNotContain(madeiraMap.Portals, p => p.FacilityId == "shipyard");

        PortState genoa = state.Ports.First(p => p.Id == "port_genoa");
        PortMapGrid genoaMap = PortMapBuilder.Build(genoa);
        Assert.Equal("template_major", genoaMap.LayoutStyle);
        Assert.Equal(8, genoaMap.Portals.Count);
        Assert.DoesNotContain(genoaMap.Portals, p => p.FacilityId == "palace");

        PortState venice = state.Ports.First(p => p.Id == "port_venice");
        PortMapGrid veniceMap = PortMapBuilder.Build(venice);
        Assert.Equal("template_capital", veniceMap.LayoutStyle);
        Assert.Equal(9, veniceMap.Portals.Count);
    }

    [Fact]
    public void TryMovePlayer_BlocksWallsAndWaterWhileAllowingCobbleRoads()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        PortState lisbon = PortState.FromData(catalog.FindPort("port_lisbon")!);
        PortMapGrid map = PortMapBuilder.Build(lisbon);

        bool movedRoad = map.TryMovePlayer(map.SpawnX, map.SpawnY, 0.0, -0.4, out double nx, out double ny);
        Assert.True(movedRoad);
        Assert.True(ny < map.SpawnY);

        // 남쪽 테주강 물 타일(x=10.5, y=22) 진입 차단 확인
        bool movedWater = map.TryMovePlayer(10.5, 21.6, 0.0, 0.8, out _, out double waterY);
        Assert.False(movedWater);
        Assert.True(waterY < 22.0);
        Assert.False(map.CanOccupy(10.5, 22.5));
        // 건물 벽(조선소 x=5, y=14) 진입 차단 확인
        Assert.False(map.CanOccupy(5.5, 14.5));
    }

    [Fact]
    public void DayNightSchedule_TogglesFacilityAccessAndNightBlackMarketNpc()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        PortState lisbon = PortState.FromData(catalog.FindPort("port_lisbon")!);
        PortMapGrid map = PortMapBuilder.Build(lisbon);

        Assert.True(PortTimeRules.IsFacilityOpen("shipyard", 12));
        Assert.True(PortTimeRules.IsFacilityOpen("market", 12));
        Assert.False(PortTimeRules.IsFacilityOpen("black_market", 12));

        Assert.False(PortTimeRules.IsFacilityOpen("shipyard", 22));
        Assert.False(PortTimeRules.IsFacilityOpen("market", 22));
        Assert.True(PortTimeRules.IsFacilityOpen("black_market", 22));
        Assert.True(PortTimeRules.IsFacilityOpen("harbor", 22));
        Assert.True(PortTimeRules.IsFacilityOpen("tavern", 22));
        Assert.True(PortTimeRules.IsFacilityOpen("inn", 22));

        PortNpcDefinition bm = map.Npcs.First(n => n.FacilityId == "black_market");
        PortInteractionTarget? dayTarget = map.FindNearbyInteraction(bm.TileX + 0.5, bm.TileY + 0.5, 12);
        PortInteractionTarget? nightTarget = map.FindNearbyInteraction(bm.TileX + 0.5, bm.TileY + 0.5, 22);

        Assert.Null(dayTarget);
        Assert.NotNull(nightTarget);
        Assert.Equal("black_market", nightTarget!.FacilityId);
        Assert.True(nightTarget.IsFacilityOpen);
    }

    [Fact]
    public void FindPath_RoutesAroundBuildingsSnapsWallClicksAndRejectsWater()
    {
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(JsonDataLoaderTests.LocateDataDirectory());
        PortState lisbon = PortState.FromData(catalog.FindPort("port_lisbon")!);
        PortMapGrid map = PortMapBuilder.Build(lisbon);

        // 스폰 지점에서 북쪽 길드 문(12, 8)까지 경로 탐색 성공
        IReadOnlyList<(double X, double Y)> pathToGuild = map.FindPath(map.SpawnX, map.SpawnY, 12, 8);
        Assert.NotEmpty(pathToGuild);
        Assert.Equal((12.5, 8.5), pathToGuild[^1]);
        foreach ((double wx, double wy) in pathToGuild)
        {
            Assert.True(map.IsWalkable((int)Math.Floor(wx), (int)Math.Floor(wy)));
        }

        // 조선소 건물 지붕/벽(5, 14) 클릭 시 인접 보행 타일로 자동 스냅
        IReadOnlyList<(double X, double Y)> pathToBuilding = map.FindPath(map.SpawnX, map.SpawnY, 5, 14);
        Assert.NotEmpty(pathToBuilding);

        // 남쪽 테주강 물 타일(10, 24) 클릭 시 빈 경로 반환
        IReadOnlyList<(double X, double Y)> pathToWater = map.FindPath(map.SpawnX, map.SpawnY, 10, 24);
        Assert.Empty(pathToWater);
    }

    private static HashSet<(int X, int Y)> ComputeReachableTiles(PortMapGrid map, int startX, int startY)
    {
        var visited = new HashSet<(int X, int Y)>();
        var queue = new Queue<(int X, int Y)>();
        visited.Add((startX, startY));
        queue.Enqueue((startX, startY));

        int[] dx = { 1, -1, 0, 0 };
        int[] dy = { 0, 0, 1, -1 };

        while (queue.Count > 0)
        {
            (int cx, int cy) = queue.Dequeue();
            for (int i = 0; i < 4; i++)
            {
                int nx = cx + dx[i];
                int ny = cy + dy[i];
                if (!map.IsWalkable(nx, ny))
                {
                    continue;
                }

                if (visited.Add((nx, ny)))
                {
                    queue.Enqueue((nx, ny));
                }
            }
        }

        return visited;
    }
}
