using EdgeOfTheChart.SimulationCore.Economy;
using EdgeOfTheChart.SimulationCore.Fleet;
using EdgeOfTheChart.SimulationCore.Port;
using EdgeOfTheChart.SimulationCore.Routing;
using EdgeOfTheChart.SimulationCore.World;
using Godot;

namespace EdgeOfTheChart.Godot.Port;

public partial class PortSceneController : Node2D
{
    private const double WalkTilesPerSecond = 4.6;
    private const double WalkSecondsPerGameHour = 8.0;

    private GameSession? _session;
    private SceneRouter? _router;
    private PortMapGrid? _portMap;
    private PortState? _portState;
    private PortFacilityUiBuilder? _uiBuilder;
    private readonly PortUiState _uiState = new();

    private bool _nodesReady;
    private bool _portBuilt;
    private double _playerX;
    private double _playerY;
    private double _walkHourAccumulator;
    private double _walkAnimTimer;
    private double _toastTimer;
    private int _lastSyncedHour = -1;

    private TileMapLayer _portTileMap = null!;
    private Node2D _propsRoot = null!;
    private Node2D _lightsRoot = null!;
    private Node2D _npcsRoot = null!;
    private Sprite2D _playerSprite = null!;
    private Camera2D _camera = null!;
    private CanvasModulate _dayNightModulate = null!;

    private Label _lblPortHeader = null!;
    private Label _lblTimeBadge = null!;
    private Label _lblResources = null!;
    private Label _lblInteractionPrompt = null!;
    private Label _lblToast = null!;

    private PanelContainer _facilityModal = null!;
    private Label _lblFacilityTitle = null!;
    private Label _lblFacilityStatus = null!;
    private HBoxContainer _facilitySubTabs = null!;
    private ScrollContainer _facilityScroll = null!;
    private VBoxContainer _facilityBody = null!;

    private PanelContainer _officerModal = null!;
    private Label _lblOfficerBonusSummary = null!;
    private ScrollContainer _officerScroll = null!;
    private VBoxContainer _officerManageBody = null!;

    private PanelContainer _departureWarningModal = null!;
    private Label _lblDepartureWarnings = null!;

    private readonly List<PointLight2D> _streetLights = new();
    private readonly Dictionary<string, Node2D> _npcVisuals = new();
    private readonly List<(PortFacilityPortal Portal, Label Label)> _portalSignLabels = new();
    private readonly Queue<(double X, double Y)> _clickPath = new();
    private bool _pendingClickInteract;

    private ImageTexture _playerIdleTex = null!;
    private ImageTexture _playerStepATex = null!;
    private ImageTexture _playerStepBTex = null!;
    private Sprite2D _clickMarker = null!;
    private Label _interactBadge = null!;

    public override void _Ready()
    {
        _portTileMap = GetNode<TileMapLayer>("PortTileMap");
        _propsRoot = GetNode<Node2D>("PropsRoot");
        _lightsRoot = GetNode<Node2D>("LightsRoot");
        _npcsRoot = GetNode<Node2D>("NpcsRoot");
        _playerSprite = GetNode<Sprite2D>("PlayerSprite");
        _camera = GetNode<Camera2D>("PlayerSprite/Camera2D");
        _dayNightModulate = GetNode<CanvasModulate>("DayNightModulate");

        _lblPortHeader = GetNode<Label>("%LblPortHeader");
        _lblTimeBadge = GetNode<Label>("%LblTimeBadge");
        _lblResources = GetNode<Label>("%LblResources");
        _lblInteractionPrompt = GetNode<Label>("%LblInteractionPrompt");
        _lblToast = GetNode<Label>("%LblToast");

        _facilityModal = GetNode<PanelContainer>("%FacilityModal");
        _lblFacilityTitle = GetNode<Label>("%LblFacilityTitle");
        _lblFacilityStatus = GetNode<Label>("%LblFacilityStatus");
        _facilitySubTabs = GetNode<HBoxContainer>("%FacilitySubTabs");
        _facilityScroll = GetNode<ScrollContainer>("%FacilityScroll");
        _facilityBody = GetNode<VBoxContainer>("%FacilityBody");

        _officerModal = GetNode<PanelContainer>("%OfficerManageModal");
        _lblOfficerBonusSummary = GetNode<Label>("%LblOfficerBonusSummary");
        _officerScroll = GetNode<ScrollContainer>("%OfficerScroll");
        _officerManageBody = GetNode<VBoxContainer>("%OfficerManageBody");

        _departureWarningModal = GetNode<PanelContainer>("%DepartureWarningModal");
        _lblDepartureWarnings = GetNode<Label>("%LblDepartureWarnings");

        GetNode<Button>("%BtnCloseFacility").Pressed += CloseFacilityModal;
        GetNode<Button>("%BtnOpenOfficers").Pressed += ToggleOfficerModal;
        GetNode<Button>("%BtnCloseOfficers").Pressed += CloseOfficerModal;
        GetNode<Button>("%BtnDepartQuick").Pressed += RequestDepartToWorldMap;
        GetNode<Button>("%BtnConfirmDepart").Pressed += ExecuteDepartToWorldMap;
        GetNode<Button>("%BtnCancelDepart").Pressed += CloseDepartureWarningModal;
        GetNode<Button>("%BtnBackTitle").Pressed += () => _router?.NavigateTo(GameSceneId.Title);

        (_playerIdleTex, _playerStepATex, _playerStepBTex) = ProceduralPortAtlas.BuildPlayerWalkFrames();
        _playerSprite.Texture = _playerIdleTex;
        _playerSprite.ZIndex = 10;

        var shadow = new Sprite2D
        {
            Texture = ProceduralPortAtlas.BuildShadowTexture(),
            ZIndex = -1
        };
        _playerSprite.AddChild(shadow);

        _clickMarker = new Sprite2D
        {
            Texture = ProceduralPortAtlas.BuildClickMarkerTexture(),
            ZIndex = 1,
            Visible = false
        };
        AddChild(_clickMarker);

        _interactBadge = new Label
        {
            Text = "[E]",
            ZIndex = 20,
            Visible = false
        };
        _interactBadge.AddThemeFontSizeOverride("font_size", 11);
        _interactBadge.AddThemeColorOverride("font_color", new Color(1.0f, 0.92f, 0.45f, 1f));
        _interactBadge.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.08f, 0.14f, 1f));
        _interactBadge.AddThemeConstantOverride("outline_size", 3);
        AddChild(_interactBadge);

        _nodesReady = true;

        if (_session is not null)
        {
            InitializePortPresentation();
        }
        else
        {
            CallDeferred(nameof(EnsureStandaloneInitialized));
        }
    }

    public void Bind(GameSession session, SceneRouter router)
    {
        _session = session;
        _router = router;
        if (_nodesReady && !_portBuilt)
        {
            InitializePortPresentation();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_portBuilt || _session?.CurrentWorld is not { } world)
        {
            return;
        }

        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            if (!_facilityModal.Visible && !_officerModal.Visible && !_departureWarningModal.Visible && _portMap is not null)
            {
                Vector2 worldPos = GetGlobalMousePosition();
                int tx = (int)Math.Floor(worldPos.X / ProceduralPortAtlas.TileSize);
                int ty = (int)Math.Floor(worldPos.Y / ProceduralPortAtlas.TileSize);
                if (tx >= 0 && tx < _portMap.Width && ty >= 0 && ty < _portMap.Height)
                {
                    IReadOnlyList<(double X, double Y)> path = _portMap.FindPath(_playerX, _playerY, tx, ty);
                    _clickPath.Clear();
                    foreach ((double px, double py) in path)
                    {
                        _clickPath.Enqueue((px, py));
                    }

                    if (_clickPath.Count > 0)
                    {
                        (double gx, double gy) = path[^1];
                        _clickMarker.Position = new Vector2(
                            (float)(gx * ProceduralPortAtlas.TileSize),
                            (float)(gy * ProceduralPortAtlas.TileSize));
                        _clickMarker.Visible = true;
                        _pendingClickInteract = IsInteractiveTargetNearTile(_portMap, tx, ty, world.Clock.Hour);
                        GetViewport().SetInputAsHandled();
                    }
                    else
                    {
                        _clickMarker.Visible = false;
                        _pendingClickInteract = false;
                    }
                }
            }
            return;
        }

        if (@event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        if (keyEvent.Keycode == Key.Escape)
        {
            if (_departureWarningModal.Visible)
            {
                CloseDepartureWarningModal();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_facilityModal.Visible)
            {
                CloseFacilityModal();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_officerModal.Visible)
            {
                CloseOfficerModal();
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (_departureWarningModal.Visible)
        {
            return;
        }

        if (keyEvent.Keycode == Key.Tab)
        {
            ToggleOfficerModal();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_facilityModal.Visible || _officerModal.Visible)
        {
            return;
        }

        if (keyEvent.Keycode == Key.E)
        {
            TryInteractAtCurrentPosition(world);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        if (!_portBuilt || _session?.CurrentWorld is not { } world || _portMap is null)
        {
            return;
        }

        if (_toastTimer > 0.0)
        {
            _toastTimer -= delta;
            if (_toastTimer <= 0.0)
            {
                _lblToast.Text = "WASD/방향키 또는 클릭 도보 · E 상호작용 · Tab 함대/항해사 · Esc 닫기";
            }
        }

        if (_facilityModal.Visible || _officerModal.Visible || _departureWarningModal.Visible)
        {
            UpdateWalkVisuals(Vector2.Zero, false, delta);
            return;
        }

        Vector2 keyDir = ReadMovementVector();
        Vector2 moveDir = keyDir;
        bool movedThisFrame = false;

        if (keyDir.LengthSquared() > 0.001f)
        {
            if (_clickPath.Count > 0 || _clickMarker.Visible)
            {
                _clickPath.Clear();
                _clickMarker.Visible = false;
                _pendingClickInteract = false;
            }

            double step = WalkTilesPerSecond * delta;
            movedThisFrame = _portMap.TryMovePlayer(
                _playerX,
                _playerY,
                keyDir.X * step,
                keyDir.Y * step,
                out double nextX,
                out double nextY);

            if (movedThisFrame)
            {
                _playerX = nextX;
                _playerY = nextY;
            }
        }
        else if (_clickPath.Count > 0)
        {
            (double targetX, double targetY) = _clickPath.Peek();
            double dx = targetX - _playerX;
            double dy = targetY - _playerY;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            double step = WalkTilesPerSecond * delta;

            if (dist <= Math.Max(0.08, step))
            {
                _playerX = targetX;
                _playerY = targetY;
                _clickPath.Dequeue();
                movedThisFrame = true;
                if (dist > 1e-4)
                {
                    moveDir = new Vector2((float)(dx / dist), (float)(dy / dist));
                }
            }
            else
            {
                moveDir = new Vector2((float)(dx / dist), (float)(dy / dist));
                movedThisFrame = _portMap.TryMovePlayer(
                    _playerX,
                    _playerY,
                    moveDir.X * step,
                    moveDir.Y * step,
                    out double nextX,
                    out double nextY);

                if (movedThisFrame)
                {
                    _playerX = nextX;
                    _playerY = nextY;
                }
                else
                {
                    _clickPath.Clear();
                    _clickMarker.Visible = false;
                    _pendingClickInteract = false;
                }
            }

            if (_clickPath.Count == 0)
            {
                _clickMarker.Visible = false;
                if (_pendingClickInteract)
                {
                    _pendingClickInteract = false;
                    SyncPlayerTransform();
                    UpdateWalkVisuals(Vector2.Zero, false, delta);
                    UpdateInteractionPrompt(world);
                    TryInteractAtCurrentPosition(world);
                    return;
                }
            }
        }

        if (movedThisFrame)
        {
            SyncPlayerTransform();
            _walkHourAccumulator += delta;
            if (_walkHourAccumulator >= WalkSecondsPerGameHour)
            {
                _walkHourAccumulator -= WalkSecondsPerGameHour;
                world.Clock.AdvanceHours(1);
                IReadOnlyList<string> timeEvents = WorldTimeSettlement.ProcessPendingEvents(world);
                SyncDayNightPresentation(world);
                if (timeEvents.Count > 0)
                {
                    ShowToast(string.Join(" | ", timeEvents));
                    if (_portState is not null)
                    {
                        RefreshTopHud(world, _portState);
                    }
                }
            }
        }

        UpdateWalkVisuals(moveDir, movedThisFrame, delta);
        UpdateInteractionPrompt(world);
    }

    private void EnsureStandaloneInitialized()
    {
        if (_session is not null)
        {
            return;
        }

        var session = new GameSession();
        session.Name = "StandalonePortSession";
        AddChild(session);
        session.InitializeNewSession("hero_diego");
        if (session.CurrentWorld is not null)
        {
            session.CurrentWorld.CurrentPortId ??= "port_lisbon";
        }
        _session = session;
        InitializePortPresentation();
    }

    private void InitializePortPresentation()
    {
        if (_session?.CurrentWorld is not { } world)
        {
            return;
        }

        string portId = string.IsNullOrWhiteSpace(world.CurrentPortId) ? "port_lisbon" : world.CurrentPortId;
        PortState? port = world.Ports.FirstOrDefault(p => string.Equals(p.Id, portId, StringComparison.Ordinal))
            ?? world.Ports.FirstOrDefault();
        if (port is null)
        {
            return;
        }

        world.CurrentPortId = port.Id;
        _portState = port;
        _portMap = PortMapBuilder.Build(port);
        _playerX = _portMap.SpawnX;
        _playerY = _portMap.SpawnY;
        _clickPath.Clear();
        _clickMarker.Visible = false;
        _pendingClickInteract = false;

        _uiBuilder = new PortFacilityUiBuilder(
            _session,
            _uiState,
            RefreshAllUi,
            CloseFacilityModal,
            RequestDepartToWorldMap,
            OnSaveLoaded);

        TileSet tileSet = ProceduralPortAtlas.BuildPortTileSet(port.Culture);
        _portTileMap.TileSet = tileSet;
        _portTileMap.Clear();

        for (int y = 0; y < _portMap.Height; y++)
        {
            for (int x = 0; x < _portMap.Width; x++)
            {
                int col = ProceduralPortAtlas.ToAtlasIndex(_portMap.GetTile(x, y));
                _portTileMap.SetCell(new Vector2I(x, y), 0, new Vector2I(col, 0));
            }
        }

        BuildPortalAndLandmarkLabels(_portMap);
        BuildStreetLights(_portMap);
        BuildNpcVisuals(_portMap);

        _camera.LimitLeft = 0;
        _camera.LimitTop = 0;
        _camera.LimitRight = _portMap.Width * ProceduralPortAtlas.TileSize;
        _camera.LimitBottom = _portMap.Height * ProceduralPortAtlas.TileSize;

        SyncPlayerTransform();
        _portBuilt = true;
        _lastSyncedHour = -1;
        RefreshAllUi();
    }

    private void BuildPortalAndLandmarkLabels(PortMapGrid map)
    {
        foreach (Node child in _propsRoot.GetChildren())
        {
            child.QueueFree();
        }
        _portalSignLabels.Clear();

        foreach (PortFacilityPortal portal in map.Portals)
        {
            var lbl = new Label
            {
                Text = PortTimeRules.GetFacilityNameKo(portal.FacilityId),
                Position = new Vector2(
                    portal.DoorX * ProceduralPortAtlas.TileSize - 16,
                    portal.DoorY * ProceduralPortAtlas.TileSize - 26)
            };
            lbl.AddThemeFontSizeOverride("font_size", 11);
            lbl.AddThemeColorOverride("font_color", new Color(0.98f, 0.90f, 0.64f, 1f));
            lbl.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.08f, 0.14f, 1f));
            lbl.AddThemeConstantOverride("outline_size", 3);
            _propsRoot.AddChild(lbl);
            _portalSignLabels.Add((portal, lbl));
        }

        foreach (PortLandmark lm in map.Landmarks)
        {
            var lbl = new Label
            {
                Text = $"◆ {lm.LabelKo}",
                Position = new Vector2(
                    lm.TileX * ProceduralPortAtlas.TileSize - 24,
                    lm.TileY * ProceduralPortAtlas.TileSize - 22)
            };
            lbl.AddThemeFontSizeOverride("font_size", 11);
            lbl.AddThemeColorOverride("font_color", new Color(0.75f, 0.94f, 1.0f, 1f));
            lbl.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.08f, 0.14f, 1f));
            lbl.AddThemeConstantOverride("outline_size", 3);
            _propsRoot.AddChild(lbl);
        }
    }

    private void BuildStreetLights(PortMapGrid map)
    {
        foreach (Node child in _lightsRoot.GetChildren())
        {
            child.QueueFree();
        }
        _streetLights.Clear();

        ImageTexture lightTex = ProceduralPortAtlas.BuildRadialLightTexture(128);
        foreach ((int lx, int ly) in map.LampPositions)
        {
            var light = new PointLight2D
            {
                Texture = lightTex,
                Color = new Color(1.0f, 0.78f, 0.42f, 1.0f),
                Energy = 1.25f,
                TextureScale = 1.8f,
                Position = new Vector2(
                    (lx + 0.5f) * ProceduralPortAtlas.TileSize,
                    (ly + 0.35f) * ProceduralPortAtlas.TileSize),
                Enabled = false
            };
            _lightsRoot.AddChild(light);
            _streetLights.Add(light);
        }
    }

    private void BuildNpcVisuals(PortMapGrid map)
    {
        foreach (Node child in _npcsRoot.GetChildren())
        {
            child.QueueFree();
        }
        _npcVisuals.Clear();

        ImageTexture shadowTex = ProceduralPortAtlas.BuildShadowTexture();
        foreach (PortNpcDefinition npc in map.Npcs)
        {
            var holder = new Node2D
            {
                ZIndex = 9,
                Position = new Vector2(
                    (npc.TileX + 0.5f) * ProceduralPortAtlas.TileSize,
                    (npc.TileY + 0.5f) * ProceduralPortAtlas.TileSize)
            };

            var npcShadow = new Sprite2D
            {
                Texture = shadowTex,
                ZIndex = -1
            };
            holder.AddChild(npcShadow);

            var sprite = new Sprite2D
            {
                Texture = ProceduralPortAtlas.BuildNpcTexture(npc.RoleTag)
            };
            holder.AddChild(sprite);

            var nameLbl = new Label
            {
                Text = npc.NameKo,
                Position = new Vector2(-34, -28)
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 10);
            nameLbl.AddThemeColorOverride("font_color", npc.RoleTag == "black_market"
                ? new Color(1.0f, 0.55f, 0.55f, 1f)
                : new Color(0.90f, 0.96f, 0.82f, 1f));
            nameLbl.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.08f, 0.14f, 1f));
            nameLbl.AddThemeConstantOverride("outline_size", 3);
            holder.AddChild(nameLbl);

            _npcsRoot.AddChild(holder);
            _npcVisuals[npc.Id] = holder;
        }
    }

    private void SyncPlayerTransform()
    {
        _playerSprite.Position = new Vector2(
            (float)(_playerX * ProceduralPortAtlas.TileSize),
            (float)(_playerY * ProceduralPortAtlas.TileSize));
    }

    private void RefreshAllUi()
    {
        if (_session?.CurrentWorld is not { } world || _portState is null)
        {
            return;
        }

        int prevFacilityScroll = _uiState.ResetScrollRequested ? 0 : _facilityScroll.ScrollVertical;
        int prevOfficerScroll = _officerScroll.ScrollVertical;
        _uiState.ResetScrollRequested = false;

        SyncDayNightPresentation(world);
        RefreshTopHud(world, _portState);
        UpdateInteractionPrompt(world);

        if (_facilityModal.Visible && _uiBuilder is not null)
        {
            _uiBuilder.BuildFacilityContent(
                _lblFacilityTitle,
                _lblFacilityStatus,
                _facilitySubTabs,
                _facilityBody);
        }

        if (_officerModal.Visible && _uiBuilder is not null)
        {
            _uiBuilder.BuildOfficerManageContent(_lblOfficerBonusSummary, _officerManageBody);
        }

        CallDeferred(nameof(RestoreScrollPositions), prevFacilityScroll, prevOfficerScroll);
    }

    private void RestoreScrollPositions(int facilityScroll, int officerScroll)
    {
        if (_facilityModal.Visible)
        {
            _facilityScroll.ScrollVertical = facilityScroll;
        }

        if (_officerModal.Visible)
        {
            _officerScroll.ScrollVertical = officerScroll;
        }
    }

    private void SyncDayNightPresentation(WorldState world)
    {
        int hour = world.Clock.Hour;
        DayPhase phase = PortTimeRules.GetPhase(hour);

        _dayNightModulate.Color = phase switch
        {
            DayPhase.Dawn => new Color(0.96f, 0.84f, 0.76f, 1f),
            DayPhase.Day => Colors.White,
            DayPhase.Dusk => new Color(0.92f, 0.68f, 0.52f, 1f),
            DayPhase.Night => new Color(0.24f, 0.28f, 0.44f, 1f),
            _ => Colors.White
        };

        bool isNight = phase == DayPhase.Night;
        bool lightsOn = phase is DayPhase.Night or DayPhase.Dusk;
        foreach (PointLight2D light in _streetLights)
        {
            light.Enabled = lightsOn;
        }

        foreach ((PortFacilityPortal portal, Label signLbl) in _portalSignLabels)
        {
            bool open = PortTimeRules.IsFacilityOpen(portal.FacilityId, hour);
            string baseName = PortTimeRules.GetFacilityNameKo(portal.FacilityId);
            signLbl.Text = open ? baseName : $"{baseName} [휴업]";
            signLbl.AddThemeColorOverride("font_color", open
                ? new Color(0.98f, 0.90f, 0.64f, 1f)
                : new Color(0.58f, 0.60f, 0.66f, 0.78f));
        }

        if (_portMap is not null)
        {
            foreach (PortNpcDefinition npc in _portMap.Npcs)
            {
                if (_npcVisuals.TryGetValue(npc.Id, out Node2D? node))
                {
                    node.Visible = npc.IsVisibleAt(hour);
                }
            }
        }

        _lblTimeBadge.Text = isNight
            ? $"{world.Clock.FormattedDate} [밤 · 암시장 개방]"
            : $"{world.Clock.FormattedDate} [{PortTimeRules.GetPhaseLabelKo(hour)}]";
        _lblTimeBadge.AddThemeColorOverride("font_color", isNight
            ? new Color(0.96f, 0.58f, 0.58f, 1f)
            : new Color(0.95f, 0.88f, 0.62f, 1f));

        if (_lastSyncedHour != hour)
        {
            _lastSyncedHour = hour;
        }
    }

    private void RefreshTopHud(WorldState world, PortState port)
    {
        string cultureKo = port.Culture switch
        {
            "iberia" => "이베리아",
            "mediterranean" => "지중해",
            "islamic" => "이슬람",
            "north_europe" => "북유럽",
            "east_asia" => "동아시아",
            _ => port.Culture
        };

        _lblPortHeader.Text = $"{port.NameKo} ({cultureKo} · {_portMap?.LayoutStyle})";
        _lblResources.Text =
            $"금화 {world.Gold:N0}G · 예금 {world.BankDeposit:N0}G · 채무 {world.Debt:N0}G · " +
            $"함대 {world.PlayerFleet.Ships.Count}/{Fleet.MaxShips} · 적재 {world.PlayerFleet.UsedCargoSpace}/{world.PlayerFleet.TotalCargoCapacity}";
    }

    private void UpdateInteractionPrompt(WorldState world)
    {
        if (_portMap is null)
        {
            return;
        }

        PortInteractionTarget? target = _portMap.FindNearbyInteraction(_playerX, _playerY, world.Clock.Hour);
        if (target is null)
        {
            _lblInteractionPrompt.Text = "이동하여 항구 시설 입구나 주민에게 다가가세요.";
            _interactBadge.Visible = false;
            return;
        }

        if (target.IsNpc && target.Npc is { } npc)
        {
            _lblInteractionPrompt.Text = target.FacilityId is not null
                ? $"[E] {target.LabelKo} 대화 / 거래"
                : $"[E] {target.LabelKo} 대화";
            _interactBadge.Text = "[E]";
            _interactBadge.AddThemeColorOverride("font_color", new Color(0.65f, 0.96f, 1.0f, 1f));
            _interactBadge.Position = new Vector2(
                npc.TileX * ProceduralPortAtlas.TileSize + 6,
                npc.TileY * ProceduralPortAtlas.TileSize - 18);
            _interactBadge.Visible = true;
        }
        else if (target.Portal is { } portal)
        {
            _lblInteractionPrompt.Text = target.IsFacilityOpen
                ? $"[E] {target.LabelKo} 입장"
                : $"[E] {target.LabelKo} (야간 휴업 — 여관에서 낮으로 전환 가능)";
            _interactBadge.Text = target.IsFacilityOpen ? "[E]" : "[휴업]";
            _interactBadge.AddThemeColorOverride("font_color", target.IsFacilityOpen
                ? new Color(1.0f, 0.92f, 0.45f, 1f)
                : new Color(0.75f, 0.75f, 0.82f, 1f));
            _interactBadge.Position = new Vector2(
                portal.DoorX * ProceduralPortAtlas.TileSize + (target.IsFacilityOpen ? 6 : -2),
                portal.DoorY * ProceduralPortAtlas.TileSize - 12);
            _interactBadge.Visible = true;
        }
    }

    private void TryInteractAtCurrentPosition(WorldState world)
    {
        if (_portMap is null)
        {
            return;
        }

        PortInteractionTarget? target = _portMap.FindNearbyInteraction(_playerX, _playerY, world.Clock.Hour);
        if (target is null)
        {
            ShowToast("주변에 상호작용할 NPC나 시설 입구가 없습니다.");
            return;
        }

        if (target.IsNpc && target.Npc is { } npc)
        {
            ShowToast($"{npc.NameKo}: \"{npc.Dialogue}\"");
            if (!string.IsNullOrWhiteSpace(npc.FacilityId) && target.IsFacilityOpen)
            {
                OpenFacilityModal(npc.FacilityId);
            }
            return;
        }

        if (!string.IsNullOrWhiteSpace(target.FacilityId))
        {
            if (!target.IsFacilityOpen)
            {
                ShowToast($"{target.LabelKo}은(는) 야간 영업 종료입니다. 여관에서 낮으로 시간을 보내거나 뒷골목 암시장을 찾으세요.");
                return;
            }

            OpenFacilityModal(target.FacilityId);
        }
    }

    private void OpenFacilityModal(string facilityId)
    {
        _officerModal.Visible = false;
        _departureWarningModal.Visible = false;
        _uiState.ActiveFacilityId = facilityId;
        _uiState.PendingReplaceTemplateId = null;
        _uiState.RefitShipId = null;
        _uiState.StatusMessage = string.Empty;
        _uiState.LastActionSucceeded = true;
        _uiState.ResetScrollRequested = true;
        _facilityModal.Visible = true;
        RefreshAllUi();
    }

    private void CloseFacilityModal()
    {
        _facilityModal.Visible = false;
        _uiState.ActiveFacilityId = null;
        _uiState.PendingReplaceTemplateId = null;
        RefreshAllUi();
    }

    private void ToggleOfficerModal()
    {
        if (_officerModal.Visible)
        {
            CloseOfficerModal();
            return;
        }

        _facilityModal.Visible = false;
        _departureWarningModal.Visible = false;
        _officerModal.Visible = true;
        _officerScroll.ScrollVertical = 0;
        RefreshAllUi();
    }

    private void CloseOfficerModal()
    {
        _officerModal.Visible = false;
        RefreshAllUi();
    }

    private void OnSaveLoaded()
    {
        _facilityModal.Visible = false;
        _officerModal.Visible = false;
        _departureWarningModal.Visible = false;
        _uiState.ActiveFacilityId = null;
        _uiState.PendingReplaceTemplateId = null;
        _uiState.RefitShipId = null;

        if (_router is not null)
        {
            _router.NavigateTo(GameSceneId.Port);
        }
        else
        {
            _portBuilt = false;
            InitializePortPresentation();
            if (!string.IsNullOrWhiteSpace(_uiState.StatusMessage))
            {
                ShowToast(_uiState.StatusMessage);
            }
        }
    }

    private void RequestDepartToWorldMap()
    {
        if (_session?.CurrentWorld is not { } world)
        {
            ExecuteDepartToWorldMap();
            return;
        }

        DepartureCheckResult check = PortFacilityEngine.EvaluateDepartureReadiness(world);
        if (check.HasBlockers)
        {
            string blockerMsg = string.Join(" ", check.Blockers);
            _uiState.LastActionSucceeded = false;
            _uiState.StatusMessage = blockerMsg;
            ShowToast($"출항 불가: {blockerMsg}");
            if (_facilityModal.Visible)
            {
                RefreshAllUi();
            }
            return;
        }

        if (check.HasWarnings)
        {
            _lblDepartureWarnings.Text = string.Join("\n• ", check.Warnings.Prepend("출항 전 아래 사항을 확인하세요:"));
            _departureWarningModal.Visible = true;
            return;
        }

        ExecuteDepartToWorldMap();
    }

    private void CloseDepartureWarningModal()
    {
        _departureWarningModal.Visible = false;
    }

    private void ExecuteDepartToWorldMap()
    {
        _departureWarningModal.Visible = false;
        if (_session?.CurrentWorld is { } world && _portState is not null)
        {
            if (_portState.Phase1X is int px && _portState.Phase1Y is int py)
            {
                world.ShipX = px + 0.5;
                world.ShipY = py + 0.5;
            }
            world.PlayerFleet.DaysAtSea = 0;
            world.AddVoyageLog($"{_portState.NameKo} 항구에서 대양으로 출항했습니다.");
        }

        if (_router is not null)
        {
            _router.NavigateTo(GameSceneId.WorldMap);
        }
        else
        {
            CloseFacilityModal();
            ShowToast("단독 씬 모드: 메인 게임에서 대양 맵으로 출항합니다.");
        }
    }

    private void UpdateWalkVisuals(Vector2 moveDir, bool isMoving, double delta)
    {
        if (!isMoving)
        {
            _walkAnimTimer = 0.0;
            _playerSprite.Texture = _playerIdleTex;
            return;
        }

        if (Mathf.Abs(moveDir.X) > 0.05f)
        {
            _playerSprite.FlipH = moveDir.X < 0f;
        }

        _walkAnimTimer += delta;
        int phase = (int)(_walkAnimTimer / 0.16) % 2;
        _playerSprite.Texture = phase == 0 ? _playerStepATex : _playerStepBTex;
    }

    private static bool IsInteractiveTargetNearTile(PortMapGrid map, int tx, int ty, int hour)
    {
        foreach (PortFacilityPortal portal in map.Portals)
        {
            if (Math.Abs(portal.DoorX - tx) <= 1 && Math.Abs(portal.DoorY - ty) <= 1)
            {
                return true;
            }
        }

        foreach (PortNpcDefinition npc in map.Npcs)
        {
            if (npc.IsVisibleAt(hour) && Math.Abs(npc.TileX - tx) <= 1 && Math.Abs(npc.TileY - ty) <= 1)
            {
                return true;
            }
        }

        return false;
    }

    private void ShowToast(string message)
    {
        _lblToast.Text = message;
        _toastTimer = 5.0;
    }

    private static Vector2 ReadMovementVector()
    {
        float x = 0f;
        float y = 0f;

        if (Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A)) x -= 1f;
        if (Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D)) x += 1f;
        if (Input.IsKeyPressed(Key.Up) || Input.IsKeyPressed(Key.W)) y -= 1f;
        if (Input.IsKeyPressed(Key.Down) || Input.IsKeyPressed(Key.S)) y += 1f;

        var v = new Vector2(x, y);
        return v.LengthSquared() > 1f ? v.Normalized() : v;
    }
}
