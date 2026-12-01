using EdgeOfTheChart.SimulationCore.Data;
using EdgeOfTheChart.SimulationCore.Economy;
using EdgeOfTheChart.SimulationCore.Fleet;
using EdgeOfTheChart.SimulationCore.Officers;
using EdgeOfTheChart.SimulationCore.Port;
using EdgeOfTheChart.SimulationCore.Survival;
using EdgeOfTheChart.SimulationCore.World;
using Godot;

namespace EdgeOfTheChart.Godot.Port;

public sealed class PortUiState
{
    public string? ActiveFacilityId { get; set; }
    public int ShipyardTabIndex { get; set; }
    public string? SelectedShipId { get; set; }
    public string? PendingReplaceTemplateId { get; set; }
    public string? RefitShipId { get; set; }
    public int RefitCrew { get; set; }
    public int RefitGuns { get; set; }
    public int RefitCargo { get; set; }
    public string StatusMessage { get; set; } = string.Empty;
    public bool LastActionSucceeded { get; set; } = true;
    public bool ResetScrollRequested { get; set; }
}

public sealed class PortFacilityUiBuilder
{
    private readonly GameSession _session;
    private readonly PortUiState _uiState;
    private readonly Action _refreshAll;
    private readonly Action _closeFacilityModal;
    private readonly Action _requestDepartToWorldMap;
    private readonly Action _onSaveLoaded;

    public PortFacilityUiBuilder(
        GameSession session,
        PortUiState uiState,
        Action refreshAll,
        Action closeFacilityModal,
        Action requestDepartToWorldMap,
        Action onSaveLoaded)
    {
        _session = session;
        _uiState = uiState;
        _refreshAll = refreshAll;
        _closeFacilityModal = closeFacilityModal;
        _requestDepartToWorldMap = requestDepartToWorldMap;
        _onSaveLoaded = onSaveLoaded;
    }

    public void BuildFacilityContent(
        Label titleLabel,
        Label statusLabel,
        HBoxContainer subTabsRow,
        VBoxContainer bodyContainer)
    {
        ClearChildren(subTabsRow);
        ClearChildren(bodyContainer);

        if (_session.CurrentWorld is not { } world || _session.Catalog is not { } catalog)
        {
            return;
        }

        string facilityId = _uiState.ActiveFacilityId ?? "harbor";
        string portId = world.CurrentPortId ?? "port_lisbon";
        PortState? port = world.Ports.FirstOrDefault(p => string.Equals(p.Id, portId, StringComparison.Ordinal));
        if (port is null)
        {
            return;
        }

        string facName = PortTimeRules.GetFacilityNameKo(facilityId);
        titleLabel.Text = $"{port.NameKo} — {facName}";
        titleLabel.AddThemeColorOverride("font_color", facilityId == "black_market"
            ? new Color(0.98f, 0.45f, 0.45f, 1f)
            : new Color(0.95f, 0.84f, 0.57f, 1f));

        bool hasStatus = !string.IsNullOrWhiteSpace(_uiState.StatusMessage);
        statusLabel.Text = hasStatus
            ? _uiState.StatusMessage
            : $"소지금 {world.Gold:N0} G | 적재 {world.PlayerFleet.UsedCargoSpace}/{world.PlayerFleet.TotalCargoCapacity} | 함대 {world.PlayerFleet.Ships.Count}/{Fleet.MaxShips}척";
        statusLabel.AddThemeColorOverride("font_color", !hasStatus || _uiState.LastActionSucceeded
            ? new Color(0.564706f, 0.878431f, 0.690196f, 1f)
            : new Color(0.98f, 0.52f, 0.48f, 1f));

        switch (facilityId)
        {
            case "harbor":
                BuildHarborUi(world, port, bodyContainer);
                break;
            case "shipyard":
                BuildShipyardUi(world, catalog, port, subTabsRow, bodyContainer);
                break;
            case "market":
                BuildMarketUi(world, catalog, port, bodyContainer, isBlackMarket: false);
                break;
            case "tavern":
                BuildTavernUi(world, catalog, port, bodyContainer);
                break;
            case "inn":
                BuildInnUi(world, bodyContainer);
                break;
            case "bank":
                BuildBankUi(world, bodyContainer);
                break;
            case "guild":
                BuildGuildUi(world, catalog, port, bodyContainer);
                break;
            case "palace":
                BuildPalaceUi(world, port, bodyContainer);
                break;
            case "item_shop":
                BuildShopUi(world, catalog, bodyContainer, isBlackMarket: false);
                break;
            case "black_market":
                BuildBlackMarketUi(world, catalog, port, bodyContainer);
                break;
        }
    }

    public void BuildOfficerManageContent(Label summaryLabel, VBoxContainer bodyContainer)
    {
        ClearChildren(bodyContainer);

        if (_session.CurrentWorld is not { } world || _session.Catalog is not { } catalog)
        {
            return;
        }

        double speedBonus = OfficerEngine.CalculateSailingSpeedBonus(world) * 100.0;
        int fogBonus = OfficerEngine.CalculateFogRadiusBonus(world);
        double buyDisc = OfficerEngine.CalculatePurserBuyDiscount(world) * 100.0;
        double sellBonus = OfficerEngine.CalculatePurserSellBonus(world) * 100.0;
        double foodMult = OfficerEngine.CalculatePurserFoodMultiplier(world) * 100.0;
        double gunBonus = OfficerEngine.CalculateGunneryBonus(world) * 100.0;

        summaryLabel.Text =
            $"함대 보정: 항해속도 {speedBonus:+0.0;-0.0;0.0}% | 시야 +{fogBonus}타일 | " +
            $"회계사(매수 -{buyDisc:0.0}% / 매도 +{sellBonus:0.0}% / 식량 {foodMult:0}%) | 포격 +{gunBonus:0.0}%";

        AddSectionHeader(bodyContainer, $"보유 함대 ({world.PlayerFleet.Ships.Count}/{Fleet.MaxShips}척)");
        for (int i = 0; i < world.PlayerFleet.Ships.Count; i++)
        {
            Ship ship = world.PlayerFleet.Ships[i];
            string roleTag = i == 0 ? "[기함]" : $"[요함 {i}]";
            string cannonName = ShipyardEngine.FindCannon(catalog, ship.CannonTypeId)?.NameKo ?? ship.CannonTypeId;
            string figName = string.IsNullOrWhiteSpace(ship.FigureheadId)
                ? "없음"
                : catalog.FindRelicOrFigurehead(ship.FigureheadId)?.NameKo ?? ship.FigureheadId;
            string captainName = string.IsNullOrWhiteSpace(ship.CaptainOfficerId)
                ? "미배정"
                : world.Officers.FirstOrDefault(o => o.Id == ship.CaptainOfficerId)?.Name ?? "미배정";

            var shipLbl = new Label
            {
                Text = $"{roleTag} {ship.Name} | 내구 {ship.HullHp}/{ship.MaxHullHp} | 선원 {ship.CrewCount}/{ship.CabinCrewSlots} (최소 {ship.MinCrew}) | " +
                       $"포실 {ship.CabinGunSlots} | 적재창 {ship.CabinCargoSlots} | 대포: {cannonName} | 선수상: {figName} | 선장: {captainName}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            bodyContainer.AddChild(shipLbl);
        }

        AddSectionHeader(bodyContainer, $"보유 항해사 ({world.Officers.Count}명) — 직책 클릭 시 즉시 반영");

        foreach (Officer officer in world.Officers)
        {
            var card = new PanelContainer();
            var vbox = new VBoxContainer();
            card.AddChild(vbox);

            string shipNote = string.Empty;
            if (!string.IsNullOrWhiteSpace(officer.AssignedShipId))
            {
                Ship? assignedShip = world.PlayerFleet.Ships.FirstOrDefault(s => s.Id == officer.AssignedShipId);
                if (assignedShip is not null)
                {
                    shipNote = $" ({assignedShip.Name})";
                }
            }

            string personalitiesText = Officer.FormatPersonalitiesKo(officer.Personalities);
            var info = new Label
            {
                Text =
                    $"{officer.Name} | 현재 직책: [{Officer.GetRoleLabelKo(officer.AssignedRole)}{shipNote}] (추천: {Officer.GetRoleLabelKo(officer.RecommendedRole)})\n" +
                    $"항해 Lv.{officer.NavLevel} ({officer.NavExp}/{officer.NavLevel * 100}) · 전투 Lv.{officer.CombatLevel} ({officer.CombatExp}/{officer.CombatLevel * 100}) | " +
                    $"충성도 {officer.Loyalty}/100 | 월급 {officer.MonthlySalary} G | 성격: {personalitiesText}\n" +
                    $"능력치 — 조타 {officer.Stats.Helm} · 측량 {officer.Stats.Survey} · 협상 {officer.Stats.Negotiate} · 포술 {officer.Stats.Gunnery} · 지휘 {officer.Stats.Leadership}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            vbox.AddChild(info);

            var btnRow = new HBoxContainer();
            btnRow.AddThemeConstantOverride("separation", 6);
            vbox.AddChild(btnRow);

            string officerId = officer.Id;
            AddRoleButton(btnRow, "1등 부관", officer.AssignedRole == OfficerRole.FirstMate,
                () => RunAction(() => OfficerEngine.AssignRole(world, officerId, OfficerRole.FirstMate)));
            AddRoleButton(btnRow, "측량사", officer.AssignedRole == OfficerRole.Navigator,
                () => RunAction(() => OfficerEngine.AssignRole(world, officerId, OfficerRole.Navigator)));
            AddRoleButton(btnRow, "회계사", officer.AssignedRole == OfficerRole.Purser,
                () => RunAction(() => OfficerEngine.AssignRole(world, officerId, OfficerRole.Purser)));
            AddRoleButton(btnRow, "포술장", officer.AssignedRole == OfficerRole.MasterGunner,
                () => RunAction(() => OfficerEngine.AssignRole(world, officerId, OfficerRole.MasterGunner)));

            if (world.PlayerFleet.Ships.Count >= 2)
            {
                string ship2Id = world.PlayerFleet.Ships[1].Id;
                bool isCap2 = officer.AssignedRole == OfficerRole.EscortCaptain && officer.AssignedShipId == ship2Id;
                AddRoleButton(btnRow, "요함2 선장", isCap2,
                    () => RunAction(() => OfficerEngine.AssignRole(world, officerId, OfficerRole.EscortCaptain, targetShipId: ship2Id)));
            }

            if (world.PlayerFleet.Ships.Count >= 3)
            {
                string ship3Id = world.PlayerFleet.Ships[2].Id;
                bool isCap3 = officer.AssignedRole == OfficerRole.EscortCaptain && officer.AssignedShipId == ship3Id;
                AddRoleButton(btnRow, "요함3 선장", isCap3,
                    () => RunAction(() => OfficerEngine.AssignRole(world, officerId, OfficerRole.EscortCaptain, targetShipId: ship3Id)));
            }

            PortState? indepPort = world.Ports.FirstOrDefault(p => p.OwnerFactionId == "faction_player_independent");
            if (indepPort is not null)
            {
                string indepId = indepPort.Id;
                AddRoleButton(btnRow, $"총독({indepPort.NameKo})", officer.AssignedRole == OfficerRole.PortGovernor,
                    () => RunAction(() => OfficerEngine.AssignRole(world, officerId, OfficerRole.PortGovernor, targetPortId: indepId)));
            }

            AddRoleButton(btnRow, "해제", officer.AssignedRole == OfficerRole.None,
                () => RunAction(() => OfficerEngine.AssignRole(world, officerId, OfficerRole.None)));

            bodyContainer.AddChild(card);
        }
    }

    private void BuildHarborUi(WorldState world, PortState port, VBoxContainer body)
    {
        Fleet fleet = world.PlayerFleet;
        double discountPct = OfficerEngine.CalculatePurserBuyDiscount(world) * 100.0;

        body.AddChild(new Label
        {
            Text = $"보유 보급품: 식량 {fleet.Food} · 식수 {fleet.Water} · 수리 목재 {fleet.RepairWood} · 라임 주스 {fleet.LimeJuice} · 일반 포탄 {fleet.AmmoNormal}\n" +
                   $"회계사 보급 할인: -{discountPct:0.0}% | 현재 배급률: {fleet.RationPercent}% | 항구 소속: {port.OwnerFactionId}",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        AddSectionHeader(body, "출항 보급품 적재");
        var supplyRow = new HBoxContainer();
        supplyRow.AddThemeConstantOverride("separation", 6);
        body.AddChild(supplyRow);

        AddActionButton(supplyRow, "식량 +50 (100G)", () => RunAction(() => PortFacilityEngine.ResupplyAtHarbor(world, 50, 0, 0, 0)));
        AddActionButton(supplyRow, "식수 +50 (50G)", () => RunAction(() => PortFacilityEngine.ResupplyAtHarbor(world, 0, 50, 0, 0)));
        AddActionButton(supplyRow, "목재 +10 (120G)", () => RunAction(() => PortFacilityEngine.ResupplyAtHarbor(world, 0, 0, 10, 0)));
        AddActionButton(supplyRow, "라임 +2 (70G)", () => RunAction(() => PortFacilityEngine.ResupplyAtHarbor(world, 0, 0, 0, 2)));
        AddActionButton(supplyRow, "포탄 +20 (120G)", () => RunAction(() => PortFacilityEngine.ResupplyAtHarbor(world, 0, 0, 0, 0, 20)));

        ResupplyEstimate est15 = PortFacilityEngine.EstimateResupplyForDays(world, 15);
        ResupplyEstimate est30 = PortFacilityEngine.EstimateResupplyForDays(world, 30);
        var bulkRow = new HBoxContainer();
        bulkRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(bulkRow);

        var btn15 = new Button
        {
            Text = est15.AddFood == 0 && est15.AddWater == 0
                ? "15일치 보급 충족"
                : $"15일치 일괄 보급 (+식량{est15.AddFood}/식수{est15.AddWater}, {est15.EstimatedCost:N0}G)",
            Disabled = est15.AddFood == 0 && est15.AddWater == 0
        };
        btn15.Pressed += () => RunAction(() => PortFacilityEngine.ResupplyForDays(world, 15));
        bulkRow.AddChild(btn15);

        var btn30 = new Button
        {
            Text = est30.AddFood == 0 && est30.AddWater == 0
                ? "30일치 보급 충족"
                : $"30일치 일괄 보급 (+식량{est30.AddFood}/식수{est30.AddWater}, {est30.EstimatedCost:N0}G)",
            Disabled = est30.AddFood == 0 && est30.AddWater == 0
        };
        btn30.Pressed += () => RunAction(() => PortFacilityEngine.ResupplyForDays(world, 30));
        bulkRow.AddChild(btn30);

        AddSectionHeader(body, "선원 배급률 설정");
        var rationRow = new HBoxContainer();
        rationRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(rationRow);

        AddRoleButton(rationRow, "50% 비상", fleet.RationPercent == 50, () =>
        {
            fleet.SetRationPercent(50);
            _uiState.LastActionSucceeded = true;
            _uiState.StatusMessage = "배급률을 50%로 설정했습니다.";
            _refreshAll();
        });
        AddRoleButton(rationRow, "75% 절약", fleet.RationPercent == 75, () =>
        {
            fleet.SetRationPercent(75);
            _uiState.LastActionSucceeded = true;
            _uiState.StatusMessage = "배급률을 75%로 설정했습니다.";
            _refreshAll();
        });
        AddRoleButton(rationRow, "100% 정상", fleet.RationPercent == 100, () =>
        {
            fleet.SetRationPercent(100);
            _uiState.LastActionSucceeded = true;
            _uiState.StatusMessage = "배급률을 100%로 설정했습니다.";
            _refreshAll();
        });

        AddSectionHeader(body, "출항");
        DepartureCheckResult readiness = PortFacilityEngine.EvaluateDepartureReadiness(world);
        var readinessLbl = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        if (readiness.HasBlockers)
        {
            readinessLbl.Text = $"✖ 출항 불가: {string.Join(" / ", readiness.Blockers)}";
            readinessLbl.AddThemeColorOverride("font_color", new Color(0.98f, 0.48f, 0.45f, 1f));
        }
        else if (readiness.HasWarnings)
        {
            readinessLbl.Text = $"⚠ 주의: {string.Join(" / ", readiness.Warnings)}";
            readinessLbl.AddThemeColorOverride("font_color", new Color(1.0f, 0.78f, 0.40f, 1f));
        }
        else
        {
            readinessLbl.Text = $"✓ 출항 준비 양호 (1일 소모: 식량 {est15.DailyFoodNeed} / 식수 {est15.DailyWaterNeed})";
            readinessLbl.AddThemeColorOverride("font_color", new Color(0.56f, 0.88f, 0.69f, 1f));
        }
        body.AddChild(readinessLbl);

        var departRow = new HBoxContainer();
        departRow.AddThemeConstantOverride("separation", 10);
        body.AddChild(departRow);

        var btnDepart = new Button
        {
            Text = "⚓ 출항하기 (대양 항해로)",
            CustomMinimumSize = new Vector2(240, 38)
        };
        btnDepart.Pressed += () => _requestDepartToWorldMap();
        departRow.AddChild(btnDepart);

        var btnStay = new Button
        {
            Text = "항구 탐색 계속",
            CustomMinimumSize = new Vector2(160, 38)
        };
        btnStay.Pressed += () => _closeFacilityModal();
        departRow.AddChild(btnStay);
    }

    private void BuildShipyardUi(
        WorldState world,
        MasterDataCatalog catalog,
        PortState port,
        HBoxContainer subTabsRow,
        VBoxContainer body)
    {
        AddRoleButton(subTabsRow, "1. 선박 매매 (3척 제한)", _uiState.ShipyardTabIndex == 0, () =>
        {
            _uiState.ShipyardTabIndex = 0;
            _uiState.ResetScrollRequested = true;
            _refreshAll();
        });
        AddRoleButton(subTabsRow, "2. 선실 배분 개조", _uiState.ShipyardTabIndex == 1, () =>
        {
            _uiState.ShipyardTabIndex = 1;
            _uiState.ResetScrollRequested = true;
            _refreshAll();
        });
        AddRoleButton(subTabsRow, "3. 수리 · 선수상 · 대포 · 유물", _uiState.ShipyardTabIndex == 2, () =>
        {
            _uiState.ShipyardTabIndex = 2;
            _uiState.ResetScrollRequested = true;
            _refreshAll();
        });

        EnsureValidSelectedShip(world);

        if (_uiState.ShipyardTabIndex == 0)
        {
            BuildShipyardBuySellTab(world, catalog, port, body);
        }
        else if (_uiState.ShipyardTabIndex == 1)
        {
            BuildShipyardRefitTab(world, catalog, body);
        }
        else
        {
            BuildShipyardGearTab(world, catalog, port, body);
        }
    }

    private void BuildShipyardBuySellTab(
        WorldState world,
        MasterDataCatalog catalog,
        PortState port,
        VBoxContainer body)
    {
        if (!string.IsNullOrWhiteSpace(_uiState.PendingReplaceTemplateId))
        {
            ShipTemplateData? pendingTpl = catalog.FindShip(_uiState.PendingReplaceTemplateId);
            if (pendingTpl is not null)
            {
                var warnPanel = new PanelContainer();
                var warnBox = new VBoxContainer();
                warnPanel.AddChild(warnBox);

                var warnLabel = new Label
                {
                    Text = $"⚠ 함대가 최대 {Fleet.MaxShips}척으로 가득 찼습니다! '{pendingTpl.NameKo}'({pendingTpl.BasePrice:N0} G)와 교체할 기존 선박을 선택하거나 취소하세요.",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                warnLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.72f, 0.38f, 1f));
                warnBox.AddChild(warnLabel);

                foreach (Ship owned in world.PlayerFleet.Ships)
                {
                    ShipTemplateData? oldTpl = catalog.FindShip(owned.TemplateId);
                    int refund = (int)Math.Round((oldTpl?.BasePrice ?? 4000) * 0.60);
                    int netCost = pendingTpl.BasePrice - refund;
                    string netText = netCost >= 0 ? $"차액 -{netCost:N0} G" : $"환급 +{-netCost:N0} G";
                    string replaceId = owned.Id;
                    string tplId = pendingTpl.Id;
                    string portId = port.Id;

                    AddActionButton(warnBox, $"'{owned.Name}' 교체 (매각 +{refund:N0} G → {netText})", () =>
                    {
                        ShipPurchaseResult res = ShipyardEngine.BuyShipReplacing(world, catalog, portId, tplId, replaceId);
                        _uiState.LastActionSucceeded = res.Success;
                        _uiState.StatusMessage = res.Message;
                        if (res.Success)
                        {
                            _uiState.PendingReplaceTemplateId = null;
                        }
                        _refreshAll();
                    });
                }

                AddActionButton(warnBox, "교체 구매 취소", () =>
                {
                    _uiState.PendingReplaceTemplateId = null;
                    _uiState.LastActionSucceeded = true;
                    _uiState.StatusMessage = "선박 교체 구매를 취소했습니다.";
                    _refreshAll();
                });

                body.AddChild(warnPanel);
            }
        }

        AddSectionHeader(body, $"현재 편성 함대 ({world.PlayerFleet.Ships.Count}/{Fleet.MaxShips}척)");
        for (int i = 0; i < world.PlayerFleet.Ships.Count; i++)
        {
            Ship ship = world.PlayerFleet.Ships[i];
            ShipTemplateData? tpl = catalog.FindShip(ship.TemplateId);
            int refund = (int)Math.Round((tpl?.BasePrice ?? 4000) * 0.60);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            body.AddChild(row);

            row.AddChild(new Label
            {
                Text = $"{(i == 0 ? "[기함]" : $"[요함{i}]")} {ship.Name} ({tpl?.NameKo ?? ship.TemplateId}) · 내구 {ship.HullHp}/{ship.MaxHullHp} · 선실 {ship.CabinCrewSlots}/{ship.CabinGunSlots}/{ship.CabinCargoSlots}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            });

            if (i > 0)
            {
                int idx = i;
                AddActionButton(row, "기함 지정", () =>
                {
                    world.PlayerFleet.AssignFlagship(idx);
                    _uiState.LastActionSucceeded = true;
                    _uiState.StatusMessage = $"'{ship.Name}'을(를) 새 기함으로 임명했습니다.";
                    _refreshAll();
                });
            }

            if (world.PlayerFleet.Ships.Count > 1)
            {
                string shipId = ship.Id;
                AddActionButton(row, $"매각 (+{refund:N0}G)", () =>
                    RunAction(() => ShipyardEngine.SellShip(world, catalog, shipId)));
            }
        }

        AddSectionHeader(body, $"조선소 건조 목록 ({port.NameKo} 공업도 {port.IndustryDev})");
        foreach (ShipTemplateData tpl in ShipyardEngine.GetAvailableShipTemplates(port, catalog))
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            body.AddChild(row);

            string rigKo = tpl.RigType switch { "square" => "횡범", "hybrid" => "복합", _ => "종범" };
            row.AddChild(new Label
            {
                Text = $"{tpl.NameKo} [{rigKo}] | 속도 {tpl.BaseSpeed} · 내구 {tpl.MaxHullHp} · 용적 {tpl.TotalCapacity} · 최소선원 {tpl.MinCrew} | {tpl.BasePrice:N0} G",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            });

            string tplId = tpl.Id;
            string portId = port.Id;
            AddActionButton(row, "건조 구매", () =>
            {
                ShipPurchaseResult res = ShipyardEngine.BuyShip(world, catalog, portId, tplId);
                _uiState.LastActionSucceeded = res.Success;
                _uiState.StatusMessage = res.Message;
                if (res.RequiresReplacement)
                {
                    _uiState.PendingReplaceTemplateId = tplId;
                }
                else if (res.Success)
                {
                    _uiState.PendingReplaceTemplateId = null;
                }
                _refreshAll();
            });
        }
    }

    private void BuildShipyardRefitTab(WorldState world, MasterDataCatalog catalog, VBoxContainer body)
    {
        AddShipSelectorRow(world, body);

        Ship? ship = world.PlayerFleet.Ships.FirstOrDefault(s => s.Id == _uiState.SelectedShipId);
        if (ship is null)
        {
            return;
        }

        ShipTemplateData? tpl = catalog.FindShip(ship.TemplateId);
        if (tpl is null)
        {
            return;
        }

        if (_uiState.RefitShipId != ship.Id)
        {
            _uiState.RefitShipId = ship.Id;
            _uiState.RefitCrew = ship.CabinCrewSlots;
            _uiState.RefitGuns = ship.CabinGunSlots;
            _uiState.RefitCargo = ship.CabinCargoSlots;
        }

        int sum = _uiState.RefitCrew + _uiState.RefitGuns + _uiState.RefitCargo;
        int remainingCap = Math.Max(0, ship.TotalCapacity - sum);
        int diff = Math.Abs(_uiState.RefitCrew - ship.CabinCrewSlots)
                 + Math.Abs(_uiState.RefitGuns - ship.CabinGunSlots)
                 + Math.Abs(_uiState.RefitCargo - ship.CabinCargoSlots);
        int estCost = diff == 0 ? 0 : Math.Max(100, diff * 10);

        body.AddChild(new Label
        {
            Text = $"대상: {ship.Name} ({tpl.NameKo}) | 용적 사용: {sum}/{ship.TotalCapacity} (남은 용적 {remainingCap}) | 최소 선원 {ship.MinCrew} (현재 {ship.CrewCount}) | 최대 포실 {tpl.MaxGunSlots} | 예상 비용: {estCost:N0} G",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        int minAllowedCrew = Math.Max(ship.MinCrew, ship.CrewCount);
        AddCabinStepper(body, "선원실", _uiState.RefitCrew,
            () => { _uiState.RefitCrew = Math.Max(minAllowedCrew, _uiState.RefitCrew - 5); _refreshAll(); },
            () => { _uiState.RefitCrew = Math.Min(ship.TotalCapacity - _uiState.RefitGuns - _uiState.RefitCargo, _uiState.RefitCrew + 5); _refreshAll(); },
            () => { _uiState.RefitCrew = Math.Max(minAllowedCrew, _uiState.RefitCrew - 1); _refreshAll(); },
            () => { _uiState.RefitCrew = Math.Min(ship.TotalCapacity - _uiState.RefitGuns - _uiState.RefitCargo, _uiState.RefitCrew + 1); _refreshAll(); });

        AddCabinStepper(body, "포실", _uiState.RefitGuns,
            () => { _uiState.RefitGuns = Math.Max(0, _uiState.RefitGuns - 5); _refreshAll(); },
            () => { _uiState.RefitGuns = Math.Min(Math.Min(tpl.MaxGunSlots, ship.TotalCapacity - _uiState.RefitCrew - _uiState.RefitCargo), _uiState.RefitGuns + 5); _refreshAll(); },
            () => { _uiState.RefitGuns = Math.Max(0, _uiState.RefitGuns - 1); _refreshAll(); },
            () => { _uiState.RefitGuns = Math.Min(Math.Min(tpl.MaxGunSlots, ship.TotalCapacity - _uiState.RefitCrew - _uiState.RefitCargo), _uiState.RefitGuns + 1); _refreshAll(); });

        AddCabinStepper(body, "적재창", _uiState.RefitCargo,
            () => { _uiState.RefitCargo = Math.Max(0, _uiState.RefitCargo - 5); _refreshAll(); },
            () => { _uiState.RefitCargo = Math.Min(ship.TotalCapacity - _uiState.RefitCrew - _uiState.RefitGuns, _uiState.RefitCargo + 5); _refreshAll(); },
            () => { _uiState.RefitCargo = Math.Max(0, _uiState.RefitCargo - 1); _refreshAll(); },
            () => { _uiState.RefitCargo = Math.Min(ship.TotalCapacity - _uiState.RefitCrew - _uiState.RefitGuns, _uiState.RefitCargo + 1); _refreshAll(); });

        var applyRow = new HBoxContainer();
        applyRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(applyRow);

        AddActionButton(applyRow, $"선실 개조 확정 (-{estCost:N0} G)", () =>
        {
            (bool ok, string msg) = ShipyardEngine.RefitCabins(
                world, catalog, ship.Id, _uiState.RefitCrew, _uiState.RefitGuns, _uiState.RefitCargo);
            _uiState.LastActionSucceeded = ok;
            _uiState.StatusMessage = msg;
            if (ok)
            {
                _uiState.RefitShipId = null;
            }
            _refreshAll();
        });

        if (remainingCap > 0)
        {
            AddActionButton(applyRow, $"남은 용적(+{remainingCap}) → 적재창", () =>
            {
                _uiState.RefitCargo += remainingCap;
                _refreshAll();
            });
        }

        AddActionButton(applyRow, "초기화", () =>
        {
            _uiState.RefitShipId = null;
            _refreshAll();
        });
    }

    private void BuildShipyardGearTab(
        WorldState world,
        MasterDataCatalog catalog,
        PortState port,
        VBoxContainer body)
    {
        AddActionButton(body, "함대 전체 선체 수리", () => RunAction(() => SurvivalEngine.RepairAtPort(world)));
        AddShipSelectorRow(world, body);

        Ship? ship = world.PlayerFleet.Ships.FirstOrDefault(s => s.Id == _uiState.SelectedShipId);
        if (ship is null)
        {
            return;
        }

        CannonData? equippedCannon = ShipyardEngine.FindCannon(catalog, ship.CannonTypeId);
        AddSectionHeader(body, $"대포 장착 (현재: {equippedCannon?.NameKo ?? ship.CannonTypeId} | 항구 공업도 {port.IndustryDev})");
        var cannonGrid = new GridContainer { Columns = 2 };
        cannonGrid.AddThemeConstantOverride("h_separation", 6);
        cannonGrid.AddThemeConstantOverride("v_separation", 6);
        body.AddChild(cannonGrid);

        foreach (CannonData cannon in ShipyardEngine.GetCannons(catalog))
        {
            bool equipped = string.Equals(equippedCannon?.Id ?? ship.CannonTypeId, cannon.Id, StringComparison.Ordinal);
            string cannonId = cannon.Id;
            string fireTag = cannon.SpecialEffect == "ignite" ? " · 화재" : string.Empty;
            AddRoleButton(
                cannonGrid,
                $"{cannon.NameKo} (사거리 {cannon.MinRange}~{cannon.MaxRange} · 위력 {cannon.BasePower}{fireTag} · {cannon.Price:N0}G · 공업{cannon.MinIndustryDev})",
                equipped,
                () => RunAction(() => ShipyardEngine.EquipCannon(world, catalog, port.Id, ship.Id, cannonId)));
        }

        AddSectionHeader(body, "선수상 장착");
        string currentFigName = string.IsNullOrWhiteSpace(ship.FigureheadId)
            ? "없음"
            : catalog.FindRelicOrFigurehead(ship.FigureheadId)?.NameKo ?? ship.FigureheadId;
        var figRow = new HFlowContainer();
        figRow.AddThemeConstantOverride("h_separation", 6);
        figRow.AddThemeConstantOverride("v_separation", 6);
        body.AddChild(figRow);
        figRow.AddChild(new Label { Text = $"현재 선수상: {currentFigName}" });
        if (!string.IsNullOrWhiteSpace(ship.FigureheadId))
        {
            AddActionButton(figRow, "해제", () => RunAction(() => ShipyardEngine.EquipFigurehead(world, catalog, ship.Id, null)));
        }
        foreach (string figId in world.OwnedFigureheadIds.ToList())
        {
            string idCopy = figId;
            string name = catalog.FindRelicOrFigurehead(idCopy)?.NameKo ?? idCopy;
            AddActionButton(figRow, $"{name} 장착", () => RunAction(() => ShipyardEngine.EquipFigurehead(world, catalog, ship.Id, idCopy)));
        }

        int shipIdx = world.PlayerFleet.Ships.IndexOf(ship);
        int maxRelics = shipIdx == 0 ? 2 : 1;
        AddSectionHeader(body, $"유물 슬롯 ({ship.RelicIds.Count}/{maxRelics}개)");
        var relicRow = new HFlowContainer();
        relicRow.AddThemeConstantOverride("h_separation", 6);
        relicRow.AddThemeConstantOverride("v_separation", 6);
        body.AddChild(relicRow);
        foreach (string eqRelicId in ship.RelicIds.ToList())
        {
            string idCopy = eqRelicId;
            string name = catalog.FindRelicOrFigurehead(idCopy)?.NameKo ?? idCopy;
            AddActionButton(relicRow, $"[해제] {name}", () => RunAction(() => ShipyardEngine.UnequipRelic(world, ship.Id, idCopy)));
        }
        foreach (string ownedRelicId in world.OwnedRelicIds.ToList())
        {
            string idCopy = ownedRelicId;
            string name = catalog.FindRelicOrFigurehead(idCopy)?.NameKo ?? idCopy;
            AddActionButton(relicRow, $"[탑재] {name}", () => RunAction(() => ShipyardEngine.EquipRelic(world, catalog, ship.Id, idCopy)));
        }
    }

    private void BuildMarketUi(
        WorldState world,
        MasterDataCatalog catalog,
        PortState port,
        VBoxContainer body,
        bool isBlackMarket)
    {
        double buyDisc = OfficerEngine.CalculatePurserBuyDiscount(world) * 100.0;
        double sellBon = OfficerEngine.CalculatePurserSellBonus(world) * 100.0;
        body.AddChild(new Label
        {
            Text = $"회계사 시세 보정: 매수 -{buyDisc:0.0}% / 매도 +{sellBon:0.0}% | 함대 적재창: {world.PlayerFleet.UsedCargoSpace}/{world.PlayerFleet.TotalCargoCapacity} (여유 {world.PlayerFleet.FreeCargoSpace})"
        });

        IReadOnlyList<MarketQuote> quotes = MarketEngine.GetPortMarketQuotes(world, catalog, port.Id, isBlackMarket);
        if (isBlackMarket)
        {
            quotes = quotes.Where(q => q.IsContraband || q.OwnedQuantity > 0).ToList();
        }

        foreach (MarketQuote q in quotes)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            body.AddChild(row);

            string tag = q.IsContraband ? "[밀수]" : (q.IsSpecialty ? "[특산]" : "      ");
            string trend = q.PriceTrendPercent >= 0 ? $"+{q.PriceTrendPercent}%" : $"{q.PriceTrendPercent}%";
            string ownedNote = q.OwnedQuantity > 0 ? $" | 보유 {q.OwnedQuantity}(평균 {q.AverageBuyPrice}G)" : string.Empty;

            row.AddChild(new Label
            {
                Text = $"{tag} {q.NameKo} ({trend}) | 매수 {q.BuyPrice}G · 매도 {q.SellPrice}G{ownedNote}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            });

            if (q.OwnedQuantity > 0)
            {
                int estProfit = (q.SellPrice - q.AverageBuyPrice) * q.OwnedQuantity;
                string sign = estProfit >= 0 ? "+" : "";
                var profitLbl = new Label { Text = $"({sign}{estProfit:N0}G)" };
                profitLbl.AddThemeColorOverride("font_color", estProfit >= 0
                    ? new Color(0.56f, 0.90f, 0.66f, 1f)
                    : new Color(0.98f, 0.52f, 0.48f, 1f));
                row.AddChild(profitLbl);
            }

            string goodId = q.GoodId;
            string portId = port.Id;
            int maxQty = MarketEngine.CalculateMaxBuyQuantity(world, q);
            AddActionButton(row, "+1", () => RunAction(() => MarketEngine.BuyGood(world, catalog, portId, goodId, 1, isBlackMarket)));
            AddActionButton(row, "+10", () => RunAction(() => MarketEngine.BuyGood(world, catalog, portId, goodId, 10, isBlackMarket)));
            var btnMax = new Button
            {
                Text = $"Max({maxQty})",
                Disabled = maxQty <= 0
            };
            btnMax.Pressed += () => RunAction(() => MarketEngine.BuyGood(world, catalog, portId, goodId, maxQty, isBlackMarket));
            row.AddChild(btnMax);

            if (q.OwnedQuantity > 0)
            {
                int ownedQty = q.OwnedQuantity;
                AddActionButton(row, "-1", () => RunAction(() => MarketEngine.SellGood(world, catalog, portId, goodId, 1, isBlackMarket)));
                AddActionButton(row, "전량매도", () => RunAction(() => MarketEngine.SellGood(world, catalog, portId, goodId, ownedQty, isBlackMarket)));
            }
        }
    }

    private void BuildTavernUi(
        WorldState world,
        MasterDataCatalog catalog,
        PortState port,
        VBoxContainer body)
    {
        EnsureValidSelectedShip(world);
        AddSectionHeader(body, "선원 모집 & 사기 관리");
        AddShipSelectorRow(world, body);

        Ship? selectedShip = world.PlayerFleet.Ships.FirstOrDefault(s => s.Id == _uiState.SelectedShipId);
        if (selectedShip is not null)
        {
            var crewRow = new HBoxContainer();
            crewRow.AddThemeConstantOverride("separation", 8);
            body.AddChild(crewRow);

            crewRow.AddChild(new Label
            {
                Text = $"{selectedShip.Name} 선원: {selectedShip.CrewCount}/{selectedShip.CabinCrewSlots} (사기 {world.PlayerFleet.Morale})",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            });

            string shipId = selectedShip.Id;
            AddActionButton(crewRow, "+5명 (50G)", () => RunAction(() => PortFacilityEngine.RecruitCrewForShip(world, shipId, 5)));
            AddActionButton(crewRow, "+10명 (100G)", () => RunAction(() => PortFacilityEngine.RecruitCrewForShip(world, shipId, 10)));
            AddActionButton(crewRow, "선원 회식 (200G)", () => RunAction(() => PortFacilityEngine.HostTavernFeast(world)));
        }

        AddSectionHeader(body, "항해사 영입 (영입 후 [Tab] 함대/항해사 창에서 직책 배정)");
        IReadOnlyList<OfficerData> candidates = OfficerEngine.GetRecruitableOfficersAtPort(world, catalog, port.Id);
        if (candidates.Count == 0)
        {
            body.AddChild(new Label { Text = "현재 이 술집에서 영입 가능한 새로운 항해사가 없습니다." });
        }
        else
        {
            foreach (OfficerData off in candidates)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                body.AddChild(row);

                string recRole = Officer.GetRoleLabelKo(Officer.ParseRole(off.RecommendedRole));
                string pers = Officer.FormatPersonalitiesKo(off.Personalities);
                row.AddChild(new Label
                {
                    Text = $"{off.NameKo} [{recRole}] | 항해 Lv.{off.NavLevel} · 전투 Lv.{off.CombatLevel} | 조타 {off.Stats.Helm} 측량 {off.Stats.Survey} 협상 {off.Stats.Negotiate} 포술 {off.Stats.Gunnery} 지휘 {off.Stats.Leadership} | 성격: {pers} | 월급 {off.MonthlySalary}G",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                });

                string offId = off.Id;
                AddActionButton(row, $"영입 ({off.RecruitCost}G)", () => RunAction(() => OfficerEngine.RecruitOfficer(world, catalog, offId)));
            }
        }

        AddSectionHeader(body, "술집 소문");
        foreach (string rumor in PortFacilityEngine.GetTavernRumors(world, port.Id))
        {
            body.AddChild(new Label
            {
                Text = rumor,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        }
    }

    private void BuildInnUi(WorldState world, VBoxContainer body)
    {
        bool isNight = PortTimeRules.IsNight(world.Clock.Hour);
        body.AddChild(new Label
        {
            Text = $"현재 시각: {world.Clock.FormattedDate} ({PortTimeRules.GetPhaseLabelKo(world.Clock.Hour)}) | 선원 사기 {world.PlayerFleet.Morale} | 괴혈병: {(world.PlayerFleet.HasScurvy ? "발병" : "없음")}"
        });

        var actRow = new HBoxContainer();
        actRow.AddThemeConstantOverride("separation", 8);
        body.AddChild(actRow);

        AddActionButton(actRow, "아침까지 휴식 (100G)", () => RunAction(() => PortFacilityEngine.RestUntilMorning(world)));
        AddActionButton(actRow, isNight ? "낮(08:00)으로 시간 보내기" : "밤(21:00)으로 시간 보내기",
            () => RunAction(() => PortFacilityEngine.AdvanceToOppositeTimeOfDay(world)));

        AddSectionHeader(body, "수동 저장 및 불러오기");
        for (int slot = 1; slot <= 3; slot++)
        {
            int s = slot;
            string file = $"port_slot_{s}.json";
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            body.AddChild(row);

            row.AddChild(new Label { Text = $"항해 일지 슬롯 {s}", CustomMinimumSize = new Vector2(140, 0) });
            AddActionButton(row, "저장하기", () =>
            {
                _uiState.LastActionSucceeded = true;
                _uiState.StatusMessage = _session.SaveToUserSlot(file);
                _refreshAll();
            });
            AddActionButton(row, "불러오기", () =>
            {
                bool ok = _session.TryLoadFromUserSlot(file, out string loadMsg);
                _uiState.LastActionSucceeded = ok;
                _uiState.StatusMessage = loadMsg;
                if (ok)
                {
                    _onSaveLoaded();
                }
                else
                {
                    _refreshAll();
                }
            });
        }
    }

    private void BuildBankUi(WorldState world, VBoxContainer body)
    {
        body.AddChild(new Label
        {
            Text = $"소지금: {world.Gold:N0} G | 은행 예금: {world.BankDeposit:N0} G (월 이자 1%) | 채무: {world.Debt:N0} G (대출 한도 {PortFacilityEngine.MaxBankLoan:N0} G)"
        });

        var row1 = new HBoxContainer();
        row1.AddThemeConstantOverride("separation", 8);
        body.AddChild(row1);
        AddActionButton(row1, "예금 +500G", () => RunAction(() => PortFacilityEngine.DepositGold(world, 500)));
        AddActionButton(row1, "예금 +2000G", () => RunAction(() => PortFacilityEngine.DepositGold(world, 2000)));
        AddActionButton(row1, "출금 500G", () => RunAction(() => PortFacilityEngine.WithdrawGold(world, 500)));
        AddActionButton(row1, "전액 출금", () => RunAction(() => PortFacilityEngine.WithdrawGold(world, world.BankDeposit)));

        var row2 = new HBoxContainer();
        row2.AddThemeConstantOverride("separation", 8);
        body.AddChild(row2);
        AddActionButton(row2, "대출 +1000G", () => RunAction(() => PortFacilityEngine.TakeLoan(world, 1000)));
        AddActionButton(row2, "채무 상환 500G", () => RunAction(() => PortFacilityEngine.RepayDebt(world, 500)));
        AddActionButton(row2, "채무 전액 상환", () => RunAction(() => PortFacilityEngine.RepayDebt(world, world.Debt)));
    }

    private void BuildGuildUi(WorldState world, MasterDataCatalog catalog, PortState port, VBoxContainer body)
    {
        int unreported = Math.Max(0, world.ExploredTileIndices.Count - world.LastReportedExploredTiles);
        AddActionButton(body, $"항해도 미보고 해역 정산 ({unreported}타일 → +{unreported * 3:N0} G)",
            () => RunAction(() => PortFacilityEngine.ReportChartExploration(world)));

        AddSectionHeader(body, $"수주 중인 의뢰 ({world.ActiveContracts.Count}/{PortFacilityEngine.MaxActiveContracts})");
        if (world.ActiveContracts.Count == 0)
        {
            body.AddChild(new Label { Text = "현재 진행 중인 길드 의뢰가 없습니다." });
        }
        else
        {
            foreach (GuildContract c in world.ActiveContracts.ToList())
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                body.AddChild(row);

                int owned = world.PlayerFleet.GetCargoQuantity(c.RequiredGoodId);
                bool atTarget = string.Equals(c.TargetPortId, port.Id, StringComparison.Ordinal);
                int daysLeft = Math.Max(0, c.DeadlineDayStamp - world.Clock.DayStamp);
                row.AddChild(new Label
                {
                    Text = $"{c.TitleKo} | 보수 {c.RewardGold:N0}G | 기한 D-{daysLeft} | 납품 {owned}/{c.RequiredQuantity} {(atTarget ? "[도착!]" : "")}",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
                });

                string cid = c.ContractId;
                AddActionButton(row, "완료 보고", () => RunAction(() => PortFacilityEngine.CompleteContract(world, port.Id, cid)));
            }
        }

        AddSectionHeader(body, $"{port.NameKo} 길드 의뢰 게시판");
        foreach (GuildContract c in PortFacilityEngine.GeneratePortContracts(world, catalog, port.Id))
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            body.AddChild(row);

            row.AddChild(new Label
            {
                Text = $"{c.TitleKo} | 보수 {c.RewardGold:N0}G · 항해Exp +{c.RewardNavExp}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            });

            bool alreadyAccepted = world.ActiveContracts.Any(
                a => string.Equals(a.ContractId, c.ContractId, StringComparison.Ordinal));
            if (alreadyAccepted)
            {
                row.AddChild(new Button { Text = "수주중", Disabled = true });
            }
            else
            {
                GuildContract contractCopy = c;
                AddActionButton(row, "수주", () => RunAction(() => PortFacilityEngine.AcceptContract(world, contractCopy)));
            }
        }
    }

    private void BuildPalaceUi(WorldState world, PortState port, VBoxContainer body)
    {
        var faction = world.Factions.FirstOrDefault(f => string.Equals(f.Id, port.OwnerFactionId, StringComparison.Ordinal));
        string factionName = faction?.NameKo ?? port.OwnerFactionId;
        int relation = faction?.RelationScore ?? 0;

        body.AddChild(new Label
        {
            Text = $"지배 세력: {factionName} (우호도 {relation:+0;-0;0})\n" +
                   $"상업 발전도: {port.CommerceDev}/100 · 공업 발전도: {port.IndustryDev}/100 · 요새 수준: {port.FortLevel}",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        body.AddChild(row);

        AddActionButton(row, "상업 투자 (500G → 상업도 +3)",
            () => RunAction(() => PortFacilityEngine.InvestInPort(world, port.Id, investCommerce: true)));
        AddActionButton(row, "공업 투자 (500G → 공업도 +3)",
            () => RunAction(() => PortFacilityEngine.InvestInPort(world, port.Id, investCommerce: false)));
    }

    private void BuildShopUi(WorldState world, MasterDataCatalog catalog, VBoxContainer body, bool isBlackMarket)
    {
        AddSectionHeader(body, isBlackMarket ? "특수 탄약 · 금지된 유물 · 희귀 선수상" : "항해 도구 · 수호 선수상 · 성유물");
        foreach (ShopItemOffer offer in PortFacilityEngine.GetShopOffers(world, catalog, isBlackMarket))
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            body.AddChild(row);

            row.AddChild(new Label
            {
                Text = $"{offer.NameKo} ({offer.Price:N0} G) — {offer.Description}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });

            string itemId = offer.Id;
            AddActionButton(row, "구매", () => RunAction(() => PortFacilityEngine.BuyShopItem(world, catalog, itemId, isBlackMarket)));
        }
    }

    private void BuildBlackMarketUi(WorldState world, MasterDataCatalog catalog, PortState port, VBoxContainer body)
    {
        body.AddChild(new Label
        {
            Text = $"야간 비밀 거래소 — 특수 탄약·금기 유물·밀수 교역품 (보유 은포탄 {world.PlayerFleet.AmmoSilver} · 화전 {world.PlayerFleet.AmmoFireArrow} · 작살 {world.PlayerFleet.AmmoHarpoon})",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        BuildShopUi(world, catalog, body, isBlackMarket: true);
        AddSectionHeader(body, "밀수 교역품 거래");
        BuildMarketUi(world, catalog, port, body, isBlackMarket: true);
    }

    private void EnsureValidSelectedShip(WorldState world)
    {
        if (world.PlayerFleet.Ships.Count == 0)
        {
            _uiState.SelectedShipId = null;
            return;
        }

        if (string.IsNullOrWhiteSpace(_uiState.SelectedShipId) ||
            !world.PlayerFleet.Ships.Any(s => string.Equals(s.Id, _uiState.SelectedShipId, StringComparison.Ordinal)))
        {
            _uiState.SelectedShipId = world.PlayerFleet.Ships[0].Id;
        }
    }

    private void AddShipSelectorRow(WorldState world, VBoxContainer body)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        body.AddChild(row);

        for (int i = 0; i < world.PlayerFleet.Ships.Count; i++)
        {
            Ship ship = world.PlayerFleet.Ships[i];
            string shipId = ship.Id;
            bool selected = string.Equals(_uiState.SelectedShipId, shipId, StringComparison.Ordinal);
            AddRoleButton(row, $"{i + 1}. {ship.Name}", selected, () =>
            {
                _uiState.SelectedShipId = shipId;
                _uiState.RefitShipId = null;
                _refreshAll();
            });
        }
    }

    private static void AddCabinStepper(
        VBoxContainer body,
        string label,
        int value,
        Action onMinus5,
        Action onPlus5,
        Action onMinus1,
        Action onPlus1)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        body.AddChild(row);

        row.AddChild(new Label { Text = $"{label}: {value}", CustomMinimumSize = new Vector2(120, 0) });
        AddActionButton(row, "-5", onMinus5);
        AddActionButton(row, "-1", onMinus1);
        AddActionButton(row, "+1", onPlus1);
        AddActionButton(row, "+5", onPlus5);
    }

    private void RunAction(Func<(bool Success, string Message)> action)
    {
        (bool ok, string msg) = action();
        _uiState.LastActionSucceeded = ok;
        _uiState.StatusMessage = msg;
        _refreshAll();
    }

    private static void AddSectionHeader(VBoxContainer container, string text)
    {
        var lbl = new Label { Text = $"■ {text}" };
        lbl.AddThemeColorOverride("font_color", new Color(0.95f, 0.84f, 0.57f, 1f));
        container.AddChild(lbl);
    }

    private static void AddActionButton(Control parent, string text, Action onPressed)
    {
        var btn = new Button { Text = text };
        btn.Pressed += onPressed;
        parent.AddChild(btn);
    }

    private static void AddRoleButton(Control parent, string text, bool active, Action onPressed)
    {
        var btn = new Button { Text = active ? $"[{text}]" : text };
        if (active)
        {
            btn.AddThemeColorOverride("font_color", new Color(0.98f, 0.88f, 0.48f, 1f));
        }
        btn.Pressed += onPressed;
        parent.AddChild(btn);
    }

    private static void ClearChildren(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
