using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Godot;

namespace Refii.Titles.Fable2;

using Refii.Ui;

/// <summary>
/// THE PICTURE WORLD MAP — the drawn map of Albion that stands as the first page of a region row on the
/// world map screen (23). The art and the marker data are assets (`assets/ui/worldmap/albion.jpg` and
/// `albion.json`: the size the markers are authored against, and each region's id, label and place in those
/// design units, y down). Everything the player is told is the guest's: the markers are bound to the
/// guest's own region rows (type 41, id `index + 999`), hovering or picking one moves the list's highlight
/// onto its row — the lever a list click uses — so the guest fills its own region page, and A on a visited
/// region is that row's own A (the guest's stop chooser). Nothing about travel is decided here.
///
/// This class is the pure part: the data, the placement and hit rules, the pad's jump to the nearest marker,
/// the row-to-region binding, the page turn. The statement the hover card reads is
/// <see cref="Engine_UiWorldMapCard"/>; the pixels are <see cref="Engine_UiWorldMapGlyphs"/>; the nodes are
/// <see cref="Engine_UiWorldMapPictureView"/>; the frame's drive is `GameUi.WorldMapPicture`.
///
/// THE PAGE. The picture stands in the slot of the book's `Page2` (the minimap): its own art and legend are
/// hidden and the view stands under `Page2.Contents`, sized to the minimap image's frame, so the book's slide
/// and fold carry it. The region row's pages are then three: the picture first, the readout (`Page1`), the
/// minimap (`Page2`'s own art) — a stick turn to the right moves on, to the left moves back.
/// </summary>
public static class Engine_UiWorldMapPicture
{
	/// <summary>The map art, an imported texture (a committed `.import` beside it).</summary>
	public const string MapAsset = "res://assets/ui/worldmap/albion.jpg";

	/// <summary>The marker data, read as bytes.</summary>
	public const string DataAsset = "res://assets/ui/worldmap/albion.json";

	/// <summary>The row type of a region, `sub_829A3A30`'s spawn.</summary>
	private const int RegionEventType = 41;

	/// <summary>One region as the data states it: the id, the label, and the place in design units (y down).</summary>
	public readonly record struct Region(string Id, string Label, Vector2 Design);

	/// <summary>The data file: the size the places are authored against, and the regions.</summary>
	public sealed record MapData(Vector2 Size, IReadOnlyList<Region> Regions)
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
	}

	// ---------------------------------------------------------------------------------------
	// THE DATA
	// ---------------------------------------------------------------------------------------

	private static MapData? _data;

	private static bool _loaded;

	/// <summary>The data file's regions, read once from the project; null when it is missing or unreadable.</summary>
	public static MapData? Data
	{
		get
		{
			if (!_loaded)
			{
				_loaded = true;
				_data = Load();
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
		}

		return data;
	}

	/// <summary>
	/// A data file's text as <see cref="MapData"/>: `size` [w, h] and `regions` of `id`, `label`, `x`, `y`
	/// (extra keys, such as the roads, are ignored). Null for text that is not that, or has a size that is not
	/// positive or no region.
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

			var list = new List<Region>(regions.GetArrayLength());
			foreach (JsonElement entry in regions.EnumerateArray())
			{
				string id = entry.GetProperty("id").GetString() ?? string.Empty;
				if (id.Length == 0)
				{
					continue;
				}

				list.Add(new Region(
					id, entry.TryGetProperty("label", out JsonElement label) ? label.GetString() ?? id : id,
					new Vector2(entry.GetProperty("x").GetSingle(), entry.GetProperty("y").GetSingle())));
			}

			return list.Count == 0 ? null : new MapData(extent, list);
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
		("BOWERSTONEINDUSTRIAL", "bowerstone_industrial"), ("BWSINDUSTRIAL", "bowerstone_industrial"),
		("INDUSTRIAL", "bowerstone_industrial"),
		("FAIRFAX", "fairfax_castle"), ("FAIRFAXCASTLE", "fairfax_castle"),
		("GYPSYCAMP", "gypsy_camp"), ("GYPSYCAMPS", "gypsy_camp"), ("GYPSY", "gypsy_camp"),
		("ROOKRIDGE", "rookridge"), ("OAKFIELD", "oakfield"), ("WESTCLIFF", "westcliff"),
		("BOWERLAKE", "bower_lake"), ("BRIGHTWOOD", "brightwood"), ("WRAITHMARSH", "wraithmarsh"),
		("BLOODSTONE", "bloodstone"), ("TATTEREDSPIRE", "tattered_spire"), ("SPIRE", "tattered_spire"),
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

	/// <summary>The region ids bound to the guest's rows, and what was left over on either side.</summary>
	public sealed class Binding
	{
		/// <summary>The guest's row for each region id it has one for.</summary>
		public readonly Dictionary<string, Engine_UiExpandableMenu.Item> Rows = new(System.StringComparer.Ordinal);

		/// <summary>The rows no region id was found for, as `name / tag / label`.</summary>
		public readonly List<string> UnmatchedRows = new();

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
	/// first that <see cref="IdFor"/> knows; a region two rows name keeps the first.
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

	/// <summary>Whether the picture is the page for this highlighted row: a region row, the picture first.</summary>
	public static bool Standing(Engine_UiExpandableMenu.Item? row) =>
		Preferred && Engine_UiWorldMapPage.RegionOf(row) >= 0;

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

	/// <summary>The screen is left: the next visit opens on the picture again, and what was stated is forgotten.</summary>
	public static void Reset()
	{
		Preferred = true;
		_turnCooldown = 0f;
		Engine_UiWorldMapCard.Forget();
	}

	/// <summary>Every legend row the minimap's own page authors, which the picture hides with it.</summary>
	private const int LegendRows = 13;

	/// <summary>
	/// What the page switches while the picture stands: the readout and the minimap's own art, legend and
	/// A-button down, the minimap's slot up for the view to stand in.
	/// </summary>
	public static IReadOnlyDictionary<string, bool> Active(Engine_UiExpandableMenu.Item? row)
	{
		var active = new Dictionary<string, bool>(2 * LegendRows + 5, System.StringComparer.Ordinal);
		if (!Standing(row))
		{
			return active;
		}

		active[RegionPage] = false;
		active[MapPage] = true;
		active[MapContents + ".Bowerstone"] = false;
		active[MapContents + ".AButton"] = false;
		active[MapContents + ".Legend"] = false;
		for (int i = 1; i <= LegendRows; ++i)
		{
			active[MapContents + ".Legend.KeyName" + i.ToString(CultureInfo.InvariantCulture)] = false;
			active[MapContents + ".Legend.KeyImage" + i.ToString(CultureInfo.InvariantCulture)] = false;
		}

		return active;
	}
}
