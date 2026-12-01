using EdgeOfTheChart.SimulationCore.Data;
using Xunit;

namespace EdgeOfTheChart.SimulationCore.Tests;

public sealed class JsonDataLoaderTests
{
    internal static string LocateDataDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "data");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "ports.json")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("테스트 실행 경로 상위에서 data 디렉터리를 찾을 수 없습니다.");
    }

    [Fact]
    public void LoadFromDirectory_LoadsAllPhase0MasterData()
    {
        string dataDir = LocateDataDirectory();
        MasterDataCatalog catalog = JsonDataLoader.LoadFromDirectory(dataDir);

        Assert.Equal(19, catalog.Ports.Count);
        Assert.Equal(15, catalog.Ports.Count(p => p.Phase1Tile is not null));
        Assert.NotNull(catalog.FindPort("port_lisbon"));
        Assert.NotNull(catalog.FindPort("port_madeira"));
        Assert.NotNull(catalog.FindPort("port_venice"));
        Assert.NotNull(catalog.FindPort("port_busanpo"));

        Assert.Equal(6, catalog.Ships.Count);
        Assert.NotNull(catalog.FindShip("ship_caravel_latina"));
        Assert.NotNull(catalog.FindShip("ship_joseon_haeryong_hybrid"));

        Assert.Equal(14, catalog.Officers.Count);
        Assert.NotNull(catalog.FindOfficer("off_goncalo_alves"));
        Assert.NotNull(catalog.FindOfficer("off_choi_mugang"));
        Assert.NotNull(catalog.FindOfficer("off_duarte_silva"));
        Assert.NotNull(catalog.FindOfficer("off_henri_laurent"));

        Assert.Equal(7, catalog.RelicsAndFigureheads.Count);
        Assert.True(catalog.TradeGoods.Count >= 42);
        foreach (PortData port in catalog.Ports)
        {
            foreach (string specialtyId in port.Specialties)
            {
                Assert.NotNull(catalog.FindTradeGood(specialtyId));
            }
        }

        Assert.Equal(5, catalog.Cannons.Count);
        Assert.NotNull(catalog.FindCannon("cannon_pedrero"));
        Assert.NotNull(catalog.FindCannon("cannon_demi_culverin"));
        Assert.NotNull(catalog.FindCannon("cannon_culverin"));
        Assert.NotNull(catalog.FindCannon("cannon_heavy_cannon"));
        Assert.NotNull(catalog.FindCannon("cannon_chongtong"));
        Assert.Equal("cannon_demi_culverin", catalog.FindCannon("cannon_demicannon")?.Id);
        Assert.Equal("cannon_heavy_cannon", catalog.FindCannon("cannon_carronade")?.Id);

        Assert.Single(catalog.Leviathans);
        Assert.Equal("levi_atlantic_kraken", catalog.Leviathans[0].Id);

        ScenarioData scenario = Assert.Single(catalog.Scenarios);
        Assert.Equal("diego_ch1", scenario.ScenarioId);
        Assert.Equal(2, scenario.Events.Count);
        Assert.Contains(scenario.Events, e => e.Id == "evt_diego_intro_lisbon");
        Assert.Contains(scenario.Events, e => e.Id == "evt_cameo_gibraltar_1522");
    }

    [Fact]
    public void LoadFromDirectory_ThrowsWhenDirectoryMissing()
    {
        string missingPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Assert.Throws<DirectoryNotFoundException>(() => JsonDataLoader.LoadFromDirectory(missingPath));
    }
}
