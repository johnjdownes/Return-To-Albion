namespace Refii.Tests.Titles;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using Godot;
using Refii.Launcher.Core;
using Refii.Mods;
using Refii.Tests.Modding;
using Refii.Titles.Fable2;
using Refii.Ui;
using static GdUnit4.Assertions;

/// <summary>
/// The spell wheel's rules (layout, saved layout, LB/RB, release choice, stick), the hold on the world while the
/// wheel is open, the abilities book's chooser, the pause list's Extras and the setting.
/// </summary>
[TestSuite]
public class Fable2SpellWheelTests
{
	private const int None = Fable2SpellWheel.Empty;

	private static int Mask(params int[] types) => types.Aggregate(0, (mask, type) => mask | (1 << type));

	private static int[] Layout(int player) => Fable2SpellWheel.LayoutOf(player).ToArray();

	/// <summary>Opens player one's wheel with <paramref name="known"/> answered and no saved layout.</summary>
	private static void Open(int known, int player = 1)
	{
		Fable2SpellWheel.SetKnown(player, known);
		Fable2SpellWheel.SetSaved(player, null, 0);
		Follow(player, true, true, None);
		AssertThat(Fable2SpellWheel.IsOpen(player)).IsTrue();
	}

	private static long _now;

	private static int Follow(int player, bool back, bool inWorld, int sector, bool canOpen = true) =>
		Fable2SpellWheel.Follow(player, back, inWorld, sector, _now, canOpen);

	[BeforeTest]
	public void Clear()
	{
		_now = 1000;
		Fable2SpellWheel.Reset();
		Fable2WheelFreeze.Reset();
		Fable2WheelFreeze.Enabled = true;
		Fable2Extras.Reset();
	}

	[AfterTest]
	public void Forget() => Clear();

	[TestCase]
	public void TheDefaultLayoutRunsClockwiseFromTheTopAndLeavesTheDogsWedge()
	{
		AssertThat(Fable2SpellWheel.DefaultLayout(Mask(0, 2, 5))).ContainsExactly(None, 5, 2, 0, None, None, None, None);
		// From the top, clockwise, then wrapping: sectors 3 2 1 7 6 5 4.
		AssertThat(Fable2SpellWheel.DefaultLayout(Mask(0, 1, 2, 3))).ContainsExactly(None, 2, 1, 0, None, None, None, 3);
		// Eight spells, seven wedges: the last is reached by changing a wedge.
		AssertThat(Fable2SpellWheel.DefaultLayout(0xFF)).ContainsExactly(None, 2, 1, 0, 6, 5, 4, 3);
	}

	[TestCase]
	public void ASavedLayoutDropsForgottenSpellsAndTakesNewOnes()
	{
		var layout = new int[Fable2SpellWheel.Sectors];
		var saved = new[] { None, 4, None, 2, None, 0, None, None };

		// Spell 4 is no longer known; spell 1 was learned since the save and takes the first empty wedge in
		// fill order (the top is taken, so north-east).
		Fable2SpellWheel.Reconcile(saved, Mask(0, 2, 4), Mask(0, 1, 2), layout);
		AssertThat(layout).ContainsExactly(None, None, 1, 2, None, 0, None, None);

		Fable2SpellWheel.Reconcile(saved, Mask(0, 2, 4), Mask(0, 1, 2, 4), layout);
		AssertThat(layout).ContainsExactly(None, 4, 1, 2, None, 0, None, None);
	}

	[TestCase]
	public void AClearedSpellStaysOffAndARepeatIsDropped()
	{
		var layout = new int[Fable2SpellWheel.Sectors];
		// Known and seen 0 and 1; 1 was cleared off the wheel. A hand-edited repeat of 0 is kept once.
		Fable2SpellWheel.Reconcile(new[] { None, None, 0, 0, None, None, None, None }, Mask(0, 1), Mask(0, 1), layout);
		AssertThat(layout).ContainsExactly(None, None, 0, None, None, None, None, None);
	}

	[TestCase]
	public void BumpersCycleThroughEmptyAndTheKnownSpellsAndSwap()
	{
		var layout = new[] { None, None, 5, 2, None, None, None, None };
		int known = Mask(2, 5, 7);

		// Next after 2 is 5, which stands on wedge 2: they swap.
		AssertThat(Fable2SpellWheel.Cycle(layout, 3, 1, known)).IsTrue();
		AssertThat(layout).ContainsExactly(None, None, 2, 5, None, None, None, None);
		AssertThat(Fable2SpellWheel.Cycle(layout, 3, 1, known)).IsTrue();
		AssertThat(layout[3]).IsEqual(7);
		// Past the last spell is the empty choice, which clears the wedge.
		AssertThat(Fable2SpellWheel.Cycle(layout, 3, 1, known)).IsTrue();
		AssertThat(layout[3]).IsEqual(None);
		AssertThat(Fable2SpellWheel.Cycle(layout, 3, -1, known)).IsTrue();
		AssertThat(layout[3]).IsEqual(7);

		AssertThat(Fable2SpellWheel.Cycle(layout, 0, 1, known)).IsFalse();
		AssertThat(Fable2SpellWheel.Cycle(layout, 3, 1, 0)).IsFalse();
	}

	[TestCase]
	public void APressOpensAtOnceAndTheReleaseReadiesTheLastHighlightedWedge()
	{
		Open(Mask(0, 2));
		Follow(1, true, true, 3);
		Follow(1, true, true, 2);
		// A centred stick keeps the wedge; the release chooses it (spell 2 on wedge 2).
		Follow(1, true, true, None);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsTrue();
		AssertThat(Follow(1, false, true, None)).IsEqual(2);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
	}

	[TestCase]
	public void NothingIsChosenUnhighlightedEmptyOrCancelled()
	{
		Open(Mask(0));
		AssertThat(Follow(1, false, true, None)).IsEqual(None);

		Follow(1, true, true, 5);
		AssertThat(Follow(1, false, true, None)).IsEqual(None);

		Follow(1, true, true, 3);
		AssertThat(Fable2SpellWheel.Press(1, cancel: true, false, false)).IsFalse();
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		// Back is still held: nothing reopens or chooses, and the pushed stick stays off the camera.
		AssertThat(Follow(1, true, true, 3)).IsEqual(None);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		AssertThat(Fable2SpellWheel.SwallowsStick(1)).IsTrue();
		AssertThat(Follow(1, false, true, None)).IsEqual(None);
		AssertThat(Fable2SpellWheel.SwallowsStick(1)).IsFalse();
	}

	[TestCase]
	public void TheStickIsGivenBackAfterASecondThoughStillPushed()
	{
		Open(Mask(0));
		Follow(1, true, true, 3);
		Follow(1, false, true, 3);
		AssertThat(Fable2SpellWheel.SwallowsStick(1)).IsTrue();
		_now += Fable2SpellWheel.SwallowMs - 1;
		Follow(1, false, true, 3);
		AssertThat(Fable2SpellWheel.SwallowsStick(1)).IsTrue();
		_now += 1;
		Follow(1, false, true, 3);
		AssertThat(Fable2SpellWheel.SwallowsStick(1)).IsFalse();
	}

	[TestCase]
	public void ItOpensOnAPressInPlayOnlyAndOneWheelAtATime()
	{
		Fable2SpellWheel.SetKnown(1, Mask(0));
		Follow(1, true, false, None);
		Follow(1, true, true, None); // still held from outside: not a press
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		Follow(1, false, true, None);
		Follow(1, true, true, None, canOpen: false);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();

		Follow(1, false, true, None);
		Follow(1, true, true, 3);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsTrue();
		Follow(2, true, true, 3);
		AssertThat(Fable2SpellWheel.IsOpen(2)).IsFalse();
		AssertThat(Fable2SpellWheel.OpenPlayer).IsEqual(1);
	}

	[TestCase]
	public void NothingIsDrawnOrHeldUntilTheGuestSaysThereIsASpell()
	{
		Follow(1, true, true, None);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		AssertThat(Sync(Fable2SpellWheel.OpenPlayer != 0)).IsEqual(Fable2WheelFreeze.Step.None);
		// The guest's Back stays off while asked.
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Back)).IsEqual(false);
		Fable2SpellWheel.SetKnown(1, Mask(1));
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsTrue();
		AssertThat(Fable2SpellWheel.TakeNoSpells(1)).IsFalse();
	}

	[TestCase]
	public void AHeroWithNoSpellIsToldOncePerPressAndAskedAgain()
	{
		Follow(1, true, true, None);
		Fable2SpellWheel.SetKnown(1, 0);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		AssertThat(Fable2SpellWheel.TakeNoSpells(1)).IsTrue();
		AssertThat(Fable2SpellWheel.TakeNoSpells(1)).IsFalse();
		Follow(1, false, true, None);

		// The next press says nothing until the guest has answered again: a spell learned since opens.
		Follow(1, true, true, None);
		AssertThat(Fable2SpellWheel.TakeNoSpells(1)).IsFalse();
		Fable2SpellWheel.SetKnown(1, Mask(1));
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsTrue();
		AssertThat(Fable2SpellWheel.TakeNoSpells(1)).IsFalse();
	}

	[TestCase]
	public void AnAnswerAfterBackIsLetGoOpensNothing()
	{
		Follow(1, true, true, None);
		Follow(1, false, true, None);
		Fable2SpellWheel.SetKnown(1, Mask(1));
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
	}

	[TestCase]
	public void ButtonsHeldAsTheWheelOpensStayHeldForTheGameUntilItCloses()
	{
		uint all = Refii.Game.GameInput.ButtonB | Refii.Game.GameInput.ButtonY |
			Refii.Game.GameInput.LeftShoulder | Refii.Game.GameInput.RightShoulder;
		Fable2SpellWheel.Press(1, true, true, true, view: true);
		Open(Mask(0));
		AssertThat(Fable2SpellWheel.KeptBits(1, all)).IsEqual(all);
		// Only what the game was being sent: a mod's claim is not handed to it.
		AssertThat(Fable2SpellWheel.KeptBits(1, Refii.Game.GameInput.ButtonB)).IsEqual(Refii.Game.GameInput.ButtonB);
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Cancel)).IsEqual(true);
		// Still held: no press, so B does not cancel; let go mid-wheel, the game still reads it held.
		Fable2SpellWheel.Press(1, true, true, true, view: true, viewOffered: true);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsTrue();
		Fable2SpellWheel.Press(1, false, false, false);
		AssertThat(Fable2SpellWheel.KeptBits(1, all)).IsEqual(all);
		// A press that starts after opening is the wheel's.
		Fable2SpellWheel.Press(1, true, false, false);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		AssertThat(Fable2SpellWheel.KeptBits(1, all)).IsEqual(0u);
	}

	[TestCase]
	public void AButtonStillHeldFromBeforeIsTheGamesAfterTheClose()
	{
		Fable2SpellWheel.Press(1, true, false, false);
		Open(Mask(0));
		Follow(1, false, true, None);
		Fable2SpellWheel.Press(1, true, false, false);
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Cancel)).IsNull();
	}

	[TestCase]
	public void RbOpensTheExpressionWheelBesideTheOtherPlayersWheelButNotFromTheClosingFrame()
	{
		Open(Mask(0), player: 2);
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Next)).IsNull();
		AssertThat(Fable2SpellWheel.ModSees(2, Fable2SpellWheel.Button.Next)).IsEqual(false);
		Follow(2, true, true, 3);
		// RB pressed on the frame the wheel closes changes the wedge and stays the wheel's until let go.
		Fable2SpellWheel.Press(2, false, false, true);
		Follow(2, false, true, None);
		AssertThat(Fable2SpellWheel.ModSees(2, Fable2SpellWheel.Button.Next)).IsEqual(false);
		Fable2SpellWheel.Press(2, false, false, false);
		AssertThat(Fable2SpellWheel.ModSees(2, Fable2SpellWheel.Button.Next)).IsNull();
	}

	[TestCase]
	public void TheLeftTriggerPassesThroughWhileTheWheelStands()
	{
		bool left = false, right = false;
		AssertThat(Fable2SpellWheel.Triggers(true, false, 255, 255, ref left, ref right)).IsEqual((255u, 0u));
		// The right one stays hidden until let go.
		AssertThat(Fable2SpellWheel.Triggers(false, false, 255, 255, ref left, ref right)).IsEqual((255u, 0u));
		AssertThat(Fable2SpellWheel.Triggers(false, false, 255, 0, ref left, ref right)).IsEqual((255u, 0u));
		AssertThat(Fable2SpellWheel.Triggers(false, false, 255, 200, ref left, ref right)).IsEqual((255u, 200u));
	}

	[TestCase]
	public void TheStickThatPointsIsTheOneTakenUnderSouthpawToo()
	{
		AssertThat(Fable2SpellWheel.StickZeroes(true, false, held: false, southpaw: false)).IsEqual((false, true));
		AssertThat(Fable2SpellWheel.StickZeroes(true, false, held: false, southpaw: true)).IsEqual((true, false));
		AssertThat(Fable2SpellWheel.StickZeroes(false, true, held: false, southpaw: true)).IsEqual((true, false));
		AssertThat(Fable2SpellWheel.StickZeroes(true, false, held: true, southpaw: true)).IsEqual((true, true));
		AssertThat(Fable2SpellWheel.StickZeroes(false, false, held: false, southpaw: true)).IsEqual((false, false));
	}

	[TestCase]
	public void ALostPadOrFocusOwesThePauseItsSettingAsksFor()
	{
		long due = Fable2WheelFreeze.PauseDelayMs;
		Fable2WheelFreeze.ReleasedBy(Fable2WheelFreeze.Loss.Pad, padSetting: true, focusSetting: false, coop: true, now: 0);
		AssertThat(Fable2WheelFreeze.TakePause(due - 1)).IsFalse();
		AssertThat(Fable2WheelFreeze.TakePause(due)).IsTrue();
		AssertThat(Fable2WheelFreeze.TakePause(due)).IsFalse();

		Fable2WheelFreeze.ReleasedBy(Fable2WheelFreeze.Loss.Pad, padSetting: false, focusSetting: true, coop: false, now: 0);
		Fable2WheelFreeze.ReleasedBy(Fable2WheelFreeze.Loss.Focus, padSetting: true, focusSetting: false, coop: false, now: 0);
		Fable2WheelFreeze.ReleasedBy(Fable2WheelFreeze.Loss.Focus, padSetting: true, focusSetting: true, coop: true, now: 0);
		AssertThat(Fable2WheelFreeze.TakePause(due)).IsFalse();
		Fable2WheelFreeze.ReleasedBy(Fable2WheelFreeze.Loss.Focus, padSetting: false, focusSetting: true, coop: false, now: 0);
		AssertThat(Fable2WheelFreeze.TakePause(due)).IsTrue();
	}

	[TestCase]
	public void ALostPadOrFocusClosesWithNoSpellReadied()
	{
		if (GodotModScripts.RepoRoot() is not { } root)
		{
			return;
		}

		string game = Path.Combine(root, "Godot", "src", "Titles", "Fable2", "game");
		string glue = File.ReadAllText(Path.Combine(game, "Fable2SpellWheelGame.cs"));
		AssertThat(glue).Contains("inWorld &= !padGone && GameInput.DevicesLive;");
		AssertThat(glue).Contains("Lost = Fable2WheelFreeze.Loss.Pad;");
		AssertThat(glue).Contains("Lost = Fable2WheelFreeze.Loss.Focus;");
		AssertThat(File.ReadAllText(Path.Combine(game, "GameUi.SpellWheel.cs"))).Contains("GameInput.PressOnce(GameInput.PadStart);");

		// And the rule under it: out of play closes, and the release after it chooses nothing.
		Open(Mask(0));
		Follow(1, true, true, 3);
		AssertThat(Follow(1, true, false, 3)).IsEqual(None);
		AssertThat(Follow(1, false, true, None)).IsEqual(None);
	}

	private static Refii.Ui.UiNode Node(int ordinal, bool text, params Refii.Ui.UiNode[] children)
	{
		var node = new Refii.Ui.UiNode { Ordinal = ordinal, Text = text ? new Refii.Ui.UiText() : null };
		foreach (Refii.Ui.UiNode child in children)
		{
			child.Parent = node;
			node.Children.Add(child);
		}

		return node;
	}

	[TestCase]
	public void TheGamesOwnPromptsAreTheTextsThatAreNoWedgeTitle()
	{
		Refii.Ui.UiNode title = Node(2, true);
		// wheel(0) { wedge(1) { title(2), art(3) }, buttons(4) { glyph(5), label(6) }, loose(7), frame(8) }
		Refii.Ui.UiNode wheel = Node(0, false,
			Node(1, false, title, Node(3, false)),
			Node(4, false, Node(5, false), Node(6, true)),
			Node(7, true),
			Node(8, false));
		var found = new List<int>();
		Fable2SpellWheel.Prompts(wheel, new[] { title }, found);
		found.Sort();
		AssertThat(found).ContainsExactly(4, 5, 6, 7);
	}

	[TestCase]
	public void YClosesWithNoSpellReadiedAndAsksForTheViewSwitchOnce()
	{
		Open(Mask(0));
		Follow(1, true, true, 3);
		Fable2SpellWheel.Press(1, false, false, false, view: true, viewOffered: true);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		AssertThat(Fable2SpellWheel.TakeViewSwitch(1)).IsTrue();
		AssertThat(Fable2SpellWheel.TakeViewSwitch(1)).IsFalse();
		Fable2SpellWheel.Press(1, false, false, false, view: true, viewOffered: true);
		AssertThat(Fable2SpellWheel.TakeViewSwitch(1)).IsFalse();
		AssertThat(Follow(1, false, true, None)).IsEqual(None);
	}

	[TestCase]
	public void YDoesNothingWhereFirstPersonIsNotOffered()
	{
		Open(Mask(0));
		Follow(1, true, true, 3);
		Fable2SpellWheel.Press(1, false, false, false, view: true, viewOffered: false);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsTrue();
		AssertThat(Fable2SpellWheel.TakeViewSwitch(1)).IsFalse();
		AssertThat(Follow(1, false, true, None)).IsEqual(0);
	}

	[TestCase]
	public void TheModsDoNotSeeTheWheelsButtonsUntilLetGo()
	{
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Cancel)).IsNull();
		Open(Mask(0));
		foreach (Fable2SpellWheel.Button button in System.Enum.GetValues<Fable2SpellWheel.Button>())
		{
			AssertThat(Fable2SpellWheel.ModSees(1, button)).IsEqual(false);
			AssertThat(Fable2SpellWheel.ModSees(2, button)).IsNull();
		}

		Fable2SpellWheel.Press(1, cancel: true, false, false); // B closes, both still held
		Follow(1, true, true, None);
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Cancel)).IsEqual(false);
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Back)).IsEqual(false);
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Next)).IsNull();
		Fable2SpellWheel.Press(1, cancel: false, false, false);
		Follow(1, false, true, None);
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Cancel)).IsNull();
		AssertThat(Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Back)).IsNull();
	}

	[TestCase]
	public void EveryWayTheWheelClosesReleasesTheHold()
	{
		var closes = new (string Name, System.Action Close)[]
		{
			("release", () => Follow(1, false, true, None)),
			("B", () => Fable2SpellWheel.Press(1, true, false, false)),
			("Y", () => Fable2SpellWheel.Press(1, false, false, false, view: true, viewOffered: true)),
			("out of play", () => Follow(1, true, false, None)),
			("seat gone", () => Fable2SpellWheel.Close(1)),
		};
		foreach ((string name, System.Action close) in closes)
		{
			Clear();
			Open(Mask(0));
			AssertThat(Sync(Fable2SpellWheel.OpenPlayer != 0)).IsEqual(Fable2WheelFreeze.Step.Take);
			close();
			AssertThat(Sync(Fable2SpellWheel.OpenPlayer != 0)).OverrideFailureMessage(name).IsEqual(Fable2WheelFreeze.Step.Release);
		}
	}

	[TestCase]
	public void BumpersChangeTheHighlightedWedgeOncePerPressAndSaveIt()
	{
		Fable2SpellWheel.Press(1, false, previous: false, next: true); // held before the wheel opened
		Open(Mask(0, 1));
		Follow(1, true, true, 3);
		AssertThat(Fable2SpellWheel.Press(1, false, false, true)).IsFalse();
		Fable2SpellWheel.Press(1, false, false, false);
		AssertThat(Fable2SpellWheel.Press(1, false, false, true)).IsTrue();
		AssertThat(Fable2SpellWheel.Press(1, false, false, true)).IsFalse();
		AssertThat(Layout(1)[3]).IsEqual(1);
		(IReadOnlyList<int> saved, int seen) = Fable2SpellWheel.SavedOf(1);
		AssertThat(saved.ToArray()).ContainsExactly(None, None, 0, 1, None, None, None, None);
		AssertThat(seen).IsEqual(Mask(0, 1));

		// Read back, the store gives the same wheel.
		Fable2SpellWheel.SetSaved(1, saved.ToArray(), seen);
		AssertThat(Layout(1)[2]).IsEqual(0);
		AssertThat(Layout(1)[3]).IsEqual(1);
	}

	[TestCase]
	public void TheStickDecodesAsTheModWheelsWithAHalfDeadzone()
	{
		float d = Mathf.Sqrt(0.5f);
		AssertThat(Fable2WheelStick.Sector(new Vector2(d, -d), Fable2SpellWheel.DeadzoneSquared)).IsEqual(0);
		AssertThat(Fable2WheelStick.Sector(new Vector2(0f, 1f), Fable2SpellWheel.DeadzoneSquared)).IsEqual(Refii.Mods.ModWheel.TopSector);
		AssertThat(Fable2WheelStick.Sector(new Vector2(0f, -1f), Fable2SpellWheel.DeadzoneSquared)).IsEqual(Refii.Mods.ModWheel.CloseSector);
		AssertThat(Fable2WheelStick.Sector(new Vector2(0.4f, 0f), Fable2SpellWheel.DeadzoneSquared)).IsEqual(None);
		AssertThat(Fable2WheelStick.Sector(new Vector2(0.6f, 0f), Fable2SpellWheel.DeadzoneSquared)).IsEqual(1);
	}

	private static Fable2WheelFreeze.Step Sync(bool open, bool online = false, bool photo = false, bool book = false) =>
		Fable2WheelFreeze.Sync(open, online, photo, book);

	[TestCase]
	public void TheWheelTakesTheHoldAndReleasesItOnClosing()
	{
		AssertThat(Sync(open: true)).IsEqual(Fable2WheelFreeze.Step.Take);
		AssertThat(Sync(open: true)).IsEqual(Fable2WheelFreeze.Step.None);
		AssertThat(Sync(open: false)).IsEqual(Fable2WheelFreeze.Step.Release);
		AssertThat(Sync(open: false)).IsEqual(Fable2WheelFreeze.Step.None);
	}

	[TestCase]
	public void PhotoModeKeepsItsOwnHold()
	{
		// Photo mode up before the wheel's close is seen: nothing is released.
		Sync(open: true);
		AssertThat(Sync(open: false, photo: true)).IsEqual(Fable2WheelFreeze.Step.None);
		AssertThat(Fable2WheelFreeze.Held).IsFalse();
		AssertThat(Sync(open: false)).IsEqual(Fable2WheelFreeze.Step.None);
		AssertThat(Sync(open: true, photo: true)).IsEqual(Fable2WheelFreeze.Step.None);
	}

	[TestCase]
	public void ThePauseBooksHoldIsNotPoppedAndOnlineAndTheSettingNeverHold()
	{
		AssertThat(Sync(open: true, book: true)).IsEqual(Fable2WheelFreeze.Step.None);
		Sync(open: true);
		AssertThat(Sync(open: false, book: true)).IsEqual(Fable2WheelFreeze.Step.ReleaseDrawn);

		AssertThat(Sync(open: true, online: true)).IsEqual(Fable2WheelFreeze.Step.None);
		Sync(open: true);
		AssertThat(Sync(open: true, online: true)).IsEqual(Fable2WheelFreeze.Step.Release);

		Fable2WheelFreeze.Enabled = false;
		AssertThat(Sync(open: true)).IsEqual(Fable2WheelFreeze.Step.None);
		AssertThat(Fable2WheelFreeze.Held).IsFalse();
	}

	[TestCase]
	public void TheChooserPlacesSwapsAndClearsAndKeepsTheStoreKeys()
	{
		var chooser = new Fable2SpellChooser();
		// No saved layout: spell 0 on the top wedge (3), spell 2 on wedge 2. The cursor starts on the spell's wedge.
		chooser.Start(1, 2, null, 0, Mask(0, 2));
		AssertThat(chooser.Cursor).IsEqual(2);
		chooser.Step(-1);
		AssertThat(chooser.Cursor).IsEqual(3);
		AssertThat(chooser.Place()).IsTrue();
		AssertThat(chooser.Layout[3]).IsEqual(2);
		AssertThat(chooser.Layout[2]).IsEqual(0);
		AssertThat(chooser.Place()).IsFalse();
		AssertThat(chooser.Clear()).IsTrue();
		AssertThat(chooser.Layout[3]).IsEqual(None);
		AssertThat(chooser.Clear()).IsFalse();
		chooser.Point(0);
		AssertThat(chooser.Cursor).IsEqual(3);
		chooser.Close();
		AssertThat(chooser.Place()).IsFalse();

		AssertThat(Fable2SpellWheelGame.SlotKeys[3]).IsEqual("spellwheel.slot3");
		AssertThat(Fable2SpellWheelGame.SeenKey).IsEqual("spellwheel.seen");
	}

	[TestCase]
	public void OnlyALearnedSpellsRowOffersTheWheel()
	{
		int known = Mask(0, 7);
		AssertThat(Fable2SpellChooser.LearnedSpell(7, known)).IsEqual(0);
		AssertThat(Fable2SpellChooser.LearnedSpell(14, known)).IsEqual(7);
		AssertThat(Fable2SpellChooser.LearnedSpell(8, known)).IsEqual(None);
		AssertThat(Fable2SpellChooser.LearnedSpell(1, known)).IsEqual(None);
		AssertThat(Engine_UiAbilitySource.TypeOf("no such row")).IsEqual(0);
	}

	private static ModInput.Action ModEntry(string name, ModInput.WheelPlayers players = ModInput.WheelPlayers.Both) =>
		new ModInput.Action(name, "m", name, System.Array.Empty<Godot.Key>(), System.Array.Empty<Godot.JoyButton>(),
			System.Array.Empty<Godot.JoyAxis>(), null, 0) { Wheel = name, WheelFor = players };

	[TestCase]
	public void ExtrasListsTheCoresEntriesThenTheModsForEachPlayer()
	{
		ModWheel.Fixed?[] before = Enumerable.Range(1, 6).Select(sector => ModWheel.CoreAt(1, sector)).ToArray();
		try
		{
			for (int sector = 1; sector <= 6; ++sector)
			{
				ModWheel.SetCore(sector, null);
			}

			ModWheel.SetTop(new ModWheel.Fixed("Photo Mode", string.Empty, () => { }) { Shown = seat => seat == 1 });
			ModWheel.SetCore(GamePartnerPort.WheelSector, new ModWheel.Fixed("Go to Partner", string.Empty, () => { }));
			var mods = new[] { ModEntry("b"), ModEntry("a", ModInput.WheelPlayers.Two) };

			AssertThat(string.Join(",", Fable2Extras.RowsFor(2, mods).Select(row => row.Label))).IsEqual("Go to Partner,b,a");
			AssertThat(string.Join(",", Fable2Extras.RowsFor(1, mods).Select(row => row.Label))).IsEqual("Photo Mode,Go to Partner,b");
			// The same list while nothing moved.
			AssertThat(ReferenceEquals(Fable2Extras.RowsFor(1, mods), Fable2Extras.RowsFor(1, mods))).IsTrue();
			AssertThat(Fable2Extras.RowsFor(1, mods)[2].Command).IsEqual("Extras:mod:b");
		}
		finally
		{
			for (int sector = 1; sector <= 6; ++sector)
			{
				ModWheel.SetCore(sector, before[sector - 1]);
			}
		}

		AssertThat(Fable2Extras.SeatOf(2, localCoop: true)).IsEqual(2);
		AssertThat(Fable2Extras.SeatOf(2, localCoop: false)).IsEqual(1);
	}

	[TestCase]
	public void AnExtrasChoiceWaitsForPlayAndRunsOnce()
	{
		ModWheel.Fixed? before = ModWheel.CoreAt(1, ModWheel.TopSector);
		int chosen = 0;
		try
		{
			ModWheel.SetTop(new ModWheel.Fixed("Photo Mode", string.Empty, () => chosen++));
			Fable2Extras.Choose("core:" + ModWheel.TopSector, 1, now: 0);
			AssertThat(Fable2Extras.Follow(inPlay: false, now: 10)).IsFalse();
			AssertThat(chosen).IsEqual(0);
			AssertThat(Fable2Extras.Follow(inPlay: true, now: 20)).IsTrue();
			AssertThat(Fable2Extras.Follow(inPlay: true, now: 30)).IsFalse();
			AssertThat(chosen).IsEqual(1);

			// A book that never gave way to play drops the choice.
			Fable2Extras.Choose("core:" + ModWheel.TopSector, 1, now: 0);
			AssertThat(Fable2Extras.Follow(inPlay: true, now: Fable2Extras.PendingMs)).IsFalse();
			AssertThat(chosen).IsEqual(1);
		}
		finally
		{
			ModWheel.SetTop(before);
		}
	}

	[TestCase]
	public void TheWheelsWordsAreInEveryCulture()
	{
		foreach (string key in new[]
		{
			"REFII_SPELL_WHEEL_READY", "REFII_SPELL_WHEEL_CHANGE", "REFII_SPELL_WHEEL_CANCEL",
			"REFII_SPELL_WHEEL_NO_SPELLS", "REFII_SPELL_WHEEL_PLACE", "REFII_SPELL_WHEEL_EMPTY",
			"REFII_SPELL_WHEEL_CLOSE", "REFII_F2_SPELL_WHEEL_BUTTON", "REFII_F2_EXTRAS", "REFII_FIRST_PERSON",
			"REFII_THIRD_PERSON",
		})
		{
			foreach (string culture in Refii.Text.Engine_OwnWords.Cultures)
			{
				AssertThat(string.IsNullOrEmpty(Refii.Text.Engine_OwnWords.Find(key, culture)))
					.OverrideFailureMessage(key + " " + culture).IsFalse();
			}
		}
	}

	[TestCase]
	public void TheSettingIsRegisteredForFable2AndOnByDefault()
	{
		RuntimeCVarDefinition definition = RuntimeCVarSet.All.Single(d => d.Name == Fable2WheelFreeze.Key);
		AssertThat(definition.Type).IsEqual(RuntimeCVarType.Bool);
		AssertThat(definition.DefaultValue).IsEqual("true");
		AssertThat(definition.OwnerTitle).IsEqual(Refii.Core.Engine_Title.Fable2.Folder);
		AssertThat(SettingMetadata.HasExplicit(Fable2WheelFreeze.Key)).IsTrue();
	}

	[TestCase]
	public void TheInputTakesBackBeforeTheMasksAndTheKeyboardsBackKeepsTheExpressionWheel()
	{
		if (GodotModScripts.RepoRoot() is not { } root)
		{
			return;
		}

		string game = Path.Combine(root, "Godot", "src", "Titles", "Fable2", "game");
		string input = File.ReadAllText(Path.Combine(game, "Fable2Input.cs"));
		int follow = input.IndexOf("Fable2SpellWheelGame.Follow(", System.StringComparison.Ordinal);
		AssertThat(follow > 0 && follow < input.IndexOf("Published published = SetMasked(", System.StringComparison.Ordinal)).IsTrue();
		AssertThat(input).Contains("uint controllerBack = (seen.PhysicalButtons & ~GameInput.Touch.Buttons) & Back;");
		AssertThat(input).Contains("PublishHolds(seen.Buttons & ~controllerBack);");
		AssertThat(input).Contains("PadState raw = pad == 0 ? seen : GameInput.Seen(pad);");
		AssertThat(input).Contains("Fable2SpellWheel.Triggers(spellOpen,");
		// A button kept held is not among the masked ones, or the lift would hide it and read as let go.
		AssertThat(input).Contains("Fable2SpellWheel.ModSees(seat, button) == false ? bit : 0u;");
		AssertThat(input).Contains("Fable2SpellWheel.ModSees(1, Fable2SpellWheel.Button.Next) is null");
		AssertThat(input).Contains("Fable2SpellWheel.ModSees(2, Fable2SpellWheel.Button.Next) is null");
		AssertThat(input).NotContains("ModWheel.Follow(");
		string ui = File.ReadAllText(Path.Combine(game, "GameUi.cs"));
		AssertThat(ui).Contains("SyncWheels();");
		AssertThat(ui).Contains("if (DriveSpellWheelButton(state.ScreenId)) return true;");
		AssertThat(File.ReadAllText(Path.Combine(game, "Fable2SpellWheelGame.cs"))).Contains("ModWheel.CoreAt(seat, FirstPersonRule.WheelSector)");
	}

	[TestCase]
	public void AButtonHeldAsTheWheelOpenedIsTheWheelsOncePressedAgain()
	{
		Fable2SpellWheel.SetKnown(1, Mask(0));
		Fable2SpellWheel.SetSaved(1, null, 0);
		// B, LB, RB and Y all held as the wheel opens: still the game's.
		Fable2SpellWheel.Press(1, true, true, true, true);
		Follow(1, true, true, None);
		var buttons = new[]
		{
			Fable2SpellWheel.Button.Previous, Fable2SpellWheel.Button.Next, Fable2SpellWheel.Button.View,
			Fable2SpellWheel.Button.Cancel,
		};
		foreach (Fable2SpellWheel.Button button in buttons)
		{
			AssertThat(Fable2SpellWheel.ModSees(1, button)).IsEqual(true);
		}

		// All let go, then pressed again with the wheel open: B closes it, and none of the four reaches the game.
		Fable2SpellWheel.Press(1, false, false, false, false);
		Fable2SpellWheel.Press(1, true, true, true, true);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		foreach (Fable2SpellWheel.Button button in buttons)
		{
			AssertThat(Fable2SpellWheel.ModSees(1, button)).IsEqual(false);
		}
	}

	[TestCase]
	public void AnUnansweredAskLeavesNoSpellAndSaysNothing()
	{
		Open(Mask(0, 1));
		Fable2SpellWheelGame.Answered(1, Fable2SpellWheel.Ticket(1), new Dictionary<string, object> { ["ok"] = false });
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		AssertThat(Fable2SpellWheel.KnownOf(1)).IsEqual(0);
		AssertThat(Layout(1).All(type => type == None)).IsTrue();
		AssertThat(Fable2SpellWheel.TakeNoSpells(1)).IsFalse();

		// A wheel waiting on the answer stops waiting.
		Follow(1, false, true, None);
		Follow(1, true, true, None);
		Fable2SpellWheelGame.Answered(1, Fable2SpellWheel.Ticket(1), new Dictionary<string, object> { ["ok"] = true });
		Fable2SpellWheel.SetKnown(1, Mask(0));
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
	}

	[TestCase]
	public void ForgettingDropsTheHeroAndAnAnswerStillOut()
	{
		Open(Mask(0, 1));
		Fable2SpellWheel.SetSaved(1, new[] { None, 1, None, None, None, None, None, None }, Mask(0, 1));
		int ticket = Fable2SpellWheel.Ticket(1);
		Fable2SpellWheel.Forget(1);
		AssertThat(Fable2SpellWheel.IsOpen(1)).IsFalse();
		AssertThat(Fable2SpellWheel.KnownOf(1)).IsEqual(0);
		AssertThat(Layout(1).All(type => type == None)).IsTrue();

		var late = new Dictionary<string, object> { ["ok"] = true, ["mask"] = (long)Mask(3) };
		Fable2SpellWheelGame.Answered(1, ticket, late);
		AssertThat(Fable2SpellWheel.KnownOf(1)).IsEqual(0);

		// The saved layout went too: the next hero's spells stand in the default one.
		Fable2SpellWheelGame.Answered(1, Fable2SpellWheel.Ticket(1), late);
		AssertThat(Layout(1)).ContainsExactly(Fable2SpellWheel.DefaultLayout(Mask(3)));
	}

	private const System.Reflection.BindingFlags Hidden =
		System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

	private static T FieldOf<T>(object on, string name) => (T)on.GetType().GetField(name, Hidden)!.GetValue(on)!;

	private static void Call(object on, string name, params object?[] args) =>
		on.GetType().GetMethod(name, Hidden)!.Invoke(on, args);

	[TestCase, RequireGodotRuntime]
	public void TheFreezeSettingIsFollowedWhateverCaseItsKeyArrivesIn()
	{
		var ui = new GameUi();
		bool before = Fable2WheelFreeze.Enabled;
		try
		{
			Call(ui, "StartWheelFreeze");
			Fable2WheelFreeze.Enabled = true;
			FieldOf<System.Action<string, string>>(ui, "_wheelFreezeChanged")(Fable2WheelFreeze.Key.ToUpperInvariant(), "false");
			AssertThat(Fable2WheelFreeze.Enabled).IsFalse();
		}
		finally
		{
			Call(ui, "StopWheelFreeze");
			Fable2WheelFreeze.Enabled = before;
			ui.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void TheHudsFirstPersonSettingsAreFollowedWhateverCaseTheirKeysArriveIn()
	{
		var ui = new GameUi();
		try
		{
			Call(ui, "OnFirstPersonHudConfig", Engine_FirstPersonCrosshair.Key.ToUpperInvariant(), "true");
			Call(ui, "OnFirstPersonHudConfig", Engine_FirstPersonHitMarker.Key.ToUpperInvariant(), "false");
			AssertThat(FieldOf<int>(ui, "_crosshairSetting")).IsEqual(2);
			AssertThat(FieldOf<int>(ui, "_hitMarkerSetting")).IsEqual(1);
		}
		finally
		{
			ui.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void TheAbilitiesBooksKnownSpellsDoNotOutliveALoad()
	{
		var ui = new GameUi();
		try
		{
			int[] known = FieldOf<int[]>(ui, "_spellKnown");
			long[] asked = FieldOf<long[]>(ui, "_spellKnownAsked");
			var answer = new Dictionary<string, object> { ["ok"] = true, ["mask"] = 5L };
			int ticket = Fable2SpellWheel.Ticket(1);
			Call(ui, "TakeSpellsKnown", 1, ticket, answer);
			AssertThat(known[0]).IsEqual(5);
			asked[1] = 123L;

			// Not revealed: a load, so the next hero is asked afresh.
			Call(ui, "SyncWheels");
			AssertThat(known[0]).IsEqual(0);
			AssertThat(asked[1]).IsEqual(0L);

			// The last hero's answer arriving late is dropped.
			Call(ui, "TakeSpellsKnown", 1, ticket, answer);
			AssertThat(known[0]).IsEqual(0);
		}
		finally
		{
			ui.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void ThePromptKeycapsNameTheBoundKey()
	{
		bool keyboard = Engine_UiInputMode.KeyboardMouse;
		System.Func<string, string?>? labels = Engine_UiKeyGlyphs.LabelFor;
		var prompts = new Fable2WheelPrompts();
		try
		{
			Engine_UiInputMode.KeyboardMouse = true;
			Engine_UiKeyGlyphs.LabelFor = button => button == "LB" ? "Q" : null;
			prompts.State(new Engine_UiTheme(), new (string[], string)[] { (new[] { "LB" }, "Change") });

			MeshInstance3D glyph = prompts.GetChildren().OfType<MeshInstance3D>().First(mesh => mesh.MaterialOverride is ShaderMaterial);
			var material = (ShaderMaterial)glyph.MaterialOverride;
			Texture2D bound = Engine_UiKeyGlyphs.ActionGlyph("Q", "LB")!;
			AssertThat(material.GetShaderParameter("diffuse_tex").As<Texture2D>()).IsSame(bound);
		}
		finally
		{
			Engine_UiKeyGlyphs.LabelFor = labels;
			Engine_UiInputMode.KeyboardMouse = keyboard;
			prompts.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void TheChoosersCentreIsKnownAsSoonAsItsViewIsBuilt()
	{
		var piece = new Engine_HudLayout.Piece("group.ExpressionWheel.wheelmenu", Fable2HudLayout.ExpressionWheelName,
			new Engine_HudLayout.Anchor(0.25f, 0.75f), Vector2.Zero);
		var window = new Vector2(1920f, 1080f);
		// Built and not yet walked: the wheel's node still stands at the view's origin.
		var view = new Engine_HudView { Layout = new Engine_HudLayout().Add(piece), Window = window };
		view.AddChild(new Node3D { Name = "group_ExpressionWheel_wheelmenu" });
		try
		{
			var wheel = new Fable2SpellWheelView();
			typeof(Fable2SpellWheelView).GetField("_view", Hidden)!.SetValue(wheel, view);
			AssertThat(wheel.TryCentre(out Vector2 centre)).IsTrue();
			AssertThat(centre).IsNotEqual(Vector2.Zero);
			AssertThat(centre).IsEqual(Engine_HudLayout.Place(piece, Engine_UiSeats.Of(window, Engine_UiSeats.Seat.Whole).Extent));
		}
		finally
		{
			view.Free();
		}
	}
}
