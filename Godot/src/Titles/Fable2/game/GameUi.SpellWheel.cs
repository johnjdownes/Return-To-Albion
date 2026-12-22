using System.Collections.Generic;
using Godot;
using Refii.Core;
using Refii.Game;
using Refii.Host;
using Refii.Mods;
using Refii.Text;
using Refii.Ui;

namespace Refii.Titles.Fable2;

using Refii.Game;

/// <summary>
/// The spell wheel (<see cref="Fable2SpellWheel"/>) on screen: the game's wheel art built as a view of its own
/// (<see cref="Fable2SpellWheelView"/>) with its button prompts, the world held while it stands
/// (<see cref="Fable2WheelFreeze"/>), and the abilities book's wedge chooser (<see cref="Fable2SpellChooser"/>).
/// </summary>
public partial class GameUi
{
	/// <summary>The abilities book's chooser stands at this scale of the wheel.</summary>
	private const float SpellChooserScale = 0.75f;

	/// <summary>Depths over the books and boxes.</summary>
	private const float SpellChooserDepth = 8600f;
	private const float SpellPromptDepth = 8700f;

	/// <summary>A pointer closer to the chooser's centre than this, in canvas units, points at no wedge.</summary>
	private const float SpellPointerDead = 60f;

	private readonly Fable2SpellWheelView _spellWheelView = new();
	private readonly Fable2SpellWheelView _spellChooserView = new();
	private readonly Fable2SpellChooser _spellChooser = new();
	private Fable2WheelPrompts? _spellPrompts;
	private System.Action<string, string>? _wheelFreezeChanged;
	private readonly int[] _spellChooserRead = new int[Fable2SpellWheel.Sectors];
	private int _spellChooserStep;

	private void StartWheelFreeze()
	{
		Fable2WheelFreeze.Enabled = Engine_RefiiConfig.Bool(Engine_RefiiConfig.Read(out _), Fable2WheelFreeze.Key, true);
		Fable2Extras.Said = static line => GD.Print(line);
		_wheelFreezeChanged = (name, value) =>
		{
			if (string.Equals(name, Fable2WheelFreeze.Key, System.StringComparison.OrdinalIgnoreCase))
			{
				Fable2WheelFreeze.Enabled = Engine_RefiiConfig.Bool(new Dictionary<string, string> { [name] = value }, name, true);
			}
		};
		Engine_RefiiConfig.OnConfigChanged += _wheelFreezeChanged;
	}

	private void StopWheelFreeze()
	{
		if (_wheelFreezeChanged is not null)
		{
			Engine_RefiiConfig.OnConfigChanged -= _wheelFreezeChanged;
			_wheelFreezeChanged = null;
		}

		if (Fable2WheelFreeze.Held && !GamePhotoMode.Active)
		{
			Engine_StatedPause.HostHold = false;
			Engine_TitleGame.Active.HoldWorld(false);
		}

		Fable2WheelFreeze.Reset();
		Fable2SpellWheel.Reset();
		Fable2Extras.Reset();
		Fable2Extras.Said = null;
		_spellChooser.Close();
		_spellWheelView.Drop();
		_spellChooserView.Drop();
	}

	/// <summary>Once a frame, after the HUD's feed: the wheel on screen, its prompts and the world hold.</summary>
	private void SyncWheels()
	{
		bool pauseMenu = HostBridge.GetPauseState() is { RootActive: true };

		// An Extras row's choice, on the first frame back in play.
		if (Fable2Extras.Pending)
		{
			Fable2Extras.Follow(Fable2Input.Instance.WorldHasInput && WorldInteractionAllowed &&
				!Engine_StatedPause.Latched && !pauseMenu,
				System.Environment.TickCount64);
		}

		// Player two's seat gone, a load, a cutscene or the pause menu: the wheel closes with no choice. A load also
		// forgets the hero's spells.
		if (Fable2SpellWheel.IsOpen(2) && !(CoopSession.LocalCoop && Fable2Input.PlayerTwoPad >= 1))
		{
			Fable2SpellWheel.Close(2);
		}

		if (!IsRevealed || GameWorld.CoverHeld)
		{
			Fable2SpellWheel.Forget(1);
			Fable2SpellWheel.Forget(2);
			// The abilities book's too: the next hero's are asked afresh.
			System.Array.Clear(_spellKnown);
			System.Array.Clear(_spellKnownAsked);
		}
		else if (_fullCutscene || pauseMenu)
		{
			Fable2SpellWheel.Close(1);
			Fable2SpellWheel.Close(2);
		}

		if (_spellChooser.Open && (!IsRevealed || UpScreenId() != Engine_UiScreenInput.AbilitiesScreenId))
		{
			_spellChooser.Close();
		}

		int player = Fable2SpellWheel.OpenPlayer;
		DriveSpellWheelView(player);
		if (!_spellChooser.Open)
		{
			_spellChooserView.Hide();
		}

		if (player == 0 && !_spellChooser.Open && _spellPrompts is { Visible: true })
		{
			_spellPrompts.Visible = false;
		}

		// The pause the settings ask for when the pad or the focus went, once the hold's release is behind it.
		Fable2WheelFreeze.Loss lost = Fable2SpellWheelGame.Lost;
		Fable2SpellWheelGame.Lost = Fable2WheelFreeze.Loss.None;
		if (Fable2WheelFreeze.TakePause(System.Environment.TickCount64) && GameInput.Playing && !GameInput.InOverlay &&
			!GamePhotoMode.Active && !Engine_StatedPause.Latched && !pauseMenu)
		{
			GameInput.PressOnce(GameInput.PadStart);
		}

		if (player == 0 && !Fable2WheelFreeze.Held)
		{
			return;
		}

		Fable2WheelFreeze.Step step = Fable2WheelFreeze.Sync(
			player != 0,
			CoopSession.IsClient || CoopSession.PeerStanding,
			GamePhotoMode.Active,
			pauseMenu);
		if (step is Fable2WheelFreeze.Step.Release or Fable2WheelFreeze.Step.ReleaseDrawn &&
			lost != Fable2WheelFreeze.Loss.None)
		{
			Fable2WheelFreeze.ReleasedBy(lost, Engine_ControllerOptions.Current.PauseOnDisconnect,
				Engine_RefiiConfig.Bool(Engine_RefiiConfig.Read(out _), Engine_FocusPause.Key, false),
				CoopSession.LocalCoop, System.Environment.TickCount64);
		}

		switch (step)
		{
			case Fable2WheelFreeze.Step.Take:
				Engine_TitleGame.Active.HoldWorld(true);
				Engine_StatedPause.HostHold = true;
				break;
			case Fable2WheelFreeze.Step.Release:
				Engine_StatedPause.HostHold = false;
				Engine_TitleGame.Active.HoldWorld(false);
				break;
			case Fable2WheelFreeze.Step.ReleaseDrawn:
				Engine_StatedPause.HostHold = false;
				break;
		}
	}

	private uint[]? _spellHudTextures;
	private Engine_UiHudStand? _spellTextureStand;
	private ulong _spellTextureGeneration;
	private int _spellTextureItems;

	/// <summary>The HUD's textures, copied again only when its stand or the wheel's stated items moved.</summary>
	private uint[] SpellHudTextures(Engine_UiHudStand stand)
	{
		if (_spellHudTextures is null || !ReferenceEquals(_spellTextureStand, stand) ||
			_spellTextureGeneration != stand.Generation || _spellTextureItems != _wheelItems.Generation)
		{
			_spellHudTextures = (uint[])HudTextures(stand).Clone();
			_spellTextureStand = stand;
			_spellTextureGeneration = stand.Generation;
			_spellTextureItems = _wheelItems.Generation;
		}

		return _spellHudTextures;
	}

	private void DriveSpellWheelView(int player)
	{
		if (player == 0 || _presentation is null || _hud is null || _hudStand is not { } stand)
		{
			_spellWheelView.Hide();
			return;
		}

		Engine_UiSeats.Seat seat = Engine_UiSeats.For(player, Engine_Views.Split);
		Engine_UiSeats.Frame frame = Engine_UiSeats.Of(GetViewport().GetVisibleRect().Size, seat);
		if (!_spellWheelView.Show(_presentation, _hud, stand.Screen, stand.Slides, stand.Active, SpellHudTextures(stand),
				stand.Texts, Fable2SpellWheel.LayoutOf(player), Fable2SpellWheel.HighlightOf(player), player, seat,
				frame.IsWhole ? Transform3D.Identity : frame.Transform(0f)))
		{
			return;
		}

		ModWheel.Fixed? view = Fable2SpellWheelGame.ViewEntry(player);
		string viewLabel = view?.LabelOf(player) ?? string.Empty;
		string culture = Engine_GameCulture.Current;
		StateSpellPrompts(SpellPromptLines(culture, viewLabel), frame, new Vector2(300f, -150f));
	}

	private (string Culture, string View, List<(string[] Buttons, string Caption)> Lines)? _spellPromptLines;

	/// <summary>The wheel's prompts, built again only when the language or the offered view changes.</summary>
	private List<(string[] Buttons, string Caption)> SpellPromptLines(string culture, string viewLabel)
	{
		if (_spellPromptLines is { } standing && standing.Culture == culture && standing.View == viewLabel)
		{
			return standing.Lines;
		}

		var lines = new List<(string[], string)>
		{
			(new[] { "Back" }, Engine_OwnWords.Say("REFII_SPELL_WHEEL_READY")),
			(new[] { "LB", "RB" }, Engine_OwnWords.Say("REFII_SPELL_WHEEL_CHANGE")),
			(new[] { "B" }, Engine_OwnWords.Say("REFII_SPELL_WHEEL_CANCEL")),
		};
		if (viewLabel.Length != 0)
		{
			lines.Add((new[] { "Y" }, ModText.Game(viewLabel)));
		}

		_spellPromptLines = (culture, viewLabel, lines);
		return lines;
	}

	private void StateSpellPrompts(List<(string[] Buttons, string Caption)> lines, Engine_UiSeats.Frame frame, Vector2 at)
	{
		if (_presentation?.Theme is not { } theme)
		{
			return;
		}

		if (_spellPrompts is null || !IsInstanceValid(_spellPrompts))
		{
			_spellPrompts = new Fable2WheelPrompts { Name = "SpellWheelPrompts" };
			_presentation.AddChild(_spellPrompts);
		}

		Vector2 canvas = frame.ToCanvas(at);
		_spellPrompts.Position = new Vector3(canvas.X, canvas.Y, SpellPromptDepth);
		_spellPrompts.Scale = new Vector3(frame.Scale, frame.Scale, 1f);
		_spellPrompts.State(theme, lines);
	}

	/// <summary>How often the acting player's spells are asked while a spell's row is highlighted.</summary>
	private const long SpellKnownAskMs = 500;

	private readonly int[] _spellKnown = new int[2];
	private readonly long[] _spellKnownAsked = new long[2];

	/// <summary>The guest's answer to the abilities book's ask; one from before a load is dropped.</summary>
	private void TakeSpellsKnown(int player, int ticket, IReadOnlyDictionary<string, object> fields)
	{
		if (ticket != Fable2SpellWheel.Ticket(player))
		{
			return;
		}

		// No answer is no spell known: the last hero's must not stand.
		_spellKnown[player - 1] = fields.TryGetValue("ok", out object? ok) && ok is true &&
			fields.TryGetValue("mask", out object? mask) && mask is long value
				? (int)value
				: 0;
	}

	/// <summary>
	/// The abilities book's "Spell Wheel" button on a learned spell's row: the prompt beside the page buttons, X or a
	/// click opening the chooser. True when the frame is answered. X is free on that list (A learns, Y unlearns) and
	/// is held from the guest for as long as the prompt stands.
	/// </summary>
	private bool DriveSpellWheelButton(uint screenId)
	{
		if (screenId != Engine_UiScreenInput.AbilitiesScreenId || _screenMenu?.Script.Highlighted is not { } row ||
			row.IsGhosted)
		{
			return false;
		}

		int type = Engine_UiAbilitySource.TypeOf(row.Name);
		int player = Engine_UiSource.Current.ActingPlayer;
		if (type < Fable2SpellChooser.FirstWillAbility || player is not (1 or 2))
		{
			return false;
		}

		// The acting player's own spells, as the guest answers them: the vitals state one hero's only.
		int index = player - 1;
		long now = System.Environment.TickCount64;
		if (now - _spellKnownAsked[index] >= SpellKnownAskMs)
		{
			_spellKnownAsked[index] = now;
			int ticket = Fable2SpellWheel.Ticket(player);
			ModHostQueries.Ask("spells_known", player.ToString(System.Globalization.CultureInfo.InvariantCulture),
				fields => TakeSpellsKnown(player, ticket, fields));
		}

		int spell = Fable2SpellChooser.LearnedSpell(type, _spellKnown[index]);
		if (spell == Fable2SpellWheel.Empty)
		{
			return false;
		}

		Fable2Input.RowActionHolds |= Fable2Input.PadButtonX;
		bool clicked = ShowRowActionPrompt(
			new Engine_UiRowActions.RowAction("X", Engine_OwnWords.Say("REFII_F2_SPELL_WHEEL_BUTTON"), string.Empty, string.Empty),
			player, screenId);
		if (!clicked && !Fable2Input.MenuEquipPressed)
		{
			return false;
		}

		bool saved = Fable2SpellWheelGame.Read(player, _spellChooserRead, out int seen);
		_spellChooser.Start(player, spell, saved ? _spellChooserRead : null, seen, _spellKnown[index]);
		// A direction held as it opened is not a step.
		_spellChooserStep = System.Math.Sign(Fable2Input.MenuHorizontal != 0 ? Fable2Input.MenuHorizontal : Fable2Input.MenuDirection);
		_rowActionPrompt?.Hide();
		return true;
	}

	/// <summary>
	/// The standing chooser's frame: the book under it takes nothing. The stick or D-pad steps round the wedges, A
	/// or a click places, X empties, B (a right click is played as B) closes; the pointer's hover picks a wedge.
	/// </summary>
	private void DriveSpellChooser()
	{
		if (Fable2Input.MenuBackPressed || _presentation is null || _hud is null ||
			_hudStand is not { } stand)
		{
			_spellChooser.Close();
			return;
		}

		int step = Fable2Input.MenuHorizontal != 0 ? Fable2Input.MenuHorizontal : Fable2Input.MenuDirection;
		step = System.Math.Sign(step);
		if (step != 0 && step != _spellChooserStep)
		{
			_spellChooser.Step(step);
		}

		_spellChooserStep = step;

		// The wheel's own centre, where the game's art places it: the chooser scales about it and the pointer
		// is read from it.
		// Built before its centre is read, so its first frame scales about the wheel too.
		_spellChooserView.Ensure(_presentation, _hud, stand.Screen);
		Vector2 centre = _spellChooserView.TryCentre(out Vector2 found) ? found : Vector2.Zero;
		bool clicked = false;
		if (Engine_UiInputMode.Keycaps && Engine_UiPointer.Canvas is { } pointer &&
			(pointer - centre).Length() > SpellPointerDead)
		{
			_spellChooser.Point(Fable2WheelStick.Sector(pointer - centre, 0f));
			clicked = Engine_UiPointer.TakeLeft();
		}

		bool changed = false;
		if (Fable2Input.MenuAcceptPressed || clicked)
		{
			changed = _spellChooser.Place();
		}
		else if (Fable2Input.MenuEquipPressed)
		{
			changed = _spellChooser.Clear();
		}

		if (changed)
		{
			Fable2SpellWheelGame.Save(_spellChooser.Player, _spellChooser.Layout, _spellChooser.Known);
		}

		var transform = new Transform3D(
			Basis.Identity.Scaled(new Vector3(SpellChooserScale, SpellChooserScale, 1f)),
			new Vector3(centre.X * (1f - SpellChooserScale), centre.Y * (1f - SpellChooserScale), SpellChooserDepth));
		if (!_spellChooserView.Show(_presentation, _hud, stand.Screen, stand.Slides, stand.Active, SpellHudTextures(stand),
				stand.Texts, _spellChooser.Layout, _spellChooser.Cursor, _spellChooser.Player, Engine_UiSeats.Seat.Whole,
				transform))
		{
			_spellChooser.Close();
			return;
		}

		string culture = Engine_GameCulture.Current;
		if (_spellChooserLines is not { } lines || lines.Culture != culture)
		{
			_spellChooserLines = lines = (culture, new List<(string[], string)>
			{
				(new[] { "A" }, Engine_OwnWords.Say("REFII_SPELL_WHEEL_PLACE")),
				(new[] { "X" }, Engine_OwnWords.Say("REFII_SPELL_WHEEL_EMPTY")),
				(new[] { "B" }, Engine_OwnWords.Say("REFII_SPELL_WHEEL_CLOSE")),
			});
		}

		StateSpellPrompts(lines.Lines, Engine_UiSeats.Of(GetViewport().GetVisibleRect().Size, Engine_UiSeats.Seat.Whole),
			new Vector2(240f, -130f));
	}

	private (string Culture, List<(string[] Buttons, string Caption)> Lines)? _spellChooserLines;
}
