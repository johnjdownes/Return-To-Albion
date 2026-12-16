using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Godot;

namespace Refii.Titles.Fable2;

using Refii.Ui;

/// <summary>
/// THE PICTURE WORLD MAP — the drawn map of Albion that stands as the first page of the world map screen
/// (23): the host-only `WorldMap` row at the top of the list (<see cref="RowName"/>), and a region row's own
/// first page. The art and the marker data are assets (`assets/ui/worldmap/albion.jpg` and `albion.json`: the
/// size the medallions are authored against, the medallion's diameter, and each region's id, label, icon and
/// place in those design units, y down; the regions marked `dock` are not on the map and stand in a row: in the strip painted along the art's
/// foot (`dock_band`) when it has one, else along the page's foot). Everything the player is told is the guest's: the medallions are bound to the guest's own
/// region rows (type 41, id `index + 999`), hovering or picking one moves the list's highlight onto its row —
/// the lever a list click uses — so the guest fills its own region page, and A on a visited region is that
/// row's own A (the guest's stop chooser). Nothing about travel is decided here.
///
/// This class is the pure part: the data, the placement and hit rules, the pad's jump to the nearest marker,
/// the row-to-region binding, the page turn. The statement the hover card reads is
/// <see cref="Engine_UiWorldMapCard"/>; the pixels are <see cref="Engine_UiWorldMapGlyphs"/>; the nodes are
/// <see cref="Engine_UiWorldMapPictureView"/>; the frame's drive is `GameUi.WorldMapPicture`.
///
/// THE PAGE. The picture stands in the slot of the book's `Page2` (the minimap): its own art and legend are
/// hidden and the view stands under `Page2.Contents`, laid out from the page's own bounds (<see cref="Layout"/>),
/// so the book's slide and fold carry it. A region row's pages are then three: the picture first, the readout
/// (`Page1`), the minimap (`Page2`'s own art) — a stick turn to the right moves on, to the left moves back. The
/// `WorldMap` row has the picture alone.
/// </summary>
public static class Engine_UiWorldMapPicture
{
	/// <summary>The folder the art and the data stand in; a region's `icon` is a path under it.</summary>
	public const string Folder = "res://assets/ui/worldmap/";

	/// <summary>The map art, an imported texture (a committed `.import` beside it).</summary>
	public const string MapAsset = Folder + "albion.jpg";

	/// <summary>The marker data, read as bytes (a `.json` is not imported, so the export presets include it).</summary>
	public const string DataAsset = Folder + "albion.json";

	/// <summary>The name of the host-only first row of the world map's list: the picture's own row.</summary>
	public const string RowName = "WorldMap";

	/// <summary>The row's text key (<see cref="Refii.Text.Engine_OwnWords"/>).</summary>
	public const string RowTag = "REFII_F2_MAP_PICTURE";

	/// <summary>The medallion's diameter in design units when the data does not state one.</summary>
	public const float DefaultMedallion = 68f;

	/// <summary>Where an enabled mod ships its overlay: the entry in its package, read with the mods' UI data.</summary>
	public const string ModDataEntry = "ui/worldmap/albion.json";

	/// <summary>The folder in a mod's package its icons stand in; a mod region's `icon` is a path under it.</summary>
	public const string ModIconFolder = "ui/worldmap/";

	/// <summary>The most pixels a mod's icon is decoded to along its longer side.</summary>
	public const int ModIconLimit = 256;

	/// <summary>
	/// A merged mod icon (`mod:&lt;mod&gt;|&lt;path&gt;`) as the mod that named it and the path inside its folder; null for a project icon.
	/// </summary>
	public static (string Mod, string Path)? ModIconOf(string icon)
	{
		if (!icon.StartsWith(ModIconPrefix, System.StringComparison.Ordinal))
		{
			return null;
		}

		int bar = icon.IndexOf('|', ModIconPrefix.Length);
		return bar <= ModIconPrefix.Length ? null : (icon[ModIconPrefix.Length..bar], icon[(bar + 1)..]);
	}

	/// <summary>What a mod's icon path starts with once merged, so the art's loader reads it from the mod, not the project.</summary>
	public const string ModIconPrefix = "mod:";

	/// <summary>The row type of a region, `sub_829A3A30`'s spawn.</summary>
	private const int RegionEventType = 41;

	/// <summary>
	/// One region as the data states it: the id, the label, the place of its medallion's centre in design units
	/// (y down; zero for a dock region, which has none), the icon (a path under <see cref="Folder"/>, empty for
	/// none) and whether it stands in the dock rather than on the map.
	/// </summary>
	public readonly record struct Region(string Id, string Label, Vector2 Design, string Icon = "", bool Dock = false)
	{
		/// <summary>The icon's resource path, or empty when the region names none.</summary>
		public string IconPath => Icon.Length == 0 ? string.Empty : Icon.StartsWith(ModIconPrefix, System.StringComparison.Ordinal) ? Icon : Folder + Icon;
	}

	/// <summary>
	/// The data file: the size the places are authored against, the medallion's diameter in those units, and the
	/// regions (those on the map and the dock's). <paramref name="DockBand"/> is the empty strip painted in the art
	/// that the dock's row stands in: its top and bottom in design units (y down); <see cref="Vector2.Zero"/> when the
	/// art has none, and the dock then stands in a strip of its own below the art.
	/// </summary>
	public sealed record MapData(
		Vector2 Size, IReadOnlyList<Region> Regions, float Medallion = DefaultMedallion, Vector2 DockBand = default)
	{
		/// <summary>Whether the art has a painted strip for the dock.</summary>
		public bool HasDockBand => HasBand(DockBand);

		/// <summary>The index of the region with that id, or -1.</summary>
		public int IndexOf(string id)
		{
			for (int i = 0; i < Regions.Count; ++i)
			{
				if (Regions[i].Id == id)
				{
					return i;
				}
			}

			return -1;
		}

		/// <summary>How many of the regions stand in the dock.</summary>
		public int DockCount
		{
			get
			{
				int count = 0;
				foreach (Region region in Regions)
				{
					if (region.Dock)
					{
						++count;
					}
				}

				return count;
			}
		}
	}

	// ---------------------------------------------------------------------------------------
	// THE DATA
	// ---------------------------------------------------------------------------------------

	private static MapData? _data;

	private static bool _loaded;

	/// <summary>The data was looked for and is missing or unreadable: no row stands the picture, and the readout stands as it did before the picture existed.</summary>
	private static bool _missing;

	/// <summary>The data file's regions, read once from the project; null when it is missing or unreadable.</summary>
	public static MapData? Data
	{
		get
		{
			if (!_loaded)
			{
				_loaded = true;
				_data = Load();
				_missing = _data is null;
			}

			return _data;
		}
	}

	private static MapData? Load()
	{
		if (!Godot.FileAccess.FileExists(DataAsset))
		{
			GD.PushWarning($"[worldmap-picture] {DataAsset} is missing — the picture map stays down");
			return null;
		}

		MapData? data = Parse(Encoding.UTF8.GetString(Godot.FileAccess.GetFileAsBytes(DataAsset)));
		if (data is null)
		{
			GD.PushWarning($"[worldmap-picture] {DataAsset} is not a map file — the picture map stays down");
			return null;
		}

		// ENABLED MODS' OVERLAYS, lowest priority first so the highest applies last, as every other mod UI data does.
		foreach ((string mod, string text) in Refii.Mods.ModEntries.ReadEnabledText(ModDataEntry))
		{
			data = Overlay(data, text, mod, warning => GD.PushWarning($"[worldmap-picture] {warning}"));
		}

		return data;
	}

	/// <summary>The "here" ring's radius as a multiple of the (drawn) medallion's.</summary>
	public const float HereRing = 1.24f;

	/// <summary>How far below a dock medallion's centre its name starts: clear of the grown medallion and of the "here" ring about it.</summary>
	public static float LabelDrop(float radius) => Mathf.Max(radius * GrowTo * HereRing, (radius * GrowTo) + 2f);

	/// <summary>Whether a dock band (top, bottom; zero for none) names a strip.</summary>
	public static bool HasBand(Vector2 band) => band.Y > band.X;

	/// <summary>
	/// A mod's regions merged over <paramref name="data"/> by id: a region the mod names that the map has is
	/// replaced field by field (only what the entry states changes), one it has not is added. The map's size,
	/// the dock band and the medallion's diameter stay the game's. An entry is skipped, with a warning, when it has no id, a place
	/// off the map (or on it but reaching into the dock band), an icon path that leaves the mod's folder, or — new and not a dock region — no place; the rest
	/// of the file still applies. Text that is not an object with `regions` changes nothing.
	/// </summary>
	public static MapData Overlay(MapData data, string json, string mod, System.Action<string>? warn = null)
	{
		JsonDocument document;
		try
		{
			document = JsonDocument.Parse(json);
		}
		catch (JsonException)
		{
			warn?.Invoke($"{mod}: {ModDataEntry} is not JSON; ignored");
			return data;
		}

		using (document)
		{
			if (document.RootElement.ValueKind != JsonValueKind.Object ||
				!document.RootElement.TryGetProperty("regions", out JsonElement regions) ||
				regions.ValueKind != JsonValueKind.Array)
			{
				warn?.Invoke($"{mod}: {ModDataEntry} has no regions list; ignored");
				return data;
			}

			var list = new List<Region>(data.Regions);
			foreach (JsonElement entry in regions.EnumerateArray())
			{
				if (entry.ValueKind != JsonValueKind.Object ||
					!entry.TryGetProperty("id", out JsonElement idNode) || idNode.ValueKind != JsonValueKind.String ||
					string.IsNullOrEmpty(idNode.GetString()))
				{
					warn?.Invoke($"{mod}: a region with no id; skipped");
					continue;
				}

				string id = idNode.GetString()!;
				int at = list.FindIndex(region => region.Id == id);
				Region region = at >= 0 ? list[at] : new Region(id, id, Vector2.Zero);
				if (entry.TryGetProperty("label", out JsonElement label) && label.ValueKind == JsonValueKind.String &&
					!string.IsNullOrEmpty(label.GetString()))
				{
					region = region with { Label = label.GetString()! };
				}

				if (entry.TryGetProperty("icon", out JsonElement icon) && icon.ValueKind == JsonValueKind.String)
				{
					string path = icon.GetString() ?? string.Empty;
					if (path.Length != 0 && (path.Contains("..", System.StringComparison.Ordinal) || path.StartsWith('/') ||
						path.Contains('\\') || path.Contains(':') || path.Contains('|') || FormatOf(path) == ArtFormat.None))
					{
						warn?.Invoke($"{mod}: region '{id}' has an icon '{path}' that is not a picture inside its folder; skipped");
						continue;
					}

					region = region with { Icon = path.Length == 0 ? string.Empty : ModIconPrefix + mod + "|" + path };
				}

				bool dock = entry.TryGetProperty("dock", out JsonElement docked)
					? docked.ValueKind == JsonValueKind.True
					: region.Dock;
				bool stated = entry.TryGetProperty("x", out JsonElement x) && entry.TryGetProperty("y", out JsonElement y) &&
					x.ValueKind == JsonValueKind.Number && y.ValueKind == JsonValueKind.Number;
				Vector2 place = region.Design;
				if (stated)
				{
					place = new Vector2(entry.GetProperty("x").GetSingle(), entry.GetProperty("y").GetSingle());
					if (!float.IsFinite(place.X) || !float.IsFinite(place.Y) || place.X < 0f || place.Y < 0f ||
						place.X > data.Size.X || place.Y > data.Size.Y)
					{
						warn?.Invoke($"{mod}: region '{id}' is placed off the map; skipped");
						continue;
					}

					if (!dock && data.HasDockBand && place.Y + (data.Medallion * 0.5f) > data.DockBand.X)
					{
						warn?.Invoke($"{mod}: region '{id}' is placed in the dock band; skipped");
						continue;
					}
				}
				else if (at < 0 && !dock)
				{
					warn?.Invoke($"{mod}: region '{id}' is new and has no x and y (or dock); skipped");
					continue;
				}
				else if (at >= 0 && region.Dock && !dock)
				{
					warn?.Invoke($"{mod}: region '{id}' leaves the dock with no x and y; skipped");
					continue;
				}

				region = region with { Design = dock ? Vector2.Zero : place, Dock = dock };
				if (at >= 0)
				{
					list[at] = region;
				}
				else
				{
					list.Add(region);
				}
			}

			return data with { Regions = list };
		}
	}

	/// <summary>
	/// A data file's text as <see cref="MapData"/>: `size` [w, h], `medallion` (the diameter, optional) and
	/// `regions` of `id`, `label`, `icon`, `x`, `y` — or `dock: true` and no place, for a region that is not on
	/// the map (extra keys, such as the roads of an older file, are ignored). Null for text that is not that,
	/// or has a size or medallion that is not positive, or no region, or a region off the dock with no place. The
	/// optional `dock_band` [top, bottom] (design units, y down) is the painted strip the dock stands in; absent
	/// means none, and one that is not two numbers with 0 &lt;= top &lt; bottom &lt;= the size's height refuses the file.
	/// </summary>
	public static MapData? Parse(string json)
	{
		try
		{
			using JsonDocument document = JsonDocument.Parse(json);
			JsonElement root = document.RootElement;
			if (root.ValueKind != JsonValueKind.Object ||
				!root.TryGetProperty("size", out JsonElement size) || size.ValueKind != JsonValueKind.Array ||
				size.GetArrayLength() != 2 ||
				!root.TryGetProperty("regions", out JsonElement regions) || regions.ValueKind != JsonValueKind.Array)
			{
				return null;
			}

			var extent = new Vector2(size[0].GetSingle(), size[1].GetSingle());
			if (extent.X <= 0f || extent.Y <= 0f)
			{
				return null;
			}

			float medallion = DefaultMedallion;
			if (root.TryGetProperty("medallion", out JsonElement diameter))
			{
				medallion = diameter.GetSingle();
				if (medallion <= 0f)
				{
					return null;
				}
			}

			Vector2 band = Vector2.Zero;
			if (root.TryGetProperty("dock_band", out JsonElement bandNode))
			{
				if (bandNode.ValueKind != JsonValueKind.Array || bandNode.GetArrayLength() != 2 ||
					bandNode[0].ValueKind != JsonValueKind.Number || bandNode[1].ValueKind != JsonValueKind.Number)
				{
					return null;
				}

				band = new Vector2(bandNode[0].GetSingle(), bandNode[1].GetSingle());
				if (!float.IsFinite(band.X) || !float.IsFinite(band.Y) || band.X < 0f || band.X >= band.Y || band.Y > extent.Y)
				{
					return null;
				}
			}

			var list = new List<Region>(regions.GetArrayLength());
			foreach (JsonElement entry in regions.EnumerateArray())
			{
				string id = entry.GetProperty("id").GetString() ?? string.Empty;
				if (id.Length == 0)
				{
					continue;
				}

				bool dock = entry.TryGetProperty("dock", out JsonElement docked) && docked.ValueKind == JsonValueKind.True;
				list.Add(new Region(
					id, entry.TryGetProperty("label", out JsonElement label) ? label.GetString() ?? id : id,
					dock ? Vector2.Zero : new Vector2(entry.GetProperty("x").GetSingle(), entry.GetProperty("y").GetSingle()),
					entry.TryGetProperty("icon", out JsonElement icon) ? icon.GetString() ?? string.Empty : string.Empty,
					dock));
			}

			return list.Count == 0 ? null : new MapData(extent, list, medallion, band);
		}
		catch (System.Exception ex) when (ex is JsonException or System.InvalidOperationException or
			System.FormatException or KeyNotFoundException)
		{
			return null;
		}
	}

	// ---------------------------------------------------------------------------------------
	// PLACEMENT
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// The picture's rectangle in page units, y UP (the book's own): <paramref name="width"/> wide, as tall as the
	/// design's aspect gives, centred on <paramref name="centre"/>. The rect's position is its bottom-left corner.
	/// </summary>
	public static Rect2 Fit(Vector2 centre, float width, Vector2 design)
	{
		float height = design.X > 0f ? width * design.Y / design.X : width;
		return new Rect2(centre.X - (width * 0.5f), centre.Y - (height * 0.5f), width, height);
	}

	/// <summary>A place in design units (y down) as a place in the page rect (y up).</summary>
	public static Vector2 Place(Rect2 rect, Vector2 design, Vector2 at) =>
		new(
			rect.Position.X + (at.X / design.X * rect.Size.X),
			rect.Position.Y + ((1f - (at.Y / design.Y)) * rect.Size.Y));

	/// <summary>A place in the page rect (y up) as a place in design units (y down): <see cref="Place"/> backwards.</summary>
	public static Vector2 ToDesign(Rect2 rect, Vector2 design, Vector2 local) =>
		new(
			(local.X - rect.Position.X) / rect.Size.X * design.X,
			(1f - ((local.Y - rect.Position.Y) / rect.Size.Y)) * design.Y);

	/// <summary>The index of the placed marker nearest <paramref name="local"/> within <paramref name="radius"/>, or -1.</summary>
	public static int MarkerAt(IReadOnlyList<Vector2> placed, Vector2 local, float radius)
	{
		int best = -1;
		float bestDistance = radius * radius;
		for (int i = 0; i < placed.Count; ++i)
		{
			float distance = placed[i].DistanceSquaredTo(local);
			if (distance <= bestDistance)
			{
				bestDistance = distance;
				best = i;
			}
		}

		return best;
	}

	/// <summary>
	/// The index of the placed medallion under <paramref name="local"/>, or -1: each medallion is hit within its
	/// own DRAWN radius (<paramref name="radii"/>, which grows while it is hovered), and where two overlap the
	/// pointer is given to the one whose centre is nearest, measured against its radius so a small medallion is
	/// not swallowed by a large one beside it.
	/// </summary>
	public static int MarkerAt(IReadOnlyList<Vector2> placed, IReadOnlyList<float> radii, Vector2 local)
	{
		int best = -1;
		float bestFraction = 1f;
		for (int i = 0; i < placed.Count && i < radii.Count; ++i)
		{
			float radius = radii[i];
			if (radius <= 0f)
			{
				continue;
			}

			float fraction = placed[i].DistanceTo(local) / radius;
			if (fraction <= bestFraction)
			{
				bestFraction = fraction;
				best = i;
			}
		}

		return best;
	}

	/// <summary>Which medallion the pointer last moved onto (-1 for none) and which one the picture has still to put the list's highlight on (-1 for none).</summary>
	public readonly record struct HoverState(int Hover, int Want);

	/// <summary>
	/// THE POINTER ACTS ON THE LIST ONLY WHEN IT MOVES. A mouse at rest over a medallion must not keep putting
	/// the highlight back, or a Back (Esc) that closed the Regions folder would be undone the next frame and a
	/// reopened screen would jump to a stale region. So: the hover is the medallion the pointer is over on a
	/// frame it moved; the picture <i>wants</i> the highlight on it (when it has a row, and is not already there)
	/// until it gets there — a highlight refused mid-slide is asked again — and gives up the moment the cursor
	/// is moved by any other route (the pad, a collapse, the list's own click): then the hover is forgotten too,
	/// since the pointer has said nothing since.
	/// </summary>
	/// <param name="was">Last frame's state.</param>
	/// <param name="moved">Whether the pointer moved this frame.</param>
	/// <param name="hit">The medallion under the pointer now (only read when it moved), or -1.</param>
	/// <param name="hitHasRow">Whether that medallion has a guest row to highlight.</param>
	/// <param name="selected">The medallion the list's highlight is on, or -1.</param>
	/// <param name="selectedWas">The same, last frame.</param>
	public static HoverState HoverStep(
		HoverState was, bool moved, int hit, bool hitHasRow, int selected, int selectedWas)
	{
		int hover = was.Hover;
		int want = was.Want;
		if (selected != selectedWas && (want < 0 || selected != want))
		{
			hover = -1;
			want = -1;
		}

		if (moved)
		{
			hover = hit;
			want = hit >= 0 && hitHasRow && hit != selected ? hit : -1;
		}

		if (want == selected)
		{
			want = -1;
		}

		return new HoverState(hover, want);
	}

	/// <summary>
	/// Where the page's picture and its dock stand: the map's square (y up), the dock's row, and the sizes the
	/// dock's medallions take.
	/// </summary>
	/// <param name="Map">The map art's rectangle in the page's units, square-fitted to the art's aspect.</param>
	/// <param name="Unit">Page units per design unit of the map.</param>
	/// <param name="DockY">The dock medallions' centre height.</param>
	/// <param name="DockRadius">The dock medallions' radius.</param>
	/// <param name="DockStep">The distance between neighbouring dock medallions, and the width a label may take.</param>
	/// <param name="LabelTop">The height of the top of a dock label.</param>
	/// <param name="SingleLine">The dock stands in the art's own band: its names are one line, drawn just under the medallion at rest.</param>
	public readonly record struct PageLayout(
		Rect2 Map, float Unit, float DockY, float DockRadius, float DockStep, float LabelTop, bool SingleLine = false);

	/// <summary>
	/// THE PICTURE FILLS ITS PAGE. From the page's own bounds (y up) it first settles the dock's row — the dock is
	/// the only way to the downloadable regions, so its medallions are made large: each a radius of nine
	/// hundredths of the page's width (clearly larger than the map's own, which are small beside the art), or
	/// less where the row of <paramref name="dockCount"/> has no more room, in one centred row — then the strip
	/// those and the names under them (<paramref name="labelHeight"/> tall) take. The map is then as large as the
	/// page allows (as wide as the page less a margin, and as tall as is left once the strip and the margins are
	/// taken from the height), keeping the art's aspect, and the map and the dock together are centred in the
	/// page. With no dock there is no strip and the map takes the room.
	/// <para>
	/// With a <paramref name="dockBand"/> (top and bottom in design units, y down; zero for none) and a dock, the
	/// art carries its own strip: none is reserved, the map takes the whole page less its margins, and the row
	/// stands inside the band — its radius (from the map's width, not the page's) capped so the medallion at rest,
	/// the room its grown size needs below the centre, and one name line fit the band's height, the block centred in
	/// the band. The cap is on the resting size: a medallion grown by a hover may spill past the band's top.
	/// </para>
	/// </summary>
	public static PageLayout Layout(
		Rect2 page, Vector2 design, int dockCount, float labelHeight, Vector2 dockBand = default)
	{
		if (dockCount > 0 && HasBand(dockBand) && design.Y > 0f)
		{
			return LayoutInBand(page, design, dockCount, labelHeight, dockBand);
		}

		float width = page.Size.X;
		float margin = Mathf.Max(2f, 0.035f * Mathf.Min(width, page.Size.Y));
		float usable = Mathf.Max(1f, width - (2f * margin));

		// The dock first: its radius, the row's step, and the strip they and their names need.
		int count = Mathf.Max(1, dockCount);
		float radius = Mathf.Max(2f, width * 0.09f);
		float step = Mathf.Min(radius * 2.5f, usable / count);
		radius = Mathf.Min(radius, step * 0.45f);
		float strip = dockCount > 0 ? (2f * radius * 1.35f) + labelHeight + 5f : 0f;

		// Then the map in what is left, and the block of both centred.
		float available = Mathf.Max(1f, page.Size.Y - (2f * margin) - strip);
		float aspect = design.X > 0f ? design.Y / design.X : 1f;
		float mapWidth = Mathf.Min(usable, available / Mathf.Max(0.01f, aspect));
		float mapHeight = mapWidth * aspect;
		float block = mapHeight + strip;
		float top = page.End.Y - margin - Mathf.Max(0f, (page.Size.Y - (2f * margin) - block) * 0.5f);
		var map = new Rect2(page.GetCenter().X - (mapWidth * 0.5f), top - mapHeight, mapWidth, mapHeight);
		float unit = design.X > 0f ? mapWidth / design.X : 1f;

		float dockY = map.Position.Y - 3f - (radius * 1.35f);
		return new PageLayout(map, unit, dockY, radius, step, dockY - (radius * 1.35f) - 2f);
	}

	private static PageLayout LayoutInBand(Rect2 page, Vector2 design, int dockCount, float labelHeight, Vector2 band)
	{
		float margin = Mathf.Max(2f, 0.035f * Mathf.Min(page.Size.X, page.Size.Y));
		float usable = Mathf.Max(1f, page.Size.X - (2f * margin));
		float available = Mathf.Max(1f, page.Size.Y - (2f * margin));
		float aspect = design.X > 0f ? design.Y / design.X : 1f;
		float mapWidth = Mathf.Min(usable, available / Mathf.Max(0.01f, aspect));
		float mapHeight = mapWidth * aspect;
		var map = new Rect2(
			page.GetCenter().X - (mapWidth * 0.5f), page.GetCenter().Y - (mapHeight * 0.5f), mapWidth, mapHeight);
		float unit = design.X > 0f ? mapWidth / design.X : 1f;

		float bandTop = Place(map, design, new Vector2(0f, band.X)).Y;
		float bandBottom = Place(map, design, new Vector2(0f, band.Y)).Y;
		float bandHeight = bandTop - bandBottom;

		// One name line is kept (half the two-line label height); a hovered medallion may grow past the band.
		float line = labelHeight * 0.5f;
		float radius = Mathf.Max(2f, mapWidth * 0.09f);
		float step = Mathf.Min(radius * 2.5f, mapWidth / dockCount);
		radius = Mathf.Min(radius, step * 0.45f);
		radius = Mathf.Max(2f, Mathf.Min(radius, (bandHeight - line - 4f) / (1f + (HereRing * GrowTo))));

		float drop = LabelDrop(radius);
		float block = radius + drop + line;
		float dockY = ((bandTop + bandBottom) * 0.5f) + (block * 0.5f) - radius;
		return new PageLayout(map, unit, dockY, radius, step, dockY - drop, true);
	}

	/// <summary>The centre of dock slot <paramref name="index"/> of <paramref name="count"/>, in the page's units.</summary>
	public static Vector2 DockAt(in PageLayout layout, float pageCentreX, int index, int count) =>
		new(pageCentreX + ((index - ((count - 1) * 0.5f)) * layout.DockStep), layout.DockY);

	/// <summary>
	/// The marker the pad jumps to from marker <paramref name="from"/> when pushed <paramref name="direction"/>
	/// (x right, y DOWN, as the stick and the design both read), among the markers with a row; -1 for none. A
	/// candidate must lie ahead along the push and inside a cone about it (its sideways offset at most twice its
	/// way ahead, about 63 degrees either side); the nearest by way ahead plus twice the sideways offset wins, so
	/// a straight neighbour beats a nearer one off to the side. A diagonal push is its own direction.
	/// </summary>
	public static int Nearest(
		IReadOnlyList<Vector2> design, IReadOnlyList<bool> reachable, int from, Vector2 direction)
	{
		if (from < 0 || from >= design.Count || direction == Vector2.Zero)
		{
			return -1;
		}

		Vector2 axis = direction.Normalized();
		int best = -1;
		float bestScore = float.MaxValue;
		for (int i = 0; i < design.Count; ++i)
		{
			if (i == from || !reachable[i])
			{
				continue;
			}

			Vector2 offset = design[i] - design[from];
			float ahead = offset.Dot(axis);
			float across = Mathf.Abs((offset.X * axis.Y) - (offset.Y * axis.X));
			if (ahead <= 0f || across > ahead * 2f)
			{
				continue;
			}

			float score = ahead + (2f * across);
			if (score < bestScore)
			{
				bestScore = score;
				best = i;
			}
		}

		return best;
	}

	/// <summary>
	/// Where a card of <paramref name="size"/> stands for a marker at <paramref name="marker"/>, as its TOP-LEFT
	/// corner (y up), kept wholly inside <paramref name="page"/>: right of and above the marker by default, to the
	/// left when it would run out at the right, below when it would run out at the top, then clamped. A card
	/// larger than the page takes the page's top-left.
	/// </summary>
	public static Vector2 CardOrigin(Rect2 page, Vector2 marker, Vector2 size, float gap)
	{
		float left = marker.X + gap;
		if (left + size.X > page.End.X)
		{
			left = marker.X - gap - size.X;
		}

		float top = marker.Y + gap + size.Y;
		if (top > page.End.Y)
		{
			top = marker.Y - gap;
		}

		left = Mathf.Clamp(left, page.Position.X, Mathf.Max(page.Position.X, page.End.X - size.X));
		top = Mathf.Clamp(top, Mathf.Min(page.End.Y, page.Position.Y + size.Y), page.End.Y);
		return new Vector2(left, top);
	}

	// ---------------------------------------------------------------------------------------
	// THE STOP POP-UP
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// The pop-up's panel for a picked medallion at <paramref name="marker"/>: a panel of <paramref name="size"/>
	/// standing where a card would (<see cref="CardOrigin"/>), as a rectangle (y up, so its position is its
	/// bottom-left corner).
	/// </summary>
	public static Rect2 ChooserPanel(Rect2 page, Vector2 marker, Vector2 size, float gap)
	{
		Vector2 origin = CardOrigin(page, marker, size, gap);
		return new Rect2(origin.X, origin.Y - size.Y, size);
	}

	/// <summary>
	/// The rows of a pop-up's panel, top down below its title, written into <paramref name="into"/> (whose first
	/// <paramref name="rows"/> entries are set): each is the panel's width less the padding and
	/// <paramref name="rowHeight"/> tall. Allocates nothing.
	/// </summary>
	public static void ChooserRows(Rect2 panel, float pad, float titleHeight, float rowHeight, int rows, Rect2[] into)
	{
		float top = panel.End.Y - pad - titleHeight;
		for (int i = 0; i < rows && i < into.Length; ++i)
		{
			into[i] = new Rect2(panel.Position.X + pad, top - ((i + 1) * rowHeight), panel.Size.X - (2f * pad), rowHeight);
		}
	}

	/// <summary>The row of <paramref name="rects"/> (the first <paramref name="rows"/>) that holds <paramref name="at"/>, or -1.</summary>
	public static int ChooserRowAt(Rect2[] rects, int rows, Vector2 at)
	{
		for (int i = 0; i < rows && i < rects.Length; ++i)
		{
			if (rects[i].HasPoint(at))
			{
				return i;
			}
		}

		return -1;
	}

	// ---------------------------------------------------------------------------------------
	// THE MEDALLION'S GROW, AND THE ART'S LOADER
	// ---------------------------------------------------------------------------------------

	/// <summary>How much larger a hovered or picked medallion is drawn.</summary>
	public const float GrowTo = 1.35f;

	/// <summary>The time a medallion takes to grow (and to shrink back), about, in seconds.</summary>
	public const float GrowSeconds = 0.12f;

	/// <summary>How far a fully grown medallion rises towards the viewer, in page units, so it stands over its neighbours.</summary>
	public const float LiftZ = 0.9f;

	/// <summary>
	/// One frame's step of a medallion's size towards <paramref name="target"/>: an ease-out that has covered
	/// about nineteen twentieths of the way in <see cref="GrowSeconds"/> whatever the frame rate, and lands on
	/// the target rather than creeping up to it.
	/// </summary>
	public static float Ease(float current, float target, float delta)
	{
		float step = 1f - Mathf.Exp(-3f * Mathf.Max(0f, delta) / GrowSeconds);
		float next = current + ((target - current) * step);
		return Mathf.Abs(target - next) < 0.002f ? target : next;
	}

	/// <summary>How far a medallion drawn at <paramref name="grow"/> times its size has risen, 0 at rest.</summary>
	public static float Lift(float grow) => Mathf.Clamp((grow - 1f) / (GrowTo - 1f), 0f, 1f) * LiftZ;

	/// <summary>The faded copy of an icon beside it: `icons/oakfield.png` has `icons/oakfield_faded.png`.</summary>
	public static string FadedPath(string icon)
	{
		string extension = System.IO.Path.GetExtension(icon);
		return icon[..^extension.Length] + "_faded" + extension;
	}

	/// <summary>The image formats the art may be stored in.</summary>
	public enum ArtFormat
	{
		None,
		Jpg,
		Png,
		Webp,
	}

	/// <summary>
	/// The decoder a file's extension names, for the art a build has not imported (the raw bytes are then read):
	/// the picture is a `.jpg`, the medallions are `.png`, and a mod's art may be either or a `.webp`. Decoding a
	/// png as a jpg fails, which is why this is chosen by extension and not assumed.
	/// </summary>
	public static ArtFormat FormatOf(string path)
	{
		string extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
		return extension switch
		{
			".jpg" or ".jpeg" => ArtFormat.Jpg,
			".png" => ArtFormat.Png,
			".webp" => ArtFormat.Webp,
			_ => ArtFormat.None,
		};
	}

	// ---------------------------------------------------------------------------------------
	// THE PAD'S PUSH
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// A held push as steps: one on the frame the push begins or changes, then the same push again every
	/// <see cref="RepeatSeconds"/> once it has been held <see cref="FirstRepeatSeconds"/>. The menu's own
	/// direction is a level, not an edge, and a jump a frame would cross the map at once.
	/// </summary>
	public struct Stepper
	{
		public const float FirstRepeatSeconds = 0.45f;

		public const float RepeatSeconds = 0.2f;

		private int _x;
		private int _y;
		private float _next;

		/// <summary>Whether this frame's push is a step; <paramref name="delta"/> is the frame's seconds.</summary>
		public bool Step(int x, int y, float delta)
		{
			if (x == 0 && y == 0)
			{
				_x = 0;
				_y = 0;
				return false;
			}

			if (x != _x || y != _y)
			{
				_x = x;
				_y = y;
				_next = FirstRepeatSeconds;
				return true;
			}

			_next -= delta;
			if (_next > 0f)
			{
				return false;
			}

			_next += RepeatSeconds;
			return true;
		}
	}

	// ---------------------------------------------------------------------------------------
	// THE REGION ROWS
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// The names the guest's region rows and levels are known by, as <see cref="Normalise"/> writes them, and
	/// the region id each stands for. The data file's own ids and labels are added to these. The region TEXT TAGS
	/// are `TEXT_REGION_*` (the fast-travel list's namespace, see Engine_LevelNames) and the level keys are
	/// those of `LevelNameTextTags` (`BWSMarket`); the plain names are for a row whose tag does not resolve.
	/// </summary>
	private static readonly (string Key, string Id)[] Aliases =
	{
		("BOWERSTONEMARKET", "bowerstone_market"), ("BWSMARKET", "bowerstone_market"),
		("MARKET", "bowerstone_market"),
		("BOWERSTONEOLDTOWN", "bowerstone_old_town"), ("BWSOLDTOWN", "bowerstone_old_town"),
		("BWSSLUMS", "bowerstone_old_town"), ("OLDTOWN", "bowerstone_old_town"), ("SLUMS", "bowerstone_old_town"),
		("BOWERSTONECEMETERY", "bowerstone_cemetery"), ("BWSCEMETERY", "bowerstone_cemetery"),
		("CEMETERY", "bowerstone_cemetery"), ("GRAVEYARD", "bowerstone_cemetery"),
		("FAIRFAXGARDENS", "fairfax_gardens"), ("FAIRFAXCASTLE", "fairfax_gardens"),
		("FAIRFAX", "fairfax_gardens"),
		("GUILDCAVE", "guild_cave"),
		("BANDITCOAST", "bandit_coast"),
		("KNOTHOLEISLAND", "knothole_island"), ("KNOTHOLEGLADE", "knothole_island"),
		("KNOTHOLE", "knothole_island"),
		("ROOKRIDGE", "rookridge"), ("OAKFIELD", "oakfield"), ("WESTCLIFF", "westcliff"),
		("BOWERLAKE", "bower_lake"), ("BRIGHTWOOD", "brightwood"), ("WRAITHMARSH", "wraithmarsh"),
		("BLOODSTONE", "bloodstone"),

		// The four regions of the downloadable content stand in the dock.
		("SNOWGLOBE", "snowglobe"), ("CURSEDSKULL", "cursed_skull"),
		("TATTEREDSPIRE", "tattered_spire"), ("SPIRE", "tattered_spire"),
		("COLOSSEUM", "colosseum"), ("COLISEUM", "colosseum"),
	};

	/// <summary>The namespaces a tag carries before its name, once punctuation is gone.</summary>
	private static readonly string[] TagPrefixes = { "TEXTREGION", "TEXTLEVEL", "GUIREGION", "GUILEVEL", "REGION" };

	/// <summary>
	/// A tag, a label or a level key as one comparable word: upper case, letters and digits only, the tag
	/// namespace (`TEXT_REGION_`) taken off. `TEXT_REGION_BOWERSTONE_MARKET`, `Bowerstone Market` and
	/// `bowerstone_market` are all `BOWERSTONEMARKET`.
	/// </summary>
	public static string Normalise(string? text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return string.Empty;
		}

		var word = new StringBuilder(text.Length);
		foreach (char c in text)
		{
			if (char.IsLetterOrDigit(c))
			{
				word.Append(char.ToUpperInvariant(c));
			}
		}

		string whole = word.ToString();
		foreach (string prefix in TagPrefixes)
		{
			if (whole.Length > prefix.Length && whole.StartsWith(prefix, System.StringComparison.Ordinal))
			{
				return whole[prefix.Length..];
			}
		}

		return whole;
	}

	/// <summary>
	/// The region id a tag, label or level key names, or null: an exact match of its normal form against the
	/// aliases and the data's own ids and labels, else the longest alias (six letters or more) it contains.
	/// </summary>
	public static string? IdFor(MapData data, string? text)
	{
		string word = Normalise(text);
		if (word.Length == 0)
		{
			return null;
		}

		foreach (Region region in data.Regions)
		{
			if (word == Normalise(region.Id) || word == Normalise(region.Label))
			{
				return region.Id;
			}
		}

		string? contained = null;
		int longest = 0;
		foreach ((string key, string id) in Aliases)
		{
			if (word == key)
			{
				return data.IndexOf(id) >= 0 ? id : null;
			}

			if (key.Length >= 6 && key.Length > longest && word.Contains(key, System.StringComparison.Ordinal))
			{
				longest = key.Length;
				contained = id;
			}
		}

		return contained is not null && data.IndexOf(contained) >= 0 ? contained : null;
	}

	/// <summary>
	/// The player's properties grouped by the region their building name states: the resolved name first, then
	/// its tag (<see cref="IdFor"/> reads a region out of either). A property no region is read from is counted in
	/// <paramref name="unmatched"/> and in no region's totals, so a card never states a figure it is unsure of.
	/// </summary>
	public static Dictionary<string, Engine_UiWorldMapCard.PropertyTotals> PropertiesByRegion(
		MapData data, IEnumerable<Engine_UiWorldMapCard.PropertyFacts> properties, out int unmatched)
	{
		var totals = new Dictionary<string, Engine_UiWorldMapCard.PropertyTotals>(System.StringComparer.Ordinal);
		unmatched = 0;
		foreach (Engine_UiWorldMapCard.PropertyFacts property in properties)
		{
			string? id = IdFor(data, property.Name) ?? IdFor(data, property.Tag);
			if (id is null)
			{
				++unmatched;
				continue;
			}

			totals.TryGetValue(id, out Engine_UiWorldMapCard.PropertyTotals have);
			totals[id] = new Engine_UiWorldMapCard.PropertyTotals(
				have.Owned + 1, have.Value + property.Value, have.Rent + property.Income,
				have.NeedRepair + (property.NeedsRepair ? 1 : 0), have.RepairCost + (property.NeedsRepair ? property.RepairCost : 0));
		}

		return totals;
	}

	/// <summary>The region ids bound to the guest's rows, and what was left over on either side.</summary>
	public sealed class Binding
	{
		/// <summary>The guest's row for each region id it has one for.</summary>
		public readonly Dictionary<string, Engine_UiExpandableMenu.Item> Rows = new(System.StringComparer.Ordinal);

		/// <summary>The rows no region id was found for, as `name / tag / label`.</summary>
		public readonly List<string> UnmatchedRows = new();

		/// <summary>
		/// The rows themselves that have no medallion of their own — a region the data does not know (the
		/// guest's Bowerstone Industrial, a name no alias covers) or a second row for a region already bound.
		/// They are travel stops the guest offers, so the picture lists them in its dock with the fallback glyph.
		/// </summary>
		public readonly List<Engine_UiExpandableMenu.Item> Extras = new();

		/// <summary>The ids in the data file no row was found for.</summary>
		public readonly List<string> UnmatchedIds = new();

		/// <summary>One line for the log, or empty when every row and every id is bound.</summary>
		public string Complaint()
		{
			if (UnmatchedRows.Count == 0 && UnmatchedIds.Count == 0)
			{
				return string.Empty;
			}

			return $"[worldmap-picture] {Rows.Count} region row(s) bound; rows with no marker: " +
				$"{(UnmatchedRows.Count == 0 ? "none" : string.Join("; ", UnmatchedRows))}; markers with no row: " +
				$"{(UnmatchedIds.Count == 0 ? "none" : string.Join(", ", UnmatchedIds))}";
		}
	}

	/// <summary>
	/// Binds the guest's region rows (type 41) to the data's regions. Each row names its region by its text
	/// tag, its stated label, the label the tag resolves to (<paramref name="resolve"/>) or its own name, the
	/// first that <see cref="IdFor"/> knows; a region two rows name keeps the first, and a row no region claims
	/// is an <see cref="Binding.Extras"/> row.
	/// </summary>
	public static Binding Bind(
		MapData data, IEnumerable<Engine_UiExpandableMenu.Item> rows, System.Func<string, string>? resolve)
	{
		var binding = new Binding();
		foreach (Engine_UiExpandableMenu.Item row in rows)
		{
			if (row.EventType != RegionEventType)
			{
				continue;
			}

			string resolved = resolve?.Invoke(row.TextTag) ?? string.Empty;
			string? id = IdFor(data, row.TextTag) ?? IdFor(data, row.StatedLabel) ?? IdFor(data, resolved) ??
				IdFor(data, row.Name);
			if (id is null || binding.Rows.ContainsKey(id))
			{
				binding.UnmatchedRows.Add(string.Create(CultureInfo.InvariantCulture,
					$"{row.Name} / {row.TextTag} / {row.StatedLabel ?? resolved}"));
				binding.Extras.Add(row);
				continue;
			}

			binding.Rows[id] = row;
		}

		foreach (Region region in data.Regions)
		{
			if (!binding.Rows.ContainsKey(region.Id))
			{
				binding.UnmatchedIds.Add(region.Id);
			}
		}

		return binding;
	}

	/// <summary>
	/// The region the hero stands in: the level's key, else the level's display name, through
	/// <see cref="IdFor"/>. Null for a level no region names (a cave, a house, an interior).
	/// </summary>
	public static string? HereId(MapData data, string? levelKey, string? displayName) =>
		IdFor(data, levelKey) ?? IdFor(data, displayName);

	// ---------------------------------------------------------------------------------------
	// THE PAGE
	// ---------------------------------------------------------------------------------------

	/// <summary>`Page1`, the region readout.</summary>
	private const string RegionPage = "Foreground.Book.Pages.Page1";

	/// <summary>`Page2`, the minimap — the slot the picture stands in.</summary>
	private const string MapPage = "Foreground.Book.Pages.Page2";

	private const string MapContents = MapPage + ".Contents";

	/// <summary>The picture is the first page of a region row; a turn to the readout puts it down until the row's page is left.</summary>
	public static bool Preferred { get; private set; } = true;

	private static float _turnCooldown;

	/// <summary>
	/// Whether the highlighted row is the picture's own `WorldMap` row: the host-only first row of the world map's
	/// list, a root entry with no guest identity. It is named, not counted, so a mod that reorders the list
	/// keeps it.
	/// </summary>
	public static bool IsMapRow(Engine_UiExpandableMenu.Item? row) =>
		row is { HostOnly: true } && row.Name == RowName && row.Children.Count == 0;

	/// <summary>
	/// Whether the picture is the page for this highlighted row: the `WorldMap` row always, and a region row
	/// while the picture is its page (<see cref="Preferred"/>; a turn on to the readout puts it down).
	/// </summary>
	public static bool Standing(Engine_UiExpandableMenu.Item? row) =>
		!_missing && (IsMapRow(row) || IsRegionHeader(row) || (Preferred && Engine_UiWorldMapPage.RegionOf(row) >= 0));

	/// <summary>Whether the row is a folder that holds region rows (the Regions header): the picture is its page, as it is the `WorldMap` row's.</summary>
	public static bool IsRegionHeader(Engine_UiExpandableMenu.Item? row)
	{
		if (row is null || row.Children.Count == 0 || row.EventType == RegionEventType)
		{
			return false;
		}

		foreach (Engine_UiExpandableMenu.Item child in row.Children)
		{
			if (child.EventType == RegionEventType)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// States that the picture is the page again without a turn's rest: the picture's own row is up, or a medallion
	/// has been picked, and the region row that follows must open on the picture, not on the readout.
	/// </summary>
	public static void Prefer() => Preferred = true;

	/// <summary>
	/// The frame's highlighted row, as it bears on the page: only the picture's own `WorldMap` row prefers the
	/// picture again. The Regions header stands the picture too, but does not undo `world_map_picture_first` off —
	/// a pick of a medallion (<see cref="Prefer"/>) does, being asked for.
	/// </summary>
	public static void NoteRow(Engine_UiExpandableMenu.Item? row)
	{
		if (IsMapRow(row))
		{
			Prefer();
		}
	}

	/// <summary>
	/// The folder of the guest's region rows (type 41) for a highlighted row: the row's own parent when it is a
	/// region row, the header itself when the row is that header, else the root entry that holds region rows — the Regions folder, whether it is open or shut,
	/// so the picture can bind the rows while the highlight stands on the `WorldMap` row. Null for a row
	/// elsewhere in the list.
	/// </summary>
	public static Engine_UiExpandableMenu.Item? RegionFolder(Engine_UiExpandableMenu.Item? row)
	{
		if (row is null)
		{
			return null;
		}

		if (row.EventType == RegionEventType)
		{
			return row.Parent;
		}

		if (IsRegionHeader(row))
		{
			return row;
		}

		if (!IsMapRow(row) || row.Parent is not { } root)
		{
			return null;
		}

		foreach (Engine_UiExpandableMenu.Item entry in root.Children)
		{
			foreach (Engine_UiExpandableMenu.Item child in entry.Children)
			{
				if (child.EventType == RegionEventType)
				{
					return entry;
				}
			}
		}

		return null;
	}

	/// <summary>Counts the page turn's rest down.</summary>
	public static void Tick(float delta) => _turnCooldown = Mathf.Max(0f, _turnCooldown - delta);

	/// <summary>Whether a turn may be made now: half a second between turns, as the book's own.</summary>
	public static bool CanTurn => _turnCooldown <= 0f;

	/// <summary>Turns on from the picture to the readout.</summary>
	public static void LeavePicture()
	{
		Preferred = false;
		_turnCooldown = 0.5f;
	}

	/// <summary>Turns back to the picture from the readout.</summary>
	public static void ReturnToPicture()
	{
		Preferred = true;
		_turnCooldown = 0.5f;
	}

	/// <summary>A turn the minimap's own flip made: rests the picture's turn too.</summary>
	public static void NoteOtherTurn() => _turnCooldown = 0.5f;

	private static bool? _pictureFirst;

	/// <summary>
	/// Whether Quests/Maps opens on the picture (`world_map_picture_first`, default on). Read once, then kept
	/// current by the config's change event, so asking each frame costs nothing.
	/// </summary>
	public static bool PictureFirst
	{
		get
		{
			if (_pictureFirst is null)
			{
				_pictureFirst = Refii.Core.Engine_RefiiConfig.Bool(
					Refii.Core.Engine_RefiiConfig.Read(out _), Engine_UiGameplayOptions.WorldMapPictureFirstKey, true);
				Refii.Core.Engine_RefiiConfig.OnConfigChanged += (name, value) =>
				{
					if (name == Engine_UiGameplayOptions.WorldMapPictureFirstKey)
					{
						_pictureFirst = Refii.Core.Engine_RefiiConfig.Bool(
							new Dictionary<string, string> { [name] = value }, name, true);
					}
				};
			}

			return _pictureFirst.Value;
		}
	}

	/// <summary>Sets the preference directly (what the config's change event does), for a test or a caller that has read it.</summary>
	public static void SetPictureFirst(bool value) => _pictureFirst = value;

	/// <summary>
	/// Set when the screen has been left, until its next opening has put the highlight right: with the picture not
	/// first, the screen opens on Quests, not on the host `Map` row that stands above it.
	/// </summary>
	public static bool OpeningPending { get; private set; } = true;

	/// <summary>Whether the opening must still move the highlight off the Map row (the picture is not first).</summary>
	public static bool MustLeaveMapRow(Engine_UiExpandableMenu.Item? highlighted) =>
		OpeningPending && !PictureFirst && IsMapRow(highlighted);

	/// <summary>The opening is settled: the highlight is where the preference puts it, or the player moved it.</summary>
	public static void SettleOpening() => OpeningPending = false;

	/// <summary>The screen is left: the next visit opens on the picture again, and what was stated is forgotten.</summary>
	public static void Reset()
	{
		Preferred = PictureFirst;
		OpeningPending = true;
		_turnCooldown = 0f;
		Engine_UiWorldMapCard.Forget();
	}

	/// <summary>Every legend row the minimap's own page authors, which the picture hides with it.</summary>
	private const int LegendRows = 13;

	private static readonly Dictionary<string, bool> NoPages = new(System.StringComparer.Ordinal);

	private static readonly Dictionary<string, bool> PictureStands = StandingPages();

	private static Dictionary<string, bool> StandingPages()
	{
		var active = new Dictionary<string, bool>(2 * LegendRows + 5, System.StringComparer.Ordinal)
		{
			[RegionPage] = false,
			[MapPage] = true,
			[MapContents + ".Bowerstone"] = false,
			[MapContents + ".AButton"] = false,
			[MapContents + ".Legend"] = false,
		};
		for (int i = 1; i <= LegendRows; ++i)
		{
			active[MapContents + ".Legend.KeyName" + i.ToString(CultureInfo.InvariantCulture)] = false;
			active[MapContents + ".Legend.KeyImage" + i.ToString(CultureInfo.InvariantCulture)] = false;
		}

		return active;
	}

	/// <summary>
	/// What the page switches while the picture stands: the readout and the minimap's own art, legend and
	/// A-button down, the minimap's slot up for the view to stand in. Two fixed tables, one empty and one for
	/// the picture, which the caller must not change: the answer is asked for on every refill of the book.
	/// </summary>
	public static IReadOnlyDictionary<string, bool> Active(Engine_UiExpandableMenu.Item? row) =>
		Standing(row) ? PictureStands : NoPages;
}
