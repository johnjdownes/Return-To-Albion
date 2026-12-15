namespace Refii.Tests.Ui;

using System.Collections.Generic;
using System.IO;
using Godot;
using GdUnit4;
using Refii.Text;
using Refii.Titles.Fable2;
using Refii.Ui;
using static GdUnit4.Assertions;

/// <summary>
/// The picture world map's pure rules (Engine_UiWorldMapPicture, Engine_UiWorldMapCard,
/// Engine_UiWorldMapGlyphs): the data file, the placement of design units into the page, the hit test, the
/// pad's jump to the nearest marker, the binding of the guest's region rows to the markers, the page turn, the
/// card read from the guest's own page statement, and the words in every language. No Godot object is made.
/// </summary>
[TestSuite]
public sealed class WorldMapPictureTests
{
	private const string Json = """
		{ "size": [1600, 1100],
		  "regions": [
		    { "id": "bowerstone_market", "label": "Bowerstone Market", "x": 800, "y": 400 },
		    { "id": "rookridge", "label": "Rookridge", "x": 1000, "y": 400 },
		    { "id": "oakfield", "label": "Oakfield", "x": 800, "y": 700 } ],
		  "roads": [ ["a", "b"] ] }
		""";

	private static Engine_UiWorldMapPicture.MapData Data() => Engine_UiWorldMapPicture.Parse(Json)!;

	private static Engine_UiModel.GuiNativeCall Call(params string[] arguments)
	{
		var list = new List<Engine_UiModel.GuiNativeArgument>();
		foreach (string argument in arguments)
		{
			list.Add(new Engine_UiModel.GuiNativeArgument(Engine_UiModel.GuiNativeArgumentKind.String, argument));
		}

		return new Engine_UiModel.GuiNativeCall("@PageFill", list);
	}

	private static Engine_UiExpandableMenu.Item Row(string name, string tag, int id, bool ghosted = false)
	{
		var folder = new Engine_UiExpandableMenu.Item("Regions", "GUI_SCREEN_WORLD_MAP_REGIONS") { EventType = 301 };
		return new Engine_UiExpandableMenu.Item(name, tag)
		{
			EventType = 41, IdLow = id & 0xFFFF, IdHigh = id >> 16, Parent = folder, Ghosted = ghosted,
		};
	}

	// ---- the data ----------------------------------------------------------------------------

	[TestCase]
	public void TheDataFileIsParsedAndItsExtraKeysAreLeftAlone()
	{
		Engine_UiWorldMapPicture.MapData data = Data();
		AssertThat(data.Size).IsEqual(new Vector2(1600f, 1100f));
		AssertThat(data.Regions.Count).IsEqual(3);
		AssertThat(data.Regions[1].Id).IsEqual("rookridge");
		AssertThat(data.Regions[1].Design).IsEqual(new Vector2(1000f, 400f));
		AssertThat(data.IndexOf("oakfield")).IsEqual(2);
		AssertThat(data.IndexOf("nowhere")).IsEqual(-1);
	}

	[TestCase]
	public void ADataFileThatIsNotAMapIsRefused()
	{
		AssertThat(Engine_UiWorldMapPicture.Parse("not json")).IsNull();
		AssertThat(Engine_UiWorldMapPicture.Parse("{}")).IsNull();
		AssertThat(Engine_UiWorldMapPicture.Parse("{\"size\":[0,10],\"regions\":[{\"id\":\"a\",\"x\":1,\"y\":1}]}")).IsNull();
		AssertThat(Engine_UiWorldMapPicture.Parse("{\"size\":[10,10],\"regions\":[]}")).IsNull();
		AssertThat(Engine_UiWorldMapPicture.Parse("{\"size\":[10,10],\"regions\":[{\"id\":\"a\"}]}")).IsNull();
	}

	[TestCase]
	public void TheShippedMapHoldsAllThirteenRegionsInsideItsArt()
	{
		string json = RepoSourceHelper.ReadRepoFile("Godot/assets/ui/worldmap/albion.json");
		Engine_UiWorldMapPicture.MapData data = Engine_UiWorldMapPicture.Parse(json)!;
		AssertThat(data).IsNotNull();
		AssertThat(data.Regions.Count).IsEqual(13);
		foreach (Engine_UiWorldMapPicture.Region region in data.Regions)
		{
			AssertThat(region.Design.X > 0f && region.Design.X < data.Size.X).OverrideFailureMessage(region.Id).IsTrue();
			AssertThat(region.Design.Y > 0f && region.Design.Y < data.Size.Y).OverrideFailureMessage(region.Id).IsTrue();

			// Each region is known by its own id, its label and its tag form.
			AssertThat(Engine_UiWorldMapPicture.IdFor(data, region.Id)).IsEqual(region.Id);
			AssertThat(Engine_UiWorldMapPicture.IdFor(data, region.Label)).IsEqual(region.Id);
			AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_" + region.Id.ToUpperInvariant())).IsEqual(region.Id);
		}
	}

	// ---- placement ---------------------------------------------------------------------------

	[TestCase]
	public void DesignUnitsScaleIntoThePageWithYTurnedUp()
	{
		var design = new Vector2(1600f, 1100f);
		Rect2 rect = Engine_UiWorldMapPicture.Fit(new Vector2(10f, 20f), 480f, design);
		AssertThat(rect.Size.X).IsEqual(480f);
		AssertThat(Mathf.IsEqualApprox(rect.Size.Y, 330f)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(rect.GetCenter().X, 10f)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(rect.GetCenter().Y, 20f)).IsTrue();

		// Top-left of the art is the top-left of the rect: x at its left, y (down 0) at its top (largest y up).
		Vector2 topLeft = Engine_UiWorldMapPicture.Place(rect, design, Vector2.Zero);
		AssertThat(Mathf.IsEqualApprox(topLeft.X, rect.Position.X)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(topLeft.Y, rect.End.Y)).IsTrue();
		Vector2 bottomRight = Engine_UiWorldMapPicture.Place(rect, design, design);
		AssertThat(Mathf.IsEqualApprox(bottomRight.X, rect.End.X)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(bottomRight.Y, rect.Position.Y)).IsTrue();

		// And back again.
		Vector2 there = Engine_UiWorldMapPicture.Place(rect, design, new Vector2(400f, 275f));
		Vector2 back = Engine_UiWorldMapPicture.ToDesign(rect, design, there);
		AssertThat(Mathf.IsEqualApprox(back.X, 400f)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(back.Y, 275f)).IsTrue();
	}

	[TestCase]
	public void AMarkerIsHitWithinItsRadiusAndTheNearestWins()
	{
		var placed = new List<Vector2> { new(0f, 0f), new(20f, 0f), new(100f, 100f) };
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, new Vector2(2f, 0f), 13f)).IsEqual(0);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, new Vector2(12f, 0f), 13f)).IsEqual(1);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, new Vector2(50f, 50f), 13f)).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, new Vector2(100f, 112f), 13f)).IsEqual(2);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(new List<Vector2>(), Vector2.Zero, 13f)).IsEqual(-1);
	}

	[TestCase]
	public void TheCardStaysInsideThePageWhateverMarkerItHangsFrom()
	{
		var page = new Rect2(-100f, -80f, 200f, 160f);
		var card = new Vector2(90f, 50f);
		foreach (Vector2 marker in new[]
		{
			new Vector2(0f, 0f), new Vector2(-95f, -75f), new Vector2(95f, 75f), new Vector2(95f, -75f),
			new Vector2(-95f, 75f),
		})
		{
			Vector2 origin = Engine_UiWorldMapPicture.CardOrigin(page, marker, card, 14f);
			AssertThat(origin.X >= page.Position.X - 0.001f && origin.X + card.X <= page.End.X + 0.001f)
				.OverrideFailureMessage($"x for {marker}").IsTrue();
			AssertThat(origin.Y <= page.End.Y + 0.001f && origin.Y - card.Y >= page.Position.Y - 0.001f)
				.OverrideFailureMessage($"y for {marker}").IsTrue();
		}

		// Room at the right and above: right of the marker and above it.
		Vector2 roomy = Engine_UiWorldMapPicture.CardOrigin(page, new Vector2(-50f, -50f), card, 14f);
		AssertThat(roomy.X > -50f).IsTrue();
		AssertThat(roomy.Y - card.Y > -50f).IsTrue();

		// At the right edge it flips to the left of the marker.
		Vector2 flipped = Engine_UiWorldMapPicture.CardOrigin(page, new Vector2(90f, 0f), card, 14f);
		AssertThat(flipped.X + card.X < 90f).IsTrue();

		// A card larger than the page takes the page's top-left.
		Vector2 huge = Engine_UiWorldMapPicture.CardOrigin(page, Vector2.Zero, new Vector2(500f, 500f), 14f);
		AssertThat(huge).IsEqual(new Vector2(page.Position.X, page.End.Y));
	}

	// ---- the pad ------------------------------------------------------------------------------

	[TestCase]
	public void ThePadJumpsToTheNearestMarkerInItsDirection()
	{
		// A cross of four neighbours around marker 0 (design units, y down), one far off to the right.
		var design = new List<Vector2>
		{
			new(100f, 100f),   // 0: centre
			new(200f, 100f),   // 1: right
			new(0f, 100f),     // 2: left
			new(100f, 0f),     // 3: up
			new(100f, 220f),   // 4: down
			new(500f, 100f),   // 5: far right
		};
		var all = new List<bool> { true, true, true, true, true, true };
		AssertThat(Engine_UiWorldMapPicture.Nearest(design, all, 0, new Vector2(1f, 0f))).IsEqual(1);
		AssertThat(Engine_UiWorldMapPicture.Nearest(design, all, 0, new Vector2(-1f, 0f))).IsEqual(2);
		AssertThat(Engine_UiWorldMapPicture.Nearest(design, all, 0, new Vector2(0f, -1f))).IsEqual(3);
		AssertThat(Engine_UiWorldMapPicture.Nearest(design, all, 0, new Vector2(0f, 1f))).IsEqual(4);
		AssertThat(Engine_UiWorldMapPicture.Nearest(design, all, 1, new Vector2(1f, 0f))).IsEqual(5);

		// Nothing beyond the last: no jump, so the caller may turn the page instead.
		AssertThat(Engine_UiWorldMapPicture.Nearest(design, all, 5, new Vector2(1f, 0f))).IsEqual(-1);

		// A marker with no row is not a place to land.
		var noRight = new List<bool> { true, false, true, true, true, true };
		AssertThat(Engine_UiWorldMapPicture.Nearest(design, noRight, 0, new Vector2(1f, 0f))).IsEqual(5);

		// A straight neighbour beats a nearer one off to the side.
		var side = new List<Vector2> { new(0f, 0f), new(40f, 70f), new(100f, 0f) };
		AssertThat(Engine_UiWorldMapPicture.Nearest(side, new List<bool> { true, true, true }, 0, new Vector2(1f, 0f)))
			.IsEqual(2);

		// A diagonal push goes to the diagonal neighbour.
		var diagonal = new List<Vector2> { new(0f, 0f), new(100f, 100f), new(100f, 0f) };
		AssertThat(Engine_UiWorldMapPicture.Nearest(diagonal, new List<bool> { true, true, true }, 0, new Vector2(1f, 1f)))
			.IsEqual(1);

		// No push, or no start: nothing.
		AssertThat(Engine_UiWorldMapPicture.Nearest(design, all, 0, Vector2.Zero)).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.Nearest(design, all, -1, new Vector2(1f, 0f))).IsEqual(-1);
	}

	[TestCase]
	public void AHeldPushStepsOnceThenRepeats()
	{
		var stepper = new Engine_UiWorldMapPicture.Stepper();
		AssertThat(stepper.Step(0, 0, 0.016f)).IsFalse();
		AssertThat(stepper.Step(1, 0, 0.016f)).IsTrue();

		// Held: nothing until the first repeat, then one every repeat.
		float held = 0f;
		int steps = 0;
		for (int frame = 0; frame < 120; ++frame)
		{
			held += 0.016f;
			if (stepper.Step(1, 0, 0.016f))
			{
				++steps;
			}
		}

		AssertThat(held).IsGreater(1.9f);
		AssertThat(steps).IsBetween(7, 9);

		// A change of push is a step at once; letting go re-arms it.
		AssertThat(stepper.Step(0, 1, 0.016f)).IsTrue();
		AssertThat(stepper.Step(0, 0, 0.016f)).IsFalse();
		AssertThat(stepper.Step(0, 1, 0.016f)).IsTrue();
	}

	// ---- the region rows ----------------------------------------------------------------------

	[TestCase]
	public void ATagALabelOrALevelKeyNamesItsRegion()
	{
		Engine_UiWorldMapPicture.MapData data = Engine_UiWorldMapPicture.Parse(
			RepoSourceHelper.ReadRepoFile("Godot/assets/ui/worldmap/albion.json"))!;
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_BOWERSTONE_MARKET")).IsEqual("bowerstone_market");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Bowerstone Market")).IsEqual("bowerstone_market");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "BWSMarket")).IsEqual("bowerstone_market");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_BOWER_LAKE")).IsEqual("bower_lake");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Fairfax")).IsEqual("fairfax_castle");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_LEVEL_TATTERED_SPIRE")).IsEqual("tattered_spire");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "BWSSlums")).IsEqual("bowerstone_old_town");

		// A longer tag that holds a region's name still names it; a cave and nonsense name none.
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_WRAITHMARSH_NAME")).IsEqual("wraithmarsh");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Caves\\GargoylesCave")).IsNull();
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "_no tag_")).IsNull();
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, string.Empty)).IsNull();
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, null)).IsNull();

		AssertThat(Engine_UiWorldMapPicture.HereId(data, "Caves\\GargoylesCave", "Rookridge")).IsEqual("rookridge");
		AssertThat(Engine_UiWorldMapPicture.HereId(data, "Caves\\GargoylesCave", "Gargoyles Cave")).IsNull();
	}

	[TestCase]
	public void TheGuestsRegionRowsAreBoundAndTheLeftOversAreSaid()
	{
		Engine_UiWorldMapPicture.MapData data = Data();
		var rows = new List<Engine_UiExpandableMenu.Item>
		{
			Row("a", "TEXT_REGION_BOWERSTONE_MARKET", 999),
			Row("b", "TEXT_REGION_ROOKRIDGE", 1000),
			Row("c", "TEXT_REGION_SOMEWHERE_NEW", 1001),
			Row("d", "TEXT_REGION_ROOKRIDGE", 1002),
		};

		// A row of another kind is not a region.
		rows.Add(new Engine_UiExpandableMenu.Item("quest", "QUEST") { EventType = 42 });

		Engine_UiWorldMapPicture.Binding binding = Engine_UiWorldMapPicture.Bind(data, rows, null);
		AssertThat(binding.Rows.Count).IsEqual(2);
		AssertThat(binding.Rows["bowerstone_market"]).IsSame(rows[0]);
		AssertThat(binding.Rows["rookridge"]).IsSame(rows[1]);
		AssertThat(binding.UnmatchedRows.Count).IsEqual(2);
		AssertThat(binding.UnmatchedIds.Count).IsEqual(1);
		AssertThat(binding.UnmatchedIds[0]).IsEqual("oakfield");
		string said = binding.Complaint();
		AssertThat(said.Contains("TEXT_REGION_SOMEWHERE_NEW")).IsTrue();
		AssertThat(said.Contains("oakfield")).IsTrue();

		// All bound: nothing to say.
		var whole = new List<Engine_UiExpandableMenu.Item>
		{
			Row("a", "x", 999), Row("b", "y", 1000), Row("c", "z", 1001),
		};
		whole[0].StatedLabel = "Bowerstone Market";
		whole[1].TextTag = "TEXT_REGION_ROOKRIDGE";
		string Resolve(string tag) => tag == "z" ? "Oakfield" : tag;
		AssertThat(Engine_UiWorldMapPicture.Bind(data, whole, Resolve).Complaint()).IsEqual(string.Empty);
	}

	[TestCase]
	public void TheLabelTheTagResolvesToBindsARowWhoseTagIsUnknown()
	{
		Engine_UiWorldMapPicture.MapData data = Data();
		var rows = new List<Engine_UiExpandableMenu.Item> { Row("r", "GUI_UNKNOWN_TAG", 1000) };
		Engine_UiWorldMapPicture.Binding binding = Engine_UiWorldMapPicture.Bind(
			data, rows, tag => tag == "GUI_UNKNOWN_TAG" ? "Westcliff" : tag);
		AssertThat(binding.UnmatchedRows.Count).IsEqual(1);

		Engine_UiWorldMapPicture.MapData more = Engine_UiWorldMapPicture.Parse(
			RepoSourceHelper.ReadRepoFile("Godot/assets/ui/worldmap/albion.json"))!;
		AssertThat(Engine_UiWorldMapPicture.Bind(more, rows, tag => tag == "GUI_UNKNOWN_TAG" ? "Westcliff" : tag)
			.Rows.ContainsKey("westcliff")).IsTrue();
	}

	// ---- the page -----------------------------------------------------------------------------

	[TestCase]
	public void ThePictureIsTheFirstPageOfARegionRowAndOnlyOfOne()
	{
		Engine_UiWorldMapPicture.Reset();
		Engine_UiExpandableMenu.Item region = Row("Oakfield", "x", 1002);
		var quest = new Engine_UiExpandableMenu.Item("Quest", "q") { EventType = 42 };

		AssertThat(Engine_UiWorldMapPicture.Standing(region)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.Standing(quest)).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.Standing(null)).IsFalse();

		IReadOnlyDictionary<string, bool> active = Engine_UiWorldMapPicture.Active(region);
		AssertThat(active["Foreground.Book.Pages.Page1"]).IsFalse();
		AssertThat(active["Foreground.Book.Pages.Page2"]).IsTrue();
		AssertThat(active["Foreground.Book.Pages.Page2.Contents.Bowerstone"]).IsFalse();
		AssertThat(active["Foreground.Book.Pages.Page2.Contents.Legend.KeyName13"]).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.Active(quest).Count).IsEqual(0);

		// The turn on puts the picture down and gives the readout back; the turn back picks it up.
		Engine_UiWorldMapPicture.LeavePicture();
		AssertThat(Engine_UiWorldMapPicture.Standing(region)).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.Active(region).Count).IsEqual(0);
		AssertThat(Engine_UiWorldMapPicture.CanTurn).IsFalse();
		Engine_UiWorldMapPicture.Tick(0.6f);
		AssertThat(Engine_UiWorldMapPicture.CanTurn).IsTrue();
		Engine_UiWorldMapPicture.ReturnToPicture();
		AssertThat(Engine_UiWorldMapPicture.Standing(region)).IsTrue();

		// Leaving the screen opens the next visit on the picture.
		Engine_UiWorldMapPicture.LeavePicture();
		Engine_UiWorldMapPicture.Reset();
		AssertThat(Engine_UiWorldMapPicture.Standing(region)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.CanTurn).IsTrue();
	}

	// ---- the card -----------------------------------------------------------------------------

	private const string Page1 = "Foreground.Book.Pages.Page1.Contents.";

	private static void StateRegion(int id, params string[] writes)
	{
		var arguments = new List<string> { "23", "row.region", id.ToString(System.Globalization.CultureInfo.InvariantCulture) };
		arguments.AddRange(writes);
		Engine_UiPageFills.Filled(Call(arguments.ToArray()));
	}

	[TestCase]
	public void TheGuestsRegionPageIsReadAsCountsStarsAndTravel()
	{
		Engine_UiPageFills.Reset();
		StateRegion(1002,
			"text", Page1 + "PageTitle", "Oakfield",
			"slide", Page1 + "Text.StarRating", "3",
			"text", Page1 + "Text.BuildingsOwned", "4",
			"text", Page1 + "Text.SilverKeys", "5/12",
			"text", Page1 + "Text.Gargoyles", "Gargoyles 10 / 10",
			"text", Page1 + "Text.ChestsFound", "7",
			"text", Page1 + "Text.ChestsTotal", "9",
			"text", Page1 + "Text.DigSpots", "0/0",
			"text", Page1 + "Text.Dive", "2/3",
			"text", Page1 + "Text.Merchants", "Bob",
			"shown", Page1 + "AButton", "1");

		Engine_UiWorldMapCard.Statement statement = Engine_UiWorldMapCard.Read(Engine_UiPageFills.ForRow(23, "row.region", 1002)!);
		AssertThat(statement.Name).IsEqual("Oakfield");
		AssertThat(statement.Stars).IsEqual(3);
		AssertThat(statement.Buildings!.Value).IsEqual(4);
		AssertThat(statement.TravelShown).IsTrue();
		AssertThat(statement.Collectibles.Count).IsEqual(5);

		// Only what is still to find is shown: the finished gargoyles and the empty dig spots are not.
		List<Engine_UiWorldMapCard.Count> left = Engine_UiWorldMapCard.Unfinished(statement.Collectibles);
		AssertThat(left.Count).IsEqual(3);
		AssertThat(left[0]).IsEqual(new Engine_UiWorldMapCard.Count(Engine_UiWorldMapCard.Field.SilverKeys, 5, 12));
		AssertThat(left[1]).IsEqual(new Engine_UiWorldMapCard.Count(Engine_UiWorldMapCard.Field.Chests, 7, 9));
		AssertThat(left[2]).IsEqual(new Engine_UiWorldMapCard.Count(Engine_UiWorldMapCard.Field.DiveSpots, 2, 3));
		Engine_UiPageFills.Reset();
	}

	[TestCase]
	public void ThePageElementsAreRecognisedByTheWordsInTheirNames()
	{
		AssertThat(Engine_UiWorldMapCard.Classify(Page1 + "PageTitle")).IsEqual(Engine_UiWorldMapCard.Field.Name);
		AssertThat(Engine_UiWorldMapCard.Classify(Page1 + "Text.Silver Keys Value")).IsEqual(Engine_UiWorldMapCard.Field.SilverKeys);
		AssertThat(Engine_UiWorldMapCard.Classify(Page1 + "Gargoyles.Value")).IsEqual(Engine_UiWorldMapCard.Field.Gargoyles);
		AssertThat(Engine_UiWorldMapCard.Classify(Page1 + "Text.Chests")).IsEqual(Engine_UiWorldMapCard.Field.Chests);
		AssertThat(Engine_UiWorldMapCard.Classify(Page1 + "Text.DigSpots")).IsEqual(Engine_UiWorldMapCard.Field.DigSpots);
		AssertThat(Engine_UiWorldMapCard.Classify(Page1 + "Text.DiveSpots")).IsEqual(Engine_UiWorldMapCard.Field.DiveSpots);
		AssertThat(Engine_UiWorldMapCard.Classify(Page1 + "Text.Buildings Owned")).IsEqual(Engine_UiWorldMapCard.Field.Buildings);
		AssertThat(Engine_UiWorldMapCard.Classify(Page1 + "Merchants.List")).IsEqual(Engine_UiWorldMapCard.Field.None);
		AssertThat(Engine_UiWorldMapCard.Classify("Nothing")).IsEqual(Engine_UiWorldMapCard.Field.None);

		AssertThat(string.Join(",", Engine_UiWorldMapCard.Numbers("5/12"))).IsEqual("5,12");
		AssertThat(string.Join(",", Engine_UiWorldMapCard.Numbers("Keys 3 of 10!"))).IsEqual("3,10");
		AssertThat(Engine_UiWorldMapCard.Numbers("none").Count).IsEqual(0);
	}

	[TestCase]
	public void TheLastStatementPerRegionIsKeptSoGoingBackIsInstant()
	{
		Engine_UiPageFills.Reset();
		Engine_UiWorldMapCard.Forget();
		Engine_UiExpandableMenu.Item oakfield = Row("Oakfield", "x", 1002);
		Engine_UiExpandableMenu.Item rook = Row("Rookridge", "y", 1001);

		AssertThat(Engine_UiWorldMapCard.Last(3)).IsNull();
		StateRegion(1002, "text", Page1 + "PageTitle", "Oakfield", "text", Page1 + "Text.Chests", "1/4");
		Engine_UiWorldMapCard.Remember(oakfield);
		StateRegion(1001, "text", Page1 + "PageTitle", "Rookridge", "text", Page1 + "Text.Chests", "2/2");
		Engine_UiWorldMapCard.Remember(rook);

		// Both stand: the first is still there while the guest's single statement is the second's.
		AssertThat(Engine_UiWorldMapCard.Last(3)!.Name).IsEqual("Oakfield");
		AssertThat(Engine_UiWorldMapCard.Last(2)!.Name).IsEqual("Rookridge");

		// A row the guest has not stated yet keeps nothing and takes nothing.
		Engine_UiWorldMapCard.Remember(Row("Westcliff", "w", 1005));
		AssertThat(Engine_UiWorldMapCard.Last(6)).IsNull();

		Engine_UiWorldMapCard.Forget();
		AssertThat(Engine_UiWorldMapCard.Last(3)).IsNull();
		Engine_UiPageFills.Reset();
	}

	/// <summary>Words that show their key and arguments, so the lines can be read without the tables.</summary>
	private static string Said(string key, params object[] args) =>
		args.Length == 0 ? key : key + ":" + string.Join(",", args);

	[TestCase]
	public void TheCardSaysWhatTheGuestStatedAndOnlyWhatIsUnfinished()
	{
		var statement = new Engine_UiWorldMapCard.Statement(
			"Oakfield", 3, 4,
			new List<Engine_UiWorldMapCard.Count>
			{
				new(Engine_UiWorldMapCard.Field.SilverKeys, 5, 12),
				new(Engine_UiWorldMapCard.Field.Gargoyles, 10, 10),
				new(Engine_UiWorldMapCard.Field.Chests, 0, 0),
			},
			true);
		List<string> lines = Engine_UiWorldMapCard.Lines("row name", statement, true, false, "REASON", Said);
		AssertThat(string.Join("|", lines)).IsEqual(
			"Oakfield|REFII_WORLDMAP_ECONOMY:3|REFII_WORLDMAP_BUILDINGS:4|REFII_WORLDMAP_SILVER_KEYS:5,12|REFII_WORLDMAP_TRAVEL");

		// Where the hero stands.
		lines = Engine_UiWorldMapCard.Lines("row name", statement, true, true, "REASON", Said);
		AssertThat(lines[1]).IsEqual("REFII_WORLDMAP_HERE");

		// No statement yet: the row's own name and the travel line.
		lines = Engine_UiWorldMapCard.Lines("row name", null, true, false, "REASON", Said);
		AssertThat(string.Join("|", lines)).IsEqual("row name|REFII_WORLDMAP_TRAVEL");
	}

	[TestCase]
	public void TheTravelLineIsTheGamesOwnReasonWhenTheGuestWillNotTravel()
	{
		var refused = new Engine_UiWorldMapCard.Statement(
			"Oakfield", 0, null, new List<Engine_UiWorldMapCard.Count>(), false);
		List<string> lines = Engine_UiWorldMapCard.Lines("Oakfield", refused, true, false, "Cannot fast travel", Said);
		AssertThat(lines[^1]).IsEqual("Cannot fast travel");
		AssertThat(lines.Contains("REFII_WORLDMAP_TRAVEL")).IsFalse();

		// The A-button not shown is read from the fill.
		Engine_UiPageFills.Reset();
		StateRegion(1002, "text", Page1 + "PageTitle", "Oakfield", "shown", Page1 + "AButton", "0");
		AssertThat(Engine_UiWorldMapCard.Read(Engine_UiPageFills.ForRow(23, "row.region", 1002)!).TravelShown).IsFalse();
		Engine_UiPageFills.Reset();
	}

	[TestCase]
	public void ARegionNotYetVisitedIsOnlyItsNameAndThat()
	{
		List<string> lines = Engine_UiWorldMapCard.Lines(
			"Wraithmarsh", new Engine_UiWorldMapCard.Statement("x", 2, 1, new List<Engine_UiWorldMapCard.Count>(), true),
			false, false, "REASON", Said);
		AssertThat(string.Join("|", lines)).IsEqual("Wraithmarsh|REFII_WORLDMAP_NOT_VISITED");
	}

	// ---- the markers' art ---------------------------------------------------------------------

	private static (byte R, byte G, byte B, byte A) Pixel(byte[] pixels, int size, int x, int y)
	{
		int at = ((y * size) + x) * 4;
		return (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
	}

	[TestCase]
	public void TheMarkerArtIsDrawnAsTheDraftShowsIt()
	{
		int size = Engine_UiWorldMapGlyphs.Size;
		int mid = size / 2;
		foreach (Engine_UiWorldMapGlyphs.Glyph glyph in System.Enum.GetValues<Engine_UiWorldMapGlyphs.Glyph>())
		{
			byte[] pixels = Engine_UiWorldMapGlyphs.Render(glyph);
			AssertThat(pixels.Length).IsEqual(size * size * 4);

			// Every glyph is clear in its corners and draws something.
			AssertThat(Pixel(pixels, size, 0, 0).A).IsEqual((byte)0);
			bool any = false;
			for (int i = 3; i < pixels.Length; i += 4)
			{
				any |= pixels[i] > 0;
			}

			AssertThat(any).OverrideFailureMessage(glyph.ToString()).IsTrue();
		}

		// The seal's heart is the pale gold dot on red; its body (between the dot and the inner ring) is red.
		byte[] seal = Engine_UiWorldMapGlyphs.Render(Engine_UiWorldMapGlyphs.Glyph.Seal);
		var centre = Pixel(seal, size, mid, mid);
		AssertThat(centre.A).IsEqual((byte)255);
		AssertThat(centre.R > 200 && centre.G > 160).IsTrue();
		float perPixel = 2f * Engine_UiWorldMapGlyphs.ExtentOf(Engine_UiWorldMapGlyphs.Glyph.Seal) / size;
		var body = Pixel(seal, size, mid + Mathf.RoundToInt(7.5f / perPixel), mid);
		AssertThat(body.R > body.G + 50).IsTrue();
		AssertThat(body.A).IsEqual((byte)255);

		// The faded ring is soft: translucent inside, dashed at its edge.
		byte[] faded = Engine_UiWorldMapGlyphs.Render(Engine_UiWorldMapGlyphs.Glyph.Faded);
		byte fadedAlpha = Pixel(faded, size, mid, mid).A;
		AssertThat(fadedAlpha > 150 && fadedAlpha < 255).IsTrue();

		// The here ring is hollow and gold.
		byte[] here = Engine_UiWorldMapGlyphs.Render(Engine_UiWorldMapGlyphs.Glyph.Here);
		AssertThat(Pixel(here, size, mid, mid).A).IsEqual((byte)0);
		int ringAt = mid + Mathf.RoundToInt(27f / perPixel);
		AssertThat(Pixel(here, size, ringAt, mid).A > 200).IsTrue();

		// A badge is its colour with a cream mark, on a smaller extent.
		AssertThat(Engine_UiWorldMapGlyphs.IsBadge(Engine_UiWorldMapGlyphs.Glyph.BadgeQuest)).IsTrue();
		AssertThat(Engine_UiWorldMapGlyphs.IsBadge(Engine_UiWorldMapGlyphs.Glyph.Seal)).IsFalse();
		AssertThat(Engine_UiWorldMapGlyphs.ExtentOf(Engine_UiWorldMapGlyphs.Glyph.BadgeKey)).IsLess(
			Engine_UiWorldMapGlyphs.ExtentOf(Engine_UiWorldMapGlyphs.Glyph.Seal));
	}

	// ---- the words ----------------------------------------------------------------------------

	[TestCase]
	public void TheCardsWordsAreSaidInEveryLanguage()
	{
		string[] withTwo =
		{
			"REFII_WORLDMAP_SILVER_KEYS", "REFII_WORLDMAP_GARGOYLES", "REFII_WORLDMAP_CHESTS",
			"REFII_WORLDMAP_DIG_SPOTS", "REFII_WORLDMAP_DIVE_SPOTS",
		};
		string[] withOne = { "REFII_WORLDMAP_ECONOMY", "REFII_WORLDMAP_BUILDINGS" };
		string[] plain =
		{
			"REFII_WORLDMAP_TRAVEL", "REFII_WORLDMAP_CANNOT_TRAVEL", "REFII_WORLDMAP_NOT_VISITED",
			"REFII_WORLDMAP_HERE",
		};
		foreach (string key in withTwo)
		{
			AssertCulture(key, "{0}", "{1}");
		}

		foreach (string key in withOne)
		{
			AssertCulture(key, "{0}");
		}

		foreach (string key in plain)
		{
			AssertCulture(key);
		}
	}

	private static void AssertCulture(string key, params string[] placeholders)
	{
		AssertThat(Engine_OwnWords.Shared.Has(key)).OverrideFailureMessage(key).IsTrue();
		string english = Engine_OwnWords.Shared.Get(key, "en-uk") ?? string.Empty;
		foreach (string culture in Engine_OwnWords.Cultures)
		{
			string? line = Engine_OwnWords.Shared.Get(key, culture);
			AssertThat(string.IsNullOrWhiteSpace(line)).OverrideFailureMessage($"{key} {culture}").IsFalse();
			foreach (string placeholder in placeholders)
			{
				AssertThat(line!.Contains(placeholder)).OverrideFailureMessage($"{key} {culture} lacks {placeholder}").IsTrue();
			}

			// Most lines differ from the English; the ones that are the same word in a language are few.
			if (culture is "ja-jp" or "ko-kr" or "zh-cht" or "ru-ru")
			{
				AssertThat(line).OverrideFailureMessage($"{key} {culture} is the English").IsNotEqual(english);
			}
		}
	}

	[TestCase]
	public void NoShippedMapFileIsMissingItsSidecars()
	{
		string worldmap = Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "assets", "ui", "worldmap");
		AssertThat(File.Exists(Path.Combine(worldmap, "albion.jpg"))).IsTrue();
		AssertThat(File.Exists(Path.Combine(worldmap, "albion.jpg.import"))).IsTrue();
		AssertThat(File.ReadAllText(Path.Combine(worldmap, "albion.jpg.import"))
			.Contains("source_file=\"" + Engine_UiWorldMapPicture.MapAsset + "\"")).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.DataAsset.EndsWith("albion.json")).IsTrue();
	}
}
