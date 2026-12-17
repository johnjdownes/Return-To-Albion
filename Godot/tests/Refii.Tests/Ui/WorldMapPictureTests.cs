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

	private static Engine_UiWorldMapPicture.MapData Shipped() =>
		Engine_UiWorldMapPicture.Parse(RepoSourceHelper.ReadRepoFile("Godot/assets/ui/worldmap/albion.json"))!;

	[TestCase]
	public void TheShippedMapHoldsFourteenRegionsOnTheMapAndFourListedOnly()
	{
		Engine_UiWorldMapPicture.MapData data = Shipped();
		AssertThat(data).IsNotNull();
		AssertThat(data.Size).IsEqual(new Vector2(1254f, 1007f));
		AssertThat(data.Regions.Count - data.DockCount).IsEqual(14);
		AssertThat(RepoSourceHelper.ReadRepoFile("Godot/assets/ui/worldmap/albion.json").Contains("dock_band")).IsFalse();
		AssertThat(data.Medallion).IsEqual(68f);
		AssertThat(data.Regions.Count).IsEqual(18);
		AssertThat(data.DockCount).IsEqual(4);
		foreach (string dock in new[] { "snowglobe", "cursed_skull", "tattered_spire", "colosseum" })
		{
			AssertThat(data.Regions[data.IndexOf(dock)].Dock).OverrideFailureMessage(dock).IsTrue();
		}

		foreach (Engine_UiWorldMapPicture.Region region in data.Regions)
		{
			// Each region has its icon, and a medallion on the map fits wholly inside the art.
			AssertThat(region.Icon).OverrideFailureMessage(region.Id).IsEqual("icons/" + region.Id + ".png");
			AssertThat(region.IconPath).IsEqual("res://assets/ui/worldmap/icons/" + region.Id + ".png");
			if (!region.Dock)
			{
				float half = data.Medallion * 0.5f;
				AssertThat(region.Design.X >= half && region.Design.X <= data.Size.X - half)
					.OverrideFailureMessage(region.Id).IsTrue();
				AssertThat(region.Design.Y >= half && region.Design.Y <= data.Size.Y - half)
					.OverrideFailureMessage(region.Id).IsTrue();
			}

			// Each region is known by its own id, its label and its tag form.
			AssertThat(Engine_UiWorldMapPicture.IdFor(data, region.Id)).IsEqual(region.Id);
			AssertThat(Engine_UiWorldMapPicture.IdFor(data, region.Label)).IsEqual(region.Id);
			AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_" + region.Id.ToUpperInvariant())).IsEqual(region.Id);
		}

		// The medallions on the map do not sit on one another.
		for (int i = 0; i < data.Regions.Count; ++i)
		{
			for (int j = i + 1; j < data.Regions.Count; ++j)
			{
				if (data.Regions[i].Dock || data.Regions[j].Dock)
				{
					continue;
				}

				AssertThat(data.Regions[i].Design.DistanceTo(data.Regions[j].Design) >= data.Medallion)
					.OverrideFailureMessage($"{data.Regions[i].Id} and {data.Regions[j].Id}").IsTrue();
			}
		}
	}

	[TestCase]
	public void ADockRegionNeedsNoPlaceAndAMapRegionDoes()
	{
		Engine_UiWorldMapPicture.MapData data = Engine_UiWorldMapPicture.Parse("""
			{ "size": [100, 100], "medallion": 20, "regions": [
			    { "id": "a", "x": 10, "y": 20, "icon": "icons/a.png" },
			    { "id": "b", "dock": true, "label": "Bee", "icon": "icons/b.png" } ] }
			""")!;
		AssertThat(data.Medallion).IsEqual(20f);
		AssertThat(data.Regions[0].Dock).IsFalse();
		AssertThat(data.Regions[0].Design).IsEqual(new Vector2(10f, 20f));
		AssertThat(data.Regions[1].Dock).IsTrue();
		AssertThat(data.Regions[1].Label).IsEqual("Bee");
		AssertThat(data.DockCount).IsEqual(1);

		// An on-map region without a place is not a map; a medallion that is not positive is not either.
		AssertThat(Engine_UiWorldMapPicture.Parse("{\"size\":[10,10],\"regions\":[{\"id\":\"a\"}]}")).IsNull();
		AssertThat(Engine_UiWorldMapPicture.Parse(
			"{\"size\":[10,10],\"medallion\":0,\"regions\":[{\"id\":\"a\",\"x\":1,\"y\":1}]}")).IsNull();

		// No medallion stated: the default.
		AssertThat(Data().Medallion).IsEqual(Engine_UiWorldMapPicture.DefaultMedallion);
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
	public void AMedallionIsHitWithinItsOwnDrawnRadius()
	{
		var placed = new List<Vector2> { new(0f, 0f), new(30f, 0f), new(100f, 0f) };
		var radii = new List<float> { 18f, 20f, 5f };

		// Inside its own radius, outside a neighbour's; and a miss between them.
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(-17f, 0f))).IsEqual(0);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(-19f, 0f))).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(48f, 0f))).IsEqual(1);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(52f, 0f))).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(70f, 0f))).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(103f, 0f))).IsEqual(2);

		// Where two overlap, the one the pointer is nearer to, against its own radius, wins.
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(11f, 0f))).IsEqual(0);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(14f, 0f))).IsEqual(0);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(16f, 0f))).IsEqual(1);

		// A medallion that grows is hit further out; one with no radius is never hit.
		radii[0] = 22f;
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(-19f, 0f))).IsEqual(0);
		radii[2] = 0f;
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(placed, radii, new Vector2(100f, 0f))).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.MarkerAt(new List<Vector2>(), new List<float>(), Vector2.Zero)).IsEqual(-1);
	}

	[TestCase]
	public void TheMedallionEasesToItsGrownSizeAndBackWithoutOvershoot()
	{
		float size = 1f;
		float lastLift = 0f;
		float elapsed = 0f;
		for (int frame = 0; frame < 120; ++frame)
		{
			float next = Engine_UiWorldMapPicture.Ease(size, Engine_UiWorldMapPicture.GrowTo, 1f / 60f);
			AssertThat(next >= size && next <= Engine_UiWorldMapPicture.GrowTo).IsTrue();
			size = next;
			elapsed += 1f / 60f;
			float lift = Engine_UiWorldMapPicture.Lift(size);
			AssertThat(lift >= lastLift).IsTrue();
			lastLift = lift;
			if (elapsed < Engine_UiWorldMapPicture.GrowSeconds * 0.5f)
			{
				AssertThat(size < Engine_UiWorldMapPicture.GrowTo - 0.05f).IsTrue();
			}
		}

		// It has arrived, and risen: grown, not lifted past the stated rise.
		AssertThat(size).IsEqual(Engine_UiWorldMapPicture.GrowTo);
		AssertThat(Mathf.IsEqualApprox(Engine_UiWorldMapPicture.Lift(size), Engine_UiWorldMapPicture.LiftZ)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.Lift(1f)).IsEqual(0f);

		// About nineteen twentieths of the way in its stated time, at any frame rate.
		foreach (float step in new[] { 1f / 30f, 1f / 144f })
		{
			float grown = 1f;
			for (float t = 0f; t < Engine_UiWorldMapPicture.GrowSeconds - 0.0001f; t += step)
			{
				grown = Engine_UiWorldMapPicture.Ease(grown, Engine_UiWorldMapPicture.GrowTo, step);
			}

			AssertThat((grown - 1f) / (Engine_UiWorldMapPicture.GrowTo - 1f) > 0.85f).OverrideFailureMessage($"{step}").IsTrue();
		}

		// Back down again.
		for (int frame = 0; frame < 120; ++frame)
		{
			size = Engine_UiWorldMapPicture.Ease(size, 1f, 1f / 60f);
		}

		AssertThat(size).IsEqual(1f);
	}

	[TestCase]
	public void TheFadedCopyOfAnIconStandsBesideIt()
	{
		AssertThat(Engine_UiWorldMapPicture.FadedPath("res://a/icons/oakfield.png")).IsEqual("res://a/icons/oakfield_faded.png");
		AssertThat(Engine_UiWorldMapPicture.FadedPath("x.webp")).IsEqual("x_faded.webp");
	}

	[TestCase]
	public void TheArtIsDecodedByItsExtension()
	{
		AssertThat(Engine_UiWorldMapPicture.FormatOf("res://a/albion.jpg")).IsEqual(Engine_UiWorldMapPicture.ArtFormat.Jpg);
		AssertThat(Engine_UiWorldMapPicture.FormatOf("x.JPEG")).IsEqual(Engine_UiWorldMapPicture.ArtFormat.Jpg);
		AssertThat(Engine_UiWorldMapPicture.FormatOf("icons/oakfield.png")).IsEqual(Engine_UiWorldMapPicture.ArtFormat.Png);
		AssertThat(Engine_UiWorldMapPicture.FormatOf("a.webp")).IsEqual(Engine_UiWorldMapPicture.ArtFormat.Webp);
		AssertThat(Engine_UiWorldMapPicture.FormatOf("a.tga")).IsEqual(Engine_UiWorldMapPicture.ArtFormat.None);
		AssertThat(Engine_UiWorldMapPicture.FormatOf("noextension")).IsEqual(Engine_UiWorldMapPicture.ArtFormat.None);
	}

	[TestCase]
	public void AnUnvisitedMedallionLosesItsColourAndKeepsItsRoundEdge()
	{
		byte[] pixels = { 200, 100, 50, 255, 10, 20, 30, 0 };
		byte[] grey = (byte[])pixels.Clone();
		Engine_UiWorldMapGlyphs.Desaturate(grey, 1f);
		AssertThat(grey[0] == grey[1] && grey[1] == grey[2]).IsTrue();
		AssertThat(grey[3]).IsEqual((byte)255);
		AssertThat(grey[7]).IsEqual((byte)0);

		// Part of the way: between the colour and the grey. None: unchanged.
		byte[] half = (byte[])pixels.Clone();
		Engine_UiWorldMapGlyphs.Desaturate(half, 0.5f);
		AssertThat(half[0] < pixels[0] && half[0] > grey[0]).IsTrue();
		byte[] none = (byte[])pixels.Clone();
		Engine_UiWorldMapGlyphs.Desaturate(none, 0f);
		AssertThat(none).IsEqual(pixels);
	}

	// ---- the dock band, gone ------------------------------------------------------------------

	private const string BandHead = "{\"size\":[1000,1000],";

	private const string BandTail = "\"regions\":[{\"id\":\"a\",\"x\":1,\"y\":1}]}";

	[TestCase]
	public void ADockBandAnOlderFileStatesIsIgnoredWhateverItHolds()
	{
		foreach (string band in new[] { "[800,950]", "[800]", "\"x\"", "[950,800]", "[-1,5000]" })
		{
			Engine_UiWorldMapPicture.MapData data = Engine_UiWorldMapPicture.Parse(BandHead + "\"dock_band\":" + band + "," + BandTail)!;
			AssertThat(data).OverrideFailureMessage(band).IsNotNull();
			AssertThat(data.Size).IsEqual(new Vector2(1000f, 1000f));
			AssertThat(data.Regions.Count).IsEqual(1);
		}
	}

	[TestCase]
	public void AModRegionLowOnTheArtIsPlacedAndOneOffTheArtIsSkipped()
	{
		Engine_UiWorldMapPicture.MapData data = Engine_UiWorldMapPicture.Parse(BandHead + "\"medallion\":100," + BandTail)!;
		var said = new List<string>();
		Engine_UiWorldMapPicture.MapData merged = Engine_UiWorldMapPicture.Overlay(
			data,
			"{\"dock_band\":[1,2],\"regions\":[{\"id\":\"low\",\"x\":500,\"y\":960},{\"id\":\"off\",\"x\":500,\"y\":1200}]}", "mod",
			said.Add);
		AssertThat(merged.IndexOf("low")).IsGreaterEqual(0);
		AssertThat(merged.IndexOf("off")).IsEqual(-1);
		AssertThat(said.Count).IsEqual(1);
		AssertThat(merged.Size).IsEqual(data.Size);
	}

	[TestCase]
	public void TheShippedMapKeepsEveryMarkerWhollyOnTheArt()
	{
		Engine_UiWorldMapPicture.MapData data = Shipped();
		int onMap = 0;
		int listedOnly = 0;
		foreach (Engine_UiWorldMapPicture.Region region in data.Regions)
		{
			if (region.Dock)
			{
				++listedOnly;
				continue;
			}

			++onMap;
			float half = data.Medallion * 0.5f;
			AssertThat(region.Design.X - half >= 0f && region.Design.X + half <= data.Size.X).OverrideFailureMessage(region.Id).IsTrue();
			AssertThat(region.Design.Y - half >= 0f && region.Design.Y + half <= data.Size.Y).OverrideFailureMessage(region.Id).IsTrue();
		}

		AssertThat(onMap).IsEqual(14);
		AssertThat(listedOnly).IsEqual(4);
	}

	// ---- the full-screen layout ---------------------------------------------------------------

	private static Rect2 Canvas(float width, float height) => new(-width * 0.5f, -height * 0.5f, width, height);

	private static bool Inside(Rect2 outer, Rect2 inner) =>
		inner.Position.X >= outer.Position.X - 0.01f && inner.Position.Y >= outer.Position.Y - 0.01f &&
		inner.End.X <= outer.End.X + 0.01f && inner.End.Y <= outer.End.Y + 0.01f;

	private static bool Overlap(Rect2 a, Rect2 b) =>
		a.Position.X < b.End.X - 0.01f && b.Position.X < a.End.X - 0.01f &&
		a.Position.Y < b.End.Y - 0.01f && b.Position.Y < a.End.Y - 0.01f;

	/// <summary>The list column's width the layout tests ask for: the pause row's art, the bow and the stops' indent.</summary>
	private const float ColumnWidth = 510f;

	[TestCase]
	public void TheFullLayoutPutsTheColumnLeftAndTheMapRightOfItAtEveryShape()
	{
		Vector2 design = Shipped().Size;
		foreach ((float width, float height) in new[] { (1280f, 720f), (960f, 720f), (1680f, 720f), (1920f, 1080f) })
		{
			Rect2 canvas = Canvas(width, height);
			Engine_UiWorldMapPicture.FullLayout layout = Engine_UiWorldMapPicture.Full(canvas, design, 200f, ColumnWidth);
			string shape = $"{width}x{height}";
			AssertThat(Mathf.IsEqualApprox(layout.Scale, height / 720f)).OverrideFailureMessage(shape).IsTrue();
			AssertThat(layout.Canvas).IsEqual(canvas);

			// Everything is inside the canvas, the column left of the map, nothing overlapping.
			foreach (Rect2 part in new[] { layout.Column, layout.List, layout.Panel, layout.Map, layout.Prompt })
			{
				AssertThat(Inside(canvas, part)).OverrideFailureMessage($"{shape} {part}").IsTrue();
			}

			AssertThat(layout.Column.End.X <= layout.Map.Position.X).OverrideFailureMessage(shape).IsTrue();
			AssertThat(Overlap(layout.List, layout.Panel)).OverrideFailureMessage(shape).IsFalse();
			AssertThat(Overlap(layout.Column, layout.Map)).OverrideFailureMessage(shape).IsFalse();
			AssertThat(Overlap(layout.Map, layout.Prompt)).OverrideFailureMessage(shape).IsFalse();
			AssertThat(Overlap(layout.Column, layout.Prompt)).OverrideFailureMessage(shape).IsFalse();
			AssertThat(Inside(layout.Column, layout.List) && Inside(layout.Column, layout.Panel)).OverrideFailureMessage(shape).IsTrue();
			AssertThat(layout.List.End.Y).IsEqual(layout.Column.End.Y);
			AssertThat(layout.List.Position.Y >= layout.Panel.End.Y).OverrideFailureMessage(shape).IsTrue();

			// The art keeps the design's aspect and is centred in what is right of the column.
			AssertThat(Mathf.IsEqualApprox(layout.Map.Size.X / layout.Map.Size.Y, design.X / design.Y)).OverrideFailureMessage(shape).IsTrue();
			AssertThat(Mathf.IsEqualApprox(layout.Map.GetCenter().Y, layout.Column.GetCenter().Y)).OverrideFailureMessage(shape).IsTrue();

			// The column is as wide as the list asked for, unless the canvas is too narrow for it (55% at most).
			float wanted = Mathf.Min(ColumnWidth, 0.55f * width);
			AssertThat(Mathf.IsEqualApprox(layout.Column.Size.X, wanted)).OverrideFailureMessage(shape).IsTrue();
		}
	}

	[TestCase]
	public void TheMapTakesMostOfTheScreenAtSixteenByNine()
	{
		Engine_UiWorldMapPicture.FullLayout layout = Engine_UiWorldMapPicture.Full(Canvas(1280f, 720f), Shipped().Size, 200f, ColumnWidth);
		AssertThat(layout.Map.Size.Y >= 0.8f * layout.Column.Size.Y).IsTrue();
		AssertThat(layout.Map.Size.X * layout.Map.Size.Y >= 0.5f * layout.Canvas.Size.X * layout.Canvas.Size.Y * 0.8f).IsTrue();
		AssertThat(layout.Map.Size.X > layout.Column.Size.X).IsTrue();
	}

	[TestCase]
	public void ThePanelStandsAtTheColumnsFootWithinItsClamp()
	{
		Vector2 design = Shipped().Size;
		Rect2 canvas = Canvas(1280f, 720f);
		Engine_UiWorldMapPicture.FullLayout tiny = Engine_UiWorldMapPicture.Full(canvas, design, 1f, ColumnWidth);
		Engine_UiWorldMapPicture.FullLayout wanted = Engine_UiWorldMapPicture.Full(canvas, design, 200f, ColumnWidth);
		Engine_UiWorldMapPicture.FullLayout huge = Engine_UiWorldMapPicture.Full(canvas, design, 5000f, ColumnWidth);
		foreach (Engine_UiWorldMapPicture.FullLayout layout in new[] { tiny, wanted, huge })
		{
			AssertThat(layout.Panel.Position.Y).IsEqual(layout.Column.Position.Y);
			AssertThat(layout.Panel.Position.X).IsEqual(layout.Column.Position.X);
			AssertThat(layout.Panel.Size.X).IsEqual(layout.Column.Size.X);
		}

		AssertThat(Mathf.IsEqualApprox(tiny.Panel.Size.Y, 0.30f * tiny.Column.Size.Y)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(wanted.Panel.Size.Y, 200f)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(huge.Panel.Size.Y, 0.55f * huge.Column.Size.Y)).IsTrue();

		// The list is the column above the panel, and it gets smaller as the panel gets taller.
		AssertThat(huge.List.Size.Y < wanted.List.Size.Y && wanted.List.Size.Y < tiny.List.Size.Y).IsTrue();
	}

	[TestCase]
	public void TheLayoutScalesWithTheCanvasHeight()
	{
		Vector2 design = Shipped().Size;
		Engine_UiWorldMapPicture.FullLayout small = Engine_UiWorldMapPicture.Full(Canvas(1280f, 720f), design, 0f, ColumnWidth);
		Engine_UiWorldMapPicture.FullLayout big = Engine_UiWorldMapPicture.Full(Canvas(2560f, 1440f), design, 0f, 2f * ColumnWidth);
		AssertThat(Mathf.IsEqualApprox(big.Scale, 2f * small.Scale)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(big.Map.Size.Y, 2f * small.Map.Size.Y)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(big.Prompt.Size.Y, 2f * small.Prompt.Size.Y)).IsTrue();
	}

	[TestCase]
	public void ThePreviewFitsTheArtInsideThePageWithItsPromptUnderIt()
	{
		Vector2 design = Shipped().Size;
		foreach (Rect2 page in new[] { new Rect2(0f, -300f, 480f, 600f), new Rect2(10f, 10f, 300f, 300f), new Rect2(-100f, -50f, 700f, 400f) })
		{
			(Rect2 map, Rect2 prompt) = Engine_UiWorldMapPicture.Preview(page, design, 30f);
			float inset = 0.06f * Mathf.Min(page.Size.X, page.Size.Y);
			var inner = new Rect2(page.Position + new Vector2(inset, inset), page.Size - new Vector2(2f * inset, 2f * inset));
			AssertThat(Inside(inner, map)).OverrideFailureMessage($"{page} {map}").IsTrue();
			AssertThat(Inside(inner, prompt)).OverrideFailureMessage($"{page} {prompt}").IsTrue();
			AssertThat(Mathf.IsEqualApprox(map.Size.X / map.Size.Y, design.X / design.Y)).IsTrue();
			AssertThat(prompt.End.Y <= map.Position.Y + 0.01f).OverrideFailureMessage($"{prompt} under {map}").IsTrue();
			AssertThat(Mathf.IsEqualApprox(prompt.Size.Y, 30f)).IsTrue();
			AssertThat(Mathf.IsEqualApprox(prompt.GetCenter().X, map.GetCenter().X)).IsTrue();
			AssertThat(Mathf.IsEqualApprox(map.GetCenter().X, page.GetCenter().X)).IsTrue();
		}
	}

	// ---- the list's rules ---------------------------------------------------------------------

	[TestCase]
	public void TheListHoldsThePlacesOnTheMapByNameThenTheListedOnlyOnesByName()
	{
		var names = new List<string> { "snowglobe", "Oakfield", "colosseum", "bandit coast", "Westcliff", "Cursed Skull", "rookridge" };
		var dock = new List<bool> { true, false, true, false, false, true, false };
		var order = new List<int> { 99, 98 };
		Engine_UiWorldMapPicture.ListOrder(names, dock, System.Globalization.CultureInfo.InvariantCulture, order);
		var said = new List<string>();
		foreach (int index in order)
		{
			said.Add(names[index]);
		}

		AssertThat(string.Join(",", said)).IsEqual("bandit coast,Oakfield,rookridge,Westcliff,colosseum,Cursed Skull,snowglobe");
		AssertThat(order.Count).IsEqual(names.Count);

		Engine_UiWorldMapPicture.ListOrder(new List<string>(), new List<bool>(), System.Globalization.CultureInfo.InvariantCulture, order);
		AssertThat(order.Count).IsEqual(0);
	}

	[TestCase]
	public void TheShippedPlacesAreListedAlphabeticallyWithTheDlcLast()
	{
		Engine_UiWorldMapPicture.MapData data = Shipped();
		var names = new List<string>();
		var dock = new List<bool>();
		foreach (Engine_UiWorldMapPicture.Region region in data.Regions)
		{
			names.Add(region.Label);
			dock.Add(region.Dock);
		}

		var order = new List<int>();
		System.Globalization.CultureInfo culture = System.Globalization.CultureInfo.InvariantCulture;
		Engine_UiWorldMapPicture.ListOrder(names, dock, culture, order);
		AssertThat(order.Count).IsEqual(data.Regions.Count);
		for (int i = 0; i < order.Count; ++i)
		{
			AssertThat(data.Regions[order[i]].Dock).IsEqual(i >= 14);

			// Within each group the names ascend, case ignored.
			if (i > 0 && data.Regions[order[i - 1]].Dock == data.Regions[order[i]].Dock)
			{
				AssertThat(string.Compare(names[order[i - 1]], names[order[i]], culture, System.Globalization.CompareOptions.IgnoreCase) <= 0)
					.OverrideFailureMessage($"{names[order[i - 1]]} before {names[order[i]]}").IsTrue();
			}
		}
	}

	[TestCase]
	public void TheLanguageDecidesHowNamesSort()
	{
		var names = new List<string> { "Zebra", "Ärger", "Apple" };
		var dock = new List<bool> { false, false, false };
		var order = new List<int>();
		Engine_UiWorldMapPicture.ListOrder(names, dock, System.Globalization.CultureInfo.GetCultureInfo("de"), order);
		AssertThat(names[order[0]]).IsEqual("Apple");
		AssertThat(names[order[1]]).IsEqual("Ärger");
		AssertThat(names[order[2]]).IsEqual("Zebra");
	}

	[TestCase]
	public void ATextStepsDownOneSizeAtATimeUntilItFitsAndStopsAtTheFloor()
	{
		// The text is 10 high per point of size / 10: 19 -> 19, 18 -> 18 ...
		var asked = new List<int>();
		float Height(int size)
		{
			asked.Add(size);
			return size * 10f;
		}

		AssertThat(Engine_UiWorldMapPicture.FitSize(19, 14, 1000f, Height)).IsEqual(19);
		AssertThat(asked.Count).IsEqual(1);
		asked.Clear();
		AssertThat(Engine_UiWorldMapPicture.FitSize(19, 14, 170f, Height)).IsEqual(17);
		AssertThat(asked.Count).IsEqual(3);
		AssertThat(Engine_UiWorldMapPicture.FitSize(19, 14, 10f, Height)).IsEqual(14);
		AssertThat(Engine_UiWorldMapPicture.FitSize(12, 14, 10f, Height)).IsEqual(12);
	}

	// ---- the map's state ----------------------------------------------------------------------

	[TestCase]
	public void TheMapOpensShutsAndIsShutByTheScreensLeaving()
	{
		try
		{
			Engine_UiWorldMapPicture.Reset();
			AssertThat(Engine_UiWorldMapPicture.Open).IsFalse();
			Engine_UiWorldMapPicture.OpenMap();
			AssertThat(Engine_UiWorldMapPicture.Open).IsTrue();
			Engine_UiWorldMapPicture.CloseMap();
			AssertThat(Engine_UiWorldMapPicture.Open).IsFalse();
			Engine_UiWorldMapPicture.OpenMap();
			Engine_UiWorldMapPicture.Reset();
			AssertThat(Engine_UiWorldMapPicture.Open).IsFalse();
			AssertThat(Engine_UiWorldMapPicture.OpeningPending).IsTrue();
		}
		finally
		{
			Engine_UiWorldMapPicture.Reset();
		}
	}

	[TestCase]
	public void BothPagesAreDownWhileTheMapIsOpenOrItsPreviewStandsAndNothingElseIs()
	{
		var mapRow = new Engine_UiExpandableMenu.Item(Engine_UiWorldMapPicture.RowName, Engine_UiWorldMapPicture.RowTag) { HostOnly = true };
		Engine_UiExpandableMenu.Item region = Row("Oakfield", "TEXT_REGION_OAKFIELD", 1000);
		try
		{
			Engine_UiWorldMapPicture.Reset();

			// Closed: the Map row's preview has both pages down; a region row has no say.
			AssertThat(Engine_UiWorldMapPicture.PreviewStanding(mapRow)).IsTrue();
			AssertThat(Engine_UiWorldMapPicture.PreviewStanding(region)).IsFalse();
			AssertThat(Engine_UiWorldMapPicture.PreviewStanding(null)).IsFalse();
			IReadOnlyDictionary<string, bool> preview = Engine_UiWorldMapPicture.Active(mapRow);
			AssertThat(preview.Count).IsEqual(2);
			foreach (bool up in preview.Values)
			{
				AssertThat(up).IsFalse();
			}

			AssertThat(Engine_UiWorldMapPicture.Active(region).Count).IsEqual(0);
			AssertThat(Engine_UiWorldMapPicture.Active(null).Count).IsEqual(0);

			// Open: the same two pages down for whatever row the guest's highlight is on, and no preview.
			Engine_UiWorldMapPicture.OpenMap();
			AssertThat(Engine_UiWorldMapPicture.PreviewStanding(mapRow)).IsFalse();
			AssertThat(Engine_UiWorldMapPicture.Active(region).Count).IsEqual(2);
			AssertThat(Engine_UiWorldMapPicture.Active(mapRow)).IsSame(Engine_UiWorldMapPicture.Active(region));

			// The answer is a fixed table, not one made per call.
			Engine_UiWorldMapPicture.CloseMap();
			AssertThat(Engine_UiWorldMapPicture.Active(mapRow)).IsSame(preview);
		}
		finally
		{
			Engine_UiWorldMapPicture.Reset();
		}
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
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Fairfax")).IsEqual("fairfax_gardens");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_FAIRFAX_CASTLE")).IsEqual("fairfax_gardens");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_LEVEL_TATTERED_SPIRE")).IsEqual("tattered_spire");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "BWSSlums")).IsEqual("bowerstone_old_town");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "BWSCemetery")).IsEqual("bowerstone_cemetery");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_GRAVEYARD")).IsEqual("bowerstone_cemetery");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Guild Cave")).IsEqual("guild_cave");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_BANDIT_COAST")).IsEqual("bandit_coast");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Knothole Glade")).IsEqual("knothole_island");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Knothole Island")).IsEqual("knothole_island");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Snowglobe")).IsEqual("snowglobe");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_CURSED_SKULL")).IsEqual("cursed_skull");
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Coliseum")).IsEqual("colosseum");

		// The regions the map no longer has name nothing: their rows go to the dock as rows of their own.
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "TEXT_REGION_BOWERSTONE_INDUSTRIAL")).IsNull();
		AssertThat(Engine_UiWorldMapPicture.IdFor(data, "Gypsy Camp")).IsNull();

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

		// The rows no medallion claimed (a region the data does not know, a second row for a region) are the
		// dock's: they are still stops the guest offers.
		AssertThat(binding.Extras.Count).IsEqual(2);
		AssertThat(binding.Extras[0]).IsSame(rows[2]);
		AssertThat(binding.Extras[1]).IsSame(rows[3]);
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
	public void ARegionRowOfThePlainListStandsNoPictureAndTheMinimapsTurnRestsBetweenFlips()
	{
		Engine_UiWorldMapPicture.Reset();
		Engine_UiExpandableMenu.Item region = Row("Oakfield", "x", 1002);
		var quest = new Engine_UiExpandableMenu.Item("Quest", "q") { EventType = 42 };

		AssertThat(Engine_UiWorldMapPicture.PreviewStanding(region)).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.PreviewStanding(quest)).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.PreviewStanding(null)).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.Active(region).Count).IsEqual(0);
		AssertThat(Engine_UiWorldMapPicture.Active(quest).Count).IsEqual(0);

		// The minimap's own flip rests the next one for half a second, and leaving the screen clears the rest.
		AssertThat(Engine_UiWorldMapPicture.CanTurn).IsTrue();
		Engine_UiWorldMapPicture.NoteOtherTurn();
		AssertThat(Engine_UiWorldMapPicture.CanTurn).IsFalse();
		Engine_UiWorldMapPicture.Tick(0.6f);
		AssertThat(Engine_UiWorldMapPicture.CanTurn).IsTrue();
		Engine_UiWorldMapPicture.NoteOtherTurn();
		Engine_UiWorldMapPicture.Reset();
		AssertThat(Engine_UiWorldMapPicture.CanTurn).IsTrue();
	}

	/// <summary>The world map's list as the template builds it: the host-only `WorldMap` row first, then the guest's folders.</summary>
	private static (Engine_UiExpandableMenu.Item Root, Engine_UiExpandableMenu.Item Map,
		Engine_UiExpandableMenu.Item Regions, Engine_UiExpandableMenu.Item Quests) List()
	{
		var root = new Engine_UiExpandableMenu.Item("Root", "Root");
		var map = new Engine_UiExpandableMenu.Item(Engine_UiWorldMapPicture.RowName, Engine_UiWorldMapPicture.RowTag)
		{
			HostOnly = true, Parent = root,
		};
		var quests = new Engine_UiExpandableMenu.Item("Quests", "q") { EventType = 301, Parent = root };
		quests.Children.Add(new Engine_UiExpandableMenu.Item("Quest", "q") { EventType = 42, Parent = quests });
		var regions = new Engine_UiExpandableMenu.Item("Regions", "r") { EventType = 301, Parent = root };
		foreach (int id in new[] { 999, 1000, 1001 })
		{
			regions.Children.Add(new Engine_UiExpandableMenu.Item("Region" + id, "t")
			{
				EventType = 41, IdLow = id, Parent = regions,
			});
		}

		root.Children.Add(map);
		root.Children.Add(quests);
		root.Children.Add(regions);
		return (root, map, regions, quests);
	}

	[TestCase]
	public void OnlyTheMapRowStandsThePreviewAndTheRegionsHeaderDoesNot()
	{
		Engine_UiWorldMapPicture.Reset();
		var (_, map, regions, quests) = List();

		AssertThat(Engine_UiWorldMapPicture.IsMapRow(map)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.PreviewStanding(map)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.PreviewStanding(regions)).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.PreviewStanding(regions.Children[0])).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.PreviewStanding(quests)).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.PreviewStanding(quests.Children[0])).IsFalse();

		// A row that is not host-only is not the picture's, whatever it is called.
		var impostor = new Engine_UiExpandableMenu.Item(Engine_UiWorldMapPicture.RowName, "x") { Parent = map.Parent };
		AssertThat(Engine_UiWorldMapPicture.IsMapRow(impostor)).IsFalse();

		// The Regions header is still the folder of region rows (the map binds from it).
		AssertThat(Engine_UiWorldMapPicture.IsRegionHeader(regions)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.IsRegionHeader(quests)).IsFalse();

		// The preview's pages are down for the map row only; the answer is a fixed table.
		AssertThat(Engine_UiWorldMapPicture.Active(map).Count).IsEqual(2);
		AssertThat(Engine_UiWorldMapPicture.Active(regions).Count).IsEqual(0);
		AssertThat(Engine_UiWorldMapPicture.Active(quests)).IsSame(Engine_UiWorldMapPicture.Active(null));
		AssertThat(Engine_UiWorldMapPicture.Active(map)).IsSame(Engine_UiWorldMapPicture.Active(map));
	}

	[TestCase]
	public void TheRegionRowsAreFoundFromTheMapRowWhileTheirFolderIsShut()
	{
		Engine_UiWorldMapPicture.Reset();
		var (_, map, regions, quests) = List();
		AssertThat(regions.IsOpen).IsFalse();

		// From the map row, from the header and from a region row: the one folder that holds region rows.
		AssertThat(Engine_UiWorldMapPicture.RegionFolder(map)).IsSame(regions);
		AssertThat(Engine_UiWorldMapPicture.RegionFolder(regions)).IsSame(regions);
		AssertThat(Engine_UiWorldMapPicture.RegionFolder(regions.Children[1])).IsSame(regions);
		AssertThat(Engine_UiWorldMapPicture.RegionFolder(quests)).IsNull();
		AssertThat(Engine_UiWorldMapPicture.RegionFolder(quests.Children[0])).IsNull();
		AssertThat(Engine_UiWorldMapPicture.RegionFolder(null)).IsNull();

		// They bind exactly as they would with the folder open.
		Engine_UiWorldMapPicture.Binding binding = Engine_UiWorldMapPicture.Bind(
			Shipped(), Engine_UiWorldMapPicture.RegionFolder(map)!.Children, tag => "Westcliff");
		AssertThat(binding.Rows.Count).IsEqual(1);
		AssertThat(binding.Extras.Count).IsEqual(2);
	}

	[TestCase]
	public void TheListOpensTheRegionsFolderWithoutAPressAndKeepsItsCursor()
	{
		var screen = new Engine_UiScreenMenu { ScreenId = 23 };
		Engine_UiExpandableMenu list = screen.Script;
		Engine_UiExpandableMenu.Item map = list.Add(Engine_UiWorldMapPicture.RowName);
		map.HostOnly = true;
		Engine_UiExpandableMenu.Item quests = list.Add("Quests");
		quests.EventType = 301;
		list.Add("Quest", quests).EventType = 42;
		Engine_UiExpandableMenu.Item regions = list.Add("Regions");
		regions.EventType = 301;
		for (int id = 999; id < 1002; ++id)
		{
			Engine_UiExpandableMenu.Item region = list.Add("Region" + id, regions);
			region.EventType = 41;
			region.IdLow = id;
		}

		// The player had Quests open and the cursor on the picture's own row.
		quests.IsOpen = true;
		list.UpdateAfterSpawning();
		list.Highlight(1);
		AssertThat(list.Highlighted).IsSame(map);
		AssertThat(list.Visible.Count).IsEqual(4);

		// The picture hovers a region: its folder opens, the open Quests folder shuts (the list is an accordion),
		// and the cursor is still on the row it was on until the highlight is moved on purpose.
		AssertThat(screen.Unfold(regions)).IsTrue();
		AssertThat(regions.IsOpen).IsTrue();
		AssertThat(quests.IsOpen).IsFalse();
		AssertThat(list.Highlighted).IsSame(map);
		AssertThat(list.VisibleIndexOf(regions.Children[1])).IsGreater(0);
		AssertThat(list.Visible.Count).IsEqual(3 + 3);

		// The row can then be pointed at, as a list click would.
		list.Highlight(list.VisibleIndexOf(regions.Children[1]));
		AssertThat(Engine_UiWorldMapPage.RegionOf(list.Highlighted)).IsEqual(1);

		// Already open, or nothing in it: nothing to do.
		AssertThat(screen.Unfold(regions)).IsFalse();
		AssertThat(screen.Unfold(map)).IsFalse();
	}

	[TestCase]
	public void AFolderShutAboveTheCursorLeavesTheCursorOnItsRow()
	{
		var screen = new Engine_UiScreenMenu { ScreenId = 23 };
		Engine_UiExpandableMenu list = screen.Script;
		list.Add(Engine_UiWorldMapPicture.RowName).HostOnly = true;
		Engine_UiExpandableMenu.Item quests = list.Add("Quests");
		quests.EventType = 301;
		list.Add("Quest A", quests);
		list.Add("Quest B", quests);
		Engine_UiExpandableMenu.Item regions = list.Add("Regions");
		regions.EventType = 301;
		list.Add("Region999", regions).EventType = 41;
		quests.IsOpen = true;
		list.UpdateAfterSpawning();

		// The cursor is on the Regions header, below the open Quests folder: closing Quests moves its index up by
		// two, and the cursor goes with the row.
		list.Highlight(list.VisibleIndexOf(regions));
		AssertThat(list.CurrentHighlightIdx).IsEqual(5);
		AssertThat(screen.Unfold(regions)).IsTrue();
		AssertThat(list.Highlighted).IsSame(regions);
		AssertThat(list.CurrentHighlightIdx).IsEqual(3);

		// The cursor was inside the folder that shut: it lands on that folder's header, not on whatever row took its index.
		var second = new Engine_UiScreenMenu { ScreenId = 23 };
		Engine_UiExpandableMenu other = second.Script;
		Engine_UiExpandableMenu.Item oQuests = other.Add("Quests");
		oQuests.EventType = 301;
		Engine_UiExpandableMenu.Item inside = other.Add("Quest A", oQuests);
		Engine_UiExpandableMenu.Item oRegions = other.Add("Regions");
		oRegions.EventType = 301;
		other.Add("Region999", oRegions).EventType = 41;
		oQuests.IsOpen = true;
		other.UpdateAfterSpawning();
		other.Highlight(other.VisibleIndexOf(inside));
		AssertThat(second.Unfold(oRegions)).IsTrue();
		AssertThat(other.Highlighted).IsSame(oQuests);
	}

	/// <summary>A source that records the identity pushes a press makes at the guest.</summary>
	private sealed class RecordingSource : Engine_UiSource
	{
		public List<string> Events { get; } = new();

		public override uint MenuEvent(string name, int eventType, uint id)
		{
			Events.Add($"{name}/{eventType}/{id}");
			return 0;
		}
	}

	private static (Engine_UiScreenMenu Screen, Engine_UiExpandableMenu.Item Row) HostRow(
		int eventType, int id, string? command)
	{
		var screen = new Engine_UiScreenMenu { ScreenId = 23 };
		Engine_UiExpandableMenu.Item row = screen.Script.Add("HostRow");
		row.HostOnly = true;
		row.Committable = true;
		row.EventType = eventType;
		row.IdLow = id;
		row.Command = command;
		screen.Script.UpdateAfterSpawning();
		screen.Script.Highlight(1);
		return (screen, row);
	}

	[TestCase, RequireGodotRuntime]
	public void AHostRowWithNoActionAndNoIdentityCommitsNothingButOneWithACommandRunsIt()
	{
		Engine_UiSource was = Engine_UiSource.Current;
		var source = new RecordingSource();
		Engine_UiSource.Current = source;
		try
		{
			// Type 0, id 0, no command: the picture's own row. Nothing is pushed at the guest.
			var (screen, _) = HostRow(0, 0, null);
			AssertThat(screen.Commit()).IsTrue();
			AssertThat(source.Events.Count).IsEqual(0);

			// The guard is narrow: a host row that names a guest identity still pushes it.
			(screen, _) = HostRow(5, 7, null);
			AssertThat(screen.Commit()).IsTrue();
			AssertThat(source.Events.Count).IsEqual(1);

			// And a host row with a command runs that command and pushes nothing.
			int ran = 0;
			string verb = "WorldMapTestVerb";
			Engine_UiCommands.Register(
				new Engine_UiVerb(verb, verb, "a test verb", Engine_UiVerbs.Anywhere),
				(_, _) =>
				{
					++ran;
					return Engine_UiCommandResult.Done;
				});
			source.Events.Clear();
			(screen, _) = HostRow(0, 0, verb);
			AssertThat(screen.Commit()).IsTrue();
			AssertThat(ran).IsEqual(1);
			AssertThat(source.Events.Count).IsEqual(0);
		}
		finally
		{
			Engine_UiSource.Current = was;
		}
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
			"Oakfield|REFII_WORLDMAP_ECONOMY:3|REFII_WORLDMAP_BUILDINGS:4|REFII_WORLDMAP_SILVER_KEYS:5,12");
		AssertThat(lines.Contains("REFII_WORLDMAP_TRAVEL")).IsFalse();

		// Where the hero stands.
		lines = Engine_UiWorldMapCard.Lines("row name", statement, true, true, "REASON", Said);
		AssertThat(lines[1]).IsEqual("REFII_WORLDMAP_HERE");

		// No statement yet: the row's own name alone (the prompt bar says A travels, so the card has no travel line).
		lines = Engine_UiWorldMapCard.Lines("row name", null, true, false, "REASON", Said);
		AssertThat(string.Join("|", lines)).IsEqual("row name");
	}

	[TestCase]
	public void TheCardKeepsTheGamesOwnReasonWhenTheGuestWillNotTravel()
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
			"REFII_WORLDMAP_HERE", Engine_UiWorldMapPicture.RowTag,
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
		AssertThat(Engine_UiWorldMapPicture.MapAsset.EndsWith("albion.webp")).IsTrue();
		AssertThat(File.Exists(Path.Combine(worldmap, "albion.webp"))).IsTrue();
		AssertThat(File.Exists(Path.Combine(worldmap, "albion.webp.import"))).IsTrue();
		AssertThat(File.ReadAllText(Path.Combine(worldmap, "albion.webp.import"))
			.Contains("source_file=\"" + Engine_UiWorldMapPicture.MapAsset + "\"")).IsTrue();

		// The old jpg and its import are gone: nothing stands in the folder that the data no longer names.
		AssertThat(File.Exists(Path.Combine(worldmap, "albion.jpg"))).IsFalse();
		AssertThat(File.Exists(Path.Combine(worldmap, "albion.jpg.import"))).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.DataAsset.EndsWith("albion.json")).IsTrue();

		// Every region's icon is a png beside its import, and each import names the png it was made from.
		Engine_UiWorldMapPicture.MapData data = Shipped();
		AssertThat(data.Regions.Count).IsEqual(18);
		foreach (Engine_UiWorldMapPicture.Region region in data.Regions)
		{
			string icon = Path.Combine(worldmap, region.Icon.Replace('/', Path.DirectorySeparatorChar));
			AssertThat(File.Exists(icon)).OverrideFailureMessage(icon).IsTrue();
			AssertThat(File.Exists(icon + ".import")).OverrideFailureMessage(icon + ".import").IsTrue();
			AssertThat(File.ReadAllText(icon + ".import").Contains("source_file=\"" + region.IconPath + "\""))
				.OverrideFailureMessage(region.Id).IsTrue();

			// Its faded copy (for a region not yet visited) stands beside it, imported with mipmaps like the icon.
			string faded = Path.Combine(worldmap, Engine_UiWorldMapPicture.FadedPath(region.Icon).Replace('/', Path.DirectorySeparatorChar));
			AssertThat(File.Exists(faded)).OverrideFailureMessage(faded).IsTrue();
			AssertThat(File.Exists(faded + ".import")).OverrideFailureMessage(faded + ".import").IsTrue();
			AssertThat(File.ReadAllText(faded + ".import").Contains("source_file=\"" + Engine_UiWorldMapPicture.FadedPath(region.IconPath) + "\""))
				.OverrideFailureMessage(region.Id + " faded").IsTrue();
			foreach (string import in new[] { icon + ".import", faded + ".import" })
			{
				AssertThat(File.ReadAllText(import).Contains("mipmaps/generate=true")).OverrideFailureMessage(import).IsTrue();
			}
		}

		// The picture itself is drawn smaller than it is: it is imported with mipmaps too.
		AssertThat(File.ReadAllText(Path.Combine(worldmap, "albion.webp.import")).Contains("mipmaps/generate=true")).IsTrue();

		// Nothing else stands in the icons folder without a place in the data: an icon and its faded copy each.
		int pngs = Directory.GetFiles(Path.Combine(worldmap, "icons"), "*.png").Length;
		AssertThat(pngs).OverrideFailureMessage($"{pngs} pngs for {data.Regions.Count} regions").IsEqual(2 * data.Regions.Count);
	}

	[TestCase]
	public void TheDataFileIsExportedWithTheGame()
	{
		// A `.json` is not an imported resource, so a desktop export leaves it out unless its preset includes it.
		string presets = RepoSourceHelper.ReadRepoFile("Godot/export_presets.cfg");
		string[] blocks = presets.Split("[preset.");
		int desktop = 0;
		foreach (string block in blocks)
		{
			if (block.Contains("platform=\"Android\"") || !block.Contains("include_filter="))
			{
				continue;
			}

			++desktop;
			AssertThat(block.Contains("assets/ui/worldmap/*.json")).OverrideFailureMessage(block[..Mathf.Min(60, block.Length)]).IsTrue();
		}

		AssertThat(desktop).IsGreater(0);
	}

	// ---- the second pass ----------------------------------------------------------------------

	[TestCase]
	public void TheColumnIsAtLeastAsWideAsAskedWhenTheCanvasAllowsAndTheMapKeepsItsAspect()
	{
		Vector2 design = Shipped().Size;
		foreach (float asked in new[] { 300f, 510f, 640f })
		{
			Engine_UiWorldMapPicture.FullLayout layout = Engine_UiWorldMapPicture.Full(Canvas(1280f, 720f), design, 200f, asked);
			AssertThat(layout.Column.Size.X >= asked - 0.01f).OverrideFailureMessage($"asked {asked}").IsTrue();
			AssertThat(Inside(layout.Canvas, layout.Map)).IsTrue();
			AssertThat(Mathf.IsEqualApprox(layout.Map.Size.X / layout.Map.Size.Y, design.X / design.Y)).IsTrue();
			AssertThat(layout.Column.End.X <= layout.Map.Position.X).IsTrue();
		}

		// A canvas too narrow for the ask gives the column no more than 55% of it, and the map is still inside.
		Engine_UiWorldMapPicture.FullLayout narrow = Engine_UiWorldMapPicture.Full(Canvas(600f, 720f), design, 200f, 900f);
		AssertThat(Mathf.IsEqualApprox(narrow.Column.Size.X, 330f)).IsTrue();
		AssertThat(Inside(narrow.Canvas, narrow.Map)).IsTrue();
	}

	[TestCase]
	public void TheListColumnIsTheRowTheBowAndTheIndentTimesTheScale()
	{
		AssertThat(Engine_UiWorldMapPicture.ListColumnWidth(434f, 56f, 20f, 1f)).IsEqual(510f);
		AssertThat(Engine_UiWorldMapPicture.ListColumnWidth(434f, 56f, 20f, 2f)).IsEqual(1020f);
	}

	[TestCase]
	public void TheWorldListScaleMakesTheMapAsTallAsTheColumnAndBiggerThanAtFullSize()
	{
		Vector2 design = Shipped().Size;
		float authored = 424f * Engine_FrontEndMenuView.HeaderScale;
		float full = Engine_UiWorldMapPicture.ListColumnWidth(authored, 56f, 20f, 1f);
		float scaled = Engine_UiWorldMapPicture.ListColumnWidth(authored, 56f, 20f, GameUi.WorldListScale);
		Engine_UiWorldMapPicture.FullLayout before = Engine_UiWorldMapPicture.Full(Canvas(1280f, 720f), design, 200f, full);
		Engine_UiWorldMapPicture.FullLayout after = Engine_UiWorldMapPicture.Full(Canvas(1280f, 720f), design, 200f, scaled);
		AssertThat(Mathf.IsEqualApprox(after.Map.Size.Y, after.Column.Size.Y)).OverrideFailureMessage("height-limited").IsTrue();
		AssertThat(after.Map.Size.X > before.Map.Size.X).IsTrue();
		AssertThat(after.Map.Size.Y > before.Map.Size.Y).IsTrue();
	}

	[TestCase]
	public void TheBackdropIsCoverFittedFillingTheCanvasAndKeepingItsAspect()
	{
		Rect2 canvas = Canvas(1280f, 720f);

		// The same aspect: exactly the canvas.
		Rect2 same = Engine_UiWorldMapPicture.CoverRect(canvas, new Vector2(2000f, 1125f));
		AssertThat(Mathf.IsEqualApprox(same.Size.X, 1280f)).IsTrue();
		AssertThat(Mathf.IsEqualApprox(same.Size.Y, 720f)).IsTrue();

		// A wider picture overflows left and right, centred; a taller one overflows up and down.
		Rect2 wide = Engine_UiWorldMapPicture.CoverRect(canvas, new Vector2(4000f, 1000f));
		AssertThat(Mathf.IsEqualApprox(wide.Size.Y, 720f)).IsTrue();
		AssertThat(wide.Size.X > 1280f).IsTrue();
		AssertThat(Mathf.IsEqualApprox(wide.GetCenter().X, canvas.GetCenter().X)).IsTrue();
		Rect2 tall = Engine_UiWorldMapPicture.CoverRect(canvas, new Vector2(1000f, 4000f));
		AssertThat(Mathf.IsEqualApprox(tall.Size.X, 1280f)).IsTrue();
		AssertThat(tall.Size.Y > 720f).IsTrue();

		// Always covers the canvas, aspect kept.
		foreach (Rect2 fit in new[] { same, wide, tall })
		{
			AssertThat(fit.Position.X <= canvas.Position.X + 0.01f && fit.End.X >= canvas.End.X - 0.01f).IsTrue();
			AssertThat(fit.Position.Y <= canvas.Position.Y + 0.01f && fit.End.Y >= canvas.End.Y - 0.01f).IsTrue();
		}

		AssertThat(Mathf.IsEqualApprox(wide.Size.X / wide.Size.Y, 4f)).IsTrue();

		// An empty picture leaves the canvas.
		AssertThat(Engine_UiWorldMapPicture.CoverRect(canvas, Vector2.Zero)).IsEqual(canvas);
		AssertThat(Engine_UiWorldMapPicture.BackdropAsset).IsEqual("res://assets/ui/worldmap/backdrop.webp");
	}

	[TestCase]
	public void ThePromptWordsStartWithTheirButtonsIconTagInEveryLanguage()
	{
		foreach ((string key, string tag) in new[]
		{
			("REFII_WORLDMAP_TRAVEL", "<a_img>"), ("REFII_WORLDMAP_OPEN", "<a_img>"), ("REFII_WORLDMAP_CHOOSE", "<a_img>"),
			("REFII_WORLDMAP_CLOSE", "<b_img>"), ("REFII_WORLDMAP_BACK", "<b_img>"),
		})
		{
			foreach (string culture in Engine_OwnWords.Cultures)
			{
				string line = Engine_OwnWords.Shared.Get(key, culture)!;
				AssertThat(line.StartsWith(tag + " ", System.StringComparison.Ordinal)).OverrideFailureMessage($"{key} {culture}: {line}").IsTrue();
				AssertThat(line.Length > tag.Length + 1).OverrideFailureMessage($"{key} {culture}").IsTrue();
				AssertThat(line.StartsWith("A ", System.StringComparison.Ordinal) || line.StartsWith("B ", System.StringComparison.Ordinal))
					.OverrideFailureMessage($"{key} {culture} keeps a bare letter").IsFalse();
			}
		}
	}

	[TestCase]
	public void TheBadgeWordsAreSaidInEveryLanguageAndTheLinesAreOnlyWhereTheCardIsSilent()
	{
		AssertCulture("REFII_WORLDMAP_BADGE_QUEST");
		AssertCulture("REFII_WORLDMAP_BADGE_QUESTS", "{0}");
		AssertCulture("REFII_WORLDMAP_BADGE_REPAIR");
		AssertCulture("REFII_WORLDMAP_BADGE_FAMILY");

		var lines = new List<string>();
		Engine_UiWorldMapCard.BadgeLines(true, 0, true, false, true, Said, lines);
		AssertThat(string.Join("|", lines)).IsEqual("REFII_WORLDMAP_BADGE_QUEST|REFII_WORLDMAP_BADGE_REPAIR|REFII_WORLDMAP_BADGE_FAMILY");

		// A count says how many; the repair is not said again when the property lines state it.
		lines.Clear();
		Engine_UiWorldMapCard.BadgeLines(true, 3, true, true, false, Said, lines);
		AssertThat(string.Join("|", lines)).IsEqual("REFII_WORLDMAP_BADGE_QUESTS:3");

		// No badge, no line.
		lines.Clear();
		Engine_UiWorldMapCard.BadgeLines(false, 0, false, false, false, Said, lines);
		AssertThat(lines.Count).IsEqual(0);
	}

	[TestCase]
	public void TheStopsAreBuiltFromTheStatementAndRebuildingReplacesTheOldOnes()
	{
		var region = new Engine_UiExpandableMenu.Item("oakfield", "oakfield");
		var first = new string?[] { "Inn", "Gate", "Bridge", null, null, null };
		AssertThat(Engine_UiWorldMapPicture.SetStops(region, first, 3)).IsEqual(3);
		AssertThat(region.Children.Count).IsEqual(3);
		AssertThat(region.Children[1].StatedLabel).IsEqual("Gate");
		foreach (Engine_UiExpandableMenu.Item stop in region.Children)
		{
			AssertThat(ReferenceEquals(stop.Parent, region)).IsTrue();
			AssertThat(stop.Depth).IsEqual(1);
		}

		Engine_UiExpandableMenu.Item old = region.Children[0];
		var second = new string?[] { "Well", "Mill", null, null, null, null };
		AssertThat(Engine_UiWorldMapPicture.SetStops(region, second, 2)).IsEqual(2);
		AssertThat(region.Children.Count).IsEqual(2);
		AssertThat(region.Children.Contains(old)).IsFalse();
		AssertThat(region.Children[0].StatedLabel).IsEqual("Well");
		AssertThat(Engine_UiWorldMapPicture.StopIndex(region, region.Children[1])).IsEqual(1);
		AssertThat(Engine_UiWorldMapPicture.StopIndex(region, old)).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.StopIndex(region, null)).IsEqual(-1);

		// A count past the labels is held to them; none leaves the region bare.
		AssertThat(Engine_UiWorldMapPicture.SetStops(region, second, 99)).IsEqual(6);
		AssertThat(Engine_UiWorldMapPicture.SetStops(region, second, 0)).IsEqual(0);
		AssertThat(region.Children.Count).IsEqual(0);
	}

	[TestCase]
	public void AStopTheGuestHasNotEnabledIsGhosted()
	{
		var region = new Engine_UiExpandableMenu.Item("oakfield", "oakfield");
		Engine_UiWorldMapPicture.SetStops(region, new string?[] { "Inn", "Gate", "Bridge" }, 3, 0b101u);
		AssertThat(region.Children[0].Ghosted).IsFalse();
		AssertThat(region.Children[1].Ghosted).IsTrue();
		AssertThat(region.Children[2].Ghosted).IsFalse();
		Engine_UiWorldMapPicture.SetStops(region, new string?[] { "Inn" }, 1);
		AssertThat(region.Children[0].Ghosted).IsFalse();
	}

	[TestCase]
	public void CollapsingTheStopsClearsThemShutsTheRegionAndLightsIt()
	{
		var menu = new Engine_FrontEndMenu();
		var a = new Engine_UiExpandableMenu.Item("a", "a") { StatedLabel = "Alpha" };
		var b = new Engine_UiExpandableMenu.Item("b", "b") { StatedLabel = "Beta" };
		menu.Add(a);
		menu.Add(b);
		Engine_UiWorldMapPicture.SetStops(b, new string?[] { "One", "Two" }, 2);
		menu.Model.DirtyLayout();
		menu.Model.Highlight(2);
		menu.Activate();
		AssertThat(b.IsOpen).IsTrue();
		AssertThat(menu.Visible.Count).IsEqual(4);

		Engine_UiWorldMapPicture.CollapseStops(menu.Model, b);
		AssertThat(b.IsOpen).IsFalse();
		AssertThat(b.Children.Count).IsEqual(0);
		AssertThat(menu.Visible.Count).IsEqual(2);
		AssertThat(menu.Highlighted).IsEqual(b);

		// A region whose stops were written but never opened is cleaned the same way.
		Engine_UiWorldMapPicture.SetStops(a, new string?[] { "x" }, 1);
		Engine_UiWorldMapPicture.CollapseStops(menu.Model, a);
		AssertThat(a.Children.Count).IsEqual(0);
		AssertThat(menu.Highlighted).IsEqual(a);
	}

	[TestCase]
	public void TheStopsOpenThroughTheModelAndPutTheHighlightOnTheFirstAndBackShutsThem()
	{
		var menu = new Engine_FrontEndMenu();
		var a = new Engine_UiExpandableMenu.Item("a", "a") { StatedLabel = "Alpha" };
		var b = new Engine_UiExpandableMenu.Item("b", "b") { StatedLabel = "Beta" };
		menu.Add(a);
		menu.Add(b);
		AssertThat(menu.Visible.Count).IsEqual(2);

		Engine_UiWorldMapPicture.SetStops(a, new string?[] { "One", "Two" }, 2);
		AssertThat(menu.Visible.Count).IsEqual(2);
		menu.Model.DirtyLayout();
		AssertThat(menu.Activate()).IsNull();
		AssertThat(a.IsOpen).IsTrue();
		AssertThat(menu.Visible.Count).IsEqual(4);
		AssertThat(menu.Highlighted).IsEqual(a.Children[0]);

		// B on a stop shuts the region and puts the highlight back on it.
		AssertThat(menu.Back()).IsTrue();
		AssertThat(a.IsOpen).IsFalse();
		AssertThat(menu.Highlighted).IsEqual(a);
		AssertThat(menu.Visible.Count).IsEqual(2);
	}

	[TestCase]
	public void ABadgesMarkIsCreamOnClearAtALargerSizeAndOtherGlyphsHaveNone()
	{
		foreach (Engine_UiWorldMapGlyphs.Glyph glyph in new[]
		{
			Engine_UiWorldMapGlyphs.Glyph.BadgeQuest, Engine_UiWorldMapGlyphs.Glyph.BadgeRepair,
			Engine_UiWorldMapGlyphs.Glyph.BadgeFamily, Engine_UiWorldMapGlyphs.Glyph.BadgeKey,
		})
		{
			byte[] mark = Engine_UiWorldMapGlyphs.RenderMark(glyph);
			AssertThat(mark.Length).IsEqual(Engine_UiWorldMapGlyphs.MarkSize * Engine_UiWorldMapGlyphs.MarkSize * 4);
			int drawn = 0;
			for (int i = 3; i < mark.Length; i += 4)
			{
				drawn += mark[i] > 200 ? 1 : 0;
			}

			AssertThat(drawn).OverrideFailureMessage(glyph.ToString()).IsGreater(30);

			// The corners are clear: the disc and rim belong to the shader.
			AssertThat(mark[3]).IsEqual((byte)0);
		}

		foreach (byte b in Engine_UiWorldMapGlyphs.RenderMark(Engine_UiWorldMapGlyphs.Glyph.Seal, 8))
		{
			AssertThat(b).IsEqual((byte)0);
		}
	}
}
