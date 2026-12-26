using Refii.Ui;
using Refii.Host;
using Godot;
using Refii.Core;

namespace Refii.Game;

/// <summary>
/// The game, occupying its process's MAIN window.
/// </summary>
/// <remarks>
/// THIS USED TO BE A CHILD `Window`, and that is what put two windows on screen. The game runs
/// in a process spawned by the launcher (see <see cref="GameChildProcess"/>), and that process
/// still boots `main.tscn` — so a child window meant the game's window PLUS the launcher shell
/// that hosted it. Blanking and minimising the shell did not help: it is still a window, in the
/// taskbar and in alt-tab.
///
/// So the game configures the MAIN window instead of creating one. One process, one window,
/// and the same arrangement whether the parent is the packaged launcher or the editor — the
/// editor is simply the Godot app taking the child's place.
///
/// The guest creates no window of its own — see the host bridge's REX_EMBED_HEADLESS.
/// </remarks>
public partial class GameWindow : Node
{
	private static GameWindow? _current;

	/// <summary>
	/// Whether a game window is already up. Exposed so an unattended launcher can tell "the
	/// window opened" from "the press did nothing" — <see cref="Open"/> answers null for both a
	/// refusal and an existing window, which had the auto-driver pressing the primary action
	/// ninety-odd times into an already-running game.
	/// </summary>
	public static bool IsOpen => _current is not null && GodotObject.IsInstanceValid(_current);

	private GameSession? _session;
	private Node? _uiNode;
	private IGameTitleUi? _ui;
	private GameWorld? _world;
	private GameVideo? _video;
	private GameStartup? _startup;
	private GameIdlePower? _idlePower;
	private CanvasLayer? _uiLayer;
	private bool? _canvasLeanSetting;
	private bool _uiAttached;

	/// <summary>Optional OS-specific platform glue attached by child nodes in <c>AndroidGame.tscn</c>.</summary>
	internal IGamePlatformHost? PlatformHost { get; set; }

	/// <summary>Boot the guest with the window. Off opens the window and mounts assets only.</summary>
	public bool StartGuest { get; set; } = true;

	/// <summary>The live session, once <see cref="_Ready"/> has run.</summary>
	public GameSession? Session => _session;

	/// <summary>Whether any title UI node (including titles without an <see cref="IGameTitleUi"/> wrapper) is live.</summary>
	public bool HasActiveUi => _uiNode is not null && IsInstanceValid(_uiNode);

	/// <summary>True once the front end, a title screen, the world, or an error owns the display.</summary>
	private bool GameHasScreen =>
		_ui?.IsRevealed == true || Engine_TitleGame.Active.Input.TitleScreenUp ||
		_world?.Entities is { ReadyForRelease: true } || _stoppedShown;

	/// <summary>Forces a live reload of runtime window/quality settings (e.g. from in-game Options).</summary>
	public void ReloadSettingsNow() => ReloadWindowSettingsFromConfig();

	/// <summary>Returns the title UI's <c>UiLayer</c> once mounted; null until ready.</summary>
	public CanvasLayer? GetUiLayer()
	{
		if (_uiLayer is not null && IsInstanceValid(_uiLayer))
		{
			return _uiLayer;
		}
		return _uiLayer = _uiNode is not null && IsInstanceValid(_uiNode)
			? _uiNode.GetNodeOrNull<CanvasLayer>("UiLayer")
			: null;
	}

	/// <summary>Reveals the armed title, main menu or in-game UI; title state zero is valid when input-ready.</summary>
	public static bool ShouldRevealFrontEnd(
		bool found, Engine_UiModel.FrontEndScreen screen, bool guiUp, bool canPressA, bool hasInGameUi) =>
		hasInGameUi ||
		(found && guiUp && (screen == Engine_UiModel.FrontEndScreen.MainMenu ||
			(screen == Engine_UiModel.FrontEndScreen.Title && canPressA)));

	/// <summary>Whether UI already on screen stays up until both frontend GUI and in-game UI are gone.</summary>
	public static bool FrontEndStaysRevealed(bool revealed, bool guiUp, bool hasInGameUi) =>
		revealed && (guiUp || hasInGameUi);

	/// <summary>Describes observed frontend readiness for diagnostics without synthesizing any guest action.</summary>
	public static string DescribeFrontEndStatus(
		bool found, Engine_UiModel.FrontEndScreen screen, bool guiUp, bool canPressA)
	{
		if (!found || screen == Engine_UiModel.FrontEndScreen.None)
			return "waiting for native frontend";
		if (!guiUp)
			return "waiting for native frontend GUI";
		if (screen == Engine_UiModel.FrontEndScreen.MainMenu)
			return "main menu — select Load Game with the controller";
		return canPressA ? "title — press controller A" : "waiting for native title input readiness";
	}

	private bool _windowFocused = true;
	private int _appliedMaxFps = -1;
	private readonly Engine_FocusPause _focusPause = new();

	public override void _Notification(int what)
	{
		if (what == NotificationWMWindowFocusIn || what == NotificationApplicationFocusIn)
		{
			_windowFocused = true;
		}
		else if (what == NotificationWMWindowFocusOut || what == NotificationApplicationFocusOut)
		{
			_windowFocused = false;
		}

		// The one focus handler (9B-3 AAA-31): mute_unfocused reads it as the frame cap does, and
		// pause_on_focus_loss (9B-6a AAA-36) pauses an offline single-player game on the way out.
		Refii.Audio.Engine_AudioMixer.SetFocused(PlatformHost?.ManagesNativeWindow == true || _windowFocused);
		Engine_TitleGame title = Engine_TitleGame.Active;
		if (_focusPause.Changed(_windowFocused, _windowSettings.PauseOnFocusLoss, PlatformHost?.ManagesNativeWindow == true,
				title.LocalCoop || title.OnlineClient || title.PeerJoined, GameInput.Playing))
		{
			GD.Print("[window] focus lost: pausing (pause_on_focus_loss)");
			PauseIfIdleInWorld();
		}
	}

	private void SetMaxFps(int fps)
	{
		if (_appliedMaxFps == fps)
		{
			return;
		}

		_appliedMaxFps = fps;
		Engine.MaxFps = fps;
	}

	/// <summary>
	/// The window's ground while the game is up: what shows where neither a world nor any screen is drawn. Both
	/// guests hand over between their screens with nothing stated for a frame or more: Fable 3's Startup closes
	/// the splash (`sub_82534198` sets F+0x264, TU3 0x823197F4 / disc 0x82312E90), waits for F's own teardown
	/// (F+0x265, TU3 0x823197FC / disc 0x82312E98), ends (S+0x44 = 1, TU3 0x82319A24 / disc 0x82313094) and only
	/// then builds the game component (TU3 0x82319A9C / disc 0x82313108) whose activation creates the kind-1
	/// loading screen (`CGUIGameComponent_p_vf1` `bl sub_8230C120` TU3 0x82534A70 / disc `bl sub_82307750`
	/// 0x8250F130), which then rises from cover 0. Black, as that loading screen's own cover-0 frames are drawn
	/// (Engine_UiLoadingArt.BackdropAlpha); never Godot's project grey, which is no guest's colour.
	/// </summary>
	public static readonly Color Ground = Colors.Black;

	public override void _Ready()
	{
		_current = this;
		RenderingServer.SetDefaultClearColor(Ground);
		_windowFocused = GetWindow()?.HasFocus() ?? true;
		ProcessPriority = -100;
		Refii.Launcher.Core.CrashReporting.Install();
		Engine_TitleGame.EnsureInstalled();

		if (PlatformHost is { StartupFailure.Length: > 0 } failedHost)
		{
			AddChild(new GamePerfOverlay { Name = "GamePerfOverlay" });
			AddChild(new GameDevMenu { Name = "GameDevMenu" });
			PlatformHost.AttachOverlays(this);
			ShowStopped(failedHost.StartupFailure);
			return;
		}

		// EVERY SETTING GOES TO THE MAIN WINDOW, through DisplayServer rather than Window
		// properties — this node no longer owns a window of its own.
		const int Main = (int)DisplayServer.MainWindowId;
		bool managesNativeWindow = PlatformHost?.ManagesNativeWindow == true;

		// refii.toml owns the window, as it does for the other renderers.
		GameWindowSettings settings = GameWindowSettings.Load();
		GD.Print($"[game] window: {settings}");

		Window root = GetTree().Root;
		Vector2I initialWindowSize;
		if (!managesNativeWindow)
		{
			DisplayServer.WindowSetTitle(Engine_Title.Active.RemakeName, Main);
			Engine_TitleIcon.Apply();
			Vector2I screen = ApplyWindowShape(root, settings);
			DisplayServer.WindowMoveToForeground(Main);
			initialWindowSize = settings.Fullscreen && screen.Y > settings.Size.Y ? screen : root.Size;
		}
		else
		{
			initialWindowSize = root.Size;
			if (initialWindowSize.X > 0 && initialWindowSize.Y > 0)
			{
				Refii.Textures.Engine_TexSemantic.UpdateUiMaxEdgeForResolution(initialWindowSize.X, initialWindowSize.Y);
			}
		}

		// THE FRAME CAP IS THE DRAWING RATE, NOT THE SIM. `GameSession` advances the guest on
		// its own fixed step with a catch-up ceiling, so capping frames here changes how often
		// the world is DRAWN and nothing about how often it is simulated.
		SetMaxFps(settings.MaxFps);
		Refii.Level.Engine_TreeSwayFar.Apply();

		// 3D SCALING LEAVES THE UI ALONE. Godot renders the 3D world at this fraction and
		// upscales it into a full-resolution frame, so the HUD, the books and every glyph stay
		// native — which is the whole reason to prefer this over resizing the window.
		Viewport view = GetViewport();
		Engine_RenderStats.Track(view);
		_windowSettings = PrepareDynamicResolution(settings);
		ApplyViewportQualityAndVsync(root, view, _windowSettings, initialWindowSize, scheduleMailboxSettle: true);
		_onRootSizeChanged = () =>
		{
			if (IsInstanceValid(root) && IsInstanceValid(view))
			{
				SyncViewportQuality(root, view);
			}
		};
		root.SizeChanged += _onRootSizeChanged;
		_onConfigChanged = (key, _) =>
		{
			if (IsRelevantWindowConfigKey(key))
			{
				CallDeferred(MethodName.ReloadWindowSettingsFromConfig);
			}
		};
		Engine_RefiiConfig.OnConfigChanged += _onConfigChanged;

		// The colour-blind correction stands over the whole window, hidden while it is off.
		Refii.Ui.Engine_ColorblindFilter.Ensure();
		Refii.Audio.Engine_AudioMixer.Ensure();
		// pause_on_pad_disconnect: player one's controller gone in play opens the pause menu, as an idle return does.
		GameInput.PlayerPadLost -= PauseIfIdleInWorld;
		GameInput.PlayerPadLost += PauseIfIdleInWorld;

		// Godot renders this window; the guest never draws into it.
		IGamePlatformHost? platform = PlatformHost;
		bool useStartup = platform?.UseStartupOverlay == true;
		_session = new GameSession
		{
			Name = "GameSession",
			StartGuest = StartGuest,
			GameDirectory = platform?.GameDirectoryOverride ?? string.Empty,
			AsyncGuestThread = platform?.AsyncGuestThread ?? false,
			SkipShaderWarmupRelease = useStartup,
			ExtraGuestArgs = platform?.ExtraGuestArgs ?? System.Array.Empty<string>(),
			BeforeGuestInitialize = platform is null ? null : platform.BeforeGuestInitialize,
			OnGuestBootStarted = platform is null ? null : platform.OnGuestBootStarted,
			DeferFrontEndAttach = useStartup ? () => _startup is { HoldsFrontEnd: true } : null,
		};
		AddChild(_session);

		// Beside the session, not inside it: the guest's audio worker stalls if nothing drains
		// its output, so this must be up for the whole life of the session.
		AddChild(new GameAudio { Name = "GameAudio" });

		_video = new GameVideo { Name = "GameVideo" };

		if (useStartup)
		{
			AddChild(_video);
			Refii.Models.Engine_ShaderWarmup.BeginStartupScreen(this, "Loading Albion...");
			_startup = new GameStartup
			{
				Name = "GameStartup",
				Video = _video,
				Finished = () => GameHasScreen,
				InWorld = () => _world is not null,
				FrontEndPending = () => _session is { IsGuestInitialized: true } && !_uiAttached,
			};
			AddChild(_startup);
			_startup.AttachSession(_session);
		}
		else
		{
			// Alongside the session, not inside it: the UI stands up from the shipped assets and
			// needs no running guest, so a failed boot still shows a screen.
			AttachTitleUi();

			// The world, drawn through the guest's camera. Added before the video so the video
			// composes over it.
			AddChild(_world = new GameWorld { Name = "GameWorld" });

			// Above the UI: the startup logos play over everything.
			AddChild(_video);
		}

		// Last, so it draws over the video too. Hidden until F5 or `perf_overlay = true`.
		AddChild(new GamePerfOverlay { Name = "GamePerfOverlay" });
		AddChild(new GameFpsCounter { Name = "GameFpsCounter" });
		AddChild(new GameBatteryBadge { Name = "GameBatteryBadge" });
		_idlePower = new GameIdlePower
		{
			Name = "GameIdlePower",
			ScreenMinutes = Engine_RefiiConfig.Int(
				Engine_RefiiConfig.Read(out _), GameIdlePower.ScreenMinutesKey, GameIdlePower.DefaultScreenMinutes),
			FrameCapChanged = UpdateEffectiveMaxFps,
			PauseNow = PauseIfIdleInWorld,
		};
		AddChild(_idlePower);

		// F6: the dev menu — the full diagnostic view behind F5's spot check.
		AddChild(new GameDevMenu { Name = "GameDevMenu" });

		// Discord: what the player is playing and the level they are in (desktop builds).
		if (!Engine_Platform.IsMobileOs)
		{
			AddChild(new GamePresence { Name = "GamePresence" });
		}

		// Video over UI: a movie covers the front end and hands it back when it ends.
		_video.MovieStarted += _ =>
		{
			_movieConcealPending = true;
			_movieConcealWaited = 0;
			ResolveMovieConceal();
		};

		_session.Stopped += OnSessionStopped;
		platform?.AttachOverlays(this);

		if (!managesNativeWindow)
		{
			GetTree().Root.CloseRequested += () =>
			{
				GD.Print("[window] close_requested from the window manager");
				GD.Print(GameExit.QuittingLine);
				GetTree().Quit();
			};
		}
	}

	private void AttachTitleUi()
	{
		if (_uiAttached)
		{
			return;
		}

		_uiAttached = true;
		_uiNode = Engine_TitleGame.Active.CreateUi();
		if (_uiNode is not null)
		{
			AddChild(_uiNode);
			_ui = _uiNode as IGameTitleUi;
			if (_ui is not null && _video is not null)
			{
				_ui.Video = _video;
			}
		}
	}

	private bool _movieConcealPending;
	private int _movieConcealWaited;

	/// <summary>Frames a conceal decision waits for a live player's rect before taking the default.</summary>
	private const int MovieRectWaitFrames = 30;

	/// <summary>
	/// Conceals the UI under a movie the guest stated FULLSCREEN — decided once per movie, and
	/// only once the guest has stated the rect.
	/// </summary>
	/// <remarks>
	/// The guest states the rect in a second call after the open (`sub_82A41E30`), so it may
	/// not be known on the frame the movie starts; an ability preview states its own small
	/// frame and must not conceal. The video's EmbedOrdinal is checked as well as the slot map:
	/// `PlayEmbedded` sets it before the signal fires, where the slot registration once lost
	/// the race and a preview concealed the whole UI viewport for the rest of the session.
	/// Every successful open is followed by a statement; the wait is bounded for one that is
	/// not, and says so.
	/// </remarks>
	private void ResolveMovieConceal()
	{
		if (!_movieConcealPending || _ui is null || _video is null)
		{
			return;
		}

		if (!_video.IsPlaying || _video.EmbedOrdinal >= 0 || _ui.HasEmbeddedMovie)
		{
			_movieConcealPending = false;
			return;
		}

		bool? fullscreen = _video.StatedFullscreenIfKnown();
		if (fullscreen is null)
		{
			if (++_movieConcealWaited < MovieRectWaitFrames)
			{
				return;
			}

			GD.Print($"[game-video] the guest has a live movie player and stated no rect for it " +
				$"in {MovieRectWaitFrames} frames — treating the movie as fullscreen");
		}

		_movieConcealPending = false;
		if (fullscreen ?? true)
		{
			_ui.Conceal("a full-screen movie started over it");
		}
	}

	private Window? _hdrWindow;
	private Window.OutputMaxLinearValueChangedEventHandler? _hdrChangedHandler;

	/// <summary>
	/// `hdr_output`: requests HDR on the main window, and keeps the post-FX ceiling on the
	/// window's headroom, which moves when the window changes screens or the OS setting changes.
	/// The luminances are only set when the player gave one; -1 leaves them to the OS.
	/// </summary>
	private void ApplyHdr(Window root, GameWindowSettings settings)
	{
		const int Main = (int)DisplayServer.MainWindowId;
		Refii.Lighting.Engine_PostFxParams.OutputHeadroom = 1.0f;
		if (_hdrWindow is not null && IsInstanceValid(_hdrWindow) && _hdrChangedHandler is not null)
		{
			_hdrWindow.OutputMaxLinearValueChanged -= _hdrChangedHandler;
		}
		_hdrWindow = null;
		_hdrChangedHandler = null;

		if (!settings.Hdr)
		{
			if (DisplayServer.HasFeature(DisplayServer.Feature.HdrOutput))
			{
				root.HdrOutputRequested = false;
			}
			Refii.Lighting.Engine_PostFxParams.EmissionBoost = 1.0f;
			return;
		}

		if (!DisplayServer.HasFeature(DisplayServer.Feature.HdrOutput))
		{
			GD.Print("[game] hdr: this display server has no HDR output; drawing SDR");
			return;
		}

		if (settings.HdrReferenceNits > 0f)
		{
			DisplayServer.WindowSetHdrOutputReferenceLuminance(settings.HdrReferenceNits, Main);
		}

		if (settings.HdrPeakNits > 0f)
		{
			DisplayServer.WindowSetHdrOutputMaxLuminance(settings.HdrPeakNits, Main);
		}

		root.HdrOutputRequested = true;
		_hdrWindow = root;
		_hdrChangedHandler = _ => FollowHeadroom(root, settings);
		root.OutputMaxLinearValueChanged += _hdrChangedHandler;
		FollowHeadroom(root, settings);
	}

	private static void FollowHeadroom(Window root, GameWindowSettings settings)
	{
		const int Main = (int)DisplayServer.MainWindowId;
		float headroom = Mathf.Max(root.GetOutputMaxLinearValue(), 1.0f);
		Refii.Lighting.Engine_PostFxParams.OutputHeadroom = headroom;
		bool wantHdr2D = GameWindowSettings.ResolveEffectiveHdr2D(settings.Hdr2D, settings.Hdr, headroom);
		if (root.UseHdr2D != wantHdr2D)
		{
			root.UseHdr2D = wantHdr2D;
		}
		bool hdrActive = DisplayServer.WindowIsHdrOutputEnabled(Main) && headroom > 1.001f;
		// Closed-form dynamic mathematical model:
		// Places legacy 2008 emissive textures into the lower ~37.5% of the specular headroom
		// (e.g. 500 nits on a 1000-nit / 200-nit white display), leaving the remaining dynamic range for
		// specular glints, direct sun reflections, and bloom without clipping.
		float boost = hdrActive ? 1.0f + 0.375f * (headroom - 1.0f) : 1.0f;
		Refii.Lighting.Engine_PostFxParams.EmissionBoost = boost;

		try
		{
			RenderingServer.GlobalShaderParameterSet("fable_emission_boost", boost);
		}
		catch
		{
		}

		GD.Print(hdrActive
			? $"[game] hdr: on, white {DisplayServer.WindowGetHdrOutputCurrentReferenceLuminance(Main):0} nits, " +
				$"peak {DisplayServer.WindowGetHdrOutputCurrentMaxLuminance(Main):0} nits, headroom {headroom:0.00}x, emission boost {boost:0.00}x"
			: "[game] hdr: requested, but HDR output is not active (screen is SDR, or rendering driver does not support HDR output on this platform)");
	}

	/// <summary>
	/// A second after mailbox was asked for: where the driver fell back to plain vsync, asks for
	/// adaptive instead, and logs what the swap chain settled on.
	/// </summary>
	private void SettleVsync()
	{
		int window = (int)DisplayServer.MainWindowId;
		DisplayServer.VSyncMode settled = DisplayServer.WindowGetVsyncMode(window);
		if (settled == DisplayServer.VSyncMode.Mailbox)
		{
			return;
		}

		if (settled == DisplayServer.VSyncMode.Enabled && !_triedAdaptive)
		{
			_triedAdaptive = true;
			DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Adaptive, window);
			GetTree().CreateTimer(1.0).Timeout += SettleVsync;
			return;
		}

		GD.Print($"[game] vsync: mailbox is not available on this driver; using {settled.ToString().ToLowerInvariant()}" +
			(settled == DisplayServer.VSyncMode.Enabled ? " (adaptive is not available either)" : string.Empty));
	}

	private bool _triedAdaptive;

	private uint _frontEndCheckGuestFrame;

	public override void _Process(double delta)
	{
		using var _framePhase = Refii.Core.Engine_FramePhases.Measure("gamewindow");
		PlatformHost?.OnWindowProcess(delta);
		UpdateEffectiveMaxFps();
		SyncRoot3DQualityWithWorldState();
		Engine_Rtx.Follow(
			_appliedActiveWorld && !GameWorld.CoverHeld && _video?.IsPlaying != true,
			Engine_StatedPause.Latched || GamePhotoMode.Active,
			GameSplitView.Active,
			Engine_ColorblindFilter.Active);
		SyncGcLatencyMode();
		StepDynamicResolution(delta);
		Refii.Level.Engine_PropFarShading.Tick(this);
		Refii.Level.Engine_TreeCards.Tick(this);
		Refii.Entities.Engine_CharacterLevers.Tick(this);
		Refii.Entities.Engine_EntityPropLevers.Tick();

		// The guest frame is sampled at frame start by Engine_FrameStartNode (int.MinValue);
		// on a new guest frame the entity walk runs on its worker while the UI and the world
		// process, and GameEntities takes it later in this same frame.
		if (Refii.Core.Engine_GuestFrame.Frame == 0u)
		{
			HostBridge.SampleGuestFrame();
		}
		if (PlatformHost?.UseStartupOverlay == true && _session is { IsGuestInitialized: true })
		{
			if (!_uiAttached && _startup is not { HoldsFrontEnd: true })
			{
				AttachTitleUi();
			}
			if (_world is null && GetCachedInGame())
			{
				AddChild(_world = new GameWorld { Name = "GameWorld" });
			}
		}
		TraceFrontEnd();
		StepShots();
		ResolveMovieConceal();

		if (_ui is null || _video is null || _video.IsPlaying)
		{
			return;
		}

		if (HostBridge.TryGetAbiVersion() is null)
		{
			return;
		}

		uint guestFrame = Refii.Core.Engine_GuestFrame.Frame;
		if (guestFrame != 0u && guestFrame == _frontEndCheckGuestFrame)
		{
			return;
		}
		_frontEndCheckGuestFrame = guestFrame;

		bool useStartup = PlatformHost?.UseStartupOverlay == true;
		Engine_UiModel.FrontEndScreen screen = Engine_UiModel.FrontEndScreen.None;
		bool canPressA = false;
		bool found = useStartup && HostBridge.TryGetFrontEnd(
			out screen, out _, out canPressA, out _);
		bool guiUp = GetCachedFrontEndGuiUp();

		if (_ui.IsRevealed)
		{
			if (!FrontEndStaysRevealed(_ui.IsRevealed, guiUp, _ui.HasInGameUi))
			{
				GD.Print("[game-ui] the guest has no live UI; hiding the layer");
				_ui.Conceal("the guest has no live UI left");
			}

			return;
		}

		if (useStartup
			? ShouldRevealFrontEnd(found, screen, guiUp, canPressA, _ui.HasInGameUi)
			: (HostBridge.FrontEndState() != 0 || _ui.HasInGameUi))
		{
			_ui.Reveal();
		}
	}

	/// <summary>
	/// Writes periodic screenshots of the real window when <c>REFII_SHOT_DIR</c> asks for it.
	/// Interval is <c>REFII_SHOT_EVERY</c> in frames (default 600, ~10s at 60fps).
	/// </summary>
	private void StepShots()
	{
		if (_shotDirectory is null)
		{
			_shotDirectory = OS.GetEnvironment("REFII_SHOT_DIR");
			if (_shotDirectory.Length == 0)
			{
				return;
			}

			if (int.TryParse(OS.GetEnvironment("REFII_SHOT_EVERY"), out int every) && every > 0)
			{
				_shotEvery = every;
			}

			DirAccess.MakeDirRecursiveAbsolute(_shotDirectory);
			GD.Print($"[game-shot] writing a shot every {_shotEvery} frames to {_shotDirectory}");
		}

		if (_shotDirectory.Length == 0 || ++_shotFrames % _shotEvery != 0)
		{
			return;
		}

		// Never during a movie: the frame covers everything and says nothing about what Godot
		// rendered.
		if (_video is { IsPlaying: true })
		{
			// Try again next frame rather than waiting out another whole interval.
			--_shotFrames;
			return;
		}

		// The ROOT viewport's texture. This used to be a separate Window with a viewport of its
		// own; the game now occupies the main window, so the root is what the player sees.
		Image image = GetViewport().GetTexture().GetImage();
		if (GetWindow() is not { } win || !win.UseHdr2D || win.GetOutputMaxLinearValue() <= 1.001f)
		{
			if (image.GetFormat() is Image.Format.Rgbah or Image.Format.Rgbaf or Image.Format.Rgba8)
			{
				image.LinearToSrgb();
			}
		}

		string path = $"{_shotDirectory}/shot_{_shotFrames:D6}.png";
		GD.Print(image.SavePng(path) == Error.Ok
			? $"[game-shot] {path} (frontEnd={HostBridge.FrontEndGuiIsUp} inGame={HostBridge.IsInGame})"
			: $"[game-shot] could not write {path}");
	}

	private uint _cachedSessionFlagsFrame;
	private bool _cachedInGame;
	private bool _cachedFrontEndGuiUp;

	private void RefreshSessionFlagsIfNeeded()
	{
		uint frame = Refii.Core.Engine_GuestFrame.Frame;
		if (frame == 0u || frame != _cachedSessionFlagsFrame)
		{
			_cachedInGame = HostBridge.IsInGame;
			_cachedFrontEndGuiUp = HostBridge.FrontEndGuiIsUp;
			_cachedSessionFlagsFrame = frame;
		}
	}

	private bool GetCachedInGame()
	{
		RefreshSessionFlagsIfNeeded();
		return _cachedInGame;
	}

	private bool GetCachedFrontEndGuiUp()
	{
		RefreshSessionFlagsIfNeeded();
		return _cachedFrontEndGuiUp;
	}

	private string? _shotDirectory;

	private int _shotEvery = 600;

	private int _shotFrames;

	/// <summary>
	/// Reports the guest crossing into the game, and the fence its level load waits on —
	/// CmdLevelChange_Update's gates are silent, so a stalled load looks like an idle guest.
	/// </summary>
	private void TraceLevelLoad()
	{
		if (HostBridge.TryGetAbiVersion() is null)
		{
			return;
		}

		bool inGame = GetCachedInGame();
		if (inGame != _wasInGame)
		{
			_wasInGame = inGame;
			_loadTraceSettled = false;
			GD.Print($"[guest-game] byte_83496A5E={(inGame ? 1 : 0)} — the guest says it is " +
				$"{(inGame ? "IN GAME" : "out of the game")}");
		}

		if (_loadTraceSettled)
		{
			return;
		}

		// Every 60th tick: this is a poll, and the interesting thing is whether it MOVES.
		if (++_fenceTicks % 60 != 0)
		{
			return;
		}

		// Not gated on the in-game flag: it is set at 0x82311648, after the level change is
		// queued at 0x823115D0, so gating on it would hide the fence during the wait.
		if (HostBridge.GetRenderFence() is not { } fence)
		{
			return;
		}

		// Change-gated on a signature that quantises the values which legitimately jitter
		// (the fence's submitted counter), so only a real state change re-reports.
		var loading = HostBridge.GetLoadingScreen();
		string loadingKey = loading is { } ls
			? $"{ls.Manager:X8}/{ls.Screen:X8}/{ls.Fade:F1}/{ls.Requested}/{ls.Done}"
			: "none";
		var streams = HostBridge.GetSceneStreams();
		string ringKey = string.Empty;
		foreach (HostBridge.SceneStream s in streams)
		{
			ringKey += $"{s.WriteCursor:X}:{s.ReaderConsumed:X};";
		}
		HostBridge.InitMarkers markers = HostBridge.GetInitMarkers();

		// Sim time and submitted climb every second in steady gameplay: include them only while
		// out of game or while a level load or loading screen is active so steady gameplay does
		// not re-log every 60 frames.
		HostBridge.GameLoopPacer pacer = HostBridge.GetGameLoopPacer();
		bool steadyInGame = inGame && !fence.BlocksLevelLoad && !fence.Busy && loadingKey == "none";
		if (steadyInGame && (!pacer.Known || !pacer.WorldGate || pacer.GuiRegisteredPlayers > 0) && HostBridge.WorldIsReady())
		{
			_loadTraceSettled = true;
		}
		string fenceProgress = steadyInGame ? "steady" : $"{fence.Submitted:F1}";
		string simProgress = steadyInGame ? "steady" : $"{(int)pacer.SimTime}";
		string signature = $"{fence.Busy}/{fence.BlocksLevelLoad}/{fenceProgress}|{loadingKey}|{ringKey}|" +
			$"{markers.GdbManager:X8}/{markers.InGame}/{markers.GameMode:X8}/{markers.FrontEndMode:X8}|" +
			$"{pacer.Known}/{simProgress}/{pacer.SimulationGate}/{pacer.WorldGate}";
		if (signature == _lastLoadTrace)
		{
			return;
		}
		_lastLoadTrace = signature;

		// +176 is a render deadline barrier (writers: the ctor and sub_82388B48); it standing
		// still while submitted climbs past it is the resting state, not a stall. The busy
		// byte carries no state of its own, so the holder is the part worth reading.
		GD.Print($"[guest-fence] mgr=0x{fence.Manager:X8} preloading={fence.Busy} " +
			$"holder={fence.Holder} " +
			$"(submitted={fence.Submitted:F2} deadline={fence.Deadline:F2}) " +
			$"{(fence.BlocksLevelLoad ? "BLOCKS the level load" : "clear")}");

		// The loading screen's take-down handshake: the game thread's one unbounded wait sits
		// on this, and only the render thread's fade tick releases it.
		if (loading is { } lsValue)
		{
			// `obj != 0` only means a loading screen is wanted; the art names which one.
			string art = HostBridge.GetLoadingScreenArt() is { } picked
				? $" type={picked.Type} art='{picked.Name}' body=0x{picked.Body:X8}"
				: " art=UNREADABLE";

			GD.Print($"[guest-loadscreen] mgr=0x{lsValue.Manager:X8} obj=0x{lsValue.Screen:X8} " +
				$"fade={lsValue.Fade} requested={lsValue.Requested} done={lsValue.Done}" +
				$"{art} worldReady={HostBridge.WorldIsReady()}");
		}

		// `WouldBlock` is sub_8222ABE0's own condition for the 4-byte reserve it makes twice
		// per message.
		foreach (HostBridge.SceneStream stream in streams)
		{
			GD.Print($"[guest-ring] obj=0x{stream.Object:X8} cap=0x{stream.Capacity:X} " +
				$"write=0x{stream.WriteCursor:X} consumed=0x{stream.WriteConsumed:X} " +
				$"reader=0x{stream.ReaderConsumed:X} lastRead=0x{stream.LastRead:X}" +
				$"{(stream.WouldBlock(4u) ? "  WOULD BLOCK" : string.Empty)}");
		}

		// Whether the guest is ticking at all. `sim` is `game+0x110`, rewritten every game-loop
		// iteration including the ones where no tick is due, so a sim time standing still is a
		// blocked tick thread, not a paced one. `inFlight` is presented minus completed, read
		// from the record the frame-sync index names; it is the term `sub_82B6FCE8` adds to the
		// render deadline, and while it grows the command-stream drain burns a full present
		// period per call holding the global GPU-access lock.
		if (pacer.Known)
		{
			GD.Print($"[guest-pacer] game=0x{pacer.Game:X8} sim={pacer.SimTime:F2}s " +
				$"gates sim={pacer.SimulationGate} world={pacer.WorldGate} quit={pacer.QuitByte} " +
				$"| presented={pacer.Presented} completed={pacer.Completed} " +
				$"inFlight={pacer.InFlight} slot={pacer.SyncSlot} lock={pacer.ReaderLock} " +
				$"| timebase epoch={pacer.TimebaseEpoch:F0} hz={pacer.TimebaseTicksPerSecond:F0} " +
				$"| gui players={pacer.GuiRegisteredPlayers} update={pacer.GuiUpdateEnabled} " +
				$"window={pacer.GuiDoStringWindow} hudT={pacer.HudPresentationTime:F0} " +
				$"screenT={pacer.ScreenPresentationTime:F0}");

			// No registered player means no Gameface update at all. Posted through the guest's
			// own routine (sub_82371860), once per sample while the count stays 0.
			//
			// IN GAME ONLY. `game+0x105` stays set through the game holder's shutdown, and the
			// GUI it counts players on is the one `dword_83496B08` names — which by then is the
			// front end's, freshly constructed with no players. Registering one there is not a
			// thing the guest ever does; `byte_83496A5E` is the guest's own statement that the
			// in-game GUI exists. Also wait until level load has finished before registering.
			if (ShouldRequestPlayerRegistration(
				pacer.WorldGate, HostBridge.IsInGame, loading is not null, fence.BlocksLevelLoad,
				pacer.GuiRegisteredPlayers, pacer.GuiUpdateEnabled))
			{
				GD.Print("[guest-pacer] the in-game GUI reports 0 registered players — asking the " +
					"guest to register the first one (sub_82371860)");
				HostBridge.PostFrontEndAction("RegisterPlayer");
			}
		}

		// How far into starting a game the guest has got: Game_InitDatabases says nothing
		// until its last statement.
		GD.Print($"[guest-init] gdbManager=0x{markers.GdbManager:X8} inGame={markers.InGame} " +
			$"gameMode=0x{markers.GameMode:X8} frontEndMode=0x{markers.FrontEndMode:X8}");
	}

	internal static bool ShouldRequestPlayerRegistration(
		bool worldGate,
		bool isInGame,
		bool hasLoadingScreen,
		bool blocksLevelLoad,
		uint registeredPlayers,
		uint guiUpdateEnabled) =>
		worldGate && isInGame && !hasLoadingScreen && !blocksLevelLoad &&
		registeredPlayers == 0 && guiUpdateEnabled != 0;

	private bool _wasInGame;
	private bool _loadTraceSettled;
	private int _fenceTicks;
	private string _lastLoadTrace = string.Empty;

	private ulong _traceFrontEndGuestFrame = ulong.MaxValue;

	private void TraceFrontEnd()
	{
		if (HostBridge.TryGetAbiVersion() is null)
		{
			return;
		}

		ulong gf = Refii.Core.Engine_GuestFrame.Frame;
		if (!Refii.Core.Engine_GuestFrame.Changed && gf == _traceFrontEndGuestFrame)
		{
			return;
		}

		_traceFrontEndGuestFrame = gf;
		TraceLevelLoad();

		bool up = HostBridge.TryGetFrontEnd(out Engine_UiModel.FrontEndScreen screen,
			out uint state, out bool canPressA, out uint cursor);

		// Every frame, up or not: with the front end gone the screen is None and FollowGuest takes
		// the built front end down.
		_ui?.FollowGuest(screen);

		var now = (up, screen, state, canPressA, cursor);
		if (now == _lastFrontEnd)
		{
			return;
		}

		_lastFrontEnd = now;
		GD.Print(!up
			? "[guest-ui] no front end"
			: $"[guest-ui] {screen} state={state}" +
				(screen == Engine_UiModel.FrontEndScreen.Title ? $" canPressA={canPressA}" : $" cursor={cursor}"));
	}

	private (bool, Engine_UiModel.FrontEndScreen, uint, bool, uint) _lastFrontEnd;

	internal static readonly System.Collections.Generic.HashSet<string> RelevantWindowConfigKeys =
		new(System.StringComparer.OrdinalIgnoreCase)
		{
			"graphics_preset",
			"display_resolution",
			"window_width",
			"window_height",
			"video_mode_width",
			"video_mode_height",
			"fullscreen",
			"borderless",
			"monitor",
			"vsync",
			"vsync_mode",
			"max_fps",
			"unfocused_max_fps",
			Engine_FocusPause.Key,
			"draw_latency_ticks",
			Refii.Core.Engine_LowLatency.Key,
			"mesh_lod_pixels",
			GameWindowSettings.SunShadowMapKey,
			"sun_shadow_filter",
			"placed_light_shadows",
			"render_scale_percent",
			"msaa",
			"render_scaler",
			Engine_Rtx.FrameGenerationKey,
			Engine_Rtx.RayReconstructionKey,
			Engine_Rtx.LatePostKey,
			Engine_Rtx.SunShadowsKey,
			Engine_Rtx.LeafShadowsKey,
			Engine_Rtx.LampShadowsKey,
			Engine_Rtx.LightShaftsKey,
			Engine_Rtx.AmbientOcclusionKey,
			Engine_Rtx.BouncedLightKey,
			Engine_Rtx.ReflectionsKey,
			Engine_Rtx.WaterKey,
			"fsr_quality",
			"fsr_sharpness",
			"texture_mipmap_bias",
			"screen_space_aa",
			"taa",
			Engine_DynamicResolution.EnabledKey,
			Engine_DynamicResolution.TargetKey,
			Engine_DynamicResolution.MinKey,
			Engine_DynamicResolution.MaxKey,
			"anisotropic_filtering",
			"debanding",
			"hdr_output",
			"hdr_reference_nits",
			"hdr_peak_nits",
			"hdr_2d",
			Refii.Ui.Engine_CanvasLean.Key,
			GameIdlePower.ScreenMinutesKey,
			GameCanvasResolution.Key,
			Refii.Models.Engine_MobileOpaqueOrder.FrontToBackKey,
		};

	private static bool IsRelevantWindowConfigKey(string key) =>
		string.IsNullOrEmpty(key) || RelevantWindowConfigKeys.Contains(key);

	private GameWindowSettings _windowSettings;
	private System.Action? _onRootSizeChanged;
	private System.Action<string, string>? _onConfigChanged;

	/// <summary>
	/// Resolves the desired <see cref="DisplayServer.VSyncMode"/> from <paramref name="settings"/>
	/// and the active rendering driver. Explicitly honours <see cref="DisplayServer.VSyncMode.Disabled"/>
	/// whenever <c>!settings.Vsync</c> (<c>vsync_mode = "off"</c>) on both Vulkan and D3D12.
	/// </summary>
	/// <remarks>
	/// MAILBOX IS ASKED FOR ON DIRECT3D 12 TOO. Plain vsync with Godot's frame queue can hold a
	/// finished frame for up to the queue's depth in refreshes before it is shown; mailbox, where the
	/// driver provides it, shows the newest finished frame at each refresh without tearing. Whether a
	/// driver provides it is the driver's: Vulkan may fall back to plain vsync (<see cref="SettleVsync"/>
	/// then tries adaptive), and how Godot's Direct3D 12 driver presents a mailbox request was not
	/// verified here, so the mode the swap chain settled on is logged on both. Direct3D 12 has no
	/// adaptive mode, so that stays plain vsync, and so does mailbox on an Intel Arc or Xe adapter
	/// (<see cref="IsIntelArc"/>), whose drivers have latched stale presentation surfaces across
	/// unfocused load transitions.
	/// </remarks>
	public static DisplayServer.VSyncMode ResolveVsyncMode(GameWindowSettings settings, bool isD3d12,
		string adapterName = "", string adapterVendor = "") =>
		!settings.Vsync
			? DisplayServer.VSyncMode.Disabled
			: settings.VsyncMode switch
			{
				"on" => DisplayServer.VSyncMode.Enabled,
				"adaptive" => isD3d12 ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Adaptive,
				_ => isD3d12 && IsIntelArc(adapterName, adapterVendor)
					? DisplayServer.VSyncMode.Enabled
					: DisplayServer.VSyncMode.Mailbox,
			};

	/// <summary>
	/// Whether the adapter is an Intel GPU of the Arc and Xe driver family, by Godot's adapter name and
	/// vendor: a discrete or integrated Arc ("Intel(R) Arc(TM) A770 Graphics", "Intel(R) Arc(TM)
	/// Graphics"), an Iris Xe ("Intel(R) Iris(R) Xe Graphics"), or the newer integrated parts that
	/// name themselves plainly "Intel(R) Graphics". Older UHD and HD parts are not matched.
	/// </summary>
	public static bool IsIntelArc(string? adapterName, string? adapterVendor)
	{
		string name = adapterName ?? string.Empty;
		bool intel = name.Contains("Intel", System.StringComparison.OrdinalIgnoreCase) ||
			(adapterVendor ?? string.Empty).Contains("Intel", System.StringComparison.OrdinalIgnoreCase);
		if (!intel)
		{
			return false;
		}

		const System.Text.RegularExpressions.RegexOptions IgnoreCase =
			System.Text.RegularExpressions.RegexOptions.IgnoreCase;
		return System.Text.RegularExpressions.Regex.IsMatch(name, @"\bArc\b", IgnoreCase) ||
			System.Text.RegularExpressions.Regex.IsMatch(name, @"\bIris\b(\(R\))?\s*Xe\b", IgnoreCase) ||
			System.Text.RegularExpressions.Regex.IsMatch(name.Trim(), @"^Intel(\(R\))?\s+Graphics$", IgnoreCase);
	}

	private void ApplyViewportQualityAndVsync(
		Window root,
		Viewport view,
		GameWindowSettings settings,
		Vector2I actualWindowSize,
		bool scheduleMailboxSettle)
	{
		System.Collections.Generic.IReadOnlyDictionary<string, string> config = Engine_RefiiConfig.Read(out _);
		// The drawn world's latency lever: the shared playhead's margin cap (Engine_LowLatency).
		// Engine_TickClock's own latency is a diagnostic only and keeps following the display.
		Refii.Core.Engine_TickClock.Pair.MarginCapTicks =
			Refii.Core.Engine_LowLatency.MarginCapTicks(settings.LowLatencyMode, settings.DrawLatencyTicks);
		GameEntities.ApplyPoseFullRateRadius();
		Refii.Physics.Engine_ClothLand.Apply(config);
		if (_idlePower is not null && IsInstanceValid(_idlePower))
		{
			_idlePower.ScreenMinutes = Engine_RefiiConfig.Int(
				config, GameIdlePower.ScreenMinutesKey, GameIdlePower.DefaultScreenMinutes);
		}
		Refii.Textures.Engine_TexturePrepare.InitializeOnMainThread();
		Refii.Renderer.Mobile.MobileEnginePatchSwitches.Apply(config);
		int sunShadowMap = settings.SunShadowMap > 0
			? settings.SunShadowMap
			: GameWindowSettings.ResolveDefaultSunShadowMap(Engine_Platform.IsMobileRenderer);
		RenderingServer.DirectionalShadowAtlasSetSize(sunShadowMap, true);
		RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)settings.SunShadowFilter);
		Refii.Lighting.Engine_LevelLighting.SunShadowMap = sunShadowMap;
		Refii.Lighting.Engine_LevelLighting.ReloadConfig();
		Refii.Models.Engine_ParallaxQuality.Start();
		if (root.FindChild(Refii.Lighting.Engine_LevelLighting.SunNodeName, true, false) is DirectionalLight3D activeSun)
		{
			activeSun.ShadowBias = Refii.Lighting.Engine_LevelLighting.SunBiasFor(sunShadowMap);
		}
		int positionalAtlasSize = GameWindowSettings.ResolvePositionalShadowAtlasSize(
			settings.PlacedLightShadows, Refii.Lighting.Engine_LightShadowBudget.Budget);
		if (view.PositionalShadowAtlasSize != positionalAtlasSize)
		{
			view.PositionalShadowAtlasSize = positionalAtlasSize;
		}

		if (_canvasLeanSetting != settings.CanvasLean)
		{
			_canvasLeanSetting = settings.CanvasLean;
			Engine_CanvasLean.Enabled = settings.CanvasLean;
			GD.Print($"[game] canvas_lean {(settings.CanvasLean ? "on" : "off")}");
		}
		Refii.Models.Engine_MobileOpaqueOrder.ApplyFrontToBack(
			Engine_RefiiConfig.Bool(config, Refii.Models.Engine_MobileOpaqueOrder.FrontToBackKey, true));

		Engine_Rtx.Apply(
			settings.DlssAsked,
			settings.Fsr4Asked,
			settings.GeneratedFramesAsked,
			settings.GeneratedFrames,
			settings.Rays,
			settings.RayReconstruction,
			settings.LatePost,
			Engine_LowLatency.ReflexMode(settings.LowLatencyMode));

		bool canvasLayout = GameCanvasResolution.Apply(
			root,
			Engine_RefiiConfig.Bool(config, GameCanvasResolution.Key, false),
			out float stretch,
			out Vector2I renderedSize);
		Vector2I physicalSize = canvasLayout ? renderedSize : actualWindowSize;

		bool activeWorld = GameWorld.ShouldEnableWorldQualityAndEffects(
			GameWorld.HasActiveWorld, GameWorld.CoverHeld, GameWorld.ReadyForWarmupAndSettle, GameWorld.WorldQualityLatched);
		ApplyRoot3DQuality(view, settings, physicalSize, activeWorld, canvasLayout, stretch);
		NoteRootQuality(activeWorld);

		view.FsrSharpness = settings.FsrSharpness;
		view.AnisotropicFilteringLevel = settings.Anisotropic switch
		{
			>= 16 => Viewport.AnisotropicFiltering.Anisotropy16X,
			>= 8 => Viewport.AnisotropicFiltering.Anisotropy8X,
			>= 4 => Viewport.AnisotropicFiltering.Anisotropy4X,
			>= 2 => Viewport.AnisotropicFiltering.Anisotropy2X,
			_ => Viewport.AnisotropicFiltering.Disabled,
		};
		view.UseDebanding = settings.Debanding;

		ApplyHdr(root, settings);

		bool wantHdr2D = GameWindowSettings.ResolveEffectiveHdr2D(
			settings.Hdr2D, settings.Hdr, root.GetOutputMaxLinearValue());
		if (view.UseHdr2D != wantHdr2D)
		{
			view.UseHdr2D = wantHdr2D;
			GD.Print($"[game] world colour buffer {(wantHdr2D ? "RGBA16F" : "RGB10A2, canvas RGBA8")}");
		}

		if (PlatformHost?.ManagesNativeWindow == true)
		{
			Engine_PresentationPolicy.ApplyManagedWindow(
				settings.MaxFps,
				value => SetMaxFps(value),
				value => DisplayServer.WindowSetVsyncMode(value, (int)DisplayServer.MainWindowId));
		}
		else
		{
			bool isD3d12 = RenderingServer.GetCurrentRenderingDriverName()
				.Contains("d3d12", System.StringComparison.OrdinalIgnoreCase);
			DisplayServer.VSyncMode wanted = ResolveVsyncMode(settings, isD3d12,
				RenderingServer.GetVideoAdapterName(), RenderingServer.GetVideoAdapterVendor());
			if (wanted != DisplayServer.VSyncMode.Disabled && Engine_Rtx.NeedsVsyncOff)
			{
				GD.Print("[rtx] V-Sync off: this driver does not do it together with frame generation");
				wanted = DisplayServer.VSyncMode.Disabled;
			}
			DisplayServer.WindowSetVsyncMode(wanted, (int)DisplayServer.MainWindowId);

			if (scheduleMailboxSettle && wanted == DisplayServer.VSyncMode.Mailbox)
			{
				// Direct3D 12 has no adaptive mode to fall back to: there the settle only logs.
				_triedAdaptive = isD3d12;
				GetTree().CreateTimer(1.0).Timeout += SettleVsync;
			}
		}

		UpdateEffectiveMaxFps();
	}

	private bool _appliedActiveWorld;

	/// <summary>Records the root quality just applied, logging each switch between world and cover quality once.</summary>
	private void NoteRootQuality(bool activeWorld)
	{
		if (activeWorld != _appliedActiveWorld)
		{
			GD.Print($"[window] root 3D quality → {(activeWorld ? "world" : "cover")} (frame {Engine.GetProcessFrames()}, " +
				$"cover={GameWorld.CoverHeld}, ready={GameWorld.ReadyForWarmupAndSettle}, latched={GameWorld.WorldQualityLatched})");
		}

		_appliedActiveWorld = activeWorld;
	}

	private bool _gcLowLatency;

	/// <summary>The mode the process started with, saved at the first switch.</summary>
	private System.Runtime.GCLatencyMode _gcStartMode;

	/// <summary>
	/// The collector's latency mode: sustained low latency while a world is in play, so a blocking gen2 collection
	/// does not land in it; the starting mode at the title, in menus without a world and under a load cover. Pure.
	/// </summary>
	internal static bool WantsLowLatencyGc(bool hasActiveWorld, bool coverHeld) => hasActiveWorld && !coverHeld;

	/// <summary>Sets <see cref="System.Runtime.GCSettings.LatencyMode"/> when the answer changes.</summary>
	private void SyncGcLatencyMode()
	{
		bool low = WantsLowLatencyGc(GameWorld.HasActiveWorld, GameWorld.CoverHeld);
		if (low == _gcLowLatency)
		{
			return;
		}

		_gcLowLatency = low;
		if (low)
		{
			_gcStartMode = System.Runtime.GCSettings.LatencyMode;
		}

		System.Runtime.GCSettings.LatencyMode = low ? System.Runtime.GCLatencyMode.SustainedLowLatency : _gcStartMode;
		GD.Print($"[window] GC latency mode → {System.Runtime.GCSettings.LatencyMode}");
	}

	private void SyncViewportQuality(Window root, Viewport view)
	{
		System.Collections.Generic.IReadOnlyDictionary<string, string> config = Engine_RefiiConfig.Read(out _);
		bool canvasLayout = GameCanvasResolution.Apply(
			root,
			Engine_RefiiConfig.Bool(config, GameCanvasResolution.Key, false),
			out float stretch,
			out Vector2I renderedSize);
		Vector2I physicalSize = canvasLayout ? renderedSize : root.Size;
		bool activeWorld = GameWorld.ShouldEnableWorldQualityAndEffects(
			GameWorld.HasActiveWorld, GameWorld.CoverHeld, GameWorld.ReadyForWarmupAndSettle, GameWorld.WorldQualityLatched);
		NoteRootQuality(activeWorld);
		ApplyRoot3DQuality(view, _windowSettings, physicalSize, activeWorld, canvasLayout, stretch);
	}

	private Engine_DynamicResolution? _drs;

	private bool _drsIdle = true;

	/// <summary>
	/// DYNAMIC RESOLUTION (9B-4 AAA-29): the controller for <paramref name="settings"/>, kept while its target and
	/// range stand (a change elsewhere in the file does not reset the scale), and the settings with its scale.
	/// Off, or on the Mobile renderer, there is none and the render scale is the player's.
	/// </summary>
	private GameWindowSettings PrepareDynamicResolution(GameWindowSettings settings)
	{
		if (!settings.DrsEnabled || Engine_Platform.IsMobileRenderer)
		{
			if (_drs is not null)
			{
				GD.Print("[window] dynamic resolution off");
			}

			_drs = null;
			return settings;
		}

		int target = Engine_DynamicResolution.ResolveTargetFps(
			settings.DrsTargetFps, settings.MaxFps, DisplayServer.ScreenGetRefreshRate());
		(int min, int max) = Engine_DynamicResolution.ClampRange(settings.DrsMinScale, settings.DrsMaxScale);
		if (_drs is null || _drs.TargetFps != target || _drs.MinPercent != min || _drs.MaxPercent != max)
		{
			_drs = new Engine_DynamicResolution(target, min, max);
			_drsIdle = true;
			GD.Print($"[window] dynamic resolution on: {target} fps, {min}-{max}%");
		}

		return settings with { DynamicScalePercent = _drs.Percent };
	}

	/// <summary>
	/// One frame for the controller while a world is drawn: its length and the root view's GPU time. A change
	/// re-applies the 3D quality at the new scale (Godot rebuilds the buffers). Without a world the measuring
	/// pauses and starts afresh when the world returns. No allocation.
	/// </summary>
	private void StepDynamicResolution(double delta)
	{
		if (_drs is null)
		{
			return;
		}

		double now = Time.GetTicksUsec() / 1_000_000.0;
		// Load frames (under the cover) say nothing about the world's cost.
		if (!_appliedActiveWorld || GameWorld.CoverHeld)
		{
			_drsIdle = true;
			return;
		}

		if (_drsIdle)
		{
			_drs.Hold(now);
			_drsIdle = false;
		}

		Viewport view = GetViewport();
		Engine_RenderStats.Sample render = Engine_RenderStats.Of(view);
		if (!_drs.Feed(now, delta * 1000.0, render.Sampled ? render.GpuMs : double.NaN))
		{
			return;
		}

		GD.Print($"[window] dynamic resolution → {_drs.Percent}% (avg {_drs.LastAverageMs:0.0} ms)");
		_windowSettings = _windowSettings with { DynamicScalePercent = _drs.Percent };
		if (GetTree()?.Root is { } root && IsInstanceValid(root))
		{
			SyncViewportQuality(root, view);
		}
	}

	private void SyncRoot3DQualityWithWorldState()
	{
		bool activeWorld = GameWorld.ShouldEnableWorldQualityAndEffects(
			GameWorld.HasActiveWorld, GameWorld.CoverHeld, GameWorld.ReadyForWarmupAndSettle, GameWorld.WorldQualityLatched);
		if (activeWorld == _appliedActiveWorld || !IsInsideTree() ||
			GetTree()?.Root is not { } root || !IsInstanceValid(root))
		{
			return;
		}

		Viewport view = GetViewport();
		if (!IsInstanceValid(view))
		{
			return;
		}

		SyncViewportQuality(root, view);
	}

	private static void ApplyRoot3DQuality(
		Viewport view,
		GameWindowSettings settings,
		Vector2I actualWindowSize,
		bool activeWorld,
		bool canvasLayout = false,
		float canvasStretch = 1f)
	{
		(Viewport.Scaling3DModeEnum scalingMode,
			float scaling3D,
			float lodThreshold,
			Viewport.Msaa msaaMode,
			Viewport.ScreenSpaceAAEnum ssaaMode,
			bool useTaa) = settings.ResolveRoot3DQuality(actualWindowSize, activeWorld);

		scaling3D = GameCanvasResolution.WorldScale(scaling3D, canvasStretch, canvasLayout);
		lodThreshold = Refii.Models.Engine_MeshLodPolicy.ForRenderScale(lodThreshold, scaling3D);

		// Lower Msaa3D before changing viewport scaling/AA, and raise it last after scaling/AA stabilize
		// so transitional property writes never allocate throwaway multi-sampled framebuffers.
		if (msaaMode < view.Msaa3D)
		{
			view.Msaa3D = msaaMode;
		}
		if (view.Scaling3DMode != scalingMode)
		{
			view.Scaling3DMode = scalingMode;
		}
		if (System.MathF.Abs(view.Scaling3DScale - scaling3D) > 1e-4f)
		{
			view.Scaling3DScale = scaling3D;
		}
		if (System.MathF.Abs(view.MeshLodThreshold - lodThreshold) > 1e-4f)
		{
			view.MeshLodThreshold = lodThreshold;
		}
		if (view.ScreenSpaceAA != ssaaMode)
		{
			view.ScreenSpaceAA = ssaaMode;
		}
		if (view.UseTaa != useTaa)
		{
			view.UseTaa = useTaa;
		}
		if (msaaMode > view.Msaa3D)
		{
			view.Msaa3D = msaaMode;
		}
		// The world's AA, not the root's of this moment: a load cover turns AA off, and the trees
		// built under it are the ones the world draws.
		Refii.Models.Engine_TreeMotion.Temporal = settings.TemporalInWorld(Refii.Core.Engine_Platform.IsMobileRenderer);
		Refii.Lighting.Engine_ScreenSpaceAoEffect.Accumulates =
			settings.AccumulatesInWorld(Refii.Core.Engine_Platform.IsMobileRenderer);
		float mipmapBias = GameWindowSettings.ResolveTextureMipmapBias(
			settings.MipmapBias, scaling3D, scalingMode, useTaa);
		if (System.MathF.Abs(view.TextureMipmapBias - mipmapBias) > 1e-4f)
		{
			view.TextureMipmapBias = mipmapBias;
		}
		if (actualWindowSize.X > 0 && actualWindowSize.Y > 0)
		{
			Refii.Textures.Engine_TexSemantic.UpdateUiMaxEdgeForResolution(actualWindowSize.X, actualWindowSize.Y);
		}
	}

	internal const int UnfocusedMaxFps = 0;

	public static int ResolveEffectiveMaxFps(int configuredMaxFps, bool focused, bool loadCoverHeld) =>
		ResolveEffectiveMaxFps(configuredMaxFps, focused, loadCoverHeld, idleMenuCapped: false, unfocusedMaxFps: UnfocusedMaxFps);

	public static int ResolveEffectiveMaxFps(
		int configuredMaxFps,
		bool focused,
		bool loadCoverHeld,
		bool idleMenuCapped,
		int unfocusedMaxFps = 0)
	{
		int cap = focused || loadCoverHeld || unfocusedMaxFps <= 0
			? configuredMaxFps
			: (configuredMaxFps > 0 ? System.Math.Min(configuredMaxFps, unfocusedMaxFps) : unfocusedMaxFps);
		return loadCoverHeld ? cap : GameIdlePower.Capped(idleMenuCapped, cap);
	}

	/// <summary>
	/// THE WINDOW'S SHAPE from the config: its size, centred on the configured monitor (an
	/// out-of-range index falls back to the primary), fullscreen or windowed, the root viewport drawn
	/// 1:1 at the size, the borderless flag. The opening and the in-game Display rows
	/// (<see cref="ApplyDisplaySettings"/>) both shape it here. Answers the monitor's size.
	/// </summary>
	private static Vector2I ApplyWindowShape(Window root, GameWindowSettings settings)
	{
		const int Main = (int)DisplayServer.MainWindowId;

		// THE FRAME GOES FIRST. On Windows, dropping the frame keeps the window's outer rectangle, so
		// the client area grows by the frame's thickness (22 x 56 px at 150% display scaling): a
		// 3840x2160 borderless window came out 3862x2216, bigger than the screen. With the flag
		// already set, the size below is the client area we asked for.
		DisplayServer.WindowSetFlag(
			DisplayServer.WindowFlags.Borderless, settings.Borderless, Main);
		root.MinSize = Vector2I.Zero; // The launcher's, where the game takes its window over.
		DisplayServer.WindowSetSize(settings.Size, Main);

		// Centre on the configured monitor; an out-of-range index falls back to the primary.
		int monitor = settings.Monitor < DisplayServer.GetScreenCount() ? settings.Monitor : 0;
		Vector2I screen = DisplayServer.ScreenGetSize(monitor);
		Vector2I effectiveUiSize = settings.Fullscreen && screen.X > 0 && screen.Y > 0 ? screen : settings.Size;
		Refii.Textures.Engine_TexSemantic.UpdateUiMaxEdgeForResolution(effectiveUiSize.X, effectiveUiSize.Y);
		DisplayServer.WindowSetPosition(
			((screen - settings.Size) / 2) + DisplayServer.ScreenGetPosition(monitor), Main);

		if (settings.Fullscreen)
		{
			DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen, Main);
		}
		else
		{
			// The shell came up minimised so the launcher's blank scene never flashed; the
			// game's window has to undo that.
			DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed, Main);
		}

		// AND THE ROOT VIEWPORT DRAWS 1:1, which a child Window gave us for free and the main
		// window does not.
		//
		// `project.godot` sets the base viewport to 1280x760 with `stretch/mode=canvas_items`
		// — sized for the LAUNCHER, whose chrome needs the extra forty pixels. The game asks
		// for 1280x720, so the moment it draws into the root instead of its own window that
		// mismatch is stretched across the frame and everything sits low. Disabling the stretch
		// makes the viewport match the window exactly, which is what the child window did.
		// THE BASE SIZE HAS TO MOVE TOO, not just the scale mode.
		//
		// `project.godot` sets the base viewport to 1280x760 for the LAUNCHER's chrome. Turning
		// the stretch off was not enough on its own: the root viewport kept reporting 760 while
		// the OS window was 720, so the frame was composed 40 rows taller than the window and
		// everything sat low with the bottom cropped. The run said so plainly — the UI logged
		// `window=(1280, 760)` against a 720-tall window.
		//
		// Set through the root WINDOW rather than DisplayServer: the node's `Size` moves the
		// viewport and the OS window together, where `DisplayServer.WindowSetSize` moves only
		// the latter and leaves the viewport on the project's base.
		root.ContentScaleMode = Window.ContentScaleModeEnum.Disabled;
		root.ContentScaleAspect = Window.ContentScaleAspectEnum.Ignore;
		root.ContentScaleSize = settings.Size;
		root.Size = settings.Size;

		// The OS may still hand back another size (a frame, a display-scale rounding): ask again once
		// and say so, rather than draw a window the screen cannot hold.
		Vector2I got = DisplayServer.WindowGetSize(Main);
		if (WindowNeedsReassert(settings.Size, got, settings.Fullscreen))
		{
			GD.Print($"[game] window: asked {settings.Size.X}x{settings.Size.Y}, the OS gave {got.X}x{got.Y} — reasserted");
			DisplayServer.WindowSetSize(settings.Size, Main);
			root.ContentScaleSize = settings.Size;
			root.Size = settings.Size;
			DisplayServer.WindowSetPosition(
				((screen - settings.Size) / 2) + DisplayServer.ScreenGetPosition(monitor), Main);
		}

		return screen;
	}

	/// <summary>
	/// Whether the window must be sized again: a windowed (not fullscreen) window whose size the OS
	/// reports differently from the one asked for.
	/// </summary>
	internal static bool WindowNeedsReassert(Vector2I asked, Vector2I got, bool fullscreen) =>
		!fullscreen && asked.X > 0 && asked.Y > 0 && asked != got;

	/// <summary>
	/// The Display rows' commit in game (<see cref="Refii.Ui.Engine_UiDisplayOptions"/>): the config
	/// the launcher's own model just wrote, taken by the open window at once — its shape, then the
	/// frame cap, vsync and the 3D scale for the new size — as the opening took it.
	/// </summary>
	public static void ApplyDisplaySettings()
	{
		if (_current is not { } window || !IsInstanceValid(window) || !window.IsInsideTree() ||
			window.GetTree()?.Root is not { } root || !IsInstanceValid(root))
		{
			return;
		}

		GameWindowSettings settings = GameWindowSettings.Load();
		GD.Print($"[game] window from the Display rows: {settings}");
		// As _Ready and the reload do: without it a Display change drops the dynamic scale.
		settings = window.PrepareDynamicResolution(settings);
		window._windowSettings = settings;
		if (window.PlatformHost?.ManagesNativeWindow != true)
		{
			ApplyWindowShape(root, settings);
		}

		Viewport view = window.GetViewport();
		if (IsInstanceValid(view))
		{
			window.ApplyViewportQualityAndVsync(root, view, settings, root.Size, scheduleMailboxSettle: true);
		}
	}

	private void UpdateEffectiveMaxFps()
	{
		bool focused = PlatformHost?.ManagesNativeWindow == true || _windowFocused;
		bool loadCoverHeld = GameWorld.CoverHeld || !Refii.Models.Engine_ShaderWarmup.Done;
		int want = ResolveEffectiveMaxFps(_windowSettings.MaxFps, focused, loadCoverHeld, GameIdlePower.MenuCapped, _windowSettings.UnfocusedMaxFps);
		SetMaxFps(want);
	}

	private static void PauseIfIdleInWorld()
	{
		if (GameInput.Playing && !GameInput.InOverlay && !GamePhotoMode.Active &&
			!Engine_TitleGame.Active.InteractionOwnsDevices &&
			!Engine_TitleGame.Active.InteractionBoardUp &&
			!Engine_TitleGame.Active.InteractionDialogUp &&
			!Engine_StatedPause.Latched)
		{
			GameInput.PressOnce(GameInput.PadStart);
		}
	}

	private void ReloadWindowSettingsFromConfig()
	{
		if (!IsInsideTree() || GetTree()?.Root is not { } root || !IsInstanceValid(root))
		{
			return;
		}

		Viewport view = GetViewport();
		if (!IsInstanceValid(view))
		{
			return;
		}

		_windowSettings = PrepareDynamicResolution(GameWindowSettings.Load());
		ApplyViewportQualityAndVsync(root, view, _windowSettings, root.Size, scheduleMailboxSettle: true);
	}

	public override void _ExitTree()
	{
		Refii.Camera.Engine_FirstPersonEffectFade.Release();
		RenderingServer.SetDefaultClearColor(
			ProjectSettings.GetSetting("rendering/environment/defaults/default_clear_color").AsColor());
		if (_onConfigChanged is not null)
		{
			Engine_RefiiConfig.OnConfigChanged -= _onConfigChanged;
			_onConfigChanged = null;
		}
		if (_onRootSizeChanged is not null && GetTree()?.Root is { } root && IsInstanceValid(root))
		{
			root.SizeChanged -= _onRootSizeChanged;
		}
		_onRootSizeChanged = null;
		if (_hdrWindow is not null && IsInstanceValid(_hdrWindow) && _hdrChangedHandler is not null)
		{
			_hdrWindow.OutputMaxLinearValueChanged -= _hdrChangedHandler;
		}
		_hdrWindow = null;
		_hdrChangedHandler = null;
		GameInput.PlayerPadLost -= PauseIfIdleInWorld;
		if (_gcLowLatency)
		{
			System.Runtime.GCSettings.LatencyMode = _gcStartMode;
			_gcLowLatency = false;
		}

		// The orphan count names what the tree's teardown will NOT free: a node outside the
		// tree keeps its rendering-server instance, and Godot's own exit then destroys that
		// instance after the storage it depends on — the SIGSEGV in ~RendererSceneCull that
		// closed every session until 2026-10-11 (15 leaked instances in the core).
		GD.Print($"[window] leaving the tree after {Engine.GetProcessFrames()} frames " +
			$"(inTree={IsInsideTree()}); nodes " +
			$"{Performance.GetMonitor(Performance.Monitor.ObjectNodeCount):0}, orphan nodes " +
			$"{Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount):0}");

		if (_current == this)
		{
			_current = null;
		}
	}

	private void OnSessionStopped(string reason)
	{
		GD.Print($"[game] session stopped: {reason}");

		// Leave the window up on failure so the reason is readable; the user closes it.
		DisplayServer.WindowSetTitle(
			$"{Engine_Title.Active.RemakeName} — stopped ({reason})", (int)DisplayServer.MainWindowId);
		ShowStopped(reason);
	}

	/// <summary>True once the session has stopped and its reason is on screen; any confirm or back then closes the game.</summary>
	private bool _stoppedShown;

	/// <summary>
	/// The reason the session stopped, ON SCREEN. The title bar alone is not readable: a
	/// borderless or fullscreen window has none, and the player was left on an empty dark window
	/// that read as a hang. Above every game layer; text sized from the window so it stays legible.
	/// </summary>
	private void ShowStopped(string reason)
	{
		if (_stoppedShown || GameExit.Quitting)
		{
			return;
		}

		_stoppedShown = true;
		var layer = new CanvasLayer { Name = "StoppedLayer", Layer = 126 };
		var shade = new ColorRect { Color = new Color(0f, 0f, 0f, 0.82f), MouseFilter = Control.MouseFilterEnum.Ignore };
		shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(shade);

		float height = GetTree().Root.GetVisibleRect().Size.Y;
		int body = Mathf.Max(18, Mathf.RoundToInt(height / 40f));
		string? formatted = PlatformHost?.FormatFailure(reason);
		var text = new Label
		{
			Text = formatted ?? ($"{Engine_Title.Active.RemakeName} stopped\n\n{reason}\n\n" +
				$"The logs are in:\n{System.IO.Path.GetDirectoryName(GameLogPaths.GodotLog)}\n\n" +
				"Press Esc, Enter or any pad button to close and return to the launcher."),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		text.AddThemeFontSizeOverride("font_size", body);
		text.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		text.OffsetLeft = 48f;
		text.OffsetRight = -48f;
		layer.AddChild(text);
		AddChild(layer);
	}

	public override void _Input(InputEvent @event)
	{
		if (!_stoppedShown || !@event.IsPressed() || @event.IsEcho())
		{
			return;
		}

		if (@event is InputEventJoypadButton ||
			@event is InputEventKey { Keycode: Key.Escape or Key.Enter or Key.KpEnter or Key.Space })
		{
			GetViewport().SetInputAsHandled();
			GameExit.ToDesktop(GetTree());
		}
	}

	/// <summary>
	/// Opens a game window as a child of <paramref name="parent"/>. One at a time: the guest
	/// runtime holds process-global state (memory map, kernel, MMIO handler).
	/// </summary>
	public static GameWindow? Open(Node parent, bool startGuest = true)
	{
		// A field rather than a scan of the root's children: the add below is deferred, so a
		// window asked for but not yet attached is invisible to a scan.
		if (_current is not null && IsInstanceValid(_current))
		{
			return null;
		}

		Viewport root = parent.GetTree().Root;
		var window = new GameWindow { Name = "GameWindow", StartGuest = startGuest };
		_current = window;

		// Deferred: add_child fails while the tree is busy setting up children (the state
		// during a _Ready), and it fails by printing rather than throwing.
		root.CallDeferred(Node.MethodName.AddChild, window);
		return window;
	}
}
