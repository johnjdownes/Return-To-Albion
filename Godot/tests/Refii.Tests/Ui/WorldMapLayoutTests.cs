namespace Refii.Tests.Ui;

using System.Collections.Generic;
using Godot;
using GdUnit4;
using Refii.Titles.Fable2;
using Refii.Ui;
using static GdUnit4.Assertions;

/// <summary>
/// The picture world map's layout, pointer and card rules that run with no Godot runtime: the fixed info panel, what
/// a pointer picks, the medallions against the names painted into the art, and the card before and beyond its room.
/// </summary>
[TestSuite]
public sealed class WorldMapLayoutTests
{
	private static Engine_UiWorldMapPicture.MapData Shipped() =>
		Engine_UiWorldMapPicture.Parse(RepoSourceHelper.ReadRepoFile("Godot/assets/ui/worldmap/albion.json"))!;

	private static string Said(string key, params object[] args) =>
		args.Length == 0 ? key : key + ":" + string.Join(",", args);

	[TestCase]
	public void ThePanelIsAFixedShareOfTheColumnSoTheListNeverChangesHeight()
	{
		var canvas = new Rect2(-640f, -360f, 1280f, 720f);
		Engine_UiWorldMapPicture.FullLayout layout = Engine_UiWorldMapPicture.Full(canvas, Shipped().Size, 510f);
		AssertThat(layout.Panel.Position).IsEqual(layout.Column.Position);
		AssertThat(layout.Panel.Size.X).IsEqual(layout.Column.Size.X);
		AssertThat(Mathf.IsEqualApprox(layout.Panel.Size.Y, Engine_UiWorldMapPicture.PanelShare * layout.Column.Size.Y)).IsTrue();

		// At the design size the list holds eight still rows: the rows' centres run from half a row under the list's
		// top to half a row above its foot.
		float half = 34f * GameUi.WorldListScale;

		// The slot constants, not the view's statics: those make Godot names, which the plain test host cannot.
		int at = Engine_UiExpandableMenu.HighlightSlot;
		float pitch = (Engine_UiMenuConstants.Slots[at - 1].Position.Y - Engine_UiMenuConstants.Slots[at].Position.Y) *
			GameUi.WorldListScale;
		int rows = 1 + (int)((layout.List.Size.Y - (2f * half)) / pitch);
		AssertThat(rows).IsEqual(8);
	}

	[TestCase]
	public void APointerPicksTheMedallionThenTheRowAndOnlyOnAMove()
	{
		AssertThat(Engine_UiWorldMapPicture.PointerPick(true, false, 3, -1)).IsEqual(3);
		AssertThat(Engine_UiWorldMapPicture.PointerPick(false, true, 3, -1)).IsEqual(3);
		AssertThat(Engine_UiWorldMapPicture.PointerPick(true, false, -1, 5)).IsEqual(5);
		AssertThat(Engine_UiWorldMapPicture.PointerPick(false, true, -1, 5)).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.PointerPick(false, false, 3, 5)).IsEqual(-1);
		AssertThat(Engine_UiWorldMapPicture.PointerPick(true, false, -1, -1)).IsEqual(-1);
	}

	/// <summary>
	/// The Bowerstone names are painted into the art; the two medallions beside them, grown and ringed as picked and
	/// "you are here", stay off all three. The banners' rectangles are read off the art, in design units.
	/// </summary>
	[TestCase]
	public void TheBowerstoneMedallionsStandClearOfThePaintedNames()
	{
		Engine_UiWorldMapPicture.MapData data = Shipped();
		float reach = data.Medallion * 0.5f * Engine_UiWorldMapPicture.GrowTo * 1.31f;
		(string Name, Rect2 Area)[] banners =
		{
			("cemetery", new Rect2(704f, 331f, 127f, 53f)),
			("old town", new Rect2(840f, 417f, 100f, 42f)),
			("market", new Rect2(792f, 502f, 118f, 53f)),
		};
		foreach (string id in new[] { "bowerstone_old_town", "bowerstone_market" })
		{
			Vector2 centre = data.Regions[data.IndexOf(id)].Design;
			foreach ((string name, Rect2 area) in banners)
			{
				Vector2 nearest = centre.Clamp(area.Position, area.End);
				AssertThat(centre.DistanceTo(nearest) >= reach).OverrideFailureMessage($"{id} {centre} over {name}").IsTrue();
			}
		}
	}

	[TestCase]
	public void UntilTheStatementLandsTheCardIsTheNameAlone()
	{
		List<string> lines = Engine_UiWorldMapCard.Lines("row name", null, true, false, "REASON", Said);
		AssertThat(string.Join("|", lines)).IsEqual("row name");

		// Nor the hero's mark or the property figures.
		lines = Engine_UiWorldMapCard.Lines(
			"row name", null, true, true, "REASON", Said, new Engine_UiWorldMapCard.PropertyTotals(2, 100, 10, 1, 5));
		AssertThat(string.Join("|", lines)).IsEqual("row name");
	}

	[TestCase]
	public void TheBusiestCardIsCutToWhatFitsLeastImportantFirst()
	{
		var statement = new Engine_UiWorldMapCard.Statement(
			"Oakfield", 3, 2,
			new List<Engine_UiWorldMapCard.Count>
			{
				new(Engine_UiWorldMapCard.Field.SilverKeys, 1, 2),
				new(Engine_UiWorldMapCard.Field.Gargoyles, 1, 2),
				new(Engine_UiWorldMapCard.Field.Chests, 1, 2),
				new(Engine_UiWorldMapCard.Field.DigSpots, 1, 2),
				new(Engine_UiWorldMapCard.Field.DiveSpots, 1, 2),
			},
			false);
		var ranks = new List<int>();
		List<string> lines = Engine_UiWorldMapCard.Lines(
			"Oakfield", statement, true, true, "REASON", Said,
			new Engine_UiWorldMapCard.PropertyTotals(2, 100, 10, 1, 5), ranks);
		AssertThat(ranks.Count).IsEqual(lines.Count - 1);
		string body = string.Join("\n", lines.GetRange(1, lines.Count - 1));
		static float Height(string text) => text.Split('\n').Length * 18f;

		AssertThat(Engine_UiWorldMapCard.FitBody(body, ranks, Height(body), Height)).IsEqual(body);

		// Room for seven of the eleven: the buildings, the hero's mark and the last two counts go.
		AssertThat(Engine_UiWorldMapCard.FitBody(body, ranks, 7f * 18f, Height)).IsEqual(
			"REFII_WORLDMAP_ECONOMY:3\nREFII_WORLDMAP_SILVER_KEYS:1,2\nREFII_WORLDMAP_GARGOYLES:1,2\n" +
			"REFII_WORLDMAP_CHESTS:1,2\nREFII_WORLDMAP_PROPERTY:2,100,10\nREFII_WORLDMAP_PROPERTY_REPAIR:1,5\nREASON");
		AssertThat(Engine_UiWorldMapCard.FitBody(body, ranks, 18f, Height)).IsEqual("REASON");
		AssertThat(Engine_UiWorldMapCard.FitBody(body, ranks, 0f, Height)).IsEqual(string.Empty);
	}
}
