using EdgeOfTheChart.SimulationCore.World;

namespace EdgeOfTheChart.SimulationCore.Port;

public static class PortMapBuilder
{
    public static PortMapGrid Build(PortState port)
    {
        ArgumentNullException.ThrowIfNull(port);

        if (string.Equals(port.Id, "port_lisbon", StringComparison.Ordinal))
        {
            return BuildLisbonCustom(port);
        }

        if (string.Equals(port.Id, "port_seville", StringComparison.Ordinal))
        {
            return BuildSevilleCustom(port);
        }

        return port.Size switch
        {
            "supply" => BuildModularSupply(port),
            "capital" => BuildModularMajorOrCapital(port, 34, 24, "template_capital"),
            _ => BuildModularMajorOrCapital(port, 30, 22, "template_major")
        };
    }

    private static PortMapGrid BuildLisbonCustom(PortState port)
    {
        var map = new PortMapGrid(port.Id, port.Culture, "custom_lisbon", 36, 26)
        {
            SpawnX = 17.5,
            SpawnY = 20.5
        };

        FillRect(map, 0, 0, 36, 26, PortTileType.Grass);
        FillRect(map, 0, 22, 36, 4, PortTileType.Water);
        FillRect(map, 0, 20, 36, 2, PortTileType.CobbleRoad);

        // 테주 강 부두 & 출항구
        FillRect(map, 13, 19, 10, 4, PortTileType.DockWood);
        PlacePortal(map, "harbor", "리스본 부두", 17, 19);

        // 벨렝 탑 랜드마크 (서쪽 강변)
        FillRect(map, 3, 17, 3, 3, PortTileType.Wall);
        FillRect(map, 3, 17, 3, 1, PortTileType.Roof);
        map.SetTile(4, 19, PortTileType.Landmark);
        map.Landmarks.Add(new PortLandmark(4, 19, "벨렝 탑"));

        // 가로·세로 포장 도로 및 중앙 광장
        FillRect(map, 2, 16, 32, 3, PortTileType.CobbleRoad);
        FillRect(map, 2, 9, 32, 3, PortTileType.CobbleRoad);
        FillRect(map, 2, 9, 2, 11, PortTileType.CobbleRoad);
        FillRect(map, 15, 9, 6, 10, PortTileType.Plaza);
        FillRect(map, 26, 9, 2, 10, PortTileType.CobbleRoad);

        // 중앙 대분수 랜드마크
        map.SetTile(17, 13, PortTileType.Landmark);
        map.SetTile(18, 13, PortTileType.Landmark);
        map.Landmarks.Add(new PortLandmark(17, 13, "호시우 분수대"));

        // 남측 상가 (y=13..15, 문은 y=15)
        PlaceBuilding(map, 4, 13, 5, 3, 6, 15, "shipyard", "리스본 조선소");
        PlaceBuilding(map, 10, 13, 4, 3, 12, 15, "market", "대항해 교역소");
        PlaceBuilding(map, 22, 13, 4, 3, 24, 15, "tavern", "선원의 술집");
        PlaceBuilding(map, 29, 13, 5, 3, 31, 15, "inn", "포르투갈 여관");

        // 북측 관공서·상회 (y=5..8, 문은 y=8)
        PlaceBuilding(map, 4, 5, 5, 4, 6, 8, "bank", "왕립 은행");
        PlaceBuilding(map, 10, 5, 5, 4, 12, 8, "guild", "모험가 길드");
        PlaceBuilding(map, 16, 4, 5, 5, 18, 8, "palace", "리스본 왕궁");
        PlaceBuilding(map, 22, 5, 5, 4, 24, 8, "item_shop", "항해 도구점");

        // 북동쪽 알파마 뒷골목 (야간 암시장)
        FillRect(map, 28, 3, 6, 6, PortTileType.Wall);
        FillRect(map, 29, 4, 4, 5, PortTileType.AlleyFloor);
        FillRect(map, 30, 8, 2, 2, PortTileType.AlleyFloor);

        // 가로등 배치
        AddLamp(map, 8, 19);
        AddLamp(map, 14, 18);
        AddLamp(map, 21, 18);
        AddLamp(map, 14, 11);
        AddLamp(map, 21, 11);
        AddLamp(map, 30, 8);
        AddLamp(map, 31, 4);

        // NPC 배치
        map.Npcs.Add(new PortNpcDefinition(
            "npc_lisbon_harbormaster", "항만 관리관", "official", 19, 20, true, true, "harbor",
            "테주 강 하구는 늘 대양을 향한 돛으로 붐빕니다. 출항 준비가 끝나면 언제든 말씀하십시오."));
        map.Npcs.Add(new PortNpcDefinition(
            "npc_lisbon_clerk", "왕실 서기관", "official", 16, 10, true, false, null,
            "낮 동안 왕궁과 길드가 문을 엽니다. 신대륙과 서아프리카 항로 보고를 기다리고 있습니다."));
        map.Npcs.Add(new PortNpcDefinition(
            "npc_lisbon_merchant", "향신료 중개인", "merchant", 13, 16, true, false, "market",
            "리스본의 포트 와인과 올리브 오일은 지중해와 북유럽에서 제값을 받습니다."));
        map.Npcs.Add(new PortNpcDefinition(
            "npc_lisbon_blackmarket", "알파마 밀수 브로커", "black_market", 31, 5, false, true, "black_market",
            "쉿... 해가 진 뒤에만 거래하는 은포탄과 금지된 유물이 있소. 값을 치를 준비가 되셨소?"));
        map.Npcs.Add(new PortNpcDefinition(
            "npc_lisbon_night_informant", "심야 선창 정보상", "informant", 25, 16, false, true, null,
            "어젯밤 지브롤터 해협 부근에서 붉은 돛을 단 스페인 카라벨이 쫓기고 있다는 소문이 들렸소."));

        return map;
    }

    private static PortMapGrid BuildSevilleCustom(PortState port)
    {
        var map = new PortMapGrid(port.Id, port.Culture, "custom_seville", 36, 26)
        {
            SpawnX = 15.5,
            SpawnY = 20.5
        };

        FillRect(map, 0, 0, 36, 26, PortTileType.Grass);
        FillRect(map, 0, 22, 36, 4, PortTileType.Water);
        FillRect(map, 0, 16, 2, 6, PortTileType.Water);
        FillRect(map, 2, 20, 34, 2, PortTileType.CobbleRoad);

        // 과달키비르 강 부두
        FillRect(map, 11, 19, 9, 4, PortTileType.DockWood);
        PlacePortal(map, "harbor", "세비야 강변 부두", 15, 19);

        // 황금의 탑 (토레 델 오로)
        FillRect(map, 3, 17, 3, 3, PortTileType.Wall);
        FillRect(map, 3, 17, 3, 1, PortTileType.Roof);
        map.SetTile(4, 19, PortTileType.Landmark);
        map.Landmarks.Add(new PortLandmark(4, 19, "황금의 탑"));

        // 도로 및 대성당 광장
        FillRect(map, 3, 16, 31, 3, PortTileType.CobbleRoad);
        FillRect(map, 3, 9, 31, 3, PortTileType.CobbleRoad);
        FillRect(map, 10, 9, 2, 11, PortTileType.CobbleRoad);
        FillRect(map, 20, 9, 6, 10, PortTileType.Plaza);
        FillRect(map, 32, 9, 2, 10, PortTileType.CobbleRoad);

        map.SetTile(22, 13, PortTileType.Landmark);
        map.Landmarks.Add(new PortLandmark(22, 13, "인디아스 대성당 광장"));

        // 남측 시설
        PlaceBuilding(map, 4, 13, 5, 3, 6, 15, "shipyard", "세비야 조선소");
        PlaceBuilding(map, 13, 13, 5, 3, 15, 15, "market", "인디아스 교역소");
        PlaceBuilding(map, 27, 13, 4, 3, 29, 15, "tavern", "투우사의 술집");

        // 북측 시설
        PlaceBuilding(map, 12, 5, 4, 4, 14, 8, "inn", "세비야 여관");
        PlaceBuilding(map, 17, 5, 4, 4, 19, 8, "bank", "카스티야 은행");
        PlaceBuilding(map, 22, 4, 5, 5, 24, 8, "palace", "인디아스 통상원");
        PlaceBuilding(map, 28, 5, 4, 4, 30, 8, "guild", "항해 길드");
        PlaceBuilding(map, 28, 17, 4, 3, 30, 19, "item_shop", "톨레도 장비점");

        // 북서쪽 산타크루스 뒷골목 (야간 암시장)
        FillRect(map, 3, 3, 6, 6, PortTileType.Wall);
        FillRect(map, 4, 4, 4, 5, PortTileType.AlleyFloor);
        FillRect(map, 5, 8, 2, 2, PortTileType.AlleyFloor);

        AddLamp(map, 10, 19);
        AddLamp(map, 19, 18);
        AddLamp(map, 21, 11);
        AddLamp(map, 14, 11);
        AddLamp(map, 5, 8);
        AddLamp(map, 6, 4);

        map.Npcs.Add(new PortNpcDefinition(
            "npc_seville_harbormaster", "통상원 부두 감독", "official", 17, 20, true, true, "harbor",
            "신대륙의 은과 셰리주가 강을 따라 모이는 곳입니다. 출항 절차를 밟으시겠습니까?"));
        map.Npcs.Add(new PortNpcDefinition(
            "npc_seville_soldier", "카스티야 경비병", "official", 24, 10, true, false, null,
            "스페인 무적함대의 보급이 우선입니다. 통상원 투자로 항구 규모를 키우실 수 있습니다."));
        map.Npcs.Add(new PortNpcDefinition(
            "npc_seville_blackmarket", "산타크루스 밀수상", "black_market", 5, 5, false, true, "black_market",
            "해가 지고 경비병이 교대할 때만 여는 비밀 거래소요. 특수 탄약이 필요하지 않소?"));
        map.Npcs.Add(new PortNpcDefinition(
            "npc_seville_night_informant", "심야 기타리스트", "informant", 29, 16, false, true, null,
            "붉은 돛을 단 여선장 이사벨의 행방을 쫓는 자들이 세비야 주점을 기웃거리더군."));

        return map;
    }

    private static PortMapGrid BuildModularSupply(PortState port)
    {
        var map = new PortMapGrid(port.Id, port.Culture, "template_supply", 24, 18)
        {
            SpawnX = 11.5,
            SpawnY = 14.5
        };

        FillRect(map, 0, 0, 24, 18, PortTileType.Grass);
        FillRect(map, 0, 15, 24, 3, PortTileType.Water);
        FillRect(map, 0, 13, 24, 2, PortTileType.CobbleRoad);

        FillRect(map, 8, 13, 8, 3, PortTileType.DockWood);
        PlacePortal(map, "harbor", $"{port.NameKo} 부두", 11, 13);

        FillRect(map, 2, 10, 20, 3, PortTileType.CobbleRoad);
        FillRect(map, 10, 7, 4, 6, PortTileType.Plaza);

        // 뒷골목 암시장 구역
        FillRect(map, 19, 3, 4, 7, PortTileType.Wall);
        FillRect(map, 20, 4, 2, 6, PortTileType.AlleyFloor);
        FillRect(map, 20, 9, 2, 2, PortTileType.AlleyFloor);

        // 모듈 슬롯 4개 (harbor 외 시설 배치)
        var slots = new (int X, int Y, int W, int H, int DoorX, int DoorY)[]
        {
            (3, 6, 4, 3, 5, 8),
            (8, 6, 4, 3, 10, 8),
            (13, 6, 4, 3, 15, 8),
            (3, 11, 4, 2, 5, 12)
        };

        List<string> townFacilities = port.Facilities
            .Where(f => !string.Equals(f, "harbor", StringComparison.Ordinal))
            .ToList();

        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            if (i < townFacilities.Count)
            {
                string fac = townFacilities[i];
                PlaceBuilding(map, s.X, s.Y, s.W, s.H, s.DoorX, s.DoorY, fac,
                    $"{port.NameKo} {PortTimeRules.GetFacilityNameKo(fac)}");
            }
            else
            {
                PlaceDecorBuilding(map, s.X, s.Y, s.W, s.H);
            }
        }

        AddLamp(map, 9, 13);
        AddLamp(map, 14, 13);
        AddLamp(map, 11, 9);
        AddLamp(map, 20, 9);

        AddModularNpcs(map, port, harborNpcX: 13, harborNpcY: 14, dayX: 11, dayY: 11, alleyX: 20, alleyY: 5, nightInfoX: 6, nightInfoY: 9);
        return map;
    }

    private static PortMapGrid BuildModularMajorOrCapital(PortState port, int width, int height, string layoutStyle)
    {
        int dockY = height - 4;
        var map = new PortMapGrid(port.Id, port.Culture, layoutStyle, width, height)
        {
            SpawnX = width / 2 - 0.5,
            SpawnY = dockY + 0.5
        };

        FillRect(map, 0, 0, width, height, PortTileType.Grass);
        FillRect(map, 0, height - 3, width, 3, PortTileType.Water);
        FillRect(map, 0, height - 5, width, 2, PortTileType.CobbleRoad);

        int dockX = width / 2 - 4;
        FillRect(map, dockX, dockY - 1, 9, 3, PortTileType.DockWood);
        PlacePortal(map, "harbor", $"{port.NameKo} 부두", width / 2 - 1, dockY - 1);

        int midRoadY = height - 8;
        int northRoadY = 9;
        FillRect(map, 2, midRoadY, width - 4, 2, PortTileType.CobbleRoad);
        FillRect(map, 2, northRoadY, width - 4, 2, PortTileType.CobbleRoad);
        FillRect(map, width / 2 - 2, northRoadY, 5, midRoadY - northRoadY + 3, PortTileType.Plaza);
        FillRect(map, 2, northRoadY, 2, midRoadY - northRoadY + 2, PortTileType.CobbleRoad);

        map.SetTile(width / 2, (northRoadY + midRoadY) / 2, PortTileType.Landmark);
        map.Landmarks.Add(new PortLandmark(width / 2, (northRoadY + midRoadY) / 2, $"{port.NameKo} 항구 광장"));

        // 뒷골목 암시장
        int alleyX = width - 6;
        FillRect(map, alleyX - 1, 3, 5, 6, PortTileType.Wall);
        FillRect(map, alleyX, 4, 3, 5, PortTileType.AlleyFloor);
        FillRect(map, alleyX, 8, 2, 2, PortTileType.AlleyFloor);

        var slots = new (int X, int Y, int W, int H, int DoorX, int DoorY)[]
        {
            (4, midRoadY - 3, 4, 3, 6, midRoadY - 1),
            (9, midRoadY - 3, 4, 3, 11, midRoadY - 1),
            (width - 13, midRoadY - 3, 4, 3, width - 11, midRoadY - 1),
            (width - 8, midRoadY - 3, 4, 3, width - 6, midRoadY - 1),
            (4, 5, 4, 4, 6, 8),
            (9, 5, 4, 4, 11, 8),
            (15, 5, 4, 4, 17, 8),
            (20, 5, 4, 4, 22, 8)
        };

        List<string> townFacilities = port.Facilities
            .Where(f => !string.Equals(f, "harbor", StringComparison.Ordinal))
            .ToList();

        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            if (i < townFacilities.Count)
            {
                string fac = townFacilities[i];
                PlaceBuilding(map, s.X, s.Y, s.W, s.H, s.DoorX, s.DoorY, fac,
                    $"{port.NameKo} {PortTimeRules.GetFacilityNameKo(fac)}");
            }
            else
            {
                PlaceDecorBuilding(map, s.X, s.Y, s.W, s.H);
            }
        }

        AddLamp(map, dockX + 1, dockY - 1);
        AddLamp(map, dockX + 7, dockY - 1);
        AddLamp(map, width / 2 - 2, northRoadY + 1);
        AddLamp(map, width / 2 + 2, northRoadY + 1);
        AddLamp(map, alleyX, 8);

        AddModularNpcs(
            map,
            port,
            harborNpcX: width / 2 + 1,
            harborNpcY: dockY,
            dayX: width / 2 - 1,
            dayY: northRoadY + 1,
            alleyX: alleyX + 1,
            alleyY: 5,
            nightInfoX: width / 2 + 3,
            nightInfoY: midRoadY);

        return map;
    }

    private static void AddModularNpcs(
        PortMapGrid map,
        PortState port,
        int harborNpcX,
        int harborNpcY,
        int dayX,
        int dayY,
        int alleyX,
        int alleyY,
        int nightInfoX,
        int nightInfoY)
    {
        map.Npcs.Add(new PortNpcDefinition(
            $"npc_{port.Id}_harbormaster", $"{port.NameKo} 항만관", "official", harborNpcX, harborNpcY, true, true, "harbor",
            $"{port.NameKo} 부두에 입항하신 것을 환영합니다. 보급과 출항을 도와드리겠습니다."));
        map.Npcs.Add(new PortNpcDefinition(
            $"npc_{port.Id}_merchant", $"{port.NameKo} 조합 상인", "merchant", dayX, dayY, true, false,
            port.Facilities.Contains("market") ? "market" : null,
            $"{port.NameKo} 특산품은 원거리 교역에서 큰 이익을 안겨 줍니다."));
        map.Npcs.Add(new PortNpcDefinition(
            $"npc_{port.Id}_blackmarket", "뒷골목 암시장 상인", "black_market", alleyX, alleyY, false, true, "black_market",
            "밤이 깊었군. 일반 상점에서는 구할 수 없는 특수 탄약과 유물이 있네만."));
        map.Npcs.Add(new PortNpcDefinition(
            $"npc_{port.Id}_informant", "야간 항해 정보상", "informant", nightInfoX, nightInfoY, false, true, null,
            "술집에서 항해사를 영입해 측량사나 회계사 직책을 맡기면 항해 효율이 눈에 띄게 달라지지."));
    }

    private static void FillRect(PortMapGrid map, int x, int y, int w, int h, PortTileType tile)
    {
        for (int py = y; py < y + h; py++)
        {
            for (int px = x; px < x + w; px++)
            {
                map.SetTile(px, py, tile);
            }
        }
    }

    private static void PlaceBuilding(
        PortMapGrid map,
        int x,
        int y,
        int w,
        int h,
        int doorX,
        int doorY,
        string facilityId,
        string labelKo)
    {
        FillRect(map, x, y, w, h, PortTileType.Wall);
        FillRect(map, x, y, w, Math.Max(1, h - 1), PortTileType.Roof);
        PlacePortal(map, facilityId, labelKo, doorX, doorY);
    }

    private static void PlaceDecorBuilding(PortMapGrid map, int x, int y, int w, int h)
    {
        FillRect(map, x, y, w, h, PortTileType.Wall);
        FillRect(map, x, y, w, Math.Max(1, h - 1), PortTileType.Roof);
    }

    private static void PlacePortal(PortMapGrid map, string facilityId, string labelKo, int doorX, int doorY)
    {
        map.SetTile(doorX, doorY, PortTileType.DoorTrigger);
        map.Portals.Add(new PortFacilityPortal(facilityId, labelKo, doorX, doorY, facilityId));
    }

    private static void AddLamp(PortMapGrid map, int x, int y)
    {
        map.SetTile(x, y, PortTileType.LampPost);
        map.LampPositions.Add((x, y));
    }
}
