using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Godot;
using OpenSettlers.Domain;
using OpenSettlers.Domain.World;
using OpenSettlers.Launch;
using OpenSettlers.MapView;
using OpenSettlers.Saves;

namespace OpenSettlers.Viewer;

/// <summary>
/// The map view (<c>--map</c>): a seed field and a size picker above the terrain of the generated map. The terrain,
/// the roads, the objects, and the water are drawn on the GPU (ADR 0007) through a graphics source (ADR 0014): the
/// shared builders give a draw term for each triangle, strip, object, building, good, ripple, and (in the game view while
/// Build help is on) build marker, the source answers
/// each with an RGBA image, and the images are layers of an array texture that <c>Objects.gdshader</c> (or
/// <c>Water.gdshader</c> for the ripples) samples (alpha the coverage), one mesh per band of rows. The objects are
/// quads drawn over the terrain. The arrow keys and a mouse drag move the <see cref="Camera"/>, which
/// wraps at the map's edges; the copies of <see cref="Camera.Copies"/> tile the plane around it. The mouse wheel,
/// and the plus and minus keys, and a touchpad pinch change the <see cref="Zoom"/>; the wheel and the pinch keep
/// the map point under the pointer in place. A two-finger touchpad swipe moves the camera.
/// </summary>
/// <remarks>
/// The view of the map, opened on <c>seedText</c> and the size <c>sizeValue</c>: the
/// seed field shows the seed and the size picker selects the size. With <paramref name="gameView"/> a
/// <see cref="Game"/> on the shown map ticks at <see cref="Game.TicksPerSecond"/>; a new map starts a new game.
/// <paramref name="loadGraphics"/> gives the source the view draws from, which the host picks; <paramref name="tablesSource"/>
/// gives the rules, read from the install on the History Edition and from the set's own rule files on the basic set.
/// </remarks>
/// <param name="tablesSource">The rule tables port; reading it throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> where the tables cannot be read.</param>
/// <param name="loadGraphics">Loads the graphics source the view draws from, given the rule tables the settlers are drawn by (null outside the game view); it throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> where the source cannot be read.</param>
/// <param name="loadSteps">Reads the walk steps where the graphics load carries none, as on the History Edition, and only where the graphics load succeeded; it throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> where the walk steps cannot be read.</param>
/// <param name="seedText">The seed the view opens on, as the seed field shows it.</param>
/// <param name="sizeValue">The map size the view opens on.</param>
/// <param name="gameView">Whether a game ticks on the shown map.</param>
/// <param name="stockLevel">The start stock level of a player whose setup names none; null takes the level the seed draws.</param>
/// <param name="settlerRate">The settler rate of a player whose setup names none; null takes the rate the seed draws.</param>
/// <param name="opponents">The computer players of every game the view starts without a layout; null takes the ones each game's seed gives.</param>
public partial class MapViewControl(
    IRuleTablesSource tablesSource,
    Func<RuleTables?, GraphicsLoad> loadGraphics,
    Func<IWalkSteps> loadSteps,
    string seedText,
    int sizeValue,
    bool gameView = false,
    int? stockLevel = null,
    int? settlerRate = null,
    System.Collections.Generic.IReadOnlyList<PlayerSetup>? opponents = null
) : Control
{
    // Rows of tiles in one mesh; 16 rows of the widest map are about 8,200 vertices.
    const int BandRows = 16;
    const float KeySpeed = 700f;

    // Screen pixels per unit of a touchpad swipe's delta.
    const float PanGestureSpeed = 10f;

    // The layer limit the view assumes of a GPU array texture: the 2048 layers Metal allows and desktop Vulkan devices
    // report. Nothing queries the device (the layers Vulkan guarantees are 256).
    const int MaxArrayLayers = 2048;

    readonly bool _gameView = gameView;
    readonly int? _stockLevel = stockLevel;
    readonly int? _settlerRate = settlerRate;
    readonly System.Collections.Generic.IReadOnlyList<PlayerSetup>? _opponents = opponents;
    Game? _game;
    readonly TickPacer _pacer = new();

    // The frame counter of the animated objects (the game state's +0x206): the game's clock in the game view; in the map
    // view, a clock of its own that runs at the tick rate. The object meshes are rebuilt when it changes.
    readonly TickPacer _framePacer = new();
    ushort _frameCounter;
    ushort _framesDrawn;

    // For each wrap copy, the node that holds the meshes of the objects and the settlers in painting order.
    readonly System.Collections.Generic.List<Node2D> _spriteNodes = [];
    Label _ticks = null!;
    Label _logs = null!;
    Button _flagButton = null!;
    Button _roadButton = null!;
    (Button Button, BuildingType Type)[] _buildButtons = [];
    GridContainer _buildPanel = null!;
    Button _removeButton = null!;
    Button _geologistButton = null!;
    Button _attackButton = null!;
    SpinBox _attackCount = null!;
    Button _buildHelpButton = null!;
    Button _workAreasButton = null!;
    Button _settingsButton = null!;
    VBoxContainer _settingsPanel = null!;
    PanelContainer _settingsOverlay = null!;

    // The stand-in storage panel (StoragePanel): the storage it shows, its box, the stock text, the switch words, and the six switch buttons.
    StorageItem? _storage;
    PanelContainer _storageOverlay = null!;
    Label _storageStock = null!;
    readonly System.Collections.Generic.Dictionary<StorageSwitch, Label> _storageWords = [];
    readonly System.Collections.Generic.List<Button> _storageButtons = [];
    readonly System.Collections.Generic.Dictionary<DistributionSetting, Label> _settingLabels = [];
    readonly System.Collections.Generic.Dictionary<MilitarySetting, Label> _militaryLabels = [];
    readonly System.Collections.Generic.Dictionary<MilitarySetting, Button[]> _militaryButtons = [];
    readonly SettingPresses _settingPresses = new();
    readonly System.Collections.Generic.Dictionary<DistributionSetting, Button[]> _settingButtons = [];

    // The placement of the walking settlers (game view only), the images the source drew for them so far, and the material
    // over them.
    SettlerFigures? _settlerFigures;
    readonly ImageLayers _settlerLayers = new();
    ShaderMaterial? _settlerMaterial;
    int _settlerImages;
    int _flagsDrawn;
    ObjectLayerWatch _objectWatch = new();
    int _buildingsDrawn;
    int _revisionDrawn;
    int _roadsDrawn;
    RoadDrawing? _drawing;
    Node2D _preview = null!;
    string? _roadsProblem;
    readonly string _openSeed = seedText;
    readonly int _openSize = sizeValue;
    readonly Layout? _layout;
    MapViewState _state = null!;
    Camera _camera = null!;
    readonly Zoom _zoom = new();
    LineEdit _seed = null!;
    OptionButton _size = null!;
    Label _message = null!;
    Label _result = null!;
    ResultMessage _resultMessage = new(winnerAtStart: null);
    Label _notice = null!;
    readonly Notice _saved = new();
    Control _canvas = null!;
    Node2D _world = null!;

    // The graphics source, and for each kind of draw the images it drew so far and the material over them: the terrain
    // and the roads, the objects, and the water ripples. The ripples keep the surface color their images show over.
    IGraphicsSource? _source;

    // The walk steps the installed graphics parsed, or null under the other source or where they did not load.
    IWalkSteps? _installSteps;
    readonly ImageLayers _layers = new();
    ShaderMaterial? _surfaceMaterial;
    int _surfaceLayers;
    readonly ImageLayers _objectLayers = new();
    ShaderMaterial? _objectMaterial;
    int _objectImages;
    readonly ImageLayers _rippleLayers = new();
    ShaderMaterial? _waterMaterial;
    int _rippleImages;
    byte[]? _rippleSurface;
    readonly ImageLayers _markerLayers = new();
    ShaderMaterial? _markerMaterial;
    int _markerImages;
    readonly ImageLayers _roadMarkerLayers = new();
    ShaderMaterial? _roadMarkerMaterial;
    int _roadMarkerImages;
    readonly System.Collections.Generic.List<MeshInstance2D> _waterNodes = [];
    string? _graphicsProblem;
    string? _objectsProblem;
    string? _settlersProblem;
    string? _tablesProblem;
    bool _dragging;
    readonly ClickGesture _gesture = new();
    (int X, int Y, float Scale, float Width, float Height) _pressView;
    RuleTables? _tables;
    int _castlesDrawn;
    Vector2 _keyCarry;
    Vector2 _dragCarry;

    /// <summary>
    /// The game view on the map a <paramref name="layout"/> draws: the seed field shows the layout's seed and the
    /// size picker its size, and neither can change.
    /// </summary>
    public MapViewControl(
        IRuleTablesSource tablesSource,
        Func<RuleTables?, GraphicsLoad> loadGraphics,
        Func<IWalkSteps> loadSteps,
        Layout layout
    )
        : this(tablesSource, loadGraphics, loadSteps, layout.Seed.ToScreen(), layout.Size.Value, true)
    {
        _layout = layout;
    }

    /// <summary>The save slots the view saves to and loads from.</summary>
    public required SaveSlots Slots { get; init; }

    /// <summary>The save slot whose game the view goes on with; null for a new game.</summary>
    public int? Load { get; init; }

    /// <summary>The area the map is drawn in and the mouse acts on; a play run aims its input at it.</summary>
    public Control Canvas => _canvas;

    /// <summary>
    /// The game-view buttons a play run's <c>button</c> step may click, in column order, top to bottom; none in the map
    /// view. The Speed button is left out, so a play run always runs at normal speed.
    /// </summary>
    public System.Collections.Generic.IReadOnlyList<Button> ShownButtons =>
        [
            .. new[] { _flagButton, _roadButton }
                .Concat(_buildButtons.Select(entry => entry.Button))
                .Append(_removeButton)
                .Append(_geologistButton)
                .Append(_attackButton)
                .Append(_buildHelpButton)
                .Append(_workAreasButton)
                .Append(_settingsButton)
                .Concat(_storageButtons)
                .Where(b => b.IsVisibleInTree()),
        ];

    /// <summary>
    /// A play run's <c>set-setting</c> step: queues the command that sets the setting to the slider step, as the stand-in controls do. Returns
    /// the problem where no game runs.
    /// </summary>
    public string? SetSetting(DistributionSetting setting, int step)
    {
        if (_game is null || !_gameView)
        {
            return "set-setting: no game runs, use --game-view";
        }

        _game.Enqueue(_settingPresses.Set(_game, setting, step));

        return null;
    }

    /// <summary>
    /// A play run's <c>set-switch</c> step: queues the command that sets the switch of the storage on the node. Returns the problem where no game runs.
    /// </summary>
    public string? SetSwitch(SetSwitchStep step)
    {
        if (_game is null || !_gameView)
        {
            return "set-switch: no game runs, use --game-view";
        }

        _game.Enqueue(SettingControls.To(_game, step.Column, step.Row, step.Switch, step.Mode));

        return null;
    }

    /// <summary>
    /// A play run's <c>press-setting</c> step: presses the "-" or "+" button of the setting's row, as a player's click on it does. Returns the
    /// problem where no game runs or the Settings list is hidden.
    /// </summary>
    public string? PressSetting(DistributionSetting setting, int delta)
    {
        if (_game is null || !_gameView)
        {
            return "press-setting: no game runs, use --game-view";
        }

        if (!_settingsOverlay.Visible)
        {
            return "press-setting: the Settings list is hidden, press the Settings button first";
        }

        _settingButtons[setting][delta < 0 ? 0 : 1].EmitSignal(BaseButton.SignalName.Pressed);

        return null;
    }

    /// <summary>
    /// A play run's <c>set-setting</c> step for a military setting: queues the command that sets it to the value, as the stand-in controls do.
    /// Returns the problem where no game runs.
    /// </summary>
    public string? SetSetting(MilitarySetting setting, int value)
    {
        if (_game is null || !_gameView)
        {
            return "set-setting: no game runs, use --game-view";
        }

        _game.Enqueue(_settingPresses.Set(_game, setting, value));

        return null;
    }

    /// <summary>
    /// A play run's <c>press-setting</c> step for a military setting: presses the "-" or "+" button of its row in the Settings list.
    /// Returns the problem where no game runs or the Settings list is hidden.
    /// </summary>
    public string? PressSetting(MilitarySetting setting, int delta)
    {
        if (_game is null || !_gameView)
        {
            return "press-setting: no game runs, use --game-view";
        }

        if (!_settingsOverlay.Visible)
        {
            return "press-setting: the Settings list is hidden, press the Settings button first";
        }

        _militaryButtons[setting][delta < 0 ? 0 : 1].EmitSignal(BaseButton.SignalName.Pressed);

        return null;
    }

    // A press of a military setting's "-" or "+": one step, or the other choice, down or up.
    void MoveSetting(MilitarySetting setting, int delta)
    {
        if (_game is not null)
        {
            _game.Enqueue(_settingPresses.Press(_game, setting, delta));
        }
    }

    // A press of a setting's "-" or "+": one slider step down or up.
    void MoveSetting(DistributionSetting setting, int delta)
    {
        if (_game is not null)
        {
            _game.Enqueue(_settingPresses.Press(_game, setting, delta));
        }
    }

    // The rows of the settings panel show the words the game holds now.
    void RefreshSettings()
    {
        if (_game is null || !_settingsOverlay.Visible)
        {
            return;
        }

        foreach (var (setting, label) in _settingLabels)
        {
            label.Text = SettingControls.Readout(_game.Settings, setting);
        }

        foreach (var (setting, label) in _militaryLabels)
        {
            label.Text = SettingControls.Readout(_game, setting);
        }
    }

    /// <summary>A play run's <c>seed</c> step: types the text into the seed field and submits it, as a player's Enter does.</summary>
    public void EnterSeed(string text)
    {
        _seed.Text = text;
        _seed.EmitSignal(LineEdit.SignalName.TextSubmitted, text);
    }

    /// <summary>The map shown; null when the seed has none. A play run's <c>click-tile</c> step aims at its tiles.</summary>
    public Map? Map => _state.Map;

    /// <summary>
    /// The height of the tallest object image the graphics source draws, in map pixels (<see cref="IGraphicsSource.ObjectHeadroom"/>),
    /// 0 with no source or no object graphics. A play run's cropped <c>shot</c> leaves this much room above its tiles.
    /// </summary>
    public int ObjectHeadroom => _source?.ObjectHeadroom ?? 0;

    /// <summary>The game the view shows; null in the map view and where none runs. A measurement reads it and ticks it while nothing is drawn.</summary>
    public Game? Game => _gameView ? _game : null;

    /// <summary>Takes the milliseconds of each tick the view runs; a measurement sets it.</summary>
    public Action<double>? Ticked { get; set; }

    /// <summary>The ticks the view dropped (<see cref="TickPacer.Dropped"/>).</summary>
    public long DroppedTicks => _pacer.Dropped;

    /// <summary>Shows the node at the middle of the view at this scale, as a measurement does in place of a player's keys.</summary>
    public void Look(float scale, int column, int row)
    {
        _zoom.ByFactor(scale / _zoom.Scale, _camera, _canvas.Size.X, _canvas.Size.Y);
        _camera.CenterOn(column, row);
    }

    /// <summary>Goes on with the game of the save slot and shows it, as the start of a view with <see cref="Load"/> does.</summary>
    public void Open(int slot)
    {
        LoadGame(slot);
        Redraw();
        ShowMessage();
    }

    /// <summary>What a play run observes of the view now, the things listed.</summary>
    public PlayState Snapshot() => Snapshot(true);

    /// <summary>
    /// What a play run observes of the view now; <paramref name="things"/> false leaves <see cref="PlayState.Things"/> null
    /// and lists nothing.
    /// </summary>
    // The stock fields are the castle's: the first storage of player 0, where the stock bar (CastleReadout.Bar) sums every storage of the player.
    PlayState Snapshot(bool things) =>
        new()
        {
            CameraX = _camera.X,
            CameraY = _camera.Y,
            Zoom = _zoom.Scale,
            Seed = _state.SeedText,
            Size = _state.SizeValue,
            Ticks = _gameView ? _game?.TickCount ?? 0 : null,
            Logs = _gameView ? _game?.Storages.Of(0).Logs ?? 0 : null,
            FlagGoods =
                !_gameView ? null
                : _game is null ? []
                : ObjectDraws
                    .FlagGoodsOf(_game)
                    .ToDictionary(flag => flag.Key, flag => flag.Value.Count(good => !good.IsNone)),
            Things = things ? ListedThings() : null,
            Game = _gameView ? _game : null,
            Planks = _gameView ? _game?.Storages.Of(0).Planks ?? 0 : null,
            Stones = _gameView ? _game?.Storages.Of(0).Stones ?? 0 : null,
            Food = _gameView ? _game?.Storages.Of(0).FoodCounts ?? new int[PlayFields.Food.Length] : null,
            Knights = _gameView ? (_game is { } game ? CastleReadout.KnightsIn(game.Settlers) : 0) : null,
            Swords = _gameView ? _game?.Storages.Of(0).Count(Good.Sword) ?? 0 : null,
            Shields = _gameView ? _game?.Storages.Of(0).Count(Good.Shield) ?? 0 : null,
        };

    // The text of a build panel button, which a play script presses by (`button Sawmill`): the stable name of the type with its hyphens as
    // spaces and its first letter capital, but for the four huts of the first types, whose button drops the word hut. One list drives
    // the panel, the placement, the layout, and the drawing: BuildingPlacement.PlaceableOf.
    internal static string PanelText(BuildingType type)
    {
        var name = type.Name is "woodcutter-hut" or "stonecutter-hut" or "forester-hut" or "fisher-hut"
            ? type.Name[..^"-hut".Length]
            : type.Name;
        var words = name.Replace('-', ' ');

        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    // A click on an own finished storage opens its panel; the panel shows the storage's stock and the words of its two switches.
    void OpenStoragePanel(StorageItem item)
    {
        _storage = item;
        _storageOverlay.Visible = true;
        RefreshStoragePanel();
    }

    // The panel closes when its storage burns, is captured, or is gone, and otherwise shows what the game holds now. The buttons count as
    // shown only while it is open.
    void RefreshStoragePanel()
    {
        if (_game is null || _storage is null || !StoragePanel.IsOpen(_game, _storage))
        {
            _storage = null;
            _storageOverlay.Visible = false;

            return;
        }

        var building = _game.Buildings[_storage.BuildingSlot];
        var stock = string.Join(", ", StoragePanel.Stock(_storage).Select(good => $"{good.Name} {good.Count}"));
        _storageStock.Text =
            $"{building.Type.Name} at {building.X},{building.Y}\n{(stock.Length == 0 ? "empty" : stock)}";
        _storageWords[StorageSwitch.Goods].Text = $"Goods: {StoragePanel.Word(_storage.GoodsSwitch)}";
        _storageWords[StorageSwitch.Settlers].Text = $"Settlers: {StoragePanel.Word(_storage.SettlersSwitch)}";
    }

    // The panel's box over the canvas's top right: the stock text, then a row of three buttons for each switch. A button sends the switch
    // command of the open storage (the view never writes the game, INV-0016). The labels are unique, so a play run's button step names them.
    void BuildStoragePanel()
    {
        var column = new VBoxContainer();
        _storageStock = new Label
        {
            CustomMinimumSize = new Vector2(360, 0),
            AutowrapMode = TextServer.AutowrapMode.Word,
        };
        column.AddChild(_storageStock);
        foreach (var which in new[] { StorageSwitch.Goods, StorageSwitch.Settlers })
        {
            var row = new HBoxContainer();
            _storageWords[which] = new Label { CustomMinimumSize = new Vector2(150, 0) };
            row.AddChild(_storageWords[which]);
            foreach (var mode in new[] { SwitchMode.Accept, SwitchMode.Refuse, SwitchMode.EmptyOut })
            {
                var button = new Button
                {
                    Text = $"{which} {StoragePanel.Word(mode).ToLowerInvariant()}",
                    FocusMode = FocusModeEnum.None,
                };
                button.Pressed += () =>
                {
                    if (_game is not null && _storage is not null && StoragePanel.IsOpen(_game, _storage))
                    {
                        _game.Enqueue(StoragePanel.Switch(_game, _storage, which, mode));
                    }
                };
                _storageButtons.Add(button);
                row.AddChild(button);
            }

            column.AddChild(row);
        }

        var close = new Button { Text = "Close storage", FocusMode = FocusModeEnum.None };
        close.Pressed += () =>
        {
            _storage = null;
            RefreshStoragePanel();
        };
        _storageButtons.Add(close);
        column.AddChild(close);
        // Only the buttons take a click: the box, its rows, and its labels pass one on to the canvas, so the panel hides no tile from a click.
        column.MouseFilter = MouseFilterEnum.Ignore;
        _storageStock.MouseFilter = MouseFilterEnum.Ignore;
        foreach (var row in column.GetChildren().OfType<HBoxContainer>())
        {
            row.MouseFilter = MouseFilterEnum.Ignore;
        }

        _storageOverlay = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            Position = new Vector2(420, 8),
            ZIndex = (int)RenderingServer.CanvasItemZMax,
        };
        _storageOverlay.AddChild(column);
    }

    /// <summary>
    /// A play run's <c>fast-forward</c> step: ticks the game without drawing until the step's condition holds, then draws
    /// once. The game then ticks no more until the next shot (<see cref="ShotTaken"/>). Null when it holds; else the problem.
    /// </summary>
    public string? FastForward(FastForwardStep step)
    {
        var problem = step.Apply(_game, _gameView, _pacer, Snapshot);
        if (_game is null || !_gameView)
        {
            return problem;
        }

        ShowGame(_game);

        return problem;
    }

    /// <summary>
    /// A play run's <c>reload</c> step: the view goes on with a game restored from the state of its own. The camera, the pressed tools, the open storage
    /// panel, and the pause are the view's and stay; a road being drawn is dropped. Null when it is done; else the problem.
    /// </summary>
    public string? Reload(ReloadStep step)
    {
        if (step.Apply(_game, _gameView, out var restored) is { } problem)
        {
            return problem;
        }

        _game = restored!;
        _state.Show(_game.Map);
        _storage = _storage is { } open && _game.Storages.IsUsed(open.Slot) ? _game.Storages[open.Slot] : null;
        TakeGame(_game);
        ShowGame(_game);

        return null;
    }

    /// <summary>
    /// A play run's <c>save</c> step: saves the game to the step's slot under its name and replaces the save there. Null when it is saved; else the
    /// problem.
    /// </summary>
    public string? Save(SaveStep step) => Save(step.Slot, step.Name);

    /// <summary>Saves the game to the slot under the name, as <see cref="Save(SaveStep)"/> does.</summary>
    public string? Save(int slot, string name)
    {
        if (_game is null || !_gameView)
        {
            return "save: no game runs, use --game-view";
        }

        var save = Saves.Save.Of(_state.SeedText, _game.State()) with { Name = name };

        return Slots.Write(slot, save, _game.Tables);
    }

    // The F5 key: the game goes to the first empty slot, and the line under the seed bar says which, or why it went to none.
    void SaveGame()
    {
        if (_game is null || !_gameView)
        {
            return;
        }

        _saved.Show(Slots.WriteToEmpty(Saves.Save.Of(_state.SeedText, _game.State()), _game.Tables));
        RefreshNotice(seconds: 0);
    }

    void RefreshNotice(double seconds)
    {
        _saved.Update(seconds);
        _notice.Text = _saved.Text;
        _notice.Visible = _saved.Text.Length > 0;
    }

    // Shows what the game holds now, after a step that ran or replaced it between two frames.
    void ShowGame(Game game)
    {
        _ticks.Text = SeedBarTime.Of(game.TickCount, _pacer.Paused);
        _logs.Text = CastleReadout.Bar(game);
        RefreshResult(seconds: 0);
        RefreshSettings();
        RefreshStoragePanel();
        Redraw();
    }

    /// <summary>A play run has taken a shot: a game held by a fast-forward runs on, and a paused one stays paused.</summary>
    public void ShotTaken() => _pacer.ShotTaken();

    // The map view lists map objects only; the game view lists every kind of the game.
    System.Collections.Generic.IReadOnlyList<Thing> ListedThings()
    {
        var names = _tables is null ? null : new NameTable(_tables);

        return Thing.Listed(_gameView, _game, _state.Map, names);
    }

    /// <inheritdoc/>
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var column = new VBoxContainer();
        AddChild(column);
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var bar = new HBoxContainer();
        column.AddChild(bar);
        bar.AddChild(new Label { Text = "Seed" });
        _seed = new LineEdit
        {
            Text = _openSeed,
            MaxLength = 19,
            CustomMinimumSize = new Vector2(240, 0),
        };
        _seed.TextSubmitted += text => Apply(text);
        bar.AddChild(_seed);
        bar.AddChild(new Label { Text = "Size" });
        _size = new OptionButton();
        foreach (var size in MapSize.Offered)
        {
            _size.AddItem($"{size.Value}: {size.Width} x {size.Height}", size.Value);
        }

        // A size change keeps the applied seed; text typed but not submitted with Enter stays unapplied.
        _size.ItemSelected += _ => Apply(_state.SeedText);
        _size.Select(_size.GetItemIndex(_openSize));
        bar.AddChild(_size);
        _message = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        bar.AddChild(_message);
        // The result has a line of its own under the bar, so it takes no width from a problem and the readouts.
        _result = new Label { Visible = false };
        column.AddChild(_result);
        _notice = new Label { Visible = false };
        column.AddChild(_notice);
        _ticks = new Label { Visible = _gameView };
        bar.AddChild(_ticks);
        _logs = new Label { Visible = _gameView };
        bar.AddChild(_logs);
        // The game-view buttons stand in one column right of the canvas, so the bar keeps its width for the
        // seed, the message, and the readouts.
        var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        var buttons = new VBoxContainer { Visible = _gameView };
        // Stand-in for the original's flag button (0x442244): while it is pressed a click asks for a flag on the node
        // under it instead of the castle. The engine does not draw the original's build panel.
        _flagButton = new Button
        {
            Text = "Flag",
            ToggleMode = true,
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        buttons.AddChild(_flagButton);
        // Stand-in for the original's road button (0x440d23, action 0x18): while it is pressed the clicks draw a road,
        // from a flag a node at a time to the flag it ends on; Escape, a right click, or the button again cancels it.
        _roadButton = new Button
        {
            Text = "Road",
            ToggleMode = true,
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        _roadButton.Toggled += pressed =>
        {
            if (pressed)
            {
                ReleaseToolsExcept(_roadButton);
            }
            else
            {
                CancelRoad();
            }
        };
        _flagButton.Toggled += pressed =>
        {
            if (pressed)
            {
                ReleaseToolsExcept(_flagButton);
            }
        };
        buttons.AddChild(_roadButton);
        // The build buttons stand in two columns of a grid, so the original's 21 of them, the added ones, and the buttons below fit the window's
        // height. The original's labels alone set the columns' width (BuildPanelButtons).
        var buildPanel = new GridContainer { Columns = 2, Visible = _gameView };
        buttons.AddChild(buildPanel);
        _buildPanel = buildPanel;
        // Stand-in for the original's remove click (0x4615cf for a flag or a building, 0x462d88 for a road): while
        // it is pressed a click on a node takes down the flag, the building, or the road the original's check lets
        // it (docs/rules/removal.md).
        _removeButton = new Button
        {
            Text = "Remove",
            ToggleMode = true,
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        _removeButton.Toggled += pressed =>
        {
            if (pressed)
            {
                ReleaseToolsExcept(_removeButton);
            }
        };
        // Remove and Geologist share a row, and Attack and its count share the next, so that the column of buttons keeps the height that
        // keeps the Speed button inside the window.
        var toolRow = new HBoxContainer();
        _removeButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        toolRow.AddChild(_removeButton);
        buttons.AddChild(toolRow);
        // Stand-in for the original's geologist click (0x447d21): while it is pressed a click on a flag of the player's sends a geologist to it
        // (docs/rules/geologist.md).
        _geologistButton = new Button
        {
            Text = "Geologist",
            ToggleMode = true,
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        _geologistButton.Toggled += pressed =>
        {
            if (pressed)
            {
                ReleaseToolsExcept(_geologistButton);
            }
        };
        _geologistButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        toolRow.AddChild(_geologistButton);
        // Stand-in for the original's attack window (0x443cf0, 0x44ad2b): while it is pressed a click on an enemy military building sends
        // the knights the window would offer, or as many as the count beside the button says (0 for the offer). A click on any other node does
        // nothing (docs/rules/military-attack.md).
        _attackButton = new Button
        {
            Text = "Attack",
            ToggleMode = true,
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        _attackButton.Toggled += pressed =>
        {
            if (pressed)
            {
                ReleaseToolsExcept(_attackButton);
            }
        };
        _attackCount = new SpinBox
        {
            MinValue = 0,
            MaxValue = 100,
            Step = 1,
            Prefix = "Knights",
            TooltipText = "The count an attack sends; 0 sends the window's offer.",
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        var attackRow = new HBoxContainer();
        _attackButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        attackRow.AddChild(_attackButton);
        attackRow.AddChild(_attackCount);
        buttons.AddChild(attackRow);
        // Stand-in for the original's build-site overlay toggle (0x440d23): while it is pressed every node shows the build
        // marker of its judgment (docs/rules/build-sites.md, "The build-site overlay"). It starts off, stands apart from
        // the buttons above, and turns off when a game starts (StartGame).
        _buildHelpButton = new Button
        {
            Text = "Build help",
            ToggleMode = true,
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        _buildHelpButton.Toggled += _ => Redraw();
        buttons.AddChild(_buildHelpButton);
        // The work-area overlay (CONTEXT.md, "Work-area overlay"): while it is pressed every node in the work area of one of the
        // player's gatherer buildings or sites shows a tint mark. The original has no such toggle. It starts off and turns off
        // when a game starts (StartGame), as Build help does.
        _workAreasButton = new Button
        {
            Text = "Work areas",
            ToggleMode = true,
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        _workAreasButton.Toggled += _ => Redraw();
        buttons.AddChild(_workAreasButton);
        // The stand-in for the original's distribution panels (0x454cce, 0x454dcc, 0x454ee9, 0x4551d5, docs/rules/distribution.md): while the
        // button is pressed the player's distribution settings are listed, each with a button that lowers its slider step by one and one that
        // raises it. Each press queues the command that sets the setting (CommandKind.SetSetting); the label shows the word and step.
        _settingsButton = new Button
        {
            Text = "Settings",
            ToggleMode = true,
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        _settingsPanel = new VBoxContainer();
        foreach (var (setting, _) in DistributionSetting.All)
        {
            var settingRow = new HBoxContainer();
            var label = new Label { Text = setting.Name, CustomMinimumSize = new Vector2(260, 0) };
            _settingLabels[setting] = label;
            var lower = new Button { Text = "-", FocusMode = FocusModeEnum.None };
            var raise = new Button { Text = "+", FocusMode = FocusModeEnum.None };
            _settingButtons[setting] = [lower, raise];
            lower.Pressed += () => MoveSetting(setting, -1);
            raise.Pressed += () => MoveSetting(setting, 1);
            settingRow.AddChild(label);
            settingRow.AddChild(lower);
            settingRow.AddChild(raise);
            _settingsPanel.AddChild(settingRow);
        }

        // The military settings follow in the same list (the knight menus of the original, 0x454fcb, 0x4554ba, docs/rules/military-settings.md).
        foreach (var setting in MilitarySetting.All)
        {
            var settingRow = new HBoxContainer();
            var label = new Label { Text = setting.Name, CustomMinimumSize = new Vector2(260, 0) };
            _militaryLabels[setting] = label;
            var lower = new Button { Text = "-", FocusMode = FocusModeEnum.None };
            var raise = new Button { Text = "+", FocusMode = FocusModeEnum.None };
            _militaryButtons[setting] = [lower, raise];
            lower.Pressed += () => MoveSetting(setting, -1);
            raise.Pressed += () => MoveSetting(setting, 1);
            settingRow.AddChild(label);
            settingRow.AddChild(lower);
            settingRow.AddChild(raise);
            _settingsPanel.AddChild(settingRow);
        }

        // The rows lie in a scrolling panel over the canvas's top left, which the 23 rows would overflow the button column with.
        // The world's sprites draw at absolute z-indexes above 0, so the panel takes the highest z-index to draw over them.
        _settingsOverlay = new PanelContainer
        {
            Visible = false,
            Position = new Vector2(8, 8),
            ZIndex = (int)RenderingServer.CanvasItemZMax,
        };
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(400, 420) };
        scroll.AddChild(_settingsPanel);
        _settingsOverlay.AddChild(scroll);
        _settingsButton.Toggled += pressed => _settingsOverlay.Visible = pressed;
        buttons.AddChild(_settingsButton);
        // Stand-in for the History Edition's game-speed switch (Speed_SetFactor, 0x405fe0): each press doubles the tick
        // rate, and 8 times goes back to normal speed (docs/rules/timing.md). The speed stays when a new game starts.
        var speedButton = new Button
        {
            Text = SpeedText(),
            Visible = _gameView,
            FocusMode = FocusModeEnum.None,
        };
        speedButton.Pressed += () =>
        {
            _pacer.NextSpeed();
            speedButton.Text = SpeedText();
        };
        buttons.AddChild(speedButton);

        _canvas = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipContents = true,
            FocusMode = FocusModeEnum.Click,
        };
        _canvas.GuiInput += OnCanvasInput;
        column.AddChild(row);
        row.AddChild(_canvas);
        row.AddChild(buttons);
        _world = new Node2D();
        _canvas.AddChild(_world);
        _canvas.AddChild(_settingsOverlay);
        BuildStoragePanel();
        _canvas.AddChild(_storageOverlay);
        _preview = new Node2D { ZAsRelative = false, ZIndex = 2 };
        _world.AddChild(_preview);

        _tables = MapViewState.ReadTables(tablesSource, out _tablesProblem);
        if (_tablesProblem is not null)
        {
            GD.PrintErr($"map view: {_tablesProblem}");
        }

        if (_tables is not null)
        {
            BuildPanelButtons(_tables);
        }

        try
        {
            // A broken content set or a missing install file names its file here, and the view draws no map.
            LoadSource();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _graphicsProblem = e.Message;
            GD.PrintErr($"map view: {e.Message}");
        }

        // No map is drawn where the graphics load failed, so the settlers are not loaded and their fault is not read twice.
        if (_gameView && _tables is not null && _graphicsProblem is null)
        {
            try
            {
                _settlerFigures = new SettlerFigures(_installSteps ?? loadSteps(), _tables.Figures);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                _settlersProblem = e.Message;
                GD.PrintErr($"map view: the settlers' sprites: {e.Message}");
            }
        }

        if (Load is { } slot)
        {
            LoadGame(slot);
        }
        else
        {
            _state = _layout is null
                ? MapViewState.Open(_tables, _seed.Text, _openSize, _tablesProblem)
                : MapViewState.OpenLayout(_layout, _tablesProblem);
            _camera = new Camera(_state.Map?.Size ?? MapSize.Offered[0]);
            StartGame();
        }

        Redraw();
        ShowMessage();
    }

    // Goes on with the game of a save slot. An empty slot and a refused save show nothing and the run exits 7.
    void LoadGame(int slot)
    {
        Save? save = null;
        if (_tables is not null)
        {
            var exit = SaveLoad.Run(Slots, slot, _tables, out save, out _game, out var refusal);
            if (exit != 0)
            {
                GD.Print(refusal);
                GetTree().Quit(exit);
            }
        }

        _state = MapViewState.OpenLoaded(save?.WorldNumber ?? "", _game?.Map, _tablesProblem);
        _seed.Text = _state.SeedText;
        _size.Select(_size.GetItemIndex(_state.SizeValue));
        _camera = _game is null ? new Camera(MapSize.Offered[0]) : Camera.On(_game);
        if (_game is not null)
        {
            TakeGame(_game);
        }
    }

    string SpeedText() => $"Speed {_pacer.Speed}x";

    // The graphics source the host loads; a problem with the roads, objects, or settlers is kept for the message.
    void LoadSource()
    {
        // The settlers are drawn in the game view only: the source gets the exe's tables for them there.
        var source = loadGraphics(_gameView ? _tables : null);
        _source = source.Source;
        _installSteps = source.Steps;
        if (source.RoadsProblem is not null)
        {
            _roadsProblem = source.RoadsProblem;
            GD.PrintErr($"map view: {source.RoadsProblem}");
        }

        if (source.ObjectsProblem is not null)
        {
            _objectsProblem = source.ObjectsProblem;
            GD.PrintErr($"map view: {source.ObjectsProblem}");
        }

        if (source.SettlersProblem is not null)
        {
            _settlersProblem = source.SettlersProblem;
            GD.PrintErr($"map view: the settlers' sprites: {source.SettlersProblem}");
        }
    }

    void StartGame()
    {
        if (_gameView && _state.Map is not null && _tables is not null)
        {
            // A layout whose entry the game refuses fails the load: nothing of it is shown and the run exits 4.
            var exit = LayoutLoad.Start(
                _layout,
                _tables,
                _state.Map,
                _stockLevel ?? _state.StockLevel,
                _settlerRate ?? _state.SettlerRate,
                _opponents ?? _state.Opponents,
                out _game,
                out var layoutProblem
            );
            if (exit != 0)
            {
                GD.Print(layoutProblem);
                GetTree().Quit(exit);

                return;
            }

            TakeGame(_game!);
            ReleaseToolsExcept(null);
            // The original clears the overlay's bit when it sets up a view at the start of a game (View_Setup, 0x41f86b).
            _buildHelpButton.ButtonPressed = false;
            _workAreasButton.ButtonPressed = false;
            _settingsButton.ButtonPressed = false;
            _pacer.Reset();
        }
    }

    // What the view keeps of a game starts anew with the game it takes: the road being drawn, what was drawn last, and the told result.
    void TakeGame(Game game)
    {
        _drawing = new RoadDrawing(game);
        _castlesDrawn = 0;
        _flagsDrawn = 0;
        _objectWatch = new();
        _roadsDrawn = 0;
        _buildingsDrawn = 0;
        _revisionDrawn = 0;
        DrawPreview();
        _resultMessage = new ResultMessage(game.Winner);
    }

    /// <inheritdoc/>
    public override void _Process(double delta)
    {
        if (_game is not null)
        {
            // The frame rate does not set the tick rate: whole ticks are due, the fraction carries, up to the pacer's bound.
            // A tick moves the clock, so UpdateObjects below builds the settlers' new positions into the sprites.
            for (var due = _pacer.Due(delta); due > 0; due--)
            {
                var start = Stopwatch.GetTimestamp();
                _game.Tick();
                Ticked?.Invoke(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }

            _ticks.Text = SeedBarTime.Of(_game.TickCount, _pacer.Paused);
            _logs.Text = CastleReadout.Bar(_game);
            RefreshResult(delta);
            RefreshNotice(delta);
            RefreshSettings();
            RefreshStoragePanel();
            // Evaluated each frame, so the watch sees every change.
            var objectsChanged = _objectWatch.Changed(_game);
            if (
                objectsChanged
                || ObjectDraws.CastleCount(_game) != _castlesDrawn
                || _game.Flags.Count != _flagsDrawn
                || _game.Network.Roads.Count != _roadsDrawn
                || _game.Buildings.Count != _buildingsDrawn
                || _game.Revision != _revisionDrawn
            )
            {
                // The castle stands, a flag went up, a road was built, a hut stands, something was taken
                // down, or an object or a good on a flag changed: draw it.
                _revisionDrawn = _game.Revision;
                _castlesDrawn = ObjectDraws.CastleCount(_game);
                _flagsDrawn = _game.Flags.Count;
                _roadsDrawn = _game.Network.Roads.Count;
                _buildingsDrawn = _game.Buildings.Count;
                Redraw();
            }

            _frameCounter = _game.Clock.Now;
        }
        else
        {
            for (var due = _framePacer.Due(delta); due > 0; due--)
            {
                _frameCounter = (ushort)(_frameCounter + 8);
            }
        }

        if (_frameCounter != _framesDrawn)
        {
            UpdateObjects();
        }

        // The keys move the view at the same screen speed at every zoom.
        var step = (float)(KeySpeed * delta) / _zoom.Scale;
        var x = (Input.IsKeyPressed(Key.Right) ? step : 0) - (Input.IsKeyPressed(Key.Left) ? step : 0);
        var y = (Input.IsKeyPressed(Key.Down) ? step : 0) - (Input.IsKeyPressed(Key.Up) ? step : 0);
        if (_seed.HasFocus())
        {
            x = y = 0;
        }

        // The camera moves in whole pixels; the fraction carries to the next frame so a high frame rate still moves.
        _keyCarry += new Vector2(x, y);
        var dx = (int)_keyCarry.X;
        var dy = (int)_keyCarry.Y;
        _keyCarry -= new Vector2(dx, dy);
        if (dx != 0 || dy != 0)
        {
            _camera.Move(dx, dy);
        }

        _zoom.Fit(_camera, _canvas.Size.X, _canvas.Size.Y);
        _world.Scale = new Vector2(_zoom.Scale, _zoom.Scale);
        _world.Position = _canvas.Size / 2f - new Vector2(_camera.X, _camera.Y) * _zoom.Scale;
    }

    /// <inheritdoc/>
    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is not InputEventKey key)
        {
            return;
        }

        var bare = key.Keycode switch
        {
            Key.Escape => MapKey.Escape,
            Key.Plus => MapKey.Plus,
            Key.Equal => MapKey.Equal,
            Key.KpAdd => MapKey.KeypadAdd,
            Key.Minus => MapKey.Minus,
            Key.KpSubtract => MapKey.KeypadSubtract,
            Key.P => MapKey.P,
            Key.F5 => MapKey.F5,
            _ => MapKey.Other,
        };
        switch (MapKeys.Action(bare, key.Pressed, key.Echo, _seed.HasFocus()))
        {
            case MapKeyAction.LeaveRoadMode:
                _roadButton.ButtonPressed = false;
                CancelRoad();
                break;
            case MapKeyAction.ZoomIn:
                ZoomAt(Zoom.Step, _canvas.Size / 2f);
                break;
            case MapKeyAction.ZoomOut:
                ZoomAt(1 / Zoom.Step, _canvas.Size / 2f);
                break;
            // The map view has no game and ticks nothing by this pacer, so the key does nothing there.
            case MapKeyAction.TogglePause:
                _pacer.TogglePause();
                break;
            case MapKeyAction.Save:
                SaveGame();
                break;
        }
    }

    // Zooms by the factor and moves the camera so the map point under this canvas position stays under it.
    void ZoomAt(float factor, Vector2 at)
    {
        var fromCenter = at - _canvas.Size / 2f;
        var before = fromCenter / _zoom.Scale;
        _zoom.ByFactor(factor, _camera, _canvas.Size.X, _canvas.Size.Y);
        MoveMap(before - fromCenter / _zoom.Scale);
    }

    void OnCanvasInput(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                _dragging = button.Pressed;
                _canvas.GrabFocus();
                if (button.Pressed)
                {
                    _gesture.Press(button.Position.X, button.Position.Y);
                    _pressView = (_camera.X, _camera.Y, _zoom.Scale, _canvas.Size.X, _canvas.Size.Y);
                }
                else if (_gesture.Release(out var x, out var y))
                {
                    PlaceAt(x, y);
                }

                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                CancelRoad();
                break;
            case InputEventMouseButton
            {
                ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown,
                Pressed: true
            } wheel:
                ZoomAt(wheel.ButtonIndex == MouseButton.WheelUp ? Zoom.Step : 1 / Zoom.Step, wheel.Position);
                break;
            case InputEventMagnifyGesture pinch:
                ZoomAt(pinch.Factor, pinch.Position);
                break;
            case InputEventPanGesture swipe:
                Pan(swipe.Delta * PanGestureSpeed);
                break;
            case InputEventMouseMotion motion when _dragging:
                _gesture.Move(motion.Position.X, motion.Position.Y);
                Pan(-motion.Relative);
                break;
        }
    }

    // A click asks the game for the castle, or with the flag button pressed a flag, on the node under it. The node is
    // picked against the view as it was drawn when the button went down (camera, zoom scale, and canvas size): a hand
    // that strays within the slop of a click still pans the view a little, and a zoom or a resize during the press
    // changes none of the three.
    void PlaceAt(double screenX, double screenY)
    {
        if (_game is null || _state.Map is null)
        {
            return;
        }

        var (x, y) = MapPicking.Pick(
            _state.Map,
            _pressView.X,
            _pressView.Y,
            _pressView.Scale,
            _pressView.Width,
            _pressView.Height,
            screenX,
            screenY,
            ObjectDraws.FlagGeometry
        );
        // ClickDecision decides from the pressed buttons: the road is drawn outside the game, a node at a time, and one
        // command builds it where it reaches a flag.
        var mode = new ClickMode
        {
            Road = _roadButton.ButtonPressed,
            Remove = _removeButton.ButtonPressed,
            Geologist = _geologistButton.ButtonPressed,
            Attack = _attackButton.ButtonPressed,
            AttackCount = (int)_attackCount.Value,
            Flag = _flagButton.ButtonPressed,
            Buildings = _buildButtons.Where(entry => entry.Button.ButtonPressed).Select(entry => entry.Type).ToList(),
        };
        var outcome = ClickDecision.Decide(mode, _game, _state.Map, _drawing, _game.RemovalCommandAt, x, y);
        if (outcome.Command is { } command)
        {
            _game.Enqueue(command);
        }
        else if (outcome.Open is { } storage)
        {
            OpenStoragePanel(storage);
        }

        if (mode.Road && _drawing is not null)
        {
            DrawPreview();
        }
    }

    // Stand-in for the original's build panel: one toggle for each building type the placement builds for the loaded rule tables'
    // catalog. While one is pressed a click asks for a building site of that type on the node under it, tied to the flag south-east of
    // it (docs/rules/build-sites.md). The panel stays empty where the tables did not load. The original's labels set the width of the
    // panel's columns; an added type's label is trimmed to that width, so an added type never widens the panel or narrows the map.
    void BuildPanelButtons(RuleTables tables)
    {
        _buildButtons =
        [
            .. BuildingPlacement
                .PlaceableOf(tables.Catalog)
                .Select(type =>
                {
                    var added = !BuildingPlacement.Types.Contains(type);
                    var button = new Button
                    {
                        Text = PanelText(type),
                        ToggleMode = true,
                        Visible = _gameView,
                        FocusMode = FocusModeEnum.None,
                        ClipText = added,
                        TextOverrunBehavior = added
                            ? TextServer.OverrunBehavior.TrimEllipsis
                            : TextServer.OverrunBehavior.NoTrimming,
                        TooltipText = added ? PanelText(type) : "",
                    };
                    button.Toggled += pressed =>
                    {
                        if (pressed)
                        {
                            ReleaseToolsExcept(button);
                        }

                        // The reach markers follow the pressed build button.
                        if (_workAreasButton.ButtonPressed)
                        {
                            Redraw();
                        }
                    };
                    _buildPanel.AddChild(button);

                    return (button, type);
                }),
        ];
    }

    // Releases the flag, road, build, remove, geologist, and attack toggles but the one kept (none where it is null): at most one tool is on.
    void ReleaseToolsExcept(BaseButton? keep)
    {
        BaseButton[] tools =
        [
            _flagButton,
            _roadButton,
            .. _buildButtons.Select(entry => entry.Button),
            _removeButton,
            _geologistButton,
            _attackButton,
        ];
        foreach (var tool in tools.Where(tool => tool != keep))
        {
            tool.ButtonPressed = false;
        }
    }

    // Drops the road being drawn: nothing was built, so nothing is left behind.
    void CancelRoad()
    {
        _drawing?.Cancel();
        DrawPreview();
    }

    // The road being drawn as a line over the nodes it passes, in every copy of the map: a stand-in, where the original
    // draws the road's strips into the map as it is drawn. Over the line, the road markers of its end and the end's six
    // neighbors (docs/rules/roads.md, "The road markers"). Redraw runs this too, so a change of the game around the end
    // reaches the markers.
    void DrawPreview()
    {
        foreach (var child in _preview.GetChildren())
        {
            child.QueueFree();
        }

        if (_drawing is not { Active: true } || _state?.Map is not { } map)
        {
            return;
        }

        var points = _drawing
            .Nodes.Select(node =>
            {
                var (px, py) = Camera.NodePosition(node.X, node.Y);
                var height = map.At(node.X, node.Y).Height;

                return new Vector2(px, py - height * TerrainTriangles.HeightStep);
            })
            .ToArray();
        foreach (var (x, y) in _camera.Copies())
        {
            var line = new Line2D
            {
                Points = points,
                Width = 3,
                DefaultColor = new Color(1, 1, 1),
                Position = new Vector2(x, y),
            };
            _preview.AddChild(line);
        }

        var markerMesh = RoadMarkerMesh();
        var markerMaterial = markerMesh is null
            ? null
            : LayerMaterial(
                _roadMarkerLayers,
                "Objects",
                "the road markers",
                ref _roadMarkerMaterial,
                ref _roadMarkerImages
            );
        if (markerMaterial is null)
        {
            return;
        }

        // The road markers paint over the build markers and the road line of every copy.
        foreach (var (x, y) in _camera.Copies())
        {
            _preview.AddChild(
                new MeshInstance2D
                {
                    Mesh = markerMesh,
                    Material = markerMaterial,
                    Position = new Vector2(x, y),
                    ZAsRelative = false,
                    ZIndex = 4,
                }
            );
        }
    }

    // Moves the view by a distance in screen pixels.
    void Pan(Vector2 screen) => MoveMap(screen / _zoom.Scale);

    // Moves the view by a distance in map pixels. The camera moves in whole pixels; the fraction carries to the next
    // move, so slow drags at a high zoom and the zoom's own shifts add up without drift.
    void MoveMap(Vector2 map)
    {
        _dragCarry += map;
        var (mx, my) = ((int)_dragCarry.X, (int)_dragCarry.Y);
        _dragCarry -= new Vector2(mx, my);
        _camera.Move(mx, my);
    }

    void Apply(string seedText)
    {
        var changed = _state.Apply(seedText, _size.GetItemId(_size.Selected));
        if (changed)
        {
            _camera = new Camera(_state.Map!.Size);
            StartGame();
            Redraw();
        }

        ShowMessage();
    }

    void ShowMessage()
    {
        _message.Text = ViewMessage.Of(
            graphics: _graphicsProblem,
            state: _state.Problem,
            objects: _objectsProblem,
            roads: _roadsProblem,
            settlers: _settlersProblem
        );
        _message.Modulate = new Color(1, 0.4f, 0.4f);
    }

    void RefreshResult(double seconds)
    {
        _resultMessage.Update(_game!.Winner, seconds);
        _result.Text = _resultMessage.Text;
        _result.Visible = _resultMessage.Text.Length > 0;
    }

    void Redraw()
    {
        foreach (var child in _world.GetChildren())
        {
            if (child != _preview)
            {
                child.QueueFree();
            }
        }

        if (_state.Map is null || _source is null)
        {
            return;
        }

        var meshes = BuildMeshes(_source, TerrainTriangles.Of(_state.Map), _state.Map.Size);
        var roadMesh = BuildRoadMesh(_source, _state.Map);
        var waterMesh = BuildWaterMesh(_source, _state.Map);
        if (SurfaceMaterial() is not { } surface)
        {
            return;
        }

        var waterMaterial = waterMesh is null ? null : WaterMaterial();
        if (waterMesh is not null && waterMaterial is null)
        {
            return;
        }

        // The build markers are judged once for the whole map and drawn in every wrap copy.
        var markerMesh = BuildMarkerMesh(_source);
        var markerMaterial = markerMesh is null
            ? null
            : LayerMaterial(_markerLayers, "Objects", "the build markers", ref _markerMaterial, ref _markerImages);
        if (markerMesh is not null && markerMaterial is null)
        {
            return;
        }

        // The work-area tint is judged once for the whole map and drawn in every wrap copy.
        var tintMesh = WorkAreaMesh();
        var reachMesh = ReachMarkerMesh();
        _framesDrawn = _frameCounter;
        _spriteNodes.Clear();
        _waterNodes.Clear();
        foreach (var (x, y) in _camera.Copies())
        {
            var copy = new Node2D { Position = new Vector2(x, y) };
            foreach (var mesh in meshes)
            {
                copy.AddChild(new MeshInstance2D { Mesh = mesh, Material = surface });
            }

            // The roads are strips over the terrain of the whole map and under the objects; the border posts are drawn with
            // them, so the objects cover the posts too.
            if (roadMesh is not null)
            {
                copy.AddChild(new MeshInstance2D { Mesh = roadMesh, Material = surface });
            }

            // The water ripples paint over the terrain and the roads of their copy where the surface color shows, so the
            // screen is copied after this copy's terrain and roads are drawn. A source that draws no ripple makes no copy.
            if (waterMaterial is not null)
            {
                copy.AddChild(new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport });
                var water = new MeshInstance2D { Mesh = waterMesh, Material = waterMaterial };
                copy.AddChild(water);
                _waterNodes.Add(water);
            }

            // Objects and settlers paint over the terrain of every copy: an absolute z index above the terrain's 0. Their
            // meshes are set by UpdateSprites.
            var sprites = new Node2D { ZAsRelative = false, ZIndex = 1 };
            copy.AddChild(sprites);
            _spriteNodes.Add(sprites);

            // The work-area tint paints over the objects and the settlers of every copy, so a forest's area stays visible, and
            // under the markers.
            if (tintMesh is not null)
            {
                copy.AddChild(
                    new MeshInstance2D
                    {
                        Mesh = tintMesh,
                        ZAsRelative = false,
                        ZIndex = 2,
                    }
                );
            }

            // The markers paint over the terrain, the objects, and the settlers of every copy.
            if (markerMesh is not null)
            {
                copy.AddChild(
                    new MeshInstance2D
                    {
                        Mesh = markerMesh,
                        Material = markerMaterial,
                        ZAsRelative = false,
                        ZIndex = 3,
                    }
                );
            }

            // The reach markers paint over the build markers of every copy, so both show where Build help is on too.
            if (reachMesh is not null)
            {
                copy.AddChild(
                    new MeshInstance2D
                    {
                        Mesh = reachMesh,
                        ZAsRelative = false,
                        ZIndex = 3,
                    }
                );
            }

            _world.AddChild(copy);
        }

        UpdateSprites();
        DrawPreview();
    }

    // The objects at the current frame counter, in the nodes Redraw made: an animated object shows its next frame.
    void UpdateObjects()
    {
        _framesDrawn = _frameCounter;
        if (_state.Map is null || _source is null || _spriteNodes.Count == 0)
        {
            return;
        }

        var waterMesh = BuildWaterMesh(_source, _state.Map);
        if ((waterMesh is not null) != (_waterNodes.Count > 0))
        {
            // The source's ripples came or went with the animation step: the copies of the screen change with them.
            Redraw();
            return;
        }

        // The step may have drawn images the array does not hold yet: the material takes them in then. Where the ripples
        // pass the layer limit they draw nothing, and the objects and the settlers still draw.
        var waterMaterial = waterMesh is null ? null : WaterMaterial();
        foreach (var node in _waterNodes)
        {
            node.Mesh = waterMaterial is null ? null : waterMesh;
            node.Material = waterMaterial;
        }

        UpdateSprites();
    }

    // The objects and the walking settlers in the nodes Redraw made, one mesh per run of ObjectQuads.Runs, the same in
    // every wrap copy: a settler paints after the objects of its row and before those of the rows below. The animation
    // steps come from the frame counter and the game's clock, not from the frame time. A node past the runs draws nothing,
    // and so does a run whose material failed.
    void UpdateSprites()
    {
        if (_state.Map is null || _source is null || _spriteNodes.Count == 0)
        {
            return;
        }

        // A term the source has no image for draws nothing: the render loop neither throws nor warns.
        var settlers =
            _game is not null && _settlerFigures is not null
                ? _settlerFigures.Draws(_state.Map, _game.Settlers, _game.Clock.Now)
                : [];
        var runs = ObjectQuads.Runs(
            ObjectDraws.Of(
                _state.Map,
                _game?.Players.CastleOf(0),
                _game?.Buildings,
                _game is null ? null : ObjectDraws.FlagGoodsOf(_game),
                _frameCounter,
                // The game's current clock, never the frame counter, which lags it by one update.
                _game?.Clock.Now
                    ?? 0,
                _source.Flames,
                _tables?.Catalog,
                _game is null ? null : ObjectDraws.OtherCastlesOf(_game)
            ),
            settlers,
            _source,
            _objectLayers,
            _settlerLayers,
            _state.Map.Size.Height,
            BandRows
        );

        // The runs may have drawn images the arrays do not hold yet: the materials take them in then. A kind whose images
        // pass the layer limit has no material and draws nothing; the other kind still draws. A kind's material is asked
        // for only where it has a run.
        var objectMaterial = runs.Any(run => run.Kind == RunKind.Objects) ? ObjectMaterial() : null;
        var settlerMaterial = runs.Any(run => run.Kind == RunKind.Settlers) ? SettlerMaterial() : null;
        var meshes = runs.Select(run =>
            {
                var material = run.Kind == RunKind.Objects ? objectMaterial : settlerMaterial;
                var mesh = material is null
                    ? null
                    : BuildQuadMesh(run.Quads.Select(q => (q.X, q.Y, q.Width, q.Height, LayerColor(q.Layer))));

                return (Mesh: mesh, Material: material);
            })
            .ToList();

        // Every node is set again, since a run's place in the list moves with every build: a node never keeps a mesh
        // without its material.
        foreach (var sprites in _spriteNodes)
        {
            while (sprites.GetChildCount() < meshes.Count)
            {
                sprites.AddChild(new MeshInstance2D());
            }

            for (var index = 0; index < sprites.GetChildCount(); index++)
            {
                var node = sprites.GetChild<MeshInstance2D>(index);
                node.Mesh = index < meshes.Count ? meshes[index].Mesh : null;
                node.Material = index < meshes.Count ? meshes[index].Material : null;
            }
        }
    }

    // One mesh of the build markers of the view's player (player 0) while Build help is pressed; null where it is off, in
    // the map view, or where the source draws none.
    ArrayMesh? BuildMarkerMesh(IGraphicsSource source)
    {
        if (_game is null || !_buildHelpButton.ButtonPressed)
        {
            return null;
        }

        return MarkerMesh(BuildMarkerDraws.Of(_game, 0), source, _markerLayers);
    }

    // One mesh of the work-area tint of the view's player (player 0) while Work areas is pressed: a translucent diamond on each
    // marked node, plain shapes in one color. Null where it is off, in the map view, or where no node is marked.
    ArrayMesh? WorkAreaMesh()
    {
        if (_game is null || !_workAreasButton.ButtonPressed)
        {
            return null;
        }

        var draws = WorkAreaDraws.Of(_game, 0);
        if (draws.Count == 0)
        {
            return null;
        }

        const float HalfWidth = Camera.NodeSpacing / 2f;
        const float HalfHeight = Camera.RowSpacing / 2f;
        var tint = new Color(1f, 0.85f, 0.2f, 0.35f);
        var vertices = new Vector2[draws.Count * 6];
        var colors = new Color[draws.Count * 6];
        for (var index = 0; index < draws.Count; index++)
        {
            var (x, y) = (draws[index].X, draws[index].Y);
            Vector2 top = new(x, y - HalfHeight);
            Vector2 right = new(x + HalfWidth, y);
            Vector2 bottom = new(x, y + HalfHeight);
            Vector2 left = new(x - HalfWidth, y);
            var at = index * 6;
            (vertices[at], vertices[at + 1], vertices[at + 2]) = (top, right, bottom);
            (vertices[at + 3], vertices[at + 4], vertices[at + 5]) = (top, bottom, left);
            for (var corner = 0; corner < 6; corner++)
            {
                colors[at + corner] = tint;
            }
        }

        return TriangleMesh(vertices, colors);
    }

    // One mesh of the reach markers while Work areas and the build button of a gatherer are pressed: a filled green disc where the
    // worker would find a target, a red ring where he would find none. Null where no marker shows.
    ArrayMesh? ReachMarkerMesh()
    {
        if (_game is null || !_workAreasButton.ButtonPressed)
        {
            return null;
        }

        if (_buildButtons.FirstOrDefault(entry => entry.Button.ButtonPressed) is not { Button: not null } pressed)
        {
            return null;
        }

        var draws = ReachMarkerDraws.Of(_game, 0, pressed.Type);
        if (draws.Count == 0)
        {
            return null;
        }

        const int Sides = 12;
        const float Outer = 5f;
        const float Inner = 3f;
        var inReach = new Color(0.2f, 0.9f, 0.2f);
        var outOfReach = new Color(0.95f, 0.2f, 0.2f);
        var vertices = new System.Collections.Generic.List<Vector2>();
        var colors = new System.Collections.Generic.List<Color>();
        foreach (var draw in draws)
        {
            var center = new Vector2(draw.X, draw.Y);
            for (var side = 0; side < Sides; side++)
            {
                var from = Vector2.FromAngle(Mathf.Tau * side / Sides);
                var to = Vector2.FromAngle(Mathf.Tau * (side + 1) / Sides);
                if (draw.InReach)
                {
                    vertices.AddRange([center, center + from * Outer, center + to * Outer]);
                    colors.AddRange([inReach, inReach, inReach]);
                }
                else
                {
                    vertices.AddRange([center + from * Inner, center + from * Outer, center + to * Outer]);
                    vertices.AddRange([center + from * Inner, center + to * Outer, center + to * Inner]);
                    colors.AddRange([outOfReach, outOfReach, outOfReach, outOfReach, outOfReach, outOfReach]);
                }
            }
        }

        return TriangleMesh([.. vertices], [.. colors]);
    }

    // One mesh of plain triangles: each three vertices make one, each vertex in its color.
    static ArrayMesh TriangleMesh(Vector2[] vertices, Color[] colors)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        return mesh;
    }

    // One mesh of the road markers of the road being drawn; null where none is drawn or the source draws none.
    ArrayMesh? RoadMarkerMesh() =>
        _game is null || _drawing is null || _source is null
            ? null
            : MarkerMesh(RoadMarkerDraws.Of(_game, _drawing), _source, _roadMarkerLayers);

    // One flat mesh of marker draws, each image in its layer; null where the source draws none of them.
    ArrayMesh? MarkerMesh(
        System.Collections.Generic.IReadOnlyList<ObjectTerm> draws,
        IGraphicsSource source,
        ImageLayers layers
    )
    {
        var quads = ObjectQuads.Flat(draws, source, layers);

        return quads.Count == 0
            ? null
            : BuildQuadMesh(quads.Select(q => (q.X, q.Y, q.Width, q.Height, LayerColor(q.Layer))));
    }

    // The material of the settlers' images.
    ShaderMaterial? SettlerMaterial() =>
        LayerMaterial(_settlerLayers, "Objects", "the settlers", ref _settlerMaterial, ref _settlerImages);

    // One mesh of every road strip and border post of the map, or null where there is none or the source draws none.
    ArrayMesh? BuildRoadMesh(IGraphicsSource source, Map map)
    {
        var quads = TerrainQuads.Edges(map, source, _layers);

        return quads.Count == 0
            ? null
            : BuildQuadMesh(quads.Select(q => (q.X, q.Y, q.Width, q.Height, LayerColor(q.Layer))));
    }

    // The material of the terrain and the roads.
    ShaderMaterial? SurfaceMaterial() =>
        LayerMaterial(_layers, "Objects", "the terrain and the roads", ref _surfaceMaterial, ref _surfaceLayers);

    // The material of the objects.
    ShaderMaterial? ObjectMaterial() =>
        LayerMaterial(_objectLayers, "Objects", "the objects", ref _objectMaterial, ref _objectImages);

    // The material of the water ripples: the ripples' images, and the surface color they show over.
    ShaderMaterial? WaterMaterial()
    {
        var material = LayerMaterial(_rippleLayers, "Water", "the water", ref _waterMaterial, ref _rippleImages);
        if (material is not null && _rippleSurface is { } surface)
        {
            material.SetShaderParameter(
                "surface",
                new Color(surface[0] / 255f, surface[1] / 255f, surface[2] / 255f, surface[3] / 255f)
            );
        }

        return material;
    }

    // A material of <paramref name="shader"/> over every image in <paramref name="layers"/>, one array texture layer
    // each. An image a draw added goes into its layer; the texture is built again only where the shape of
    // <paramref name="layers"/> grew. <paramref name="built"/> counts the images uploaded. Null, with the problem shown,
    // where the images pass the GPU's layer limit.
    ShaderMaterial? LayerMaterial(
        ImageLayers layers,
        string shader,
        string what,
        ref ShaderMaterial? material,
        ref int built
    )
    {
        var images = layers.Images;
        if (images.Count > MaxArrayLayers)
        {
            _graphicsProblem = $"{what} need {images.Count} images, more than the {MaxArrayLayers} layers of the GPU";
            GD.PrintErr($"map view: {_graphicsProblem}");
            ShowMessage();

            return null;
        }

        var (count, width, height) = layers.Shape;
        var sprites = material?.GetShaderParameter("sprites").As<Texture2DArray>();
        if (
            material is null
            || sprites is null
            || sprites.GetLayers() != count
            || sprites.GetWidth() != width
            || sprites.GetHeight() != height
        )
        {
            // The layers past the images are blank: an empty map's one layer gives the shader a texture to bind.
            var textures = new Godot.Collections.Array<Image>();
            for (var layer = 0; layer < count; layer++)
            {
                textures.Add(LayerImage(layer < images.Count ? images[layer] : ObjectImage.Empty, width, height));
            }

            sprites = new Texture2DArray();
            sprites.CreateFromImages(textures);
            material ??= new ShaderMaterial { Shader = GD.Load<Shader>($"res://src/Viewer/{shader}.gdshader") };
            material.SetShaderParameter("sprites", sprites);
        }
        else
        {
            for (var layer = built; layer < images.Count; layer++)
            {
                sprites.UpdateLayer(LayerImage(images[layer], width, height), layer);
            }
        }

        built = images.Count;

        return material;
    }

    // One array texture layer of <paramref name="image"/>, at the top left of a width x height layer.
    static Image LayerImage(ObjectImage image, int width, int height) =>
        Image.CreateFromData(width, height, false, Image.Format.Rgba8, image.Padded(width, height).Rgba);

    // The vertex color that carries an image's array texture layer to Objects.gdshader and Water.gdshader.
    static Color LayerColor(int layer)
    {
        var (red, green) = SpriteLayer.Channels(layer);

        return new Color(red, green, 0, 1);
    }

    // The corners of a quad in the order its two triangles use them.
    static readonly (int X, int Y)[] Corners = [(0, 0), (1, 0), (1, 1), (0, 1)];

    // One mesh of quads: each quad is a rectangle at its position, its color carrying the array texture layers.
    static ArrayMesh BuildQuadMesh(
        System.Collections.Generic.IEnumerable<(int X, int Y, int Width, int Height, Color Color)> quads
    )
    {
        var vertices = new System.Collections.Generic.List<Vector2>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var colors = new System.Collections.Generic.List<Color>();
        var indices = new System.Collections.Generic.List<int>();
        foreach (var quad in quads)
        {
            var origin = new Vector2(quad.X, quad.Y);
            var first = vertices.Count;
            foreach (var (cx, cy) in Corners)
            {
                var corner = new Vector2(cx * quad.Width, cy * quad.Height);
                vertices.Add(origin + corner);
                uvs.Add(corner);
                colors.Add(quad.Color);
            }

            indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        return mesh;
    }

    // One mesh of the water ripples of the whole map at the frame counter, the layer in COLOR; null where the source
    // draws none.
    ArrayMesh? BuildWaterMesh(IGraphicsSource source, Map map)
    {
        var (quads, surface) = ObjectQuads.Ripples(ObjectDraws.WaterOf(map, _frameCounter), source, _rippleLayers);
        _rippleSurface = surface ?? _rippleSurface;

        return quads.Count > 0
            ? BuildQuadMesh(quads.Select(q => (q.X, q.Y, q.Width, q.Height, LayerColor(q.Layer))))
            : null;
    }

    // One mesh per band of rows, so the painting order of the rows holds across bands (each band is added after the
    // one above it) and no mesh grows with the map. A triangle is four vertices: the corners of its image.
    System.Collections.Generic.List<ArrayMesh> BuildMeshes(
        IGraphicsSource source,
        System.Collections.Generic.List<TerrainTriangle> triangles,
        MapSize size
    )
    {
        var meshes = new System.Collections.Generic.List<ArrayMesh>();
        foreach (var band in TerrainQuads.Bands(triangles, source, _layers, size.Height, BandRows))
        {
            meshes.Add(BuildQuadMesh(band.Select(q => (q.X, q.Y, q.Width, q.Height, LayerColor(q.Layer)))));
        }

        return meshes;
    }
}
