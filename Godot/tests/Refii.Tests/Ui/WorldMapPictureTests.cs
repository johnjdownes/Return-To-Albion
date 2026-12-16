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
	public void TheShippedMapHoldsFourteenRegionsOnTheMapAndFourInTheDock()
	{
		Engine_UiWorldMapPicture.MapData data = Shipped();
		AssertThat(data).IsNotNull();
		AssertThat(data.Size).IsEqual(new Vector2(1254f, 1254f));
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

	// ---- the page's layout --------------------------------------------------------------------

	/// <summary>The space above the map and the space below the dock's names, which a centred block has equal.</summary>
	private static (float Above, float Below) Gaps(Rect2 page, Engine_UiWorldMapPicture.PageLayout layout, float label, bool dock) =>
		(page.End.Y - layout.Map.End.Y,
			(dock ? layout.LabelTop - label : layout.Map.Position.Y) - page.Position.Y);

	private const string BandHead = "{\"size\":[1000,1000],";

	private const string BandTail = "\"regions\":[{\"id\":\"a\",\"x\":1,\"y\":1}]}";

	[TestCase]
	public void ADockBandIsReadAndAMissingOneIsNone()
	{
		Engine_UiWorldMapPicture.MapData with = Engine_UiWorldMapPicture.Parse(BandHead + "\"dock_band\":[800,950]," + BandTail)!;
		AssertThat(with.DockBand).IsEqual(new Vector2(800f, 950f));
		AssertThat(with.HasDockBand).IsTrue();
		Engine_UiWorldMapPicture.MapData without = Engine_UiWorldMapPicture.Parse(BandHead + BandTail)!;
		AssertThat(without.DockBand).IsEqual(Vector2.Zero);
		AssertThat(without.HasDockBand).IsFalse();
	}

	[TestCase]
	public void AMalformedDockBandRefusesTheFile()
	{
		foreach (string band in new[] { "[800]", "[1,2,3]", "\"x\"", "[\"a\",\"b\"]", "[900,900]", "[950,800]", "[-1,500]", "[500,1001]" })
		{
			AssertThat(Engine_UiWorldMapPicture.Parse(BandHead + "\"dock_band\":" + band + "," + BandTail)).OverrideFailureMessage(band).IsNull();
		}
	}

	[TestCase]
	public void AModOverlayKeepsTheGamesDockBand()
	{
		Engine_UiWorldMapPicture.MapData data = Engine_UiWorldMapPicture.Parse(BandHead + "\"dock_band\":[800,950]," + BandTail)!;
		Engine_UiWorldMapPicture.MapData merged = Engine_UiWorldMapPicture.Overlay(
			data, "{\"dock_band\":[1,2],\"regions\":[{\"id\":\"a\",\"label\":\"B\"}]}", "mod");
		AssertThat(merged.DockBand).IsEqual(new Vector2(800f, 950f));
	}

	[TestCase]
	public void WithABandTheMapFillsThePageAndTheDockStandsInIt()
	{
		Engine_UiWorldMapPicture.MapData data = Shipped();
		Vector2 design = data.Size;
		Vector2 band = data.DockBand;
		const float Label = 30f;
		foreach (Rect2 page in new[] { new Rect2(-165f, -240f, 330f, 480f), new Rect2(0f, 0f, 330f, 330f), new Rect2(-150f, -220f, 300f, 440f) })
		{
			Engine_UiWorldMapPicture.PageLayout layout = Engine_UiWorldMapPicture.Layout(page, design, 4, Label, band);
			AssertThat(layout.SingleLine).IsTrue();
			float margin = Mathf.Max(2f, 0.035f * Mathf.Min(page.Size.X, page.Size.Y));
			float side = Mathf.Min(page.Size.X - (2f * margin), page.Size.Y - (2f * margin));
			AssertThat(Mathf.IsEqualApprox(layout.Map.Size.X, side)).IsTrue();
			AssertThat(Mathf.IsEqualApprox(layout.Map.GetCenter().X, page.GetCenter().X)).IsTrue();
			AssertThat(Mathf.IsEqualApprox(layout.Map.GetCenter().Y, page.GetCenter().Y)).IsTrue();

			float top = Engine_UiWorldMapPicture.Place(layout.Map, design, new Vector2(0f, band.X)).Y;
			float bottom = Engine_UiWorldMapPicture.Place(layout.Map, design, new Vector2(0f, band.Y)).Y;
			// 1.8x is out of reach once the name clears the grown medallion and its ring (measured 1.74x, 1.66x on the narrower page).
			AssertThat(layout.DockRadius >= (page.Size.X >= 330f ? 1.7f : 1.6f) * (data.Medallion * 0.5f * layout.Unit)).OverrideFailureMessage($"{layout.DockRadius} vs {data.Medallion * 0.5f * layout.Unit}").IsTrue();
			float grown = layout.DockRadius * Engine_UiWorldMapPicture.GrowTo;
			AssertThat(layout.DockY - layout.LabelTop >= Engine_UiWorldMapPicture.LabelDrop(layout.DockRadius) - 0.001f).IsTrue();
			AssertThat(layout.DockY + layout.DockRadius <= top + 0.001f).IsTrue();
			AssertThat(layout.LabelTop - (Label * 0.5f) >= bottom - 0.001f).IsTrue();

			// The name hangs clear of the grown medallion and of the "here" ring drawn about it.
			AssertThat(layout.LabelTop <= layout.DockY - grown - 2f + 0.001f).IsTrue();
			AssertThat(layout.LabelTop <= layout.DockY - (Engine_UiWorldMapPicture.HereRing * grown) + 0.001f).OverrideFailureMessage($"ring {Engine_UiWorldMapPicture.HereRing * grown} label {layout.DockY - layout.LabelTop}").IsTrue();

			// The row is centred on the page and inside the map's width.
			Vector2 first = Engine_UiWorldMapPicture.DockAt(layout, page.GetCenter().X, 0, 4);
			Vector2 last = Engine_UiWorldMapPicture.DockAt(layout, page.GetCenter().X, 3, 4);
			AssertThat(Mathf.IsEqualApprox((first.X + last.X) * 0.5f, page.GetCenter().X)).IsTrue();
			AssertThat(first.X - layout.DockRadius >= layout.Map.Position.X && last.X + layout.DockRadius <= layout.Map.End.X).IsTrue();
		}
	}

	[TestCase]
	public void AModRegionReachingIntoTheDockBandIsSkipped()
	{
		Engine_UiWorldMapPicture.MapData data = Engine_UiWorldMapPicture.Parse(
			BandHead + "\"medallion\":100,\"dock_band\":[800,950]," + BandTail)!;
		var said = new List<string>();
		Engine_UiWorldMapPicture.MapData merged = Engine_UiWorldMapPicture.Overlay(
			data,
			"{\"regions\":[{\"id\":\"low\",\"x\":500,\"y\":760},{\"id\":\"fine\",\"x\":500,\"y\":750}]}", "mod", said.Add);
		AssertThat(merged.IndexOf("low")).IsEqual(-1);
		AssertThat(merged.IndexOf("fine")).IsGreaterEqual(0);
		AssertThat(said.Count).IsEqual(1);
	}

	[TestCase]
	public void ABandIsIgnoredWithNoDockAndTheOldLayoutStandsWithout()
	{
		var design = new Vector2(1254f, 1254f);
		var page = new Rect2(0f, 0f, 400f, 440f);
		var band = new Vector2(1004f, 1240f);
		AssertThat(Engine_UiWorldMapPicture.Layout(page, design, 0, 28f, band)).IsEqual(Engine_UiWorldMapPicture.Layout(page, design, 0, 28f));
		AssertThat(Engine_UiWorldMapPicture.Layout(page, design, 4, 28f, Vector2.Zero)).IsEqual(Engine_UiWorldMapPicture.Layout(page, design, 4, 28f));
	}

	[TestCase]
	public void TheShippedMapHasItsDockBandWithTheMarkersAboveIt()
	{
		Engine_UiWorldMapPicture.MapData data = Shipped();
		AssertThat(data.DockBand).IsEqual(new Vector2(1004f, 1240f));
		int onMap = 0;
		int docked = 0;
		foreach (Engine_UiWorldMapPicture.Region region in data.Regions)
		{
			if (region.Dock)
			{
				++docked;
				continue;
			}

			++onMap;
			AssertThat(region.Design.X - (data.Medallion * 0.5f) >= 0f && region.Design.X + (data.Medallion * 0.5f) <= data.Size.X).OverrideFailureMessage(region.Id).IsTrue();
			AssertThat(region.Design.Y - (data.Medallion * 0.5f) >= 0f && region.Design.Y + (data.Medallion * 0.5f) < data.DockBand.X).OverrideFailureMessage(region.Id).IsTrue();
		}

		AssertThat(onMap).IsEqual(14);
		AssertThat(docked).IsEqual(4);
	}

	[TestCase]
	public void ThePictureFillsThePageAndKeepsAStripForTheDock()
	{
		var design = new Vector2(1254f, 1254f);
		const float Label = 28f;

		// A tall page: as wide as the page less its margins, centred, the dock below it, all inside the page.
		var page = new Rect2(-150f, -220f, 300f, 440f);
		Engine_UiWorldMapPicture.PageLayout layout = Engine_UiWorldMapPicture.Layout(page, design, 4, Label);
		AssertThat(Mathf.IsEqualApprox(layout.Map.Size.X, layout.Map.Size.Y)).IsTrue();
		AssertThat(layout.Map.Size.X > page.Size.X * 0.9f).IsTrue();
		AssertThat(layout.Map.Position.X >= page.Position.X && layout.Map.End.X <= page.End.X).IsTrue();
		AssertThat(Mathf.IsEqualApprox(layout.Map.GetCenter().X, page.GetCenter().X)).IsTrue();
		AssertThat(layout.DockY + layout.DockRadius < layout.Map.Position.Y).IsTrue();
		AssertThat(layout.DockY - (layout.DockRadius * 1.35f) >= page.Position.Y).IsTrue();
		AssertThat(layout.LabelTop - Label >= page.Position.Y).IsTrue();
		AssertThat(Mathf.IsEqualApprox(layout.Unit, layout.Map.Size.X / design.X)).IsTrue();

		// Map and dock together are centred: as much page above the map as below the names.
		(float above, float below) = Gaps(page, layout, Label, true);
		AssertThat(Mathf.IsEqualApprox(above, below)).OverrideFailureMessage($"{above} {below}").IsTrue();

		// The dock's medallions are clearly larger than the map's own (68 of 1254 design units across).
		AssertThat(layout.DockRadius > 1.5f * (68f * 0.5f * layout.Unit)).IsTrue();

		// A page whose height limits the map: the strip is used, the map still centred, and smaller than the width allows.
		var shortPage = new Rect2(0f, 0f, 400f, 440f);
		Engine_UiWorldMapPicture.PageLayout squat = Engine_UiWorldMapPicture.Layout(shortPage, design, 4, Label);
		AssertThat(squat.Map.Size.X < shortPage.Size.X * 0.9f).IsTrue();
		AssertThat(squat.Map.End.Y <= shortPage.End.Y && squat.LabelTop - Label >= shortPage.Position.Y).IsTrue();
		AssertThat(Mathf.IsEqualApprox(squat.Map.GetCenter().X, shortPage.GetCenter().X)).IsTrue();
		(above, below) = Gaps(shortPage, squat, Label, true);
		AssertThat(Mathf.IsEqualApprox(above, below)).OverrideFailureMessage($"{above} {below}").IsTrue();

		// The same page with no dock: no strip, so the map takes it and is larger, and it is centred by itself.
		Engine_UiWorldMapPicture.PageLayout bare = Engine_UiWorldMapPicture.Layout(shortPage, design, 0, Label);
		AssertThat(bare.Map.Size.X > squat.Map.Size.X + 20f).IsTrue();
		(above, below) = Gaps(shortPage, bare, Label, false);
		AssertThat(Mathf.IsEqualApprox(above, below)).OverrideFailureMessage($"{above} {below}").IsTrue();
	}

	[TestCase]
	public void TheDockStandsInOneCentredRowInsideThePage()
	{
		var page = new Rect2(-150f, -220f, 300f, 440f);
		var design = new Vector2(1254f, 1254f);
		foreach (int count in new[] { 1, 4, 6, 10 })
		{
			Engine_UiWorldMapPicture.PageLayout layout = Engine_UiWorldMapPicture.Layout(page, design, count, 28f);
			float left = float.MaxValue;
			float right = float.MinValue;
			for (int i = 0; i < count; ++i)
			{
				Vector2 at = Engine_UiWorldMapPicture.DockAt(layout, page.GetCenter().X, i, count);
				AssertThat(Mathf.IsEqualApprox(at.Y, layout.DockY)).IsTrue();
				left = Mathf.Min(left, at.X - layout.DockRadius);
				right = Mathf.Max(right, at.X + layout.DockRadius);
				if (i > 0)
				{
					Vector2 before = Engine_UiWorldMapPicture.DockAt(layout, page.GetCenter().X, i - 1, count);
					AssertThat(at.X - before.X >= (2f * layout.DockRadius) - 0.001f).OverrideFailureMessage($"{count}").IsTrue();
				}
			}

			AssertThat(left >= page.Position.X && right <= page.End.X).OverrideFailureMessage($"{count}").IsTrue();
			AssertThat(Mathf.IsEqualApprox((left + right) * 0.5f, page.GetCenter().X)).OverrideFailureMessage($"{count}").IsTrue();
		}
	}

	[TestCase]
	public void ThePadReachesTheDockFromTheMap()
	{
		// A map region above a dock slot, in design units the way the page states them: the dock lies below the art.
		var page = new Rect2(-150f, -220f, 300f, 440f);
		var design = new Vector2(1000f, 1000f);
		Engine_UiWorldMapPicture.PageLayout layout = Engine_UiWorldMapPicture.Layout(page, design, 2, 28f);
		Vector2 onMap = Engine_UiWorldMapPicture.Place(layout.Map, design, new Vector2(500f, 900f));
		var placed = new List<Vector2>
		{
			onMap, Engine_UiWorldMapPicture.DockAt(layout, page.GetCenter().X, 0, 2),
			Engine_UiWorldMapPicture.DockAt(layout, page.GetCenter().X, 1, 2),
		};
		var inDesign = new List<Vector2>();
		foreach (Vector2 at in placed)
		{
			inDesign.Add(Engine_UiWorldMapPicture.ToDesign(layout.Map, design, at));
		}

		AssertThat(inDesign[1].Y > design.Y && inDesign[2].Y > design.Y).IsTrue();
		var all = new List<bool> { true, true, true };
		int down = Engine_UiWorldMapPicture.Nearest(inDesign, all, 0, new Vector2(0f, 1f));
		AssertThat(down == 1 || down == 2).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.Nearest(inDesign, all, 1, new Vector2(1f, 0f))).IsEqual(2);
		AssertThat(Engine_UiWorldMapPicture.Nearest(inDesign, all, 2, new Vector2(-1f, 0f))).IsEqual(1);
		AssertThat(Engine_UiWorldMapPicture.Nearest(inDesign, all, 1, new Vector2(0f, -1f))).IsEqual(0);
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
	public void TheMapRowAndTheRegionsHeaderStandThePictureWhateverTheTurn()
	{
		Engine_UiWorldMapPicture.Reset();
		var (_, map, regions, quests) = List();

		AssertThat(Engine_UiWorldMapPicture.IsMapRow(map)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.Standing(map)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.Standing(regions)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.Standing(quests)).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.Standing(quests.Children[0])).IsFalse();

		// A row that is not host-only is not the picture's, whatever it is called.
		var impostor = new Engine_UiExpandableMenu.Item(Engine_UiWorldMapPicture.RowName, "x") { Parent = map.Parent };
		AssertThat(Engine_UiWorldMapPicture.IsMapRow(impostor)).IsFalse();

		// The picture's own row is the picture even after a turn on to a readout, which only a region row has.
		Engine_UiWorldMapPicture.LeavePicture();
		AssertThat(Engine_UiWorldMapPicture.Standing(map)).IsTrue();
		AssertThat(Engine_UiWorldMapPicture.Standing(regions.Children[0])).IsFalse();
		Engine_UiWorldMapPicture.Prefer();
		AssertThat(Engine_UiWorldMapPicture.Standing(regions.Children[0])).IsTrue();

		// The same pages switch for the map row as for a region row.
		IReadOnlyDictionary<string, bool> active = Engine_UiWorldMapPicture.Active(map);
		AssertThat(active["Foreground.Book.Pages.Page2"]).IsTrue();
		AssertThat(active["Foreground.Book.Pages.Page1"]).IsFalse();
		AssertThat(Engine_UiWorldMapPicture.Active(quests).Count).IsEqual(0);

		// The answer is a fixed table, not a new one each time the book refills.
		AssertThat(Engine_UiWorldMapPicture.Active(map)).IsSame(Engine_UiWorldMapPicture.Active(regions));
		AssertThat(Engine_UiWorldMapPicture.Active(quests)).IsSame(Engine_UiWorldMapPicture.Active(null));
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

	[TestCase]
	public void TheRestingMouseDoesNotUndoABackAndTheHighlightIsWantedUntilItLands()
	{
		var none = new Engine_UiWorldMapPicture.HoverState(-1, -1);

		// The pointer moves onto medallion 3, which has a row and is not selected: it is hovered and wanted.
		var state = Engine_UiWorldMapPicture.HoverStep(none, true, 3, true, -1, -1);
		AssertThat(state).IsEqual(new Engine_UiWorldMapPicture.HoverState(3, 3));

		// The highlight was refused mid-slide: still wanted on a frame the pointer is at rest.
		state = Engine_UiWorldMapPicture.HoverStep(state, false, -1, false, -1, -1);
		AssertThat(state.Want).IsEqual(3);

		// It lands: no longer wanted, still hovered (the card and the grow follow it).
		state = Engine_UiWorldMapPicture.HoverStep(state, false, -1, false, 3, -1);
		AssertThat(state).IsEqual(new Engine_UiWorldMapPicture.HoverState(3, -1));
		state = Engine_UiWorldMapPicture.HoverStep(state, false, -1, false, 3, 3);
		AssertThat(state).IsEqual(new Engine_UiWorldMapPicture.HoverState(3, -1));

		// Back closes the folder and the cursor goes to the header (-1) while the mouse rests: the hover is
		// forgotten and nothing is wanted, so nothing puts the highlight back.
		state = Engine_UiWorldMapPicture.HoverStep(state, false, -1, false, -1, 3);
		AssertThat(state).IsEqual(none);
		state = Engine_UiWorldMapPicture.HoverStep(state, false, -1, false, -1, -1);
		AssertThat(state).IsEqual(none);

		// The pad moves the cursor to 5 while the mouse rests on 3: the mouse's hover is forgotten.
		state = Engine_UiWorldMapPicture.HoverStep(new Engine_UiWorldMapPicture.HoverState(3, -1), false, -1, false, 5, 3);
		AssertThat(state).IsEqual(none);

		// A medallion with no row is hovered but wanted for nothing; moving off to empty page clears both.
		state = Engine_UiWorldMapPicture.HoverStep(none, true, 4, false, 2, 2);
		AssertThat(state).IsEqual(new Engine_UiWorldMapPicture.HoverState(4, -1));
		state = Engine_UiWorldMapPicture.HoverStep(state, true, -1, false, 2, 2);
		AssertThat(state).IsEqual(none);

		// The pointer moving onto the medallion the cursor is already on wants nothing.
		state = Engine_UiWorldMapPicture.HoverStep(none, true, 2, true, 2, 2);
		AssertThat(state).IsEqual(new Engine_UiWorldMapPicture.HoverState(2, -1));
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
		AssertThat(File.Exists(Path.Combine(worldmap, "albion.jpg"))).IsTrue();
		AssertThat(File.Exists(Path.Combine(worldmap, "albion.jpg.import"))).IsTrue();
		AssertThat(File.ReadAllText(Path.Combine(worldmap, "albion.jpg.import"))
			.Contains("source_file=\"" + Engine_UiWorldMapPicture.MapAsset + "\"")).IsTrue();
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
		AssertThat(File.ReadAllText(Path.Combine(worldmap, "albion.jpg.import")).Contains("mipmaps/generate=true")).IsTrue();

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
}
