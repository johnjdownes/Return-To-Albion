using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Godot;

using Refii.Core;
using Refii.Titles.Fable2.PubGames.Framework;
using Refii.Textures;
using Refii.Titles.Fable2.PubGames;

namespace Refii.Titles.Fable2.PubGames.MageDice;

public partial class MageDiceHost : Node, IPubGameSession
{
    public const string GameName = "Magedice";

    public const int Unset = -1;

    [Export]
    public string GameRoot { get; set; } = "assets/game";

    [Export]
    public string Language { get; set; } = "en";

    [Export]
    public int AiPlayers { get; set; } = Unset;

    [Export]
    public ulong Seed { get; set; }

    [Export]
    public int Skin { get; set; } = Unset;

    [Export]
    public string Variant { get; set; } = "CowAndCorset1";

    [Export]
    public int BuyIn { get; set; } = Unset;

    [Export]
    public int StartingGold { get; set; } = 2000;

    /// <summary>The guest's player, as <c>sub_82EF18A0</c> hands it over; null in a harness.</summary>
    public PubGameSeed? Profile { get; set; }

    /// <summary>Where the game's fscommands go besides the trace: the guest, in a session.</summary>
    public IPubGameHost? Guest { get; set; }

    [Export]
    public bool ShowDiagnostics { get; set; } = true;

    private MageDice _game = null!;
    private Player _human = null!;
    private Node2D _view = null!;
    private Label _status = null!;
    private PubStopwatchTimer _timer = null!;
    private PubGameCommandSink _commands = null!;
    private MageDiceOverlayManager _overlays = null!;

    private SwfSceneUi? _sceneUi;
    private IPubClip _root = null!;
    private Vector2 _stageSize = new(640f, 462f);

    private double _fpsAccumulator;
    private int _fpsFrames;
    private double _fps;
    private bool _ready;
    private bool _failed;

    /// <summary>The stage loading on a worker; null before it starts and once it is in.</summary>
    private PubGameSceneLoad? _sceneLoad;

    private PubGamesSet? _set;
    private PubGameEntry? _entry;

    public MageDice Game => _game;

    public SwfSceneUi? SceneUi => _sceneUi;

    /// <summary>The board's timelines freed with it, when <c>pubgame_release_on_close</c> is on.</summary>
    public override void _Notification(int what)
    {
        _sceneLoad?.Discard(what);
        _sceneUi?.ReleaseOnPredelete(what);
    }

    public override void _Ready()
    {
        Engine_TexEnhance.EnsureRegistered();

        _view = new Node2D();
        AddChild(_view);

        _status = new Label { Position = new Vector2(8, 8), Visible = ShowDiagnostics };
        AddChild(_status);

        try
        {
            if (!Load())
            {
                FailStart("mage dice not found under " + GameRoot);
                return;
            }
        }
        catch (Exception exception)
        {
            FailStart($"mage dice: failed to start ({exception.Message})");
            return;
        }

        // Not ready yet: the stage loads on a worker, and AwaitScene finishes the start.
    }

    private bool Load()
    {
        string root = ResolveRoot();
        PubGamesSet? set = PubGamesCatalog.Discover(root);
        PubGameEntry? game = set?.Games.FirstOrDefault(g => g.Name.Contains("magedice"));
        if (set is null || game is null)
        {
            return false;
        }

        _set = set;
        _entry = game;
        _sceneLoad = PubGameSceneLoad.Begin(GameName, root);
        return true;
    }

    /// <summary>The rest of the start, once the stage is in (see <see cref="AwaitScene"/>).</summary>
    private bool FinishLoad()
    {
        PubGamesSet set = _set!;
        PubGameEntry game = _entry!;

        _timer = new PubStopwatchTimer();
        var random = new PubRandom(ResolveSeed());
        _commands = new PubGameCommandSink { Forward = Guest };
        _game = new MageDice(_commands, _timer, random, _root);

        LoadLocalization(set, game);
        List<string> applied = ApplySettings(set, game);
        GD.Print($"[pubgame] settings: {string.Join(", ", applied)}");
        WarnIfTableMissing(applied);

        PubGameSeed seed = Profile ?? PubGameSeed.Default(StartingGold);
        _human = seed.CreateHuman(_game);
        seed.ApplyAfterSettings(_game);

        _overlays = new MageDiceOverlayManager(_game, _root);
        _game.OverlayManager = _overlays;
        _game.Initialize();
        _game.Run();

        if (System.Environment.GetEnvironmentVariable("REFII_MAGEDICE_AUTOPLAY") is "1")
        {
            _game.AutoPlay = true;
            GD.Print("[pubgame] autoplay on (REFII_MAGEDICE_AUTOPLAY)");
        }

        string force = System.Environment.GetEnvironmentVariable("REFII_MAGEDICE_FORCE")
            ?? string.Empty;
        if (force.Length != 0)
        {
            var values = new List<int>();
            foreach (string part in force.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(part.Trim(), out int value))
                {
                    values.Add(value);
                }
            }

            _game.ForceReels(values);
            GD.Print($"[pubgame] forcing reels [{string.Join(" ", values)}]");
        }

        GD.Print(
            $"[pubgame] {game.Name} from {set.Root}: scene {_sceneUi!.ScenePath}, " +
            $"{_stageSize.X:0}x{_stageSize.Y:0} stage, variant '{_game.VariantName}', " +
            $"{_game.Variant.GameType} reels");

        return true;
    }

    /// <summary>
    /// Asked every frame while the stage loads on its worker; when it is in, the rest of the start
    /// (everything that needs the stage) runs here on the main thread. The guest keeps its own
    /// loading screen up meanwhile (see <see cref="IPubGameSession.Failed"/>).
    /// </summary>
    private void AwaitScene()
    {
        if (_sceneLoad is not { } load)
        {
            return;
        }

        switch (load.Poll(_view, out SwfSceneUi? ui))
        {
            case PubGameAsyncLoad<Node2D>.State.Pending:
                return;
            case PubGameAsyncLoad<Node2D>.State.Failed:
                _sceneLoad = null;
                FailStart(GameName + $": the scene ui did not load ({load.Error}); the board does not open");
                return;
        }

        _sceneLoad = null;
        bool started;
        try
        {
            _sceneUi = ui;
            _root = ui!.Root;
            _stageSize = ui.StageSize;
            started = FinishLoad();
        }
        catch (Exception exception)
        {
            GD.PrintErr($"[pubgame] {GameName}: finishing the start threw: {exception}");
            FailStart(GameName + ": the board did not start");
            return;
        }

        if (!started)
        {
            FailStart(GameName + ": the board did not start");
            return;
        }

        _ready = true;
    }

    private void FailStart(string message)
    {
        _status.Text = message;
        _status.Visible = true;
        GD.PushWarning($"[pubgame] {message}");
        _failed = true;
    }

    private List<string> ApplySettings(PubGamesSet set, PubGameEntry game)
    {
        PubGameSettings? shared = File.Exists(set.SettingsPath)
            ? PubGamesText.ParseSettings(File.ReadAllBytes(set.SettingsPath), out _)
            : null;

        string ownPath = Path.Combine(game.Folder, PubGamesCatalog.SettingsFileName);
        PubGameSettings? own = File.Exists(ownPath)
            ? PubGamesText.ParseSettings(File.ReadAllBytes(ownPath), out _)
            : null;

        string wanted = System.Environment.GetEnvironmentVariable("REFII_MAGEDICE_VARIANT")
            ?? string.Empty;
        _game.VariantName = wanted.Length != 0 ? wanted : Variant;
        List<string> applied = MageDiceConfig.Apply(_game, shared, own);

        if (AiPlayers != Unset)
        {
            _game.NumberOfAIPlayers = AiPlayers;
            applied.Add($"override numberOfAIPlayers={AiPlayers}");
        }

        if (Skin != Unset)
        {
            _game.SkinIndex = Skin;
            applied.Add($"override skinIndex={Skin}");
        }

        if (BuyIn != Unset)
        {
            _game.BuyIn = BuyIn;
            applied.Add($"override buyIn={BuyIn}");
        }

        return applied;
    }

    /// <summary>
    /// Says so, loudly, when the table the guest named is not in the file.
    /// </summary>
    /// <remarks>
    /// A VARIATION THAT DOES NOT RESOLVE IS A TABLE WITH THE WRONG STAKES, not a missing label.
    /// See <see cref="PubGameConfig.VariantMissing"/> — the guest hands the name over verbatim,
    /// and what it hands over is whatever the village's GDB holds.
    /// </remarks>
    private static void WarnIfTableMissing(List<string> applied)
    {
        foreach (string entry in applied)
        {
            if (entry.EndsWith(PubGameConfig.VariantMissing, StringComparison.Ordinal))
            {
                GD.PushWarning(
                    $"[pubgame] {entry[..^PubGameConfig.VariantMissing.Length]} is not a table in " +
                    "this game's settings.xml; playing the file's defaults instead");
            }
        }
    }

    private ulong ResolveSeed() => Seed != 0 ? Seed : (ulong)DateTime.UtcNow.Ticks;

    private string ResolveRoot()
    {
        if (Path.IsPathRooted(GameRoot) && PubGamesCatalog.ResolveRoot(GameRoot).Length != 0)
        {
            return GameRoot;
        }

        string shared = Engine_GameData.ResolveWhere(
            candidate => PubGamesCatalog.ResolveRoot(candidate).Length != 0);
        if (shared.Length != 0)
        {
            return shared;
        }

        string fromExe = Path.Combine(
            Path.GetDirectoryName(OS.GetExecutablePath()) ?? string.Empty, GameRoot);
        return Directory.Exists(fromExe) ? fromExe : GameRoot;
    }

    private void LoadLocalization(PubGamesSet set, PubGameEntry game)
    {
        var paths = new List<string>();
        if (set.SharedLocalization.TryGetValue(Language, out string? shared))
        {
            paths.Add(shared);
        }

        if (game.Localization.TryGetValue(Language, out string? own))
        {
            paths.Add(own);
        }

        foreach (string path in paths.Where(File.Exists))
        {
            Dictionary<string, string>? map =
                PubGamesText.ParseLocalization(File.ReadAllBytes(path), out _);
            if (map is null)
            {
                continue;
            }

            foreach ((string id, string text) in map)
            {
                _game.Localizer.SetString(id, text);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (IsQueuedForDeletion())
        {
            return;
        }

        if (!_ready)
        {
            AwaitScene();
            return;
        }

        _driver.Advance(_game, delta);
        GamePad pad = _game.Pad ?? _game.Input.GetKeyboardPadState();

        _sceneUi?.Advance(delta);
        Fit();
        Report(delta, pad);
        _shot.Tick(this);
    }

    private readonly PubGameShot _shot = new();

    private readonly PubGameDriver _driver = new();

    private void Fit() =>
        PubGameStageFit.Apply(_view, GetViewport().GetVisibleRect().Size, _stageSize);

    public bool IsFinished => _ready && _commands.GameOverIssued;

    public bool ReloadRequested => _ready && _commands.ReloadRequested;

    public bool TutorialRequested => _ready && _commands.TutorialRequested;

    public bool Failed => _failed;

    public bool IsReady => _ready;

    PubGame? IPubGameSession.Game => _game;

    private void Report(double delta, GamePad pad)
    {
        if (!ShowDiagnostics)
        {
            return;
        }

        _fpsAccumulator += delta;
        _fpsFrames++;
        if (_fpsAccumulator >= 1.0)
        {
            _fps = _fpsFrames / _fpsAccumulator;
            _fpsAccumulator = 0;
            _fpsFrames = 0;

            if (System.Environment.GetEnvironmentVariable("REFII_MAGEDICE_LOG") is "1")
            {
                GameBoard live = _game.GetBoard(0);
                var faces = new List<string>();
                for (var i = 0; i < _game.Variant.GameType; i++)
                {
                    int v = live.GetSwitch(i).Value;
                    faces.Add(v >= 0 && v < _game.Variant.ReelImages.Count
                        ? _game.Variant.ReelImages[v]
                        : "-");
                }

                GD.Print(
                    $"[magedice] spin {_game.TotalSpins} [{string.Join(" ", faces)}] " +
                    $"bet {live.CostPerSpin()} chips {_human.Chips} " +
                    $"won {live.Paid} chains {live.Chains.Count} " +
                    $"free {live.FreeSpins}/{live.TotalFreeSpins} mult x{live.BonusMultiplier}");
            }
        }

        string device = PubGameInput.DeviceName;

        if (_overlays.AbsorbingInput)
        {
            _status.Text =
                $"{device}   {_fps:F1} fps\n" +
                (_overlays.NeedChipsShowing ? "not enough chips - A visits the bank  B cancels"
                    : _overlays.HelpShowing ? "how to play  left/right pages  B closes"
                    : _overlays.CashOutShowing ? "cash out - A confirms and ends the session"
                    : _overlays.QuitShowing ? "quit? A confirms  B cancels"
                    : _overlays.StandingsShowing ? "session stats - release RT or B closes"
                    : _overlays.QuickTipsShowing ? "paytable - release LT or B closes"
                    : _overlays.BankSubShowing
                        ? $"left/right sets amount: {_overlays.SliderValue}   A confirms  B cancels"
                        : $"bank: {_overlays.SelectedOption}   up/down  A selects  B closes") +
                $"\nchips {_human.Chips}  gold {_human.Gold}  debt {_human.Debt}";
            return;
        }

        GameBoard board = _game.GetBoard(0);
        var reels = new List<string>();
        for (var i = 0; i < _game.Variant.GameType; i++)
        {
            int value = board.GetSwitch(i).Value;
            reels.Add(value >= 0 && value < _game.Variant.ReelImages.Count
                ? _game.Variant.ReelImages[value]
                : "-");
        }

        _status.Text =
            $"{device}   {_fps:F1} fps\n" +
            $"{_game.VariantName}  {_game.Variant.GameType} reels  skin {_game.SkinIndex}\n" +
            $"bet {board.CostPerSpin()} (x{board.BetMultiple})   chips {_human.Chips}\n" +
            $"reels [{string.Join(" ", reels)}]\n" +
            $"spin {_game.TotalSpins}  won {board.RunningPayout}  " +
            $"free {board.FreeSpins}/{board.TotalFreeSpins}  mult x{board.BonusMultiplier}\n" +
            "A spins   left/right adjusts bet   Y bank   LT paytable   RT stats";
    }
}
