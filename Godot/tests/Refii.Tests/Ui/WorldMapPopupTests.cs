namespace Refii.Tests.Ui;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using GdUnit4;
using Refii.Text;
using Refii.Titles.Fable2;
using Refii.Ui;
using static GdUnit4.Assertions;

/// <summary>
/// The world map's stop pop-up with its Back row (Engine_UiMenuChooser), the richer card and badges, the
/// screen's opening (on Quests, never on the map), and a mod's overlay of the map's regions. Pure rules only: no Godot
/// object is made.
/// </summary>
[TestSuite]
public sealed class WorldMapPopupTests
{
	private const string Json = """
		{ "size": [1600, 1100],
		  "regions": [
		    { "id": "bowerstone_market", "label": "Bowerstone Market", "icon": "icons/m.png", "x": 800, "y": 400 },
		    { "id": "oakfield", "label": "Oakfield", "x": 800, "y": 700 },
		    { "id": "guild_cave", "label": "Guild Cave", "dock": true } ] }
		""";

	private static Engine_UiWorldMapPicture.MapData Data() => Engine_UiWorldMapPicture.Parse(Json)!;

	// THE POP-UP'S CURSOR AND ANSWERS ----------------------------------------------------------

	[TestCase]
	public void StepsAreHeldInsideTheStopsAndNeverLandOnBack()
	{
		// Three stops: rows 0..2. The drop-down is clamped: no wrap, and the cursor does not wander off the stops.
		AssertThat(Engine_UiMenuChooser.Move(2, 1, 3)).IsEqual(new Engine_UiMenuChooser.Step(false, 2));
		AssertThat(Engine_UiMenuChooser.Move(0, -1, 3)).IsEqual(new Engine_UiMenuChooser.Step(false, 0));
		AssertThat(Engine_UiMenuChooser.Move(0, 1, 3)).IsEqual(new Engine_UiMenuChooser.Step(false, 1));
		AssertThat(Engine_UiMenuChooser.Move(2, -1, 3)).IsEqual(new Engine_UiMenuChooser.Step(false, 1));

		// From Back (the pointer on the region) a step enters the stops at an end.
		AssertThat(Engine_UiMenuChooser.Move(3, 1, 3)).IsEqual(new Engine_UiMenuChooser.Step(false, 0));
		AssertThat(Engine_UiMenuChooser.Move(3, -1, 3)).IsEqual(new Engine_UiMenuChooser.Step(false, 2));
	}

	[TestCase]
	public void ASingleStopRegionHoldsItsStopAndNoStopsStaysOnBack()
	{
		AssertThat(Engine_UiMenuChooser.Move(0, 1, 1)).IsEqual(new Engine_UiMenuChooser.Step(false, 0));
		AssertThat(Engine_UiMenuChooser.Move(0, -1, 1)).IsEqual(new Engine_UiMenuChooser.Step(false, 0));
		AssertThat(Engine_UiMenuChooser.Move(0, 1, 0)).IsEqual(new Engine_UiMenuChooser.Step(true, 0));
	}

	[TestCase]
	public void AnAnswerIsTheGuestsOneBasedStopOrItsCancelForBack()
	{
		AssertThat(Engine_UiMenuChooser.AnswerFor(0, 3)).IsEqual("MenuBoxAnswer:1");
		AssertThat(Engine_UiMenuChooser.AnswerFor(2, 3)).IsEqual("MenuBoxAnswer:3");
		AssertThat(Engine_UiMenuChooser.AnswerFor(3, 3)).IsEqual("MenuBoxAnswer:0");
	}

	[TestCase]
	public void TheGuestsSixOptionsLeaveRoomForBack()
	{
		Engine_UiMenuChooser.Withdraw();
		string?[] labels = { "a", "b", "c", "d", "e", "f", "g" };
		Engine_UiMenuChooser.Publish("Where?", labels, 9, 0, 0x3Fu);
		Engine_UiMenuChooser.Snapshot snapshot = Engine_UiMenuChooser.Current!;
		AssertThat(snapshot.Count).IsEqual(Engine_UiMenuBox.MaxOptions);
		AssertThat(snapshot.Rows).IsEqual(Engine_UiMenuBox.MaxOptions + 1);
		AssertThat(snapshot.IsEnabled(snapshot.Count)).IsTrue();
		Engine_UiMenuChooser.Withdraw();
		AssertThat(Engine_UiMenuChooser.Current).IsNull();
	}

	[TestCase]
	public void TheVersionRisesOnlyWhenTheWordsChange()
	{
		Engine_UiMenuChooser.Withdraw();
		string?[] labels = { "Inn", "Gate" };
		Engine_UiMenuChooser.Publish("Stops", labels, 2, 0, 3u);
		int first = Engine_UiMenuChooser.Current!.Version;
		Engine_UiMenuChooser.Publish("Stops", labels, 2, 1, 3u);
		AssertThat(Engine_UiMenuChooser.Current!.Version).IsEqual(first);
		AssertThat(Engine_UiMenuChooser.Current.Selected).IsEqual(1);
		labels[1] = "Bridge";
		Engine_UiMenuChooser.Publish("Stops", labels, 2, 1, 3u);
		AssertThat(Engine_UiMenuChooser.Current!.Version).IsNotEqual(first);
		Engine_UiMenuChooser.Withdraw();
	}

	/// <summary>Records what the pop-up posts to the guest.</summary>
	private sealed class RecordingSource : Engine_UiSource
	{
		public readonly List<string> Levers = new();

		public override uint PostFrontEndAction(string name)
		{
			Levers.Add(name);
			return 1;
		}
	}

	private static void WithSource(System.Action<RecordingSource> body)
	{
		Engine_UiSource before = Engine_UiSource.Current;
		var source = new RecordingSource();
		Engine_UiSource.Current = source;
		try
		{
			body(source);
		}
		finally
		{
			Engine_UiSource.Current = before;
		}
	}

	private static Engine_UiModel.MenuBoxState Box(int count, int selected, bool cancelable = true) =>
		new(count, selected, cancelable, false, 0x3Fu);

	private static Engine_UiSurfaceInput Press(bool accept = false, bool back = false, int direction = 0, double delta = 1.0) =>
		new() { Accept = accept, Back = back, Direction = direction, Delta = delta };

	[TestCase]
	public void AOnAStopAnswersItAndOnBackCancels()
	{
		WithSource(source =>
		{
			var cursor = new Engine_UiMenuChooser.Cursor();
			cursor.Route(Press(accept: true), Box(3, 1));
			AssertThat(string.Join(",", source.Levers)).IsEqual("MenuBoxAnswer:2");

			// Up from the first stop stays on it (clamped): A answers that stop, not Back.
			source.Levers.Clear();
			cursor = new Engine_UiMenuChooser.Cursor();
			cursor.Route(Press(direction: -1), Box(3, 0));
			AssertThat(source.Levers.Count).IsEqual(0);
			cursor.Route(Press(accept: true, delta: 1.0), Box(3, 0));
			AssertThat(string.Join(",", source.Levers)).IsEqual("MenuBoxAnswer:1");
		});
	}

	[TestCase]
	public void BAnswersBackAndStepsOverBackAreNotToldToTheGuest()
	{
		WithSource(source =>
		{
			var cursor = new Engine_UiMenuChooser.Cursor();
			cursor.Route(Press(direction: 1), Box(2, 1));
			AssertThat(source.Levers.Count).IsEqual(0);
			AssertThat(cursor.Position(Box(2, 1))).IsEqual(1);

			// The pointer on the region is Back: A there is the guest's cancel too.
			cursor.Hover(new Vector2(2f, 0f), at => 2, Box(2, 1));
			AssertThat(cursor.Position(Box(2, 1))).IsEqual(2);
			cursor.Route(Press(back: true), Box(2, 1));
			AssertThat(string.Join(",", source.Levers)).IsEqual("MenuBoxAnswer:0");
		});
	}

	[TestCase]
	public void BackIsGhostedAndBDoesNothingWhenTheBoxCannotBeCancelled()
	{
		WithSource(source =>
		{
			Engine_UiMenuChooser.Publish("T", new string?[] { "a" }, 1, 0, 1u, cancelable: false);
			AssertThat(Engine_UiMenuChooser.Current!.IsEnabled(1)).IsFalse();
			AssertThat(Engine_UiMenuChooser.Current.IsEnabled(0)).IsTrue();
			AssertThat(Engine_UiMenuChooser.Current.IsEnabled(-1)).IsFalse();
			Engine_UiMenuChooser.Withdraw();

			var cursor = new Engine_UiMenuChooser.Cursor();
			cursor.Route(Press(back: true), Box(1, 0, cancelable: false));
			cursor.Click(1, Box(1, 0, cancelable: false));
			AssertThat(source.Levers.Count).IsEqual(0);

			// With the pointer on Back (the region) A answers nothing either.
			cursor.Hover(new Vector2(2f, 0f), at => 1, Box(1, 0, cancelable: false));
			cursor.Route(Press(accept: true, delta: 1.0), Box(1, 0, cancelable: false));
			AssertThat(source.Levers.Count).IsEqual(0);
		});
	}

	[TestCase]
	public void AHoverThenAAnswersTheHoveredStopBeforeTheGuestReportsIt()
	{
		WithSource(source =>
		{
			var cursor = new Engine_UiMenuChooser.Cursor();
			System.Func<Vector2, int> rowAt = at => (int)at.X;
			Engine_UiModel.MenuBoxState box = Box(3, 0);
			cursor.Hover(new Vector2(2f, 0f), rowAt, box);
			cursor.Hover(new Vector2(2f, 5f), rowAt, box);
			AssertThat(string.Join(",", source.Levers)).IsEqual("MenuBoxSelect:2");
			AssertThat(cursor.Position(box)).IsEqual(2);
			cursor.Route(Press(accept: true), box);
			AssertThat(string.Join(",", source.Levers)).IsEqual("MenuBoxSelect:2,MenuBoxAnswer:3");

			// Once the guest reports it, the wish falls and the guest's own selection leads.
			AssertThat(cursor.Position(Box(3, 2))).IsEqual(2);
			AssertThat(cursor.Position(Box(3, 1))).IsEqual(1);
		});
	}

	[TestCase]
	public void AClickAnswersOnceAndTheClockRefusesTheNextPress()
	{
		WithSource(source =>
		{
			var cursor = new Engine_UiMenuChooser.Cursor();
			Engine_UiModel.MenuBoxState box = Box(3, 0);
			cursor.Click(1, box);
			AssertThat(string.Join(",", source.Levers)).IsEqual("MenuBoxSelect:1,MenuBoxAnswer:2");
			cursor.Route(Press(accept: true, delta: 0.01), box);
			cursor.Click(2, box);
			AssertThat(source.Levers.Count).IsEqual(2);
			// After the guest's 0.3 s a press is taken again.
			cursor.Route(Press(accept: true, delta: 0.5), Box(3, 1));
			AssertThat(source.Levers.Count).IsEqual(3);
		});
	}

	[TestCase]
	public void TheClockIsReadyAgainOnlyOnceItHasRunOut()
	{
		WithSource(source =>
		{
			var cursor = new Engine_UiMenuChooser.Cursor();
			Engine_UiModel.MenuBoxState box = Box(3, 0);
			AssertThat(cursor.Ready).IsTrue();
			cursor.Click(1, box);
			AssertThat(cursor.Ready).IsFalse();
			cursor.Route(Press(delta: 0.1), box);
			AssertThat(cursor.Ready).IsFalse();
			cursor.Route(Press(delta: Engine_UiMenuChooser.Cursor.StepInterval), box);
			AssertThat(cursor.Ready).IsTrue();
		});
	}

	[TestCase]
	public void TheRepairBadgeSaysItWhenThePropertyLinesLeaveItOut()
	{
		var totals = new Engine_UiWorldMapCard.PropertyTotals(2, 500, 10, 1, 40, 0);
		static string Say(string key, params object[] args) => key;
		var property = new List<string> { "name" };
		var ranks = new List<int>();

		// The guest states three buildings, we count two: no property line, so the badge's line is the only word of it.
		Engine_UiWorldMapCard.PropertyLines(totals, 3, property, Say);
		Engine_UiWorldMapCard.AddBadgeLines(false, true, false, Say, property, ranks);
		AssertThat(string.Join(",", property)).IsEqual("name,REFII_WORLDMAP_BADGE_REPAIR");
		AssertThat(string.Join(",", ranks)).IsEqual(Engine_UiWorldMapCard.RankBadge.ToString());

		// With the repair line on the card already, it is not said twice.
		var stated = new List<string> { "name", "owned", "repair" };
		var statedRanks = new List<int> { Engine_UiWorldMapCard.RankProperty, Engine_UiWorldMapCard.RankRepair };
		Engine_UiWorldMapCard.AddBadgeLines(false, true, true, Say, stated, statedRanks);
		AssertThat(string.Join(",", stated)).IsEqual("name,owned,repair,REFII_WORLDMAP_BADGE_FAMILY");
		AssertThat(statedRanks.Count).IsEqual(3);
	}

	[TestCase]
	public void AClickOnBackIsTheGuestsCancel()
	{
		WithSource(source =>
		{
			var cursor = new Engine_UiMenuChooser.Cursor();
			cursor.Click(3, Box(3, 0));
			AssertThat(string.Join(",", source.Levers)).IsEqual("MenuBoxAnswer:0");
		});
	}

	[TestCase]
	public void AClickHasItsOwnMappingAndTheChoosersWithdrawalClearsIt()
	{
		Engine_UiMenuChooser.ClickRowAt = at => 7;
		Engine_UiMenuChooser.RowAt = at => -1;
		AssertThat(Engine_UiMenuChooser.ClickRowAt(Vector2.Zero)).IsEqual(7);
		AssertThat(Engine_UiMenuChooser.RowAt(Vector2.Zero)).IsEqual(-1);
		Engine_UiMenuChooser.Withdraw();
		AssertThat(Engine_UiMenuChooser.ClickRowAt).IsNull();
		AssertThat(Engine_UiMenuChooser.RowAt).IsNull();
	}

	[TestCase]
	public void TheSurfaceDrawsItsOwnArtUnlessTheTitleSaysItCanDrawThePopup()
	{
		var surface = new Engine_UiMenuBoxSurface();
		AssertThat(surface.DrawsChooser).IsNull();
		AssertThat(surface.ChooserUp).IsFalse();
	}

	// THE CARD AND ITS BADGES ------------------------------------------------------------------

	[TestCase]
	public void SilverKeysLeftAreTheKeyBadge()
	{
		var left = new Engine_UiWorldMapCard.Statement("A", 3, 1,
			new[] { new Engine_UiWorldMapCard.Count(Engine_UiWorldMapCard.Field.SilverKeys, 1, 3) }, true);
		var done = new Engine_UiWorldMapCard.Statement("A", 3, 1,
			new[] { new Engine_UiWorldMapCard.Count(Engine_UiWorldMapCard.Field.SilverKeys, 3, 3) }, true);
		AssertThat(Engine_UiWorldMapCard.KeysLeft(left)).IsTrue();
		AssertThat(Engine_UiWorldMapCard.KeysLeft(done)).IsFalse();
		AssertThat(Engine_UiWorldMapCard.KeysLeft(null)).IsFalse();
	}

	[TestCase]
	public void PropertiesAreGroupedByTheRegionTheirNameStates()
	{
		var facts = new[]
		{
			new Engine_UiWorldMapCard.PropertyFacts("T1", "Bowerstone Market Shop", 100, 5000, true, 380),
			new Engine_UiWorldMapCard.PropertyFacts("T2", "Bowerstone Market House", 312, 26200, false, 0),
			new Engine_UiWorldMapCard.PropertyFacts("T3", "Oakfield Shack", 50, 900, false, 0),
			new Engine_UiWorldMapCard.PropertyFacts("T4", "A property", 10, 100, true, 20),
		};
		Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> totals =
			Engine_UiWorldMapPicture.PropertiesByRegion(Data(), facts, out int unmatched);
		AssertThat(unmatched).IsEqual(1);
		AssertThat(totals["bowerstone_market"]).IsEqual(new Engine_UiWorldMapCard.PropertyTotals(2, 31200, 412, 1, 380));
		AssertThat(totals["oakfield"].Owned).IsEqual(1);
	}

	[TestCase]
	public void TheCardStatesWhatIsOwnedAndWhatNeedsRepairOnlyWhereSomethingIsOwned()
	{
		var own = new Engine_UiWorldMapCard.PropertyTotals(4, 31200, 412, 1, 380);
		var lines = new List<string>();
		Engine_UiWorldMapCard.PropertyLines(own, null, lines, (key, args) => key + "|" + string.Join(",", args));
		AssertThat(lines.Count).IsEqual(2);
		AssertThat(lines[0]).Contains("31,200").Contains("412");
		AssertThat(lines[0]).StartsWith("REFII_WORLDMAP_PROPERTY|4");
		AssertThat(lines[1]).StartsWith("REFII_WORLDMAP_PROPERTY_REPAIR|1");
		lines.Clear();
		Engine_UiWorldMapCard.PropertyLines(own with { NeedRepair = 0 }, null, lines, (key, args) => key);
		AssertThat(lines.Count).IsEqual(1);
		lines.Clear();
		Engine_UiWorldMapCard.PropertyLines(null, null, lines, (key, args) => key);
		Engine_UiWorldMapCard.PropertyLines(new Engine_UiWorldMapCard.PropertyTotals(0, 0, 0, 0, 0), null, lines, (key, args) => key);
		AssertThat(lines.Count).IsEqual(0);
	}

	[TestCase]
	public void TheCardLeavesTheValueOutWhenSomePropertiesAreUnvalued()
	{
		var own = new Engine_UiWorldMapCard.PropertyTotals(2, 0, 305, 1, 380, 2);
		var lines = new List<string>();
		Engine_UiWorldMapCard.PropertyLines(own, null, lines, (key, args) => key + "|" + string.Join(",", args));
		AssertThat(lines.Count).IsEqual(2);
		AssertThat(lines[0]).IsEqual("REFII_WORLDMAP_PROPERTY_RENT|2,305");
		AssertThat(lines[1]).StartsWith("REFII_WORLDMAP_PROPERTY_REPAIR|1");
	}

	[TestCase]
	public void TheCardStatesNoPropertyLineWhenItsCountContradictsTheGamesOwn()
	{
		var own = new Engine_UiWorldMapCard.PropertyTotals(2, 100, 305, 1, 380);
		var lines = new List<string>();
		Engine_UiWorldMapCard.PropertyLines(own, 4, lines, (key, args) => key);
		AssertThat(lines.Count).IsEqual(0);
		Engine_UiWorldMapCard.PropertyLines(own, 2, lines, (key, args) => key);
		AssertThat(lines.Count).IsEqual(2);
		lines.Clear();
		Engine_UiWorldMapCard.PropertyLines(own, null, lines, (key, args) => key);
		AssertThat(lines.Count).IsEqual(2);
	}

	[TestCase]
	public void PropertiesWithNoValueAreCountedUnvalued()
	{
		var facts = new[]
		{
			new Engine_UiWorldMapCard.PropertyFacts("T1", "Bowerstone Market Shop", 100, 0, false, 0),
			new Engine_UiWorldMapCard.PropertyFacts("T2", "Bowerstone Market House", 312, 26200, false, 0),
		};
		Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> totals =
			Engine_UiWorldMapPicture.PropertiesByRegion(Data(), facts, out _);
		AssertThat(totals["bowerstone_market"].Unvalued).IsEqual(1);
	}

	[TestCase]
	public void APlaceNotYetVisitedIsNotOffered()
	{
		int[] order = { 2, 0, 1, 3 };
		bool[] visited = { true, false, true, false };
		var into = new List<int> { 99 };
		Engine_UiWorldMapPicture.VisitedOrder(order, visited, into);
		AssertThat(string.Join(",", into)).IsEqual("2,0");
		AssertThat(Engine_UiWorldMapPicture.FirstVisited(order, visited)).IsEqual(2);
		AssertThat(Engine_UiWorldMapPicture.FirstVisited(order, new[] { false, false, false, false })).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.FirstVisited(order, System.Array.Empty<bool>())).IsEqual(-1);
	}

	[TestCase]
	public void TheVisitedSignatureReportsOnlyARealChange()
	{
		var remembered = new List<bool>();
		AssertThat(Engine_UiWorldMapPicture.VisitedChanged(remembered, new[] { true, false })).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.VisitedChanged(remembered, new[] { true, false })).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.VisitedChanged(remembered, new[] { true, true })).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.VisitedChanged(remembered, new[] { true, true, false })).IsTrue();
		AssertThat(remembered.Count).IsEqual(3);
	}

	[TestCase]
	public void ABoxTakenAsTheChooserStaysOneUntilItCloses()
	{
		AssertThat(Engine_UiMenuBoxSurface.KeepsChooser(true, false, false)).IsTrue();
		AssertThat(Engine_UiMenuBoxSurface.KeepsChooser(true, true, false)).IsTrue();
		AssertThat(Engine_UiMenuBoxSurface.KeepsChooser(false, true, false)).IsTrue();

		// A new box after a close starts unlatched: the surface resets its latch to false, so only the title's word counts.
		AssertThat(Engine_UiMenuBoxSurface.KeepsChooser(false, false, false)).IsFalse();

		// The title's pop-up is gone altogether (freed view): the latch is dropped, the box is not left concealed.
		AssertThat(Engine_UiMenuBoxSurface.KeepsChooser(true, false, true)).IsFalse();
		AssertThat(Engine_UiMenuBoxSurface.KeepsChooser(true, true, true)).IsTrue();
	}

	[TestCase]
	public void TheMapStaysUpOverAModalThatLingersAfterTheChooserClosed()
	{
		AssertThat(GameUi.KeepMapUp(true, false, true, 100)).IsTrue();
		AssertThat(GameUi.KeepMapUp(false, false, true, 100)).IsFalse();
		AssertThat(GameUi.KeepMapUp(true, true, true, 100)).IsFalse();
		AssertThat(GameUi.KeepMapUp(true, false, false, 100)).IsFalse();
		AssertThat(GameUi.KeepMapUp(true, false, true, GameUi.WorldChooserLingerMs)).IsTrue();
		AssertThat(GameUi.KeepMapUp(true, false, true, GameUi.WorldChooserLingerMs + 1)).IsFalse();
	}

	[TestCase]
	public void ARowsRatingStripIsShownOnlyWhenItIsDriven()
	{
		AssertThat(Engine_FrontEndMenuView.StripShown(false, true)).IsTrue();
		AssertThat(Engine_FrontEndMenuView.StripShown(false, false)).IsFalse();
		AssertThat(Engine_FrontEndMenuView.StripShown(true, true)).IsFalse();
		AssertThat(Engine_FrontEndMenuView.StripShown(true, false)).IsFalse();
	}

	[TestCase]
	public void TheNewWordsAreInEveryLanguage()
	{
		foreach (string key in new[]
		{
			"REFII_WORLDMAP_PROPERTY", "REFII_WORLDMAP_PROPERTY_RENT", "REFII_WORLDMAP_PROPERTY_REPAIR",
			"REFII_WORLDMAP_OPEN", "REFII_WORLDMAP_CLOSE", "REFII_WORLDMAP_CHOOSE", "REFII_WORLDMAP_BACK",
		})
		{
			AssertThat(Engine_OwnWords.Shared.Has(key)).OverrideFailureMessage(key).IsTrue();
			foreach (string culture in Engine_OwnWords.Cultures)
			{
				AssertThat(string.IsNullOrEmpty(Engine_OwnWords.Shared.Get(key, culture))).OverrideFailureMessage(key + " " + culture).IsFalse();
			}
		}
	}

	// THE OPENING ------------------------------------------------------------------------------

	[TestCase]
	public void TheScreenOpensOnQuestsAndTheMapRowOnlyOpensTheMap()
	{
		try
		{
			var map = new Engine_UiExpandableMenu.Item(Engine_UiWorldMapPicture.RowName, "x") { HostOnly = true };
			var other = new Engine_UiExpandableMenu.Item("Quests", "x");
			Engine_UiWorldMapPicture.Reset();

			// The opening never opens the map: the highlight is moved off the `Map` row onto Quests.
			AssertThat(Engine_UiWorldMapPicture.Open).IsFalse();
			AssertThat(Engine_UiWorldMapPicture.MustLeaveMapRow(map)).IsTrue();
			AssertThat(Engine_UiWorldMapPicture.MustLeaveMapRow(other)).IsFalse();

			// The row is still the map's own row: it stands the preview and opens the map.
			AssertThat(Engine_UiWorldMapPicture.PreviewStanding(map)).IsTrue();
			Engine_UiWorldMapPicture.SettleOpening();
			AssertThat(Engine_UiWorldMapPicture.MustLeaveMapRow(map)).IsFalse();
		}
		finally
		{
			Engine_UiWorldMapPicture.Reset();
		}
	}

	/// <summary>The opening's own code never opens the full-screen map; only the `Map` row (A, a click, or a click on its preview) does.</summary>
	[TestCase]
	public void NothingButTheMapRowOpensTheMap()
	{
		string root = Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable2/game");
		string ui = File.ReadAllText(Path.Combine(root, "GameUi.cs"));
		string opening = ui[ui.IndexOf("// THE OPENING.", StringComparison.Ordinal)..ui.IndexOf("if (Engine_UiWorldMapPicture.Open)", StringComparison.Ordinal)];
		AssertThat(opening).NotContains("OpenWorldMapFull");
		AssertThat(opening).NotContains("OpenMap");
	}

	[TestCase]
	public void RegionRowsAreTheGamesOwnPages()
	{
		try
		{
			var folder = new Engine_UiExpandableMenu.Item("Regions", "x") { EventType = 301 };
			var region = new Engine_UiExpandableMenu.Item("a", "x") { EventType = 41, IdLow = 999, Parent = folder };
			folder.Children.Add(region);
			Engine_UiWorldMapPicture.Reset();
			AssertThat(Engine_UiWorldMapPicture.PreviewStanding(region)).IsFalse();
			AssertThat(Engine_UiWorldMapPicture.PreviewStanding(folder)).IsFalse();
			AssertThat(Engine_UiWorldMapPicture.Active(region).Count).IsEqual(0);
			AssertThat(Engine_UiWorldMapPicture.Active(folder).Count).IsEqual(0);
		}
		finally
		{
			Engine_UiWorldMapPicture.Reset();
		}
	}

	[TestCase]
	public void AModIconIsResolvedFromTheModThatNamedItAndTheLimitIsStated()
	{
		AssertThat(Engine_UiWorldMapPicture.ModIconOf("mod:Alpha|icons/a.png")).IsEqual(("Alpha", "icons/a.png"));
		AssertThat(Engine_UiWorldMapPicture.ModIconOf("icons/a.png")).IsNull();
		AssertThat(Engine_UiWorldMapPicture.ModIconLimit).IsEqual(256);
	}

	// A MOD'S OVERLAY --------------------------------------------------------------------------

	private static Engine_UiWorldMapPicture.MapData Overlay(string json, List<string>? said = null) =>
		Engine_UiWorldMapPicture.Overlay(Data(), json, "mod", said is null ? null : said.Add);

	[TestCase]
	public void AModReplacesARegionByIdFieldByField()
	{
		var said = new List<string>();
		Engine_UiWorldMapPicture.MapData merged = Overlay(
			"""{ "regions": [ { "id": "oakfield", "label": "New Oakfield", "x": 100, "y": 200, "icon": "icons/o.png" } ] }""", said);
		AssertThat(said.Count).IsEqual(0);
		AssertThat(merged.Regions.Count).IsEqual(3);
		Engine_UiWorldMapPicture.Region region = merged.Regions[merged.IndexOf("oakfield")];
		AssertThat(region.Label).IsEqual("New Oakfield");
		AssertThat(region.Design).IsEqual(new Vector2(100f, 200f));
		AssertThat(region.IconPath).IsEqual("mod:mod|icons/o.png");

		Engine_UiWorldMapPicture.MapData labelOnly = Overlay("""{ "regions": [ { "id": "bowerstone_market", "label": "Market" } ] }""");
		Engine_UiWorldMapPicture.Region kept = labelOnly.Regions[labelOnly.IndexOf("bowerstone_market")];
		AssertThat(kept.Label).IsEqual("Market");
		AssertThat(kept.Design).IsEqual(new Vector2(800f, 400f));
		AssertThat(kept.Icon).IsEqual("icons/m.png");
	}

	[TestCase]
	public void AModAddsARegionOnTheMapOrInTheDock()
	{
		Engine_UiWorldMapPicture.MapData merged = Overlay("""
			{ "regions": [ { "id": "new_land", "label": "New Land", "x": 10, "y": 20 },
			               { "id": "new_pack", "label": "New Pack", "dock": true } ] }
			""");
		AssertThat(merged.Regions.Count).IsEqual(5);
		AssertThat(merged.Regions[merged.IndexOf("new_land")].Dock).IsFalse();
		AssertThat(merged.Regions[merged.IndexOf("new_pack")].Dock).IsTrue();
		AssertThat(merged.Size).IsEqual(Data().Size);
	}

	[TestCase]
	public void AModsInvalidEntriesAreSkippedAndTheRestApplies()
	{
		var said = new List<string>();
		Engine_UiWorldMapPicture.MapData merged = Overlay("""
			{ "size": [1, 1], "regions": [
			  { "label": "No id", "x": 1, "y": 1 },
			  { "id": "no_place", "label": "Nowhere" },
			  { "id": "off_map", "x": 99999, "y": 5 },
			  { "id": "oakfield", "icon": "../escape.png" },
			  { "id": "oakfield", "icon": "notapicture.txt" },
			  { "id": "bowerstone_market", "x": -4, "y": 5 },
			  { "id": "fine", "label": "Fine", "x": 5, "y": 5 } ] }
			""", said);
		AssertThat(said.Count).IsEqual(6);
		AssertThat(merged.Regions.Count).IsEqual(4);
		AssertThat(merged.IndexOf("fine")).IsGreaterEqual(0);
		AssertThat(merged.Size).IsEqual(Data().Size);
		AssertThat(merged.Regions[merged.IndexOf("oakfield")].Icon).IsEqual(string.Empty);
	}

	[TestCase]
	public void AModThatIsNotAMapFileChangesNothing()
	{
		var said = new List<string>();
		AssertThat(Overlay("not json", said).Regions.Count).IsEqual(3);
		AssertThat(Overlay("[1]", said).Regions.Count).IsEqual(3);
		AssertThat(Overlay("""{ "regions": 4 }""", said).Regions.Count).IsEqual(3);
		AssertThat(said.Count).IsEqual(3);
	}

	[TestCase]
	public void ALaterModOverTheFirstWins()
	{
		Engine_UiWorldMapPicture.MapData first = Overlay("""{ "regions": [ { "id": "oakfield", "label": "One" } ] }""");
		Engine_UiWorldMapPicture.MapData second = Engine_UiWorldMapPicture.Overlay(
			first, """{ "regions": [ { "id": "oakfield", "label": "Two" } ] }""", "second");
		AssertThat(second.Regions[second.IndexOf("oakfield")].Label).IsEqual("Two");
	}

	[TestCase]
	public void TheOpeningSettingIsGone()
	{
		AssertThat(Refii.Launcher.Core.RuntimeCVarSet.TryGet("world_map_picture_first", out _)).IsFalse();
		AssertThat(Engine_UiGameplayOptions.PageRows().Any(row => row.Key == "world_map_picture_first")).IsFalse();
	}
}
