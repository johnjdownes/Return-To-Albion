using System.Collections.Concurrent;
using Godot;
using Refii.Camera;
using Refii.Core;
using Refii.Host;
using Refii.Mods;
using Refii.Ui;

namespace Refii.Titles.Fable2;

using Refii.Game;

/// <summary>
/// The first-person view's two small HUD pieces: the centre dot (<see cref="Engine_FirstPersonCrosshair"/>) and the
/// hit-direction arcs (<see cref="Engine_FirstPersonHitMarker"/>), one of each per player view and mounted as HUD widgets.
/// Each frame they are told whether their player is in first person, whether the HUD is up and whether the guest's own
/// aim reticule is, and the arcs are fed from the host's <c>hit_landed</c>.
/// </summary>
public partial class GameUi
{
	private Engine_FirstPersonCrosshair? _crosshair;
	private Engine_FirstPersonCrosshair? _crosshairTwo;
	private Engine_FirstPersonHitMarker? _hitMarker;
	private Engine_FirstPersonHitMarker? _hitMarkerTwo;

	// Read once, then followed through OnConfigChanged (any thread; 0 unset, 1 off, 2 on).
	private int _crosshairSetting;
	private int _hitMarkerSetting;

	private readonly record struct HitNote(int VictimPlayer, uint Victim, uint Attacker, float Damage);

	private readonly ConcurrentQueue<HitNote> _hitNotes = new();
	private RefiiHost? _hitHost;

	/// <summary>Builds the dot and the arcs for the window's player and, on a split screen, for player two's half.</summary>
	private void MountFirstPersonHud()
	{
		System.Collections.Generic.IReadOnlyDictionary<string, string> values = Engine_RefiiConfig.Read(out _);
		_crosshairSetting = Engine_RefiiConfig.Bool(values, Engine_FirstPersonCrosshair.Key, true) ? 2 : 1;
		_hitMarkerSetting = Engine_RefiiConfig.Bool(values, Engine_FirstPersonHitMarker.Key, true) ? 2 : 1;
		Engine_RefiiConfig.OnConfigChanged -= OnFirstPersonHudConfig;
		Engine_RefiiConfig.OnConfigChanged += OnFirstPersonHudConfig;

		_crosshair = new Engine_FirstPersonCrosshair { Name = "FirstPersonCrosshair", Position = new Vector3(0f, 0f, 55f) };
		MountHudWidget(Engine_HudWidgets.FirstPersonCrosshair, false, _crosshair);
		_crosshairTwo = new Engine_FirstPersonCrosshair
		{
			Name = "FirstPersonCrosshairTwo", Position = new Vector3(0f, 0f, 55f),
			Visible = false, ProcessMode = ProcessModeEnum.Disabled,
		};
		MountHudWidget(Engine_HudWidgets.FirstPersonCrosshair, true, _crosshairTwo);

		_hitMarker = new Engine_FirstPersonHitMarker { Name = "FirstPersonHitMarker", Position = new Vector3(0f, 0f, 56f) };
		MountHudWidget(Engine_HudWidgets.FirstPersonHitMarker, false, _hitMarker);
		_hitMarkerTwo = new Engine_FirstPersonHitMarker
		{
			Name = "FirstPersonHitMarkerTwo", Position = new Vector3(0f, 0f, 56f),
			Visible = false, ProcessMode = ProcessModeEnum.Disabled,
		};
		MountHudWidget(Engine_HudWidgets.FirstPersonHitMarker, true, _hitMarkerTwo);
	}

	public override void _ExitTree()
	{
		Engine_RefiiConfig.OnConfigChanged -= OnFirstPersonHudConfig;
		if (_hitHost is not null && GodotObject.IsInstanceValid(_hitHost))
		{
			_hitHost.hit_landed -= OnFirstPersonHit;
		}

		_hitHost = null;
		Engine_FirstPersonHitMarker.Listening = false;
		StopWheelFreeze();
		base._ExitTree();
	}

	private void OnFirstPersonHudConfig(string key, string value)
	{
		if (string.Equals(key, Engine_FirstPersonCrosshair.Key, System.StringComparison.OrdinalIgnoreCase))
		{
			System.Threading.Interlocked.Exchange(ref _crosshairSetting, FirstPersonRule.ParseBool(value) ? 2 : 1);
		}
		else if (string.Equals(key, Engine_FirstPersonHitMarker.Key, System.StringComparison.OrdinalIgnoreCase))
		{
			System.Threading.Interlocked.Exchange(ref _hitMarkerSetting, FirstPersonRule.ParseBool(value) ? 2 : 1);
		}
	}

	/// <summary>A hit: victim and attacker are mod handles (hit_landed), not guest addresses.</summary>
	private void OnFirstPersonHit(Godot.Collections.Dictionary e)
	{
		int victimPlayer = e.TryGetValue("victim_player", out Variant vp) ? vp.AsInt32() : 0;
		if (victimPlayer is not (1 or 2))
		{
			return;
		}

		uint victim = e.TryGetValue("victim", out Variant v) ? v.AsUInt32() : 0u;
		uint attacker = e.TryGetValue("attacker", out Variant a) ? a.AsUInt32() : 0u;
		float damage = e.TryGetValue("damage", out Variant d) ? d.AsSingle() : 0f;
		_hitNotes.Enqueue(new HitNote(victimPlayer, victim, attacker, damage));
	}

	/// <summary>Whether the in-game HUD is up for the world: in play, no menu, scene, photo mode or hidden HUD.</summary>
	private bool FirstPersonHudShown() =>
		HostBridge.IsInGame && HasInGameUi && !IsPauseOrModalOpen(_pauseTreeUp, _modal) &&
		_hud is { Visible: true } && GodotObject.IsInstanceValid(_hud) &&
		!ModalPanelUp && !GameMorphMirror.OwnsInput && !GameDecorate.Active && !_fullCutscene && !GamePhotoMode.Active;

	/// <summary>Each frame, after the reticule: tells the dot and the arcs what they show, and feeds the arcs the hits.</summary>
	private void DriveFirstPersonHud(double delta)
	{
		if (_crosshair is null || _hitMarker is null)
		{
			return;
		}

		bool split = Engine_Views.Split;
		// The window's player: the one this machine's pad 0 and keyboard drive (player two on an online joiner).
		int windowPlayer = ModInput.PadPlayer(1);
		bool hudShown = FirstPersonHudShown();
		bool crosshairOn = _crosshairSetting != 1;
		bool markerOn = _hitMarkerSetting != 1;
		bool anyFirstPerson = false;

		for (int view = 0; view < 2; ++view)
		{
			Engine_FirstPersonCrosshair? dot = view == 0 ? _crosshair : _crosshairTwo;
			Engine_FirstPersonHitMarker? arcs = view == 0 ? _hitMarker : _hitMarkerTwo;
			int player = view == 0 ? windowPlayer : 2;
			bool exists = view == 0 || split;
			bool inFirstPerson = exists && Engine_FirstPersonEye.InFirstPerson(player);
			bool standDown = inFirstPerson && Engine_HudCutscene.HidesMods(player);
			anyFirstPerson |= inFirstPerson;
			Vector2 extent = _spriteViews[view].Frame.Extent;
			if (dot is not null && GodotObject.IsInstanceValid(dot))
			{
				dot.ViewExtent = extent;
				bool dotWanted = Engine_FirstPersonCrosshair.IsShown(crosshairOn, inFirstPerson, hudShown && !standDown, _cachedReticuleActive[view]);
				dot.Wanted = dotWanted;
				// A charging spell's cue (fp_spell_aim.cpp's stated words): the charge ring, and the ring on the enemy the
				// release will hit, projected through this player's view.
				uint spellBits = HostBridge.Stated(PlayerSpellKey(player, false));
				uint spellTarget = HostBridge.Stated(PlayerSpellKey(player, true));
				FirstPersonSpellCue.Reading reading = FirstPersonSpellCue.Read(crosshairOn, inFirstPerson, hudShown && !standDown, spellBits, spellTarget);
				dot.Spell = reading;
				dot.TargetPoint = reading.Kind == FirstPersonSpellCueKind.Target ? SpellTargetPoint(view, spellTarget, extent) : null;
				dot.PlaceNow();
			}

			if (arcs is not null && GodotObject.IsInstanceValid(arcs))
			{
				arcs.ViewExtent = extent;
				arcs.ViewCamera = exists ? _spriteViews[view].Camera : null;
				arcs.Wanted = markerOn && inFirstPerson && hudShown && !standDown;
			}
		}

		// The core hears hit_landed only while a local view is in first person with the arcs on; the signal is
		// connected only then too, so a script's mask never keeps the event for it.
		bool listening = markerOn && anyFirstPerson;
		Engine_FirstPersonHitMarker.Listening = listening;
		RefiiHost? host = listening ? ModGodot.Host : null;
		if (!ReferenceEquals(host, _hitHost))
		{
			if (_hitHost is not null && GodotObject.IsInstanceValid(_hitHost))
			{
				_hitHost.hit_landed -= OnFirstPersonHit;
			}

			_hitHost = host;
			if (host is not null)
			{
				host.hit_landed += OnFirstPersonHit;
			}
		}

		while (_hitNotes.TryDequeue(out HitNote note))
		{
			if (note.Damage <= 0f || note.Attacker == 0u || note.Attacker == note.Victim)
			{
				continue;
			}

			int view = note.VictimPlayer == windowPlayer ? 0 : split && note.VictimPlayer == 2 ? 1 : -1;
			Engine_FirstPersonHitMarker? arcs = view == 0 ? _hitMarker : view == 1 ? _hitMarkerTwo : null;
			if (arcs is null || !GodotObject.IsInstanceValid(arcs) || !arcs.Wanted ||
				GameEntities.Current is not { } entities || !entities.TryGetEntityNode(HostBridge.ModHandleAddress(note.Attacker), out Node3D? node) || node is null)
			{
				continue;
			}

			arcs.Hit(note.Attacker, node.GlobalPosition);
		}

		_hitMarker.PlaceNow(delta);
		if (_hitMarkerTwo is not null && GodotObject.IsInstanceValid(_hitMarkerTwo))
		{
			_hitMarkerTwo.PlaceNow(delta);
		}
	}

	/// <summary>The stated word of a player's spell cue (bits) or the entity its release will use.</summary>
	private static HostBridge.StatedValue PlayerSpellKey(int player, bool target) => player == 2
		? (target ? HostBridge.StatedValue.FirstPersonSpellTargetTwo : HostBridge.StatedValue.FirstPersonSpellTwo)
		: (target ? HostBridge.StatedValue.FirstPersonSpellTargetOne : HostBridge.StatedValue.FirstPersonSpellOne);

	/// <summary>
	/// Where the enemy a spell will hit is in view <paramref name="view"/>'s seat canvas, its chest (the guest's Z is up);
	/// null when it is off the view, behind it or not drawn.
	/// </summary>
	private Vector2? SpellTargetPoint(int view, uint entity, Vector2 extent)
	{
		const float ChestHeight = 1f;
		if (entity == 0u || !GameEntities.TryGuestPosition(entity, out Vector3 guest))
		{
			return null;
		}

		Vector3 world = AnchorOf(guest + new Vector3(0f, 0f, ChestHeight), entity);
		Vector2? point = ProjectWorldSpriteInWorld(_spriteViews[view], world);
		if (point is not { } p || System.MathF.Abs(p.X) > extent.X * 0.5f || System.MathF.Abs(p.Y) > extent.Y * 0.5f)
		{
			return null;
		}

		// The dot's widget sits in a mount the HUD layout may have shifted; the ring is a child of it, so the point is
		// given in the mount's own space (the shift taken out, in the seat's canvas units).
		Node3D? dot = view == 0 ? _crosshair : _crosshairTwo;
		if (dot?.GetParent() is Node3D mount && GodotObject.IsInstanceValid(mount))
		{
			Vector3 shift = _spriteViews[view].Frame.Transform(0f).Basis.Inverse() * mount.Position;
			p -= new Vector2(shift.X, shift.Y);
		}

		return p;
	}

	/// <summary>The dot's and the arcs' redraw generations, for the HUD viewport's change gate.</summary>
	private ulong FirstPersonHudGeneration() => unchecked(
		(_crosshair?.VisualGeneration ?? 0ul) * 131075ul +
		((_crosshairTwo is { Visible: true } ? _crosshairTwo.VisualGeneration : 0ul) * 262147ul) +
		((_hitMarker?.VisualGeneration ?? 0ul) * 524309ul) +
		((_hitMarkerTwo is { Visible: true } ? _hitMarkerTwo.VisualGeneration : 0ul) * 1048583ul));
}
