using System.Collections.Generic;
using System.Globalization;
using Godot;
using Refii.Core;
using Refii.Game;
using Refii.Host;
using Refii.Mods;
using Refii.Ui;

namespace Refii.Titles.Fable2;

/// <summary>
/// The spell wheel (<see cref="Fable2SpellWheel"/>) joined to the game: the pad it reads, the hero's saved layout
/// (the player store behind <c>player_save</c>, keys <c>spellwheel.*</c>), the spells the hero knows
/// (<c>query spells_known</c>, asked on a press of Back), the choice's <c>assign_spell</c>, and Y's switch of
/// view through the First Person entry.
/// </summary>
public static class Fable2SpellWheelGame
{
	private const uint Back = 0x0020;

	/// <summary>How long the wheel's own notices stand.</summary>
	private const float NoticeSeconds = 2f;

	/// <summary>The store's key for the spells known when the layout was saved.</summary>
	public const string SeenKey = "spellwheel.seen";

	/// <summary>The store's keys for the wedges, by sector (sector 0 has none).</summary>
	public static readonly string[] SlotKeys =
	{
		"", "spellwheel.slot1", "spellwheel.slot2", "spellwheel.slot3", "spellwheel.slot4", "spellwheel.slot5",
		"spellwheel.slot6", "spellwheel.slot7",
	};

	private static readonly int[] _read = new int[Fable2SpellWheel.Sectors];

	/// <summary>How often player two's health is asked while their wheel stands.</summary>
	private const long DownAskMs = 250;

	private static bool _playerTwoDown;
	private static long _playerTwoAsked;

	/// <summary>What took a wheel down this frame that the settings pause for, until taken.</summary>
	public static Fable2WheelFreeze.Loss Lost { get; set; }

	/// <summary>Each seat's joypad as last followed: one that goes away closes the wheel with no choice.</summary>
	private static readonly int[] _joypads = { -1, -1 };

	/// <summary>
	/// One frame of <paramref name="seat"/>'s pad, before the guest's masks are built: <paramref name="buttons"/>
	/// are the joypad's (the keyboard's Back is the expression wheel's), the sticks as published,
	/// <paramref name="pad"/> the controller slot.
	/// </summary>
	public static void Follow(int seat, int pad, uint buttons, int leftX, int leftY, int rightX, int rightY, bool inWorld)
	{
		bool back = (buttons & Back) != 0;
		bool pressed = back && !Fable2SpellWheel.BackDown(seat);
		int joypad = GameInput.JoypadForPad(pad);
		int index = seat == 2 ? 1 : 0;
		bool padGone = joypad < 0 && _joypads[index] >= 0;
		inWorld &= !padGone && GameInput.DevicesLive;
		_joypads[index] = joypad;
		if (Fable2SpellWheel.IsOpen(seat))
		{
			if (padGone && seat == 1)
			{
				Lost = Fable2WheelFreeze.Loss.Pad;
			}
			else if (!GameInput.DevicesLive)
			{
				Lost = Fable2WheelFreeze.Loss.Focus;
			}
		}

		if (seat == 1 && (pressed || Fable2SpellWheel.IsOpen(seat)))
		{
			inWorld &= !HeroDown();
		}
		else if (seat == 2 && (pressed || Fable2SpellWheel.IsOpen(seat)))
		{
			long now = System.Environment.TickCount64;
			if (pressed)
			{
				_playerTwoDown = false;
			}

			if (pressed || now - _playerTwoAsked >= DownAskMs)
			{
				_playerTwoAsked = now;
				AskPlayerTwoDown();
			}

			inWorld &= !_playerTwoDown;
		}

		bool canOpen = pressed && inWorld && CanOpen(seat);
		if (canOpen)
		{
			Load(seat);
			Ask(seat);
		}

		int sector = Fable2SpellWheel.Empty;
		if (back || Fable2SpellWheel.IsOpen(seat) || Fable2SpellWheel.SwallowsStick(seat))
		{
			// The physical right stick, which southpaw publishes as the left.
			bool southpaw = Engine_ControllerOptions.Current.Southpaw;
			int x = southpaw ? leftX : rightX;
			int y = southpaw ? leftY : rightY;
			int guest = southpaw ? Engine_StickShaping.GuestLeftDeadzone : Engine_StickShaping.GuestRightDeadzone;
			sector = Fable2WheelStick.Sector(new Vector2(
				(float)Engine_StickShaping.PastGuestDeadzone(x, guest),
				(float)Engine_StickShaping.PastGuestDeadzone(y, guest)), Fable2SpellWheel.DeadzoneSquared);
		}

		ModWheel.Fixed? view = Fable2SpellWheel.IsOpen(seat) ? ViewEntry(seat) : null;
		if (Fable2SpellWheel.Press(seat, (buttons & GameInput.ButtonB) != 0, (buttons & GameInput.LeftShoulder) != 0,
			(buttons & GameInput.RightShoulder) != 0, (buttons & GameInput.ButtonY) != 0, view is not null))
		{
			(IReadOnlyList<int> layout, int seen) = Fable2SpellWheel.SavedOf(seat);
			Save(ModInput.PadPlayer(seat), layout, seen);
		}

		if (Fable2SpellWheel.TakeViewSwitch(seat) && view is not null)
		{
			SwitchView(seat, view);
		}

		// TickCount64 is monotonic and allocates nothing.
		int chosen = Fable2SpellWheel.Follow(seat, back, inWorld, sector, System.Environment.TickCount64, canOpen);
		if (Fable2SpellWheel.TakeNoSpells(seat))
		{
			Notice(seat, Refii.Text.Engine_OwnWords.Say("REFII_SPELL_WHEEL_NO_SPELLS"));
		}

		if (chosen != Fable2SpellWheel.Empty)
		{
			Choose(ModInput.PadPlayer(seat), chosen);
		}
	}

	/// <summary>The First Person entry where <paramref name="seat"/>'s player is offered it, else null.</summary>
	public static ModWheel.Fixed? ViewEntry(int seat) => ModWheel.CoreAt(seat, FirstPersonRule.WheelSector);

	/// <summary>Switches the view through the First Person entry and says which view it is now.</summary>
	private static void SwitchView(int seat, ModWheel.Fixed view)
	{
		// The entry's label names the view it switches TO, so it is read before the switch.
		string to = ModText.Game(view.LabelOf(seat));
		if (view.ChooseFor is { } chooseFor)
		{
			chooseFor(seat);
		}
		else
		{
			view.Choose();
		}

		Notice(seat, to);
	}

	private static void Notice(int seat, string text) =>
		Engine_UiNotices.Post(0u, Engine_UiModBoxes.Resolve(ModInput.PadPlayer(seat)), string.Empty, text,
			NoticeSeconds, Engine_UiCoopNotices.BoxName);

	/// <summary>A knocked-out hero has no wheel: this one reads player one's, whose vitals are stated.</summary>
	private static bool HeroDown()
	{
		HostBridge.HeroVitals vitals = HostBridge.GetHeroVitals();
		return vitals.Known && vitals.MaxHealth > 0f && vitals.Health <= 0f;
	}

	/// <summary>
	/// Player two's hero is not the one the vitals state: asked of the guest, the hero and then their health.
	/// </summary>
	private static void AskPlayerTwoDown()
	{
		ModHostQueries.Ask("hero", "2", static hero =>
		{
			if (hero.TryGetValue("hero", out object? entity) && entity is long id && id != 0)
			{
				ModHostQueries.Ask("health", id.ToString(CultureInfo.InvariantCulture), static health =>
				{
					if (health.TryGetValue("ok", out object? ok) && ok is true &&
						health.TryGetValue("current", out object? current) && health.TryGetValue("max", out object? max))
					{
						_playerTwoDown = System.Convert.ToDouble(max, CultureInfo.InvariantCulture) > 0d &&
							System.Convert.ToDouble(current, CultureInfo.InvariantCulture) <= 0d;
					}
				});
			}
		});
	}

	/// <summary>No expression wheel or spells menu is up, and the seat stands.</summary>
	private static bool CanOpen(int seat) =>
		(seat == 1 || CoopSession.LocalCoop) && (seat == 2 || !Refii.Ui.Engine_UiInputMode.Touch) &&
		!Fable2Input.QuickWheelHeld && !Fable2Input.SpellsMenuHeld &&
		Fable2Bridge.GetExpressionWheelPlayer() == 0;

	/// <summary>
	/// The layout stored for <paramref name="player"/>, into <paramref name="into"/> by sector (stored as type + 1,
	/// 0 empty); false when none was saved. <paramref name="seen"/> is the spells known when it was.
	/// </summary>
	public static bool Read(int player, int[] into, out int seen)
	{
		bool any = false;
		into[0] = Fable2SpellWheel.Empty;
		for (int sector = 1; sector < Fable2SpellWheel.Sectors; ++sector)
		{
			float? value = HostBridge.GetPlayerValue(player, SlotKeys[sector]);
			any |= value is not null;
			into[sector] = value is { } stored ? (int)stored - 1 : Fable2SpellWheel.Empty;
		}

		seen = (int)(HostBridge.GetPlayerValue(player, SeenKey) ?? 0f);
		return any;
	}

	private static void Load(int seat)
	{
		bool any = Read(ModInput.PadPlayer(seat), _read, out int seen);
		Fable2SpellWheel.SetSaved(seat, any ? _read : null, seen);
	}

	private static void Ask(int seat)
	{
		int ticket = Fable2SpellWheel.Ticket(seat);
		ModHostQueries.Ask("spells_known", ModInput.PadPlayer(seat).ToString(CultureInfo.InvariantCulture),
			fields => Answered(seat, ticket, fields));
	}

	/// <summary>
	/// The guest's <c>spells_known</c> answer to the ask made with <paramref name="ticket"/>
	/// (<see cref="Fable2SpellWheel.Ticket"/>): one for a world since gone is dropped.
	/// </summary>
	internal static void Answered(int seat, int ticket, IReadOnlyDictionary<string, object> fields)
	{
		if (ticket != Fable2SpellWheel.Ticket(seat))
		{
			return;
		}

		if (fields.TryGetValue("ok", out object? ok) && ok is true && fields.TryGetValue("mask", out object? mask))
		{
			Fable2SpellWheel.SetKnown(seat, mask is long value ? (int)value : 0);
		}
		else
		{
			Fable2SpellWheel.Unanswered(seat);
		}
	}

	/// <summary>Stores <paramref name="player"/>'s layout and the spells known with it.</summary>
	public static void Save(int player, IReadOnlyList<int> layout, int seen)
	{
		for (int sector = 1; sector < Fable2SpellWheel.Sectors; ++sector)
		{
			HostBridge.PostModCommand(string.Create(CultureInfo.InvariantCulture,
				$"player_save {player} {SlotKeys[sector]} {layout[sector] + 1}"));
		}

		HostBridge.PostModCommand(string.Create(CultureInfo.InvariantCulture, $"player_save {player} {SeenKey} {seen}"));
	}

	/// <summary>
	/// The spell <paramref name="type"/> on every tier the hero knows, through the Quickslots mod's command,
	/// ungated (flag 1): the quick menu's gate refuses under a target lock, which is where a spell is changed in a
	/// fight; a cutscene and a hero out of the world are still refused.
	/// </summary>
	private static void Choose(int player, int type)
	{
		HostBridge.PostModCommand(string.Create(CultureInfo.InvariantCulture, $"assign_spell {player} {type} 1"));
		string name = ModSpells.Info(type) is { } info ? ModText.Game("{" + info.NameTag + "}") : string.Empty;
		GD.Print($"[spell-wheel] P{player} chose {name} (type {type})");
	}
}
