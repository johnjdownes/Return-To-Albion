using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Godot;
using Refii.Core;
using Refii.Entities;
using Refii.Game;
using Refii.Launcher.Core;
using Refii.Mods;

namespace Refii.Titles.Fable2;

/// <summary>
/// FIRST PERSON'S RULES, pure: when a player holds the first-person view, what the hold is called so an
/// unchanged one is not stated again, and the wheel entry's words.
/// </summary>
public static class FirstPersonRule
{
	/// <summary>The saved setting: this machine's first seat plays in first person.</summary>
	public const string ViewKey = "first_person_view";

	/// <summary>The saved setting: the first-person field of view, in degrees.</summary>
	public const string FovKey = "first_person_fov";

	/// <summary>The saved setting: aiming a gun in first person stays in the view (a centre crosshair) rather than going over the shoulder.</summary>
	public const string AimInViewKey = "first_person_aim_in_view";

	/// <summary>The saved setting: a spell charged in first person is aimed at the enemy nearest the centre of the view (fp_spell_aim.cpp).</summary>
	public const string SpellAimKey = "first_person_spell_aim";

	/// <summary>The saved setting: simple actions (a chest, a pick-up, a knock, a switch, a read) keep the first-person view.</summary>
	public const string KeepActionsKey = "first_person_keep_actions";

	/// <summary>The saved setting: how fast the stick turns the first-person view, in percent of the game's own speed.</summary>
	public const string TurnSpeedKey = Refii.Camera.Engine_PadAimTurn.TurnSpeedKey;

	public const int MinFov = 50;
	public const int MaxFov = 120;
	public const int DefaultFov = 80;

	/// <summary>The wedge beside photo mode's top wedge (3) and Go to Partner's (4): north-east, in the guest's numbering.</summary>
	public const int WheelSector = 2;

	/// <summary>Its picture: our own art (tools/mod_wheel_icons.py), nothing of the game's.</summary>
	public const string WheelIcon = "res://assets/ui/wheel/first_person.png";

	/// <summary>A mod of this name this stands down for. The app no longer ships one (see <see cref="ModBundled.Retired"/>); the name
	/// guards a copy the player kept and edited, or a mod of their own with that name.</summary>
	public const string ModName = "first_person";

	/// <summary>The owner the view's statements are made under.</summary>
	public const string TuneOwner = "core_first_person";

	/// <summary>The key action's name (H).</summary>
	public const string ToggleAction = "toggle_first_person";

	public const string FirstPersonLabel = "{REFII_FIRST_PERSON}";
	public const string ThirdPersonLabel = "{REFII_THIRD_PERSON}";

	// The mod's defaults for how the view sits (settings.json of the mod).
	public const double EyeForward = 0.12;
	public const double EyeHeight = 0.05;
	public const double PitchLimit = 75;

	/// <summary>1: the hero turns to the view while standing.</summary>
	public const double Face = 1;

	/// <summary>1: a scene's own camera is shown through the view.</summary>
	public const double Scenes = 1;

	/// <summary>Seconds the guest's camera blends on when the hold is claimed and when it lets go (the return from a canned camera, the switch from the over-the-shoulder view).</summary>
	public const double HoldBlendSeconds = 0.35;

	/// <summary>The stick turn speed's range as a factor (the setting is 50..200 percent).</summary>
	public const int MinTurnPercent = 50;
	public const int MaxTurnPercent = 200;
	public const double MinTurnSpeed = MinTurnPercent / 100.0;
	public const double MaxTurnSpeed = MaxTurnPercent / 100.0;

	/// <summary>A turn-speed setting in percent as the factor the view states, held to its range.</summary>
	public static double TurnFactor(int percent) => Math.Clamp(percent / 100.0, MinTurnSpeed, MaxTurnSpeed);

	/// <summary>One shared screen frames both heroes: no first person there. Split screen, solo and online each frame their own.</summary>
	public static bool OwnCamera(int coopMode, bool splitScreen) => coopMode != 1 || splitScreen;

	/// <summary>Whether the player's hold should stand: wanted, on a camera of their own, not in a scene that keeps the game's camera.</summary>
	public static bool Wanted(bool on, bool ownCamera, bool inInteractiveScene, bool scenes)
	{
		if (!on || !ownCamera)
		{
			return false;
		}

		return scenes || !inInteractiveScene;
	}

	/// <summary>
	/// The hold's <c>aim</c> flag: true releases the hold to the over-the-shoulder camera while a gun aims, false keeps
	/// the first-person view. The view stays only for the player this machine's own camera manager, mouse and first
	/// pad drive (<paramref name="ownSeat"/>), where the native first-person aim acts (mouse_look.cpp), and only while the
	/// setting is on; every other player keeps the over-the-shoulder aim.
	/// </summary>
	public static bool AimFlag(bool settingOn, bool ownSeat) => !(settingOn && ownSeat);

	/// <summary>
	/// The hold's <c>spell_aim</c> flag: the native spell aim acts on this player's charged spell. It follows the setting,
	/// for a player this machine plays (the native side also needs the first-person camera to be the active one).
	/// </summary>
	public static bool SpellAimFlag(bool settingOn, bool here) => settingOn && here;

	/// <summary>Only a player this machine plays is held: another machine holds its own.</summary>
	public static bool Held(bool wanted, bool here) => wanted && here;

	/// <summary>What a hold was last stated as, so an unchanged one is not posted again.</summary>
	public static string Statement(bool held, int fov, bool aim, bool here, bool keepActions = true, double turnSpeed = 1.0, bool spellAim = false) =>
		held
			? string.Create(CultureInfo.InvariantCulture, $"{fov}/{PitchLimit}/{EyeForward}/{EyeHeight}/{Face}/{Scenes}/{aim}/{here}/{HoldBlendSeconds}/{keepActions}/{turnSpeed}/{spellAim}")
			: string.Create(CultureInfo.InvariantCulture, $"off/{here}");

	public static int ClampFov(int fov) => Math.Clamp(fov, MinFov, MaxFov);

	/// <summary>The wedge's title: what choosing it does.</summary>
	public static string LabelKey(bool on) => on ? ThirdPersonLabel : FirstPersonLabel;

	/// <summary>A config value as a bool, as <c>Engine_RefiiConfig.Bool</c> reads one.</summary>
	public static bool ParseBool(string value)
	{
		string text = value.Trim().Trim('"');
		return text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1" ||
			text.Equals("yes", StringComparison.OrdinalIgnoreCase) || text.Equals("on", StringComparison.OrdinalIgnoreCase);
	}
}

/// <summary>
/// THE SAVED CHOICE, pure: this machine's first seat's first-person choice, held in memory as the authority, and when
/// it is written to the config. A press only changes memory; the write follows once the choice has stood
/// <see cref="DebounceSeconds"/> unchanged, so several presses make at most one write, and a choice toggled back to what
/// the file holds makes none. A value that arrives from outside (the launcher, a settings row) replaces the choice only
/// while no write of ours is pending, so a not-yet-written choice is never reverted.
/// </summary>
public sealed class FirstPersonChoice
{
	/// <summary>Seconds of game time a choice must stand before it is written.</summary>
	public const double DebounceSeconds = 3.0;

	private double _quiet;

	/// <summary>The seat-one choice.</summary>
	public bool Chosen { get; private set; }

	/// <summary>What the file is known to hold (read, or last written).</summary>
	public bool Written { get; private set; }

	/// <summary>The player seat one plays: 1, or 2 on an online joiner.</summary>
	public int SeatPlayer { get; private set; } = 1;

	/// <summary>Whether the choice differs from what the file holds, so a write is owed.</summary>
	public bool Pending => Chosen != Written;

	/// <summary>Takes the value the config held at the first read.</summary>
	public void Initialize(bool saved)
	{
		Chosen = saved;
		Written = saved;
		_quiet = 0;
	}

	/// <summary>A press: flips the choice, restarting the wait. Returns the new choice.</summary>
	public bool Toggle()
	{
		Chosen = !Chosen;
		_quiet = 0;
		return Chosen;
	}

	/// <summary>Advances the wait; true (with the value to write) once a pending choice has stood long enough.</summary>
	public bool Tick(double seconds, out bool value)
	{
		value = Chosen;
		if (!Pending)
		{
			_quiet = 0;
			return false;
		}

		_quiet += seconds;
		return _quiet >= DebounceSeconds;
	}

	/// <summary>True, with the value to write, when a write is owed (the node is leaving).</summary>
	public bool Flush(out bool value)
	{
		value = Chosen;
		return Pending;
	}

	/// <summary>The write of <paramref name="value"/> landed.</summary>
	public void Wrote(bool value) => Written = value;

	/// <summary>The write failed: the choice stays, and is tried again after another wait.</summary>
	public void WriteFailed() => _quiet = 0;

	/// <summary>
	/// A value that arrived from outside. True when it replaces the choice (nothing of ours pending, and it differs);
	/// an echo of the choice, or a value while a write is pending, changes nothing.
	/// </summary>
	public bool External(bool value)
	{
		if (Pending)
		{
			return false;
		}

		Written = value;
		if (value == Chosen)
		{
			return false;
		}

		Chosen = value;
		return true;
	}

	/// <summary>Follows the player seat one plays; true when it changed (an online join makes seat one player two).</summary>
	public bool MoveSeat(int player)
	{
		if (player is not (1 or 2) || player == SeatPlayer)
		{
			return false;
		}

		SeatPlayer = player;
		return true;
	}

	/// <summary>Whether <paramref name="player"/> is the seat-one player.</summary>
	public bool IsSeatPlayer(int player) => player == SeatPlayer;
}

/// <summary>
/// FABLE II'S BUILT-IN FIRST PERSON: the free-look view, held per player
/// through the game's <c>camera_override</c> and tuned through <c>camera_tune</c>. Chosen from the controller's
/// Back wheel (a wedge per seat) or the keyboard's H for this machine's first seat; that seat's choice is kept in
/// <see cref="FirstPersonRule.ViewKey"/> (<see cref="FirstPersonChoice"/>), the field of view is <see cref="FirstPersonRule.FovKey"/>.
/// </summary>
/// <remarks>
/// While a mod named <c>first_person</c> is enabled (the bundled one is retired; this is a kept or own copy) this stands down (no wedge, no key, nothing posted to the camera): that mod answers, and both
/// would hold one camera. The set is checked at every <c>lua_ready</c>, which is when a session's mods are remounted. The
/// hold and the view's tune are cleared when the mods' Lua loads, so they are stated again then.
/// Main thread only, except <see cref="OnConfigChanged"/>, which only stores the value for <c>_Process</c>.
/// </remarks>
public sealed partial class Fable2FirstPerson : Node
{
	// Lazy: a Godot Dictionary made in a static initializer crashes the test host.
	private static readonly Lazy<Godot.Collections.Dictionary> ViewOff = new(() => new Godot.Collections.Dictionary
	{
		["fp_view"] = false, ["fp_fov"] = false, ["fp_pitch_limit"] = false, ["fp_eye_forward"] = false,
		["fp_eye_height"] = false, ["fp_face"] = false, ["fp_scenes"] = false, ["fp_keep_actions"] = false,
		["fp_turn_speed"] = false,
	});

	private readonly FirstPersonChoice _choice = new();
	private readonly bool[] _others = new bool[3];
	private readonly string[] _stated = { string.Empty, string.Empty, string.Empty };
	private RefiiHost? _host;
	private bool _standsDown;
	private bool _wheelSet;
	private bool _loaded;
	private bool _keyWasDown;
	private int _fov = FirstPersonRule.DefaultFov;
	private bool _aimInView = true;
	private bool _keepActions = true;
	private bool _spellAim = true;
	private int _turnPercent = 100;
	private int _lastCoopMode = -1;
	private bool _lastSplitScreen;

	// Config values that arrived (any thread): 0 none, else the value (view: 1 off, 2 on).
	private int _arrivedView;
	private int _arrivedFov;
	private int _arrivedAim;
	private int _arrivedKeep;
	private int _arrivedSpell;
	private int _arrivedTurn;

	public override void _Ready() => Engine_RefiiConfig.OnConfigChanged += OnConfigChanged;

	public override void _ExitTree()
	{
		Bind(null);
		Engine_RefiiConfig.OnConfigChanged -= OnConfigChanged;
		if (_wheelSet)
		{
			ModWheel.SetCore(FirstPersonRule.WheelSector, null);
			_wheelSet = false;
		}

		if (_choice.Flush(out bool value))
		{
			Write(value);
		}
	}

	public override void _Process(double delta)
	{
		Bind(ModGodot.Host);
		if (_host is null || !_loaded)
		{
			_keyWasDown = false;
			return;
		}

		// An online join makes seat one player two: the choice follows its player.
		int seatPlayer = ModInput.PadPlayer(1);
		if (_choice.SeatPlayer != seatPlayer)
		{
			int old = _choice.SeatPlayer;
			if (_choice.MoveSeat(seatPlayer))
			{
				_others[old] = false;
				_others[seatPlayer] = false;
				ApplyBoth();
			}
		}

		int coopMode = _host.coop_mode();
		bool splitScreen = _host.split_screen();
		if (coopMode != _lastCoopMode || splitScreen != _lastSplitScreen)
		{
			_lastCoopMode = coopMode;
			_lastSplitScreen = splitScreen;
			ApplyBoth();
		}

		int view = Interlocked.Exchange(ref _arrivedView, 0);
		if (view != 0 && _choice.External(view == 2))
		{
			ApplyBoth();
		}

		int fov = Interlocked.Exchange(ref _arrivedFov, 0);
		if (fov != 0 && FirstPersonRule.ClampFov(fov) != _fov)
		{
			_fov = FirstPersonRule.ClampFov(fov);
			ApplyBoth();
		}

		int aimArrived = Interlocked.Exchange(ref _arrivedAim, 0);
		if (aimArrived != 0 && (aimArrived == 2) != _aimInView)
		{
			_aimInView = aimArrived == 2;
			ApplyBoth();
		}

		int keepArrived = Interlocked.Exchange(ref _arrivedKeep, 0);
		if (keepArrived != 0 && (keepArrived == 2) != _keepActions)
		{
			_keepActions = keepArrived == 2;
			ApplyBoth();
		}

		int spellArrived = Interlocked.Exchange(ref _arrivedSpell, 0);
		if (spellArrived != 0 && (spellArrived == 2) != _spellAim)
		{
			_spellAim = spellArrived == 2;
			ApplyBoth();
		}

		int turnArrived = Interlocked.Exchange(ref _arrivedTurn, 0);
		if (turnArrived != 0 && turnArrived != _turnPercent)
		{
			_turnPercent = turnArrived;
			ApplyBoth();
		}

		if (_choice.Tick(delta, out bool write))
		{
			Write(write);
		}

		if (_standsDown)
		{
			_keyWasDown = false;
			return;
		}

		// A key typed into the dev menu, a rebind row or a text entry is not a toggle; nor is photo mode's own H.
		bool typing = GameDevMenu.KeyboardCaptured || Refii.Ui.Engine_UiInputCapture.Blocking || Refii.Ui.Engine_UiTextEntry.AnyOpen;
		bool down = !typing && !GamePhotoMode.Active && !Engine_CullingAudit.FreezeFreeCamActive && GameInput.KeyboardLive &&
			GameInput.KeyActionHeld(FirstPersonRule.ToggleAction) && Fable2Input.Instance.WorldHasInput;
		if (down && !_keyWasDown)
		{
			Toggle(1, "key");
		}

		_keyWasDown = down;
	}

	private bool WheelShown() =>
		Refii.Host.HostBridge.IsInGame && ModGodot.Host is { } host && FirstPersonRule.OwnCamera(host.coop_mode(), host.split_screen());

	private bool IsOn(int player) => player is 1 or 2 && (_choice.IsSeatPlayer(player) ? _choice.Chosen : _others[player]);

	/// <summary>Follows the host: it comes up with the guest and may be replaced on a restart.</summary>
	private void Bind(RefiiHost? host)
	{
		if (ReferenceEquals(host, _host))
		{
			return;
		}

		if (_host is not null && GodotObject.IsInstanceValid(_host))
		{
			_host.lua_ready -= OnLuaReady;
			_host.hero_ready -= OnHero;
			_host.hero_gone -= OnHero;
			_host.cutscene -= OnCutscene;
		}

		_host = host;
		if (_host is not null)
		{
			_host.lua_ready += OnLuaReady;
			_host.hero_ready += OnHero;
			_host.hero_gone += OnHero;
			_host.cutscene += OnCutscene;
			Start();
		}
	}

	private void OnLuaReady(Godot.Collections.Dictionary e) => Start();

	private void OnHero(Godot.Collections.Dictionary e) => ApplyBoth();

	private void OnCutscene(Godot.Collections.Dictionary e)
	{
		int player = e.TryGetValue("player", out Variant p) ? p.AsInt32() : 0;
		int kind = e.TryGetValue("kind", out Variant k) ? k.AsInt32() : 0;
		if (kind == ModApi.CutsceneInteractive && player is 1 or 2)
		{
			Apply(player);
		}
	}

	private void OnConfigChanged(string key, string value)
	{
		if (key.Equals(FirstPersonRule.ViewKey, StringComparison.OrdinalIgnoreCase))
		{
			Interlocked.Exchange(ref _arrivedView, FirstPersonRule.ParseBool(value) ? 2 : 1);
		}
		else if (key.Equals(FirstPersonRule.AimInViewKey, StringComparison.OrdinalIgnoreCase))
		{
			Interlocked.Exchange(ref _arrivedAim, FirstPersonRule.ParseBool(value) ? 2 : 1);
		}
		else if (key.Equals(FirstPersonRule.KeepActionsKey, StringComparison.OrdinalIgnoreCase))
		{
			Interlocked.Exchange(ref _arrivedKeep, FirstPersonRule.ParseBool(value) ? 2 : 1);
		}
		else if (key.Equals(FirstPersonRule.SpellAimKey, StringComparison.OrdinalIgnoreCase))
		{
			Interlocked.Exchange(ref _arrivedSpell, FirstPersonRule.ParseBool(value) ? 2 : 1);
		}
		else if (key.Equals(FirstPersonRule.TurnSpeedKey, StringComparison.OrdinalIgnoreCase) &&
			int.TryParse(value.Trim().Trim('"'), NumberStyles.Integer, CultureInfo.InvariantCulture, out int turn))
		{
			// Held to its range here so 0 (nothing arrived) can never be a value.
			Interlocked.Exchange(ref _arrivedTurn, Math.Clamp(turn, FirstPersonRule.MinTurnPercent, FirstPersonRule.MaxTurnPercent));
		}
		else if (key.Equals(FirstPersonRule.FovKey, StringComparison.OrdinalIgnoreCase) &&
			int.TryParse(value.Trim().Trim('"'), NumberStyles.Integer, CultureInfo.InvariantCulture, out int fov))
		{
			Interlocked.Exchange(ref _arrivedFov, FirstPersonRule.ClampFov(fov));
		}
	}

	/// <summary>
	/// A session's start and every new game VM: the stand-down is decided again (the mod set may have changed with the
	/// remount), the choice is taken from memory (read from the config once), every hold stated afresh.
	/// </summary>
	private void Start()
	{
		if (!_loaded)
		{
			IReadOnlyDictionary<string, string> values = Engine_RefiiConfig.Read(out _);
			_fov = FirstPersonRule.ClampFov(Engine_RefiiConfig.Int(values, FirstPersonRule.FovKey, FirstPersonRule.DefaultFov));
			_aimInView = Engine_RefiiConfig.Bool(values, FirstPersonRule.AimInViewKey, true);
			_keepActions = Engine_RefiiConfig.Bool(values, FirstPersonRule.KeepActionsKey, true);
			_spellAim = Engine_RefiiConfig.Bool(values, FirstPersonRule.SpellAimKey, true);
			_turnPercent = Math.Clamp(Engine_RefiiConfig.Int(values, FirstPersonRule.TurnSpeedKey, 100), FirstPersonRule.MinTurnPercent, FirstPersonRule.MaxTurnPercent);
			_choice.Initialize(Engine_RefiiConfig.Bool(values, FirstPersonRule.ViewKey, false));
			_choice.MoveSeat(ModInput.PadPlayer(1));
			_loaded = true;
		}

		for (int i = 0; i < _stated.Length; i++)
		{
			_stated[i] = string.Empty;
		}

		bool down = ModSession.IsEnabled(FirstPersonRule.ModName);
		if (down)
		{
			// The reload cleared every hold and the mod states its own: nothing is posted from here.
			if (!_standsDown)
			{
				GD.Print("[first-person] a mod named first_person is enabled: it answers, not the built-in view");
			}

			_standsDown = true;
			if (_wheelSet)
			{
				ModWheel.SetCore(FirstPersonRule.WheelSector, null);
				_wheelSet = false;
			}

			return;
		}

		_standsDown = false;
		if (!_wheelSet)
		{
			ModWheel.SetCore(FirstPersonRule.WheelSector, new ModWheel.Fixed(FirstPersonRule.FirstPersonLabel,
				FirstPersonRule.WheelIcon, () => Toggle(1, "wheel"))
			{
				Shown = _ => WheelShown(),
				ChooseFor = seat => Toggle(seat, "wheel"),
				LabelFor = seat => FirstPersonRule.LabelKey(IsOn(ModInput.PadPlayer(seat))),
			});
			_wheelSet = true;
		}

		ApplyBoth();
	}

	/// <summary>Seat <paramref name="seat"/> (1 this machine's first pad, 2 local player two's) switches its player's view.</summary>
	private void Toggle(int seat, string via)
	{
		int player = ModInput.PadPlayer(seat);
		if (_standsDown || player is not (1 or 2) || _host is not { } host)
		{
			return;
		}

		if (!FirstPersonRule.OwnCamera(host.coop_mode(), host.split_screen()))
		{
			GD.Print("[first-person] not on a shared screen");
			return;
		}

		bool on;
		if (_choice.IsSeatPlayer(player))
		{
			on = _choice.Toggle();
		}
		else
		{
			on = _others[player] = !_others[player];
		}

		Apply(player);
		GD.Print($"[first-person] player {player}: {(on ? "on" : "off")} ({via})");
	}

	/// <summary>
	/// Writes the one key into the file the game reads, in place and atomically. No change notice goes out: it would
	/// invalidate every switch reader for a value nothing else reads; the next <c>Engine_RefiiConfig.Read</c> sees the
	/// new file time and reparses (one such invalidation per settled change).
	/// </summary>
	private void Write(bool value)
	{
		string path = Engine_RefiiConfig.ResolvePath();
		string error = string.Empty;
		bool ok = path.Length != 0 && RuntimeConfig.EditValuesForTitle(Engine_Title.Active, path,
			new Dictionary<string, string>(StringComparer.Ordinal) { [FirstPersonRule.ViewKey] = value ? "true" : "false" },
			Array.Empty<string>(), out error);
		if (ok)
		{
			_choice.Wrote(value);
			return;
		}

		GD.PushWarning($"[first-person] could not save {FirstPersonRule.ViewKey}: {(path.Length == 0 ? "no config file" : error)}");
		_choice.WriteFailed();
	}

	private void ApplyBoth()
	{
		Apply(1);
		Apply(2);
	}

	/// <summary>
	/// States player <paramref name="player"/>'s hold and how its view behaves, or lets both go. The view is stated
	/// before the hold, so the camera the hold activates finds it; and a player this machine does not play is never held.
	/// </summary>
	private void Apply(int player)
	{
		if (_standsDown || _host is not { } host)
		{
			return;
		}

		bool here = host.player_here(player);
		bool own = FirstPersonRule.OwnCamera(host.coop_mode(), host.split_screen());
		bool wanted = FirstPersonRule.Wanted(IsOn(player), own, host.in_cutscene(player, ModApi.CutsceneInteractive), scenes: true);
		bool held = FirstPersonRule.Held(wanted, here);

		// A gun's aim stays in the first-person view for the player this machine's own camera manager and mouse drive
		// (the centre crosshair); everyone else's gun aim goes over the shoulder as the game does it.
		bool aim = FirstPersonRule.AimFlag(_aimInView, player == ModInput.PadPlayer(1));
		bool spellAim = FirstPersonRule.SpellAimFlag(_spellAim, here);
		string now = FirstPersonRule.Statement(held, _fov, aim, here, _keepActions, FirstPersonRule.TurnFactor(_turnPercent), spellAim);
		if (_stated[player] == now)
		{
			return;
		}

		_stated[player] = now;
		if (held)
		{
			var view = new Godot.Collections.Dictionary
			{
				["fp_view"] = 1.0, ["fp_fov"] = (double)_fov, ["fp_pitch_limit"] = FirstPersonRule.PitchLimit,
				["fp_eye_forward"] = FirstPersonRule.EyeForward, ["fp_eye_height"] = FirstPersonRule.EyeHeight,
				["fp_face"] = FirstPersonRule.Face, ["fp_scenes"] = FirstPersonRule.Scenes,
				["fp_keep_actions"] = _keepActions ? 1.0 : 0.0, ["fp_turn_speed"] = FirstPersonRule.TurnFactor(_turnPercent),
			};
			host.camera_tune(player, view, FirstPersonRule.TuneOwner);
			host.camera_override(player, Engine_FirstPersonView.FirstPersonMode, new Godot.Collections.Dictionary
			{
				["fov"] = (double)_fov, ["pitch_limit"] = FirstPersonRule.PitchLimit, ["aim"] = aim, ["spell_aim"] = spellAim,
				["blend"] = FirstPersonRule.HoldBlendSeconds,
			});
		}
		else
		{
			host.camera_override(player, 0);
			host.camera_tune(player, ViewOff.Value, FirstPersonRule.TuneOwner);
		}
	}
}
