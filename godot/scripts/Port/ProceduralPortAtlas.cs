using EdgeOfTheChart.SimulationCore.Port;
using Godot;

namespace EdgeOfTheChart.Godot.Port;

public static class ProceduralPortAtlas
{
    public const int TileSize = 32;

    public const int TileWater = 0;
    public const int TileDockWood = 1;
    public const int TileCobbleRoad = 2;
    public const int TilePlaza = 3;
    public const int TileGrass = 4;
    public const int TileWall = 5;
    public const int TileRoof = 6;
    public const int TileAlleyFloor = 7;
    public const int TileDoorTrigger = 8;
    public const int TileLampPost = 9;
    public const int TileLandmark = 10;

    public static TileSet BuildPortTileSet(string culture)
    {
        const int tileCount = 11;
        Image atlasImg = Image.CreateEmpty(TileSize * tileCount, TileSize, false, Image.Format.Rgba8);

        for (int t = 0; t < tileCount; t++)
        {
            int ox = t * TileSize;
            for (int y = 0; y < TileSize; y++)
            {
                for (int x = 0; x < TileSize; x++)
                {
                    Color pixel = SampleTilePixel(t, culture, x, y);
                    atlasImg.SetPixel(ox + x, y, pixel);
                }
            }
        }

        ImageTexture texture = ImageTexture.CreateFromImage(atlasImg);
        var atlasSource = new TileSetAtlasSource
        {
            Texture = texture,
            TextureRegionSize = new Vector2I(TileSize, TileSize)
        };

        for (int t = 0; t < tileCount; t++)
        {
            atlasSource.CreateTile(new Vector2I(t, 0));
        }

        var tileSet = new TileSet
        {
            TileSize = new Vector2I(TileSize, TileSize)
        };
        tileSet.AddSource(atlasSource, 0);
        return tileSet;
    }

    public static int ToAtlasIndex(PortTileType tileType) => tileType switch
    {
        PortTileType.Water => TileWater,
        PortTileType.DockWood => TileDockWood,
        PortTileType.CobbleRoad => TileCobbleRoad,
        PortTileType.Plaza => TilePlaza,
        PortTileType.Grass => TileGrass,
        PortTileType.Wall => TileWall,
        PortTileType.Roof => TileRoof,
        PortTileType.AlleyFloor => TileAlleyFloor,
        PortTileType.DoorTrigger => TileDoorTrigger,
        PortTileType.LampPost => TileLampPost,
        PortTileType.Landmark => TileLandmark,
        _ => TileCobbleRoad
    };

    public static ImageTexture BuildPlayerTexture() => BuildPlayerWalkFrames().Idle;

    public static (ImageTexture Idle, ImageTexture StepA, ImageTexture StepB) BuildPlayerWalkFrames()
    {
        return (
            BuildPlayerFrameTexture(bobY: 0, leftBootOffset: 0, rightBootOffset: 0),
            BuildPlayerFrameTexture(bobY: -1, leftBootOffset: -1, rightBootOffset: 1),
            BuildPlayerFrameTexture(bobY: 0, leftBootOffset: 1, rightBootOffset: -1));
    }

    private static ImageTexture BuildPlayerFrameTexture(int bobY, int leftBootOffset, int rightBootOffset)
    {
        Image img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));

        Color hat = new(0.14f, 0.16f, 0.24f, 1f);
        Color goldTrim = new(0.92f, 0.76f, 0.32f, 1f);
        Color skin = new(0.92f, 0.77f, 0.62f, 1f);
        Color coat = new(0.14f, 0.30f, 0.56f, 1f);
        Color cape = new(0.64f, 0.16f, 0.16f, 1f);
        Color boots = new(0.24f, 0.16f, 0.10f, 1f);

        // 삼각모자
        FillRect(img, 9, 4 + bobY, 14, 3, hat);
        FillRect(img, 11, 2 + bobY, 10, 3, hat);
        FillRect(img, 11, 6 + bobY, 10, 1, goldTrim);

        // 얼굴
        FillRect(img, 12, 7 + bobY, 8, 6, skin);
        img.SetPixel(14, 9 + bobY, Colors.Black);
        img.SetPixel(17, 9 + bobY, Colors.Black);

        // 망토와 항해 코트
        FillRect(img, 9, 13 + bobY, 14, 10, cape);
        FillRect(img, 11, 13 + bobY, 10, 10, coat);
        FillRect(img, 11, 18 + bobY, 10, 1, goldTrim);

        // 다리/장화
        FillRect(img, 12, 23 + bobY + leftBootOffset, 3, 6, boots);
        FillRect(img, 17, 23 + bobY + rightBootOffset, 3, 6, boots);

        return ImageTexture.CreateFromImage(img);
    }

    public static ImageTexture BuildShadowTexture()
    {
        Image img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));

        for (int y = 24; y <= 30; y++)
        {
            for (int x = 7; x <= 24; x++)
            {
                double nx = (x - 15.5) / 8.5;
                double ny = (y - 27.0) / 3.0;
                if (nx * nx + ny * ny <= 1.0)
                {
                    img.SetPixel(x, y, new Color(0.02f, 0.03f, 0.06f, 0.42f));
                }
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    public static ImageTexture BuildClickMarkerTexture()
    {
        Image img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));

        Color gold = new(0.98f, 0.86f, 0.36f, 0.92f);
        Color fill = new(0.98f, 0.86f, 0.36f, 0.16f);
        FillRect(img, 2, 2, 28, 28, fill);

        // 4개 모서리 브래킷
        FillRect(img, 2, 2, 8, 2, gold);
        FillRect(img, 2, 2, 2, 8, gold);
        FillRect(img, 22, 2, 8, 2, gold);
        FillRect(img, 28, 2, 2, 8, gold);
        FillRect(img, 2, 28, 8, 2, gold);
        FillRect(img, 2, 22, 2, 8, gold);
        FillRect(img, 22, 28, 8, 2, gold);
        FillRect(img, 28, 22, 2, 8, gold);

        return ImageTexture.CreateFromImage(img);
    }

    public static ImageTexture BuildNpcTexture(string roleTag)
    {
        Image img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));

        (Color hatColor, Color bodyColor, Color accentColor) = roleTag switch
        {
            "black_market" => (new Color(0.16f, 0.10f, 0.16f, 1f), new Color(0.24f, 0.12f, 0.20f, 1f), new Color(0.85f, 0.22f, 0.28f, 1f)),
            "informant" => (new Color(0.22f, 0.20f, 0.26f, 1f), new Color(0.28f, 0.34f, 0.42f, 1f), new Color(0.55f, 0.80f, 0.90f, 1f)),
            "merchant" => (new Color(0.45f, 0.28f, 0.14f, 1f), new Color(0.22f, 0.48f, 0.32f, 1f), new Color(0.90f, 0.78f, 0.36f, 1f)),
            _ => (new Color(0.20f, 0.28f, 0.42f, 1f), new Color(0.32f, 0.44f, 0.62f, 1f), new Color(0.88f, 0.80f, 0.56f, 1f))
        };

        Color skin = roleTag == "black_market"
            ? new Color(0.54f, 0.46f, 0.42f, 1f)
            : new Color(0.90f, 0.75f, 0.60f, 1f);

        FillRect(img, 10, 4, 12, 4, hatColor);
        FillRect(img, 12, 8, 8, 5, skin);
        FillRect(img, 10, 13, 12, 11, bodyColor);
        FillRect(img, 10, 17, 12, 2, accentColor);
        FillRect(img, 12, 24, 3, 5, new Color(0.20f, 0.15f, 0.10f, 1f));
        FillRect(img, 17, 24, 3, 5, new Color(0.20f, 0.15f, 0.10f, 1f));

        return ImageTexture.CreateFromImage(img);
    }

    public static ImageTexture BuildRadialLightTexture(int size = 128)
    {
        Image img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        double center = (size - 1) * 0.5;
        double maxRadius = size * 0.5;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                double dx = x - center;
                double dy = y - center;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                double t = Math.Clamp(1.0 - dist / maxRadius, 0.0, 1.0);
                float intensity = (float)(t * t);
                img.SetPixel(x, y, new Color(1.0f, 0.85f, 0.55f, intensity));
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static Color SampleTilePixel(int tileIndex, string culture, int x, int y)
    {
        (Color roofA, Color roofB, Color wallA, Color wallB, Color roadA, Color roadB, Color plazaA) =
            culture switch
            {
                "mediterranean" => (
                    new Color(0.68f, 0.40f, 0.24f, 1f),
                    new Color(0.54f, 0.30f, 0.18f, 1f),
                    new Color(0.92f, 0.88f, 0.80f, 1f),
                    new Color(0.82f, 0.77f, 0.69f, 1f),
                    new Color(0.64f, 0.62f, 0.58f, 1f),
                    new Color(0.55f, 0.53f, 0.50f, 1f),
                    new Color(0.85f, 0.82f, 0.75f, 1f)),
                "islamic" => (
                    new Color(0.32f, 0.54f, 0.60f, 1f),
                    new Color(0.24f, 0.42f, 0.48f, 1f),
                    new Color(0.86f, 0.76f, 0.56f, 1f),
                    new Color(0.76f, 0.66f, 0.47f, 1f),
                    new Color(0.74f, 0.64f, 0.46f, 1f),
                    new Color(0.66f, 0.56f, 0.39f, 1f),
                    new Color(0.82f, 0.74f, 0.58f, 1f)),
                "north_europe" => (
                    new Color(0.34f, 0.40f, 0.50f, 1f),
                    new Color(0.26f, 0.31f, 0.40f, 1f),
                    new Color(0.84f, 0.82f, 0.78f, 1f),
                    new Color(0.70f, 0.68f, 0.64f, 1f),
                    new Color(0.48f, 0.50f, 0.54f, 1f),
                    new Color(0.40f, 0.42f, 0.46f, 1f),
                    new Color(0.74f, 0.75f, 0.76f, 1f)),
                "east_asia" => (
                    new Color(0.24f, 0.27f, 0.32f, 1f),
                    new Color(0.17f, 0.20f, 0.24f, 1f),
                    new Color(0.89f, 0.85f, 0.74f, 1f),
                    new Color(0.74f, 0.67f, 0.54f, 1f),
                    new Color(0.62f, 0.55f, 0.44f, 1f),
                    new Color(0.52f, 0.46f, 0.36f, 1f),
                    new Color(0.78f, 0.72f, 0.58f, 1f)),
                _ => ( // iberia default
                    new Color(0.72f, 0.28f, 0.20f, 1f),
                    new Color(0.58f, 0.21f, 0.15f, 1f),
                    new Color(0.90f, 0.86f, 0.76f, 1f),
                    new Color(0.78f, 0.73f, 0.63f, 1f),
                    new Color(0.52f, 0.49f, 0.46f, 1f),
                    new Color(0.44f, 0.41f, 0.38f, 1f),
                    new Color(0.78f, 0.73f, 0.62f, 1f))
            };

        return tileIndex switch
        {
            TileWater => ((y == 8 || y == 22) && ((x + y) % 8 < 3))
                ? new Color(0.16f, 0.36f, 0.56f, 1f)
                : new Color(0.10f, 0.25f, 0.44f, 1f),
            TileDockWood => (y % 6 == 0)
                ? new Color(0.34f, 0.22f, 0.12f, 1f)
                : ((x % 16 == 0) ? new Color(0.42f, 0.28f, 0.15f, 1f) : new Color(0.54f, 0.37f, 0.20f, 1f)),
            TileCobbleRoad => ((x / 4 + y / 4) % 2 == 0 && (x % 4 == 0 || y % 4 == 0))
                ? roadB
                : roadA,
            TilePlaza => (x == 0 || y == 0 || x == 31 || y == 31) ? roadB : plazaA,
            TileGrass => ((x * 5 + y * 9) % 17 == 0)
                ? new Color(0.30f, 0.50f, 0.24f, 1f)
                : new Color(0.24f, 0.43f, 0.20f, 1f),
            TileWall => (y > 26 || x == 0 || x == 31) ? wallB : wallA,
            TileRoof => ((y % 4 == 0) || (x + y) % 7 == 0) ? roofB : roofA,
            TileAlleyFloor => ((x + y) % 5 == 0)
                ? new Color(0.24f, 0.23f, 0.26f, 1f)
                : new Color(0.30f, 0.28f, 0.31f, 1f),
            TileDoorTrigger => (x >= 8 && x <= 23 && y <= 24)
                ? (x == 8 || x == 23 || y == 0
                    ? new Color(0.84f, 0.68f, 0.34f, 1f)
                    : new Color(0.36f, 0.21f, 0.11f, 1f))
                : roadA,
            TileLampPost => SampleLampPixel(roadA, x, y),
            TileLandmark => SampleLandmarkPixel(plazaA, x, y),
            _ => roadA
        };
    }

    private static Color SampleLampPixel(Color bg, int x, int y)
    {
        if (x >= 13 && x <= 18 && y >= 6 && y <= 12)
        {
            return new Color(1.0f, 0.88f, 0.45f, 1f);
        }

        if (x >= 14 && x <= 17 && y >= 13 && y <= 28)
        {
            return new Color(0.18f, 0.20f, 0.24f, 1f);
        }

        return bg;
    }

    private static Color SampleLandmarkPixel(Color bg, int x, int y)
    {
        int dx = x - 16;
        int dy = y - 16;
        int d2 = dx * dx + dy * dy;
        if (d2 <= 36)
        {
            return new Color(0.35f, 0.68f, 0.85f, 1f);
        }

        if (d2 <= 120)
        {
            return (x + y) % 3 == 0 ? new Color(0.92f, 0.84f, 0.56f, 1f) : new Color(0.68f, 0.65f, 0.58f, 1f);
        }

        return bg;
    }

    private static void FillRect(Image img, int rx, int ry, int w, int h, Color color)
    {
        for (int y = ry; y < ry + h; y++)
        {
            for (int x = rx; x < rx + w; x++)
            {
                if (x >= 0 && x < img.GetWidth() && y >= 0 && y < img.GetHeight())
                {
                    img.SetPixel(x, y, color);
                }
            }
        }
    }
}
