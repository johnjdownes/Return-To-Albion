namespace Refii.Tests.Ui;

using System.Collections.Generic;
using System.Linq;
using Godot;
using GdUnit4;
using Refii.Text;
using Refii.Titles.Fable2;
using Refii.Ui;
using static GdUnit4.Assertions;

/// <summary>
/// The world map's stop pop-up with its Back row (Engine_UiMenuChooser), the richer card and badges, the
/// `world_map_picture_first` preference, and a mod's overlay of the map's regions. Pure rules only: no Godot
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
	public void StepsWrapOverTheOptionsAndTheBackRow()
	{
		// Three stops: rows 0..2, Back is row 3.
		AssertThat(Engine_UiMenuChooser.Move(2, 1, 3)).IsEqual(new Engine_UiMenuChooser.Step(true, 3));
		AssertThat(Engine_UiMenuChooser.Move(3, 1, 3)).IsEqual(new Engine_UiMenuChooser.Step(false, 0));
		AssertThat(Engine_UiMenuChooser.Move(0, -1, 3)).IsEqual(new Engine_UiMenuChooser.Step(true, 3));
		AssertThat(Engine_UiMenuChooser.Move(3, -1, 3)).IsEqual(new Engine_UiMenuChooser.Step(false, 2));
	}

	[TestCase]
	public void ASingleStopRegionStillHasBack()
	{
		AssertThat(Engine_UiMenuChooser.Move(0, 1, 1)).IsEqual(new Engine_UiMenuChooser.Step(true, 1));
		AssertThat(Engine_UiMenuChooser.Move(1, 1, 1)).IsEqual(new Engine_UiMenuChooser.Step(false, 0));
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

			source.Levers.Clear();
			cursor = new Engine_UiMenuChooser.Cursor();
			cursor.Route(Press(direction: -1), Box(3, 0));
			AssertThat(source.Levers.Count).IsEqual(0);
			cursor.Route(Press(accept: true), Box(3, 0));
			AssertThat(string.Join(",", source.Levers)).IsEqual("MenuBoxAnswer:0");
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
			cursor.Route(Press(direction: 1), Box(1, 0, cancelable: false));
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
	public void TheSurfaceDrawsItsOwnArtUnlessTheTitleSaysItCanDrawThePopup()
	{
		var surface = new Engine_UiMenuBoxSurface();
		AssertThat(surface.DrawsChooser).IsNull();
		AssertThat(surface.ChooserUp).IsFalse();
	}

	[TestCase]
	public void ThePanelStandsInsideThePageAndItsRowsStackWithoutOverlap()
	{
		var page = new Rect2(0f, 0f, 300f, 240f);
		Rect2 panel = Engine_UiWorldMapPicture.ChooserPanel(page, new Vector2(290f, 20f), new Vector2(120f, 130f), 14f);
		AssertThat(page.Encloses(panel)).IsTrue();
		var rects = new Rect2[Engine_UiMenuBox.MaxOptions + 1];
		Engine_UiWorldMapPicture.ChooserRows(panel, 8f, 20f, 24f, 4, rects);
		for (int i = 0; i < 4; ++i)
		{
			AssertThat(panel.Encloses(rects[i])).IsTrue();
			AssertThat(Engine_UiWorldMapPicture.ChooserRowAt(rects, 4, rects[i].GetCenter())).IsEqual(i);
			if (i > 0)
			{
				AssertThat(rects[i].End.Y <= rects[i - 1].Position.Y + 0.001f).IsTrue();
			}
		}

		AssertThat(Engine_UiWorldMapPicture.ChooserRowAt(rects, 4, new Vector2(-50f, -50f))).IsEqual(-1);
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
		Engine_UiWorldMapCard.PropertyLines(own, lines, (key, args) => key + "|" + string.Join(",", args));
		AssertThat(lines.Count).IsEqual(2);
		AssertThat(lines[0]).Contains("31,200").Contains("412");
		AssertThat(lines[0]).StartsWith("REFII_WORLDMAP_PROPERTY|4");
		AssertThat(lines[1]).StartsWith("REFII_WORLDMAP_PROPERTY_REPAIR|1");
		lines.Clear();
		Engine_UiWorldMapCard.PropertyLines(own with { NeedRepair = 0 }, lines, (key, args) => key);
		AssertThat(lines.Count).IsEqual(1);
		lines.Clear();
		Engine_UiWorldMapCard.PropertyLines(null, lines, (key, args) => key);
		Engine_UiWorldMapCard.PropertyLines(new Engine_UiWorldMapCard.PropertyTotals(0, 0, 0, 0, 0), lines, (key, args) => key);
		AssertThat(lines.Count).IsEqual(0);
	}

	[TestCase]
	public void TheNewWordsAreInEveryLanguage()
	{
		foreach (string key in new[]
		{
			"REFII_MENUBOX_BACK", "REFII_WORLDMAP_PROPERTY", "REFII_WORLDMAP_PROPERTY_REPAIR",
			"REFII_SET_WORLD_MAP_PICTURE_FIRST", "REFII_SET_WORLD_MAP_PICTURE_FIRST_DESC",
		})
		{
			AssertThat(Engine_OwnWords.Shared.Has(key)).OverrideFailureMessage(key).IsTrue();
			foreach (string culture in Engine_OwnWords.Cultures)
			{
				AssertThat(string.IsNullOrEmpty(Engine_OwnWords.Shared.Get(key, culture))).OverrideFailureMessage(key + " " + culture).IsFalse();
			}
		}
	}

	// THE PREFERENCE ---------------------------------------------------------------------------

	[TestCase]
	public void PictureNotFirstOpensOnQuestsButKeepsTheMapRow()
	{
		try
		{
			var map = new Engine_UiExpandableMenu.Item(Engine_UiWorldMapPicture.RowName, "x") { HostOnly = true };
			var other = new Engine_UiExpandableMenu.Item("Quests", "x");
			Engine_UiWorldMapPicture.SetPictureFirst(true);
			Engine_UiWorldMapPicture.Reset();
			AssertThat(Engine_UiWorldMapPicture.Preferred).IsTrue();
			AssertThat(Engine_UiWorldMapPicture.MustLeaveMapRow(map)).IsFalse();

			Engine_UiWorldMapPicture.SetPictureFirst(false);
			Engine_UiWorldMapPicture.Reset();
			AssertThat(Engine_UiWorldMapPicture.Preferred).IsFalse();
			AssertThat(Engine_UiWorldMapPicture.MustLeaveMapRow(map)).IsTrue();
			AssertThat(Engine_UiWorldMapPicture.MustLeaveMapRow(other)).IsFalse();
			// The row is still a picture row, whatever the preference.
			AssertThat(Engine_UiWorldMapPicture.Standing(map)).IsTrue();
			Engine_UiWorldMapPicture.SettleOpening();
			AssertThat(Engine_UiWorldMapPicture.MustLeaveMapRow(map)).IsFalse();
		}
		finally
		{
			Engine_UiWorldMapPicture.SetPictureFirst(true);
			Engine_UiWorldMapPicture.Reset();
		}
	}

	[TestCase]
	public void RegionRowsShowTheReadoutWhenThePictureIsNotFirstUntilAMedallionIsPicked()
	{
		try
		{
			var map = new Engine_UiExpandableMenu.Item(Engine_UiWorldMapPicture.RowName, "x") { HostOnly = true };
			var folder = new Engine_UiExpandableMenu.Item("Regions", "x") { EventType = 301 };
			var region = new Engine_UiExpandableMenu.Item("a", "x") { EventType = 41, IdLow = 999, Parent = folder };
			folder.Children.Add(region);
			Engine_UiWorldMapPicture.SetPictureFirst(false);
			Engine_UiWorldMapPicture.Reset();

			// The screen opens on Map (moved on to Quests); the Regions header and a region row are visited.
			Engine_UiWorldMapPicture.NoteRow(folder);
			Engine_UiWorldMapPicture.NoteRow(region);
			AssertThat(Engine_UiWorldMapPicture.Standing(region)).IsFalse();
			AssertThat(Engine_UiWorldMapPicture.Standing(folder)).IsTrue();

			// An explicit pick of a medallion puts the picture first for that visit.
			Engine_UiWorldMapPicture.Prefer();
			AssertThat(Engine_UiWorldMapPicture.Standing(region)).IsTrue();

			// Leaving and coming back starts from the preference again; the Map row itself prefers the picture.
			Engine_UiWorldMapPicture.Reset();
			AssertThat(Engine_UiWorldMapPicture.Standing(region)).IsFalse();
			Engine_UiWorldMapPicture.NoteRow(map);
			AssertThat(Engine_UiWorldMapPicture.Standing(region)).IsTrue();
		}
		finally
		{
			Engine_UiWorldMapPicture.SetPictureFirst(true);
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
	public void TheSettingIsDefinedForFableTwoWithMetadata()
	{
		AssertThat(Refii.Launcher.Core.RuntimeCVarSet.TryGet(Engine_UiGameplayOptions.WorldMapPictureFirstKey, out var definition)).IsTrue();
		AssertThat(definition!.DefaultValue).IsEqual("true");
		AssertThat(definition.OwnerTitle).IsEqual(Refii.Core.Engine_Title.Fable2.Folder);
		AssertThat(Refii.Launcher.Core.SettingMetadata.Label(Engine_UiGameplayOptions.WorldMapPictureFirstKey)).IsNotNull();
		AssertThat(Refii.Launcher.Core.SettingMetadata.About(Engine_UiGameplayOptions.WorldMapPictureFirstKey)).IsNotNull();
		AssertThat(Engine_UiGameplayOptions.PageRows().Any(row => row.Key == Engine_UiGameplayOptions.WorldMapPictureFirstKey)).IsTrue();
	}
}
