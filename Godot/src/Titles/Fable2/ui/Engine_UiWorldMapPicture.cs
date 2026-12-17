using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Godot;

namespace Refii.Titles.Fable2;

using Refii.Ui;

/// <summary>
/// THE PICTURE WORLD MAP — the drawn map of Albion that opens full screen over the world map screen (23):
/// the host-only `WorldMap` row at the top of the list (<see cref="RowName"/>) opens it (A or a click on the
/// row, or the screen's opening when `world_map_picture_first` is on). The art and the marker data are assets
/// (`assets/ui/worldmap/albion.webp` and `albion.json`: the size the medallions are authored against, the
/// medallion's diameter, and each region's id, label, icon and place in those design units, y down; the
/// regions marked `dock` are not on the map art at all and are only listed). Everything the player is told is
/// the guest's: the medallions and the list down the left are bound to the guest's own region rows (type 41,
/// id `index + 999`), selecting one moves the list's highlight onto its row — the lever a list click uses — so
/// the guest fills its own region page, and A on a visited region is that row's own A (the guest's stop
/// chooser). Nothing about travel is decided here.
///
/// This class is the pure part: the data, the placement and hit rules, the full-screen layout
/// (<see cref="Full"/>), the list's order and the drop-down's stop items, the backdrop's cover fit, the pad's jump
/// to the nearest marker, the row-to-region binding. The list itself is the pause menu's own widget
/// (<see cref="Refii.Ui.Engine_FrontEndMenuView"/>), driven by `GameUi.WorldMapPicture`. The statement the card reads is <see cref="Engine_UiWorldMapCard"/>; the pixels are
/// <see cref="Engine_UiWorldMapGlyphs"/>; the nodes are <see cref="Engine_UiWorldMapPictureView"/>; the
/// frame's drive is `GameUi.WorldMapPicture`.
///
/// THE SCREEN. Open, the picture stands on the UI's menu layer in canvas units, over an opaque backdrop that
/// hides the book and its list: both of the book's pages are put down (<see cref="Active"/>), the places
/// are listed in a column on the left with an info panel under it, and the map takes the rest. Closed, the
/// `WorldMap` row's right-hand page shows the art as a preview (<see cref="Preview"/>).
/// </summary>
public static class Engine_UiWorldMapPicture
{
	/// <summary>The folder the art and the data stand in; a region's `icon` is a path under it.</summary>
	public const string Folder = "res://assets/ui/worldmap/";

	/// <summary>The map art, an imported texture (a committed `.import` beside it).</summary>
	public const string MapAsset = Folder + "albion.webp";

	/// <summary>The marker data, read as bytes (a `.json` is not imported, so the export presets include it).</summary>
	public const string DataAsset = Folder + "albion.json";

	/// <summary>
	/// The optional backdrop picture behind the open map (a 3840 by 2160 image is the authored size). When the
	/// file is missing the view draws its flat colour; no import file is needed until the art exists.
	/// </summary>
	public const string BackdropAsset = Folder + "backdrop.webp";

	/// <summary>The folder the optional badge pictures stand in: `badges/&lt;quest|repair|family|key&gt;.png`.</summary>
	public const string BadgeFolder = Folder + "badges/";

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
	/// none) and whether it is listed only: a region that is not on the map art (the downloadable content's)
	/// has no medallion, and stands in the list below the places that are.
	/// </summary>
	public readonly record struct Region(string Id, string Label, Vector2 Design, string Icon = "", bool Dock = false)
	{
		/// <summary>The icon's resource path, or empty when the region names none.</summary>
		public string IconPath => Icon.Length == 0 ? string.Empty : Icon.StartsWith(ModIconPrefix, System.StringComparison.Ordinal) ? Icon : Folder + Icon;
	}

	/// <summary>
	/// The data file: the size the places are authored against (the art's extent in those units), the medallion's
	/// diameter in those units, and the regions (those on the map and those listed only).
	/// </summary>
	public sealed record MapData(Vector2 Size, IReadOnlyList<Region> Regions, float Medallion = DefaultMedallion)
	{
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

		/// <summary>How many of the regions are listed only (not on the map art).</summary>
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

	/// <summary>
	/// A mod's regions merged over <paramref name="data"/> by id: a region the mod names that the map has is
	/// replaced field by field (only what the entry states changes), one it has not is added. The map's size,
	/// and the medallion's diameter stay the game's. An entry is skipped, with a warning, when it has no id, a place
	/// off the map, an icon path that leaves the mod's folder, or — new and not a dock region — no place; the rest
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
	/// or has a size or medallion that is not positive, or no region, or a region off the dock with no place. A
	/// `dock_band` key (an older file's painted strip for the dock) is ignored, whatever it holds.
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

			return list.Count == 0 ? null : new MapData(extent, list, medallion);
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

	// ---------------------------------------------------------------------------------------
	// THE FULL-SCREEN LAYOUT
	// ---------------------------------------------------------------------------------------

	/// <summary>The canvas height every size of the layout is authored against (the game's design size).</summary>
	public const float DesignHeight = 720f;

	/// <summary>
	/// Where everything of the open map stands, in canvas units (y up, so a rectangle's position is its bottom-left
	/// corner): the whole canvas, the left column and its two parts (the list above, the info panel under it), the
	/// map's rectangle, the strip under the map the prompt is written in, and the size factor (the canvas's height
	/// over <see cref="DesignHeight"/>) the view scales its text and padding by.
	/// </summary>
	public readonly record struct FullLayout(
		Rect2 Canvas, Rect2 Column, Rect2 List, Rect2 Panel, Rect2 Map, Rect2 Prompt, float Scale);

	/// <summary>
	/// THE OPEN MAP'S LAYOUT. The column down the left is <paramref name="listWidth"/> wide (the pause list's own row
	/// art at its authored size, measured by the drive, in canvas units; kept to at most 55% of the canvas so the
	/// map is never squeezed out on a narrow window), the list above the panel (<paramref name="panelHeight"/>, the
	/// panel's wanted height, kept between 30% and 55% of the column), and the art takes everything right of the
	/// column, as large as its aspect allows and centred, with a strip under it for the prompt. The margins and the
	/// strip are design-unit sizes times <see cref="FullLayout.Scale"/>, so the layout holds at any window shape.
	/// </summary>
	public static FullLayout Full(Rect2 canvas, Vector2 design, float panelHeight, float listWidth)
	{
		float scale = canvas.Size.Y / DesignHeight;
		float margin = 18f * scale;
		float strip = 34f * scale;
		float width = Mathf.Clamp(listWidth, 1f, Mathf.Max(1f, 0.55f * canvas.Size.X));
		float bottom = canvas.Position.Y + strip + margin;
		var column = new Rect2(canvas.Position.X + margin, bottom, width, Mathf.Max(1f, canvas.End.Y - margin - bottom));

		float panelWanted = Mathf.Clamp(panelHeight, 0.30f * column.Size.Y, 0.55f * column.Size.Y);
		var panel = new Rect2(column.Position.X, column.Position.Y, column.Size.X, panelWanted);
		float listBottom = panel.End.Y + (margin * 0.5f);
		var list = new Rect2(column.Position.X, listBottom, column.Size.X, Mathf.Max(1f, column.End.Y - listBottom));

		float areaLeft = column.End.X + margin;
		var area = new Rect2(areaLeft, column.Position.Y, Mathf.Max(1f, canvas.End.X - margin - areaLeft), column.Size.Y);
		Rect2 map = FitIn(area, design);
		var prompt = new Rect2(area.Position.X, canvas.Position.Y, area.Size.X, strip);
		return new FullLayout(canvas, column, list, panel, map, prompt, scale);
	}

	/// <summary>
	/// The list column's width for a row of the pause list's art that is <paramref name="rowWidth"/> wide at its
	/// authored size: the row, the bow of the carousel's slots (<paramref name="bow"/>, the slots' x runs from 0 to
	/// 56) and the deepest child's extra indent (<paramref name="indent"/>), times the scale the list is drawn at.
	/// </summary>
	public static float ListColumnWidth(float rowWidth, float bow, float indent, float scale) =>
		(rowWidth + bow + indent) * scale;

	/// <summary>
	/// The rectangle a picture of <paramref name="image"/> pixels fills <paramref name="canvas"/> with under the
	/// "cover" fit: scaled until both sides are covered, keeping its aspect, centred, so the overflow on one axis is
	/// cropped by the screen's edge. Equal to the canvas when the aspects match; the canvas itself for an empty image.
	/// </summary>
	public static Rect2 CoverRect(Rect2 canvas, Vector2 image)
	{
		if (image.X <= 0f || image.Y <= 0f || canvas.Size.X <= 0f || canvas.Size.Y <= 0f)
		{
			return canvas;
		}

		float fill = Mathf.Max(canvas.Size.X / image.X, canvas.Size.Y / image.Y);
		var size = new Vector2(image.X * fill, image.Y * fill);
		return new Rect2(canvas.GetCenter() - (size * 0.5f), size);
	}

	/// <summary>The art's aspect fitted as large as it goes inside <paramref name="area"/> and centred in it.</summary>
	private static Rect2 FitIn(Rect2 area, Vector2 design)
	{
		float aspect = design.X > 0f && design.Y > 0f ? design.Y / design.X : 1f;
		float width = Mathf.Min(area.Size.X, area.Size.Y / aspect);
		return Fit(area.GetCenter(), width, new Vector2(1f, aspect));
	}

	/// <summary>
	/// The preview's rectangles on the right-hand page (<paramref name="page"/>, y up): the art fitted into the page
	/// less 6% of its smaller side all round, with <paramref name="promptHeight"/> kept under it for the prompt, the
	/// art and its prompt line together centred in that room, the prompt line as wide as the art.
	/// </summary>
	public static (Rect2 Map, Rect2 Prompt) Preview(Rect2 page, Vector2 design, float promptHeight)
	{
		float inset = 0.06f * Mathf.Min(page.Size.X, page.Size.Y);
		var inner = new Rect2(
			page.Position.X + inset, page.Position.Y + inset, Mathf.Max(1f, page.Size.X - (2f * inset)),
			Mathf.Max(1f, page.Size.Y - (2f * inset)));
		var room = new Rect2(inner.Position.X, inner.Position.Y + promptHeight, inner.Size.X, Mathf.Max(1f, inner.Size.Y - promptHeight));
		Rect2 art = FitIn(room, design);
		float blockBottom = inner.GetCenter().Y - ((art.Size.Y + promptHeight) * 0.5f);
		var map = new Rect2(art.Position.X, blockBottom + promptHeight, art.Size.X, art.Size.Y);
		var prompt = new Rect2(art.Position.X, blockBottom, art.Size.X, promptHeight);
		return (map, prompt);
	}

	/// <summary>
	/// The largest point size from <paramref name="size"/> down to <paramref name="floor"/>, stepping down by one, whose text
	/// height (<paramref name="heightAt"/>, asked at most once per size) fits <paramref name="room"/>; the floor when none does.
	/// </summary>
	public static int FitSize(int size, int floor, float room, System.Func<int, float> heightAt)
	{
		floor = System.Math.Min(floor, size);
		for (int at = size; at > floor; --at)
		{
			if (heightAt(at) <= room)
			{
				return at;
			}
		}

		return floor;
	}

	// ---------------------------------------------------------------------------------------
	// THE LIST
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// The order the places are listed in, written into <paramref name="into"/> (cleared first): the indices of the
	/// places on the map by name, then those that are listed only (<paramref name="dock"/>) by name, the names
	/// compared as <paramref name="culture"/> (the game's language) reads them with case ignored. Allocates no list of its own.
	/// </summary>
	public static void ListOrder(IReadOnlyList<string> names, IReadOnlyList<bool> dock, CultureInfo culture, List<int> into)
	{
		into.Clear();
		for (int i = 0; i < names.Count; ++i)
		{
			if (!dock[i])
			{
				into.Add(i);
			}
		}

		int mapEnd = into.Count;
		for (int i = 0; i < names.Count; ++i)
		{
			if (dock[i])
			{
				into.Add(i);
			}
		}

		Sort(names, culture, into, 0, mapEnd);
		Sort(names, culture, into, mapEnd, into.Count);
	}

	/// <summary>
	/// The display order cut down to the places the player has visited: a place not yet visited is not offered at all (not
	/// in the list, not as a medallion), and joins after its first visit. The order of the rest is kept.
	/// </summary>
	/// <param name="order">The display order (display position to item index).</param>
	/// <param name="visited">Whether each item (by index) has been visited.</param>
	/// <param name="into">Receives the visited items in display order; cleared first.</param>
	public static void VisitedOrder(IReadOnlyList<int> order, IReadOnlyList<bool> visited, List<int> into)
	{
		into.Clear();
		for (int i = 0; i < order.Count; ++i)
		{
			int item = order[i];
			if (item >= 0 && item < visited.Count && visited[item])
			{
				into.Add(item);
			}
		}
	}

	/// <summary>
	/// The first visited place in display order, or -1 when there is none (the map then selects nothing).
	/// </summary>
	/// <param name="order">The display order (display position to item index).</param>
	/// <param name="visited">Whether each item (by index) has been visited.</param>
	/// <returns>An item index, or -1.</returns>
	public static int FirstVisited(IReadOnlyList<int> order, IReadOnlyList<bool> visited)
	{
		for (int i = 0; i < order.Count; ++i)
		{
			int item = order[i];
			if (item >= 0 && item < visited.Count && visited[item])
			{
				return item;
			}
		}

		return -1;
	}

	/// <summary>
	/// Brings a remembered visited signature up to date with the items' current states, in place, and says whether it
	/// changed (so the list and the layout are rebuilt only then, and nothing is allocated on a frame that did not).
	/// </summary>
	/// <param name="remembered">The signature from the last build; resized and rewritten when it differs.</param>
	/// <param name="current">Whether each item is visited now (by index).</param>
	/// <returns>True when the signature differed.</returns>
	public static bool VisitedChanged(List<bool> remembered, IReadOnlyList<bool> current)
	{
		bool changed = remembered.Count != current.Count;
		for (int i = 0; !changed && i < current.Count; ++i)
		{
			changed = remembered[i] != current[i];
		}

		if (changed)
		{
			remembered.Clear();
			for (int i = 0; i < current.Count; ++i)
			{
				remembered.Add(current[i]);
			}
		}

		return changed;
	}

	/// <summary>An insertion sort of <c>into[from..to)</c> by name: the lists are a score long, and it is stable and allocates nothing.</summary>
	private static void Sort(IReadOnlyList<string> names, CultureInfo culture, List<int> into, int from, int to)
	{
		for (int i = from + 1; i < to; ++i)
		{
			int held = into[i];
			int at = i - 1;
			while (at >= from && string.Compare(names[into[at]], names[held], culture, CompareOptions.IgnoreCase) > 0)
			{
				into[at + 1] = into[at];
				--at;
			}

			into[at + 1] = held;
		}
	}

	// ---------------------------------------------------------------------------------------
	// THE STOP DROP-DOWN
	// ---------------------------------------------------------------------------------------

	/// <summary>The name of a stop item under a region (its index follows).</summary>
	public const string StopNamePrefix = "Stop";

	/// <summary>
	/// Makes <paramref name="labels"/> the stops under <paramref name="region"/>: its children are replaced by one item
	/// per label (a stop's label is its stated label, so the list's text path draws it as written), each a child of
	/// the region. Built afresh from the statement every time, never cached across openings, so a second opening
	/// can never show the first one's stops. An empty list leaves the region with no children. Returns how many
	/// stops there are. A stop the guest has not enabled (<paramref name="enabledMask"/>, one bit per stop) is ghosted:
	/// it looks so only, the guest refuses its answer. The caller opens the region through the model and puts the highlight on the first.
	/// </summary>
	public static int SetStops(
		Engine_UiExpandableMenu.Item region, IReadOnlyList<string?> labels, int count, uint enabledMask = uint.MaxValue)
	{
		region.Children.Clear();
		count = System.Math.Clamp(count, 0, labels.Count);
		for (int i = 0; i < count; ++i)
		{
			region.Children.Add(new Engine_UiExpandableMenu.Item(
				string.Create(CultureInfo.InvariantCulture, $"{StopNamePrefix}{i}"), labels[i] ?? string.Empty)
			{
				StatedLabel = labels[i] ?? string.Empty,
				Parent = region,
				Ghosted = i >= 32 || (enabledMask & (1u << i)) == 0,
			});
		}

		return count;
	}

	/// <summary>
	/// Shuts a region's drop-down through its own state: the stops are removed, the region closed and the model's
	/// highlight put on the region. Used when the chooser has closed, whether it was cancelled or travelled.
	/// </summary>
	public static void CollapseStops(Engine_UiExpandableMenu model, Engine_UiExpandableMenu.Item region)
	{
		region.IsOpen = false;
		region.Children.Clear();
		model.DirtyLayout();
		if (model.VisibleIndexOf(region) is var at and > 0)
		{
			model.Highlight(at);
		}
	}

	/// <summary>The index of <paramref name="item"/> among <paramref name="region"/>'s stops, or -1 when it is not one of them.</summary>
	public static int StopIndex(Engine_UiExpandableMenu.Item region, Engine_UiExpandableMenu.Item? item) =>
		item is null ? -1 : region.Children.IndexOf(item);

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
	/// the picture is a `.webp`, the medallions are `.png`, and a mod's art may be any of the three. Decoding a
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
				have.NeedRepair + (property.NeedsRepair ? 1 : 0), have.RepairCost + (property.NeedsRepair ? property.RepairCost : 0),
				have.Unvalued + (property.Value <= 0 ? 1 : 0));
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

	/// <summary>`Page2`, the minimap's page: its own art, ring and legend, put down while the map is open or its preview stands.</summary>
	private const string MapPage = "Foreground.Book.Pages.Page2";

	/// <summary>The rest between two page turns of the minimap's own flip (a region row in the plain list).</summary>
	private static float _turnCooldown;

	/// <summary>
	/// Whether the highlighted row is the picture's own `WorldMap` row: the host-only first row of the world map's
	/// list, a root entry with no guest identity. It is named, not counted, so a mod that reorders the list
	/// keeps it.
	/// </summary>
	public static bool IsMapRow(Engine_UiExpandableMenu.Item? row) =>
		row is { HostOnly: true } && row.Name == RowName && row.Children.Count == 0;

	/// <summary>Whether the row is a folder that holds region rows (the Regions header): the folder the map binds its rows from.</summary>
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

	/// <summary>Counts the minimap's page turn's rest down.</summary>
	public static void Tick(float delta) => _turnCooldown = Mathf.Max(0f, _turnCooldown - delta);

	/// <summary>Whether a minimap turn may be made now: half a second between turns, as the book's own.</summary>
	public static bool CanTurn => _turnCooldown <= 0f;

	/// <summary>A turn the minimap's own flip made: rests the next turn.</summary>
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

	/// <summary>The screen is left: the map is shut, the next visit opens on the picture again, and what was stated is forgotten.</summary>
	public static void Reset()
	{
		Open = false;
		OpeningPending = true;
		_turnCooldown = 0f;
		Engine_UiWorldMapCard.Forget();
	}

	/// <summary>Whether the full-screen map is open (the drive's own state: it is opened by the screen's opening, the `Map` row's A or click, or a click on the preview).</summary>
	public static bool Open { get; private set; }

	/// <summary>Opens the full-screen map.</summary>
	public static void OpenMap() => Open = true;

	/// <summary>Shuts the full-screen map.</summary>
	public static void CloseMap() => Open = false;

	/// <summary>
	/// Whether the right-hand page shows the art as a preview: the map is shut and the highlight is on the
	/// `WorldMap` row, with the data loaded.
	/// </summary>
	public static bool PreviewStanding(Engine_UiExpandableMenu.Item? row) => !_missing && !Open && IsMapRow(row);

	private static readonly Dictionary<string, bool> NoPages = new(System.StringComparer.Ordinal);

	/// <summary>Both of the book's right-hand pages down: the readout and the minimap's own art, ring and legend.</summary>
	private static readonly Dictionary<string, bool> PagesDown = new(System.StringComparer.Ordinal)
	{
		[RegionPage] = false,
		[MapPage] = false,
	};

	/// <summary>
	/// What the page switches while the picture stands (the map is open, or the `WorldMap` row's preview stands):
	/// the readout and the minimap's page both down, so the book's own art, the brown compass ring and the legend
	/// are out of the way of the view. Two fixed tables, one empty and one for the picture, which the caller must
	/// not change: the answer is asked for on every refill of the book.
	/// </summary>
	public static IReadOnlyDictionary<string, bool> Active(Engine_UiExpandableMenu.Item? row) =>
		Open || PreviewStanding(row) ? PagesDown : NoPages;
}
