using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Refii.Titles.Fable2;

using Refii.Ui;

/// <summary>
/// THE PICTURE MAP'S HOVER CARD: what the guest states for a region, read back from its own region page fill
/// (`row.region`, `sub_829AB0E0`) and put as a few lines beside the marker. The guest fills that page for
/// the HIGHLIGHTED region row only, so the card reads the statement a hover or a pad jump brought up and keeps
/// the last one per region: moving back to a region shows its card at once. Nothing is computed on our side.
///
/// The fill states texts and slides by the names of the page's elements; the names the card needs are
/// recognised by the words in them (<see cref="Classify"/>), and the counts are read as `found/total` — one
/// text carrying both numbers, or two elements one of which is named for its total. Only the collectibles not
/// yet all found are shown. The economy rating is the strip's slide, the travel line is the page's A-button:
/// when the fill states it not shown (a player who is not player one, `HideRegionTravel`), the line is the
/// game's own reason `GUI_SCREEN_WORLD_MAP_CANNOT_FAST_TRAVEL`.
/// </summary>
public static class Engine_UiWorldMapCard
{
	private const uint ScreenId = 23u;

	private const string RegionScope = "row.region";

	/// <summary>The page's travel A-button, which the fill states shown or not.</summary>
	private const string TravelButtonSuffix = "Page1.Contents.AButton";

	/// <summary>What a path of the region page's fill is about, by the words in its last two names.</summary>
	public enum Field
	{
		None,
		Name,
		Buildings,
		SilverKeys,
		Gargoyles,
		Chests,
		DigSpots,
		DiveSpots,
	}

	/// <summary>One kind of collectible and how many of its region's total are found.</summary>
	public readonly record struct Count(Field Kind, int Found, int Total)
	{
		/// <summary>Whether some are still to find; a region with none to find states a zero total.</summary>
		public bool Unfinished => Total > 0 && Found < Total;
	}

	/// <summary>What the guest stated for one region.</summary>
	public sealed record Statement(
		string Name, int Stars, int? Buildings, IReadOnlyList<Count> Collectibles, bool TravelShown);

	/// <summary>One owned property as the card reads it: the name tag and its resolved name (where the region is named), its rent, value and repair.</summary>
	public readonly record struct PropertyFacts(string Tag, string Name, int Income, int Value, bool NeedsRepair, int RepairCost);

	/// <summary>
	/// What the player owns in one region. <c>Unvalued</c> counts the owned properties that reported a value of 0 or less:
	/// the guest has not stated their worth, so the total value is not one the card may state.
	/// </summary>
	public readonly record struct PropertyTotals(
		int Owned, long Value, long Rent, int NeedRepair, long RepairCost, int Unvalued = 0);

	/// <summary>Whether the statement says some silver keys are still to find: the Key badge.</summary>
	public static bool KeysLeft(Statement? statement)
	{
		if (statement is null)
		{
			return false;
		}

		IReadOnlyList<Count> counts = statement.Collectibles;
		for (int i = 0; i < counts.Count; ++i)
		{
			if (counts[i].Kind == Field.SilverKeys && counts[i].Unfinished)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// The card's property lines: what is owned, and what needs repair; none when nothing is owned here. The card states no
	/// figure it is unsure of: when the guest's own "Buildings owned" figure (<paramref name="statedBuildings"/>) differs from
	/// our count, our grouping by building name missed some, so no property line (and no repair line) is given; and when some
	/// of the properties are unvalued the value is left out and only the rent is stated.
	/// </summary>
	/// <param name="totals">What the player owns in the region, if anything.</param>
	/// <param name="statedBuildings">The count the guest's own card line states, or null when it states none.</param>
	/// <param name="lines">Receives the lines.</param>
	/// <param name="say">The words.</param>
	public static void PropertyLines(PropertyTotals? totals, int? statedBuildings, List<string> lines, Words say)
	{
		if (totals is not { Owned: > 0 } own || (statedBuildings is { } stated && stated != own.Owned))
		{
			return;
		}

		// The same culture the words are filled in (Engine_OwnWords.Say): invariant.
		var culture = System.Globalization.CultureInfo.InvariantCulture;
		lines.Add(own.Unvalued > 0
			? say("REFII_WORLDMAP_PROPERTY_RENT", own.Owned, own.Rent.ToString("N0", culture))
			: say("REFII_WORLDMAP_PROPERTY", own.Owned, own.Value.ToString("N0", culture), own.Rent.ToString("N0", culture)));
		if (own.NeedRepair > 0)
		{
			lines.Add(say("REFII_WORLDMAP_PROPERTY_REPAIR", own.NeedRepair, own.RepairCost.ToString("N0", culture)));
		}
	}

	/// <summary>
	/// What a page element is about: the words in its path's last two names, ignoring case and punctuation.
	/// `PageTitle` is the region's name; `Building` or `Owned` the buildings owned; `Key`, `Gargoyle`, `Chest`,
	/// `Dig` and `Dive` the collectibles. None for anything else (the merchants list, the captions).
	/// </summary>
	public static Field Classify(string path)
	{
		string[] parts = path.Split('.');
		string last = Squash(parts[^1]);
		string tail = parts.Length > 1 ? Squash(parts[^2]) + last : last;
		if (last == "pagetitle")
		{
			return Field.Name;
		}

		if (tail.Contains("gargoyle"))
		{
			return Field.Gargoyles;
		}

		if (tail.Contains("chest"))
		{
			return Field.Chests;
		}

		if (tail.Contains("dig"))
		{
			return Field.DigSpots;
		}

		if (tail.Contains("dive"))
		{
			return Field.DiveSpots;
		}

		if (tail.Contains("key"))
		{
			return Field.SilverKeys;
		}

		return tail.Contains("building") || tail.Contains("owned") ? Field.Buildings : Field.None;
	}

	private static string Squash(string name)
	{
		var word = new StringBuilder(name.Length);
		foreach (char c in name)
		{
			if (char.IsLetterOrDigit(c))
			{
				word.Append(char.ToLowerInvariant(c));
			}
		}

		return word.ToString();
	}

	/// <summary>The whole numbers in a text, in order (`3/12` is 3 and 12; thousands separators split one number in two, which a count never has).</summary>
	public static List<int> Numbers(string text)
	{
		var numbers = new List<int>(2);
		int at = 0;
		while (at < text.Length)
		{
			if (!char.IsAsciiDigit(text[at]))
			{
				++at;
				continue;
			}

			int value = 0;
			while (at < text.Length && char.IsAsciiDigit(text[at]))
			{
				value = unchecked((value * 10) + (text[at] - '0'));
				if (value > 99999999)
				{
					value = 99999999;
				}

				++at;
			}

			numbers.Add(value);
		}

		return numbers;
	}

	/// <summary>
	/// The statement a fill makes: the name, the strip's stars (0 to 5), the buildings owned, the collectibles'
	/// counts, and whether the page's travel button stands. A kind the fill stated no readable count for is left out.
	/// </summary>
	public static Statement Read(Engine_UiPageFills.Fill fill)
	{
		string name = string.Empty;
		int? buildings = null;
		var found = new Dictionary<Field, int>();
		var totals = new Dictionary<Field, int>();
		var counts = new List<Count>(5);
		var seen = new List<Field>(5);
		foreach ((string path, string text) in fill.Texts)
		{
			Field field = Classify(path);
			if (field == Field.None)
			{
				continue;
			}

			if (field == Field.Name)
			{
				name = text;
				continue;
			}

			List<int> numbers = Numbers(text);
			if (numbers.Count == 0)
			{
				continue;
			}

			if (field == Field.Buildings)
			{
				buildings ??= numbers[0];
				continue;
			}

			if (!seen.Contains(field))
			{
				seen.Add(field);
			}

			if (numbers.Count >= 2)
			{
				found[field] = numbers[0];
				totals[field] = numbers[1];
			}
			else if (IsTotal(path))
			{
				totals[field] = numbers[0];
			}
			else
			{
				found[field] = numbers[0];
			}
		}

		foreach (Field kind in seen)
		{
			if (found.TryGetValue(kind, out int have) && totals.TryGetValue(kind, out int total))
			{
				counts.Add(new Count(kind, have, total));
			}
		}

		int stars = 0;
		foreach ((string path, int slide) in fill.Slides)
		{
			if (path.EndsWith("StarRating", System.StringComparison.Ordinal))
			{
				stars = System.Math.Clamp(slide, 0, 5);
			}
		}

		bool travel = true;
		foreach ((string path, bool shown) in fill.Shown)
		{
			if (path.EndsWith(TravelButtonSuffix, System.StringComparison.Ordinal) && !shown)
			{
				travel = false;
			}
		}

		return new Statement(name, stars, buildings, counts, travel);
	}

	private static bool IsTotal(string path)
	{
		string word = Squash(path.Split('.')[^1]);
		return word.Contains("total") || word.Contains("max") || word.Contains("outof");
	}

	// ---------------------------------------------------------------------------------------
	// WHAT WAS STATED, KEPT PER REGION
	// ---------------------------------------------------------------------------------------

	private static readonly Dictionary<int, Statement> Said = new();

	private static string _logged = string.Empty;

	/// <summary>The fill last read, so a statement the guest has not restated is not read again.</summary>
	private static Engine_UiPageFills.Fill? _lastFill;

	/// <summary>Forgets every statement (the screen is left; the next visit's numbers may differ).</summary>
	public static void Forget()
	{
		Said.Clear();
		_logged = string.Empty;
		_lastFill = null;
	}

	/// <summary>
	/// Keeps the statement the guest made for the highlighted region row, when it has landed for that row; the
	/// region's index is the row's own (`id - 999`). Says once, per region, which element names the fill used,
	/// so a run shows what the card was read from.
	/// </summary>
	public static void Remember(Engine_UiExpandableMenu.Item? row)
	{
		if (Engine_UiWorldMapPage.RegionOf(row) is var region and >= 0 &&
			Engine_UiPageFills.ForRow(ScreenId, RegionScope, KeyOf(row!)) is { } fill &&
			!ReferenceEquals(fill, _lastFill))
		{
			_lastFill = fill;
			Said[region] = Read(fill);
			Say(region, fill);
		}
	}

	/// <summary>The last statement made for a region (the index its row's id names), or null.</summary>
	public static Statement? Last(int region) => Said.TryGetValue(region, out Statement? kept) ? kept : null;

	private static uint KeyOf(Engine_UiExpandableMenu.Item row) =>
		((uint)row.IdHigh << 16) | ((uint)row.IdLow & 0xFFFFu);

	private static void Say(int region, Engine_UiPageFills.Fill fill)
	{
		// The test host has no Godot runtime to print through.
		if (Refii.Core.Engine_AppRoot.IsTestHost)
		{
			return;
		}

		var line = new StringBuilder();
		foreach ((string path, string text) in fill.Texts)
		{
			line.Append(CultureInfo.InvariantCulture, $"{path}={text} [{Classify(path)}]; ");
		}

		string said = $"[worldmap-picture] region {region} stated: {line}";
		if (said != _logged)
		{
			_logged = said;
			Godot.GD.Print(said);
		}
	}

	// ---------------------------------------------------------------------------------------
	// THE LINES
	// ---------------------------------------------------------------------------------------

	/// <summary>The words the card says, by key; the caller gives <see cref="Refii.Text.Engine_OwnWords.Say(string, object[])"/>'s.</summary>
	public delegate string Words(string key, params object[] args);

	/// <summary>The collectibles' word keys, by kind.</summary>
	private static string? KeyOf(Field kind) => kind switch
	{
		Field.SilverKeys => "REFII_WORLDMAP_SILVER_KEYS",
		Field.Gargoyles => "REFII_WORLDMAP_GARGOYLES",
		Field.Chests => "REFII_WORLDMAP_CHESTS",
		Field.DigSpots => "REFII_WORLDMAP_DIG_SPOTS",
		Field.DiveSpots => "REFII_WORLDMAP_DIVE_SPOTS",
		_ => null,
	};

	/// <summary>The collectibles still to find, in the page's order; a finished kind is left out.</summary>
	public static List<Count> Unfinished(IReadOnlyList<Count> counts)
	{
		var left = new List<Count>(counts.Count);
		foreach (Count count in counts)
		{
			if (count.Unfinished && KeyOf(count.Kind) is not null)
			{
				left.Add(count);
			}
		}

		return left;
	}

	/// <summary>
	/// The card's lines for one region. <paramref name="name"/> is the row's own label (the statement's title
	/// when it has one); a region with no row (<paramref name="visited"/> false) is its name and that it is not
	/// yet visited, nothing more. Until the guest's statement has landed (<paramref name="statement"/> null) a visited
	/// region is its name alone: a partly filled card would state figures that change under the player. There is no
	/// travel line: the prompt bar under the map says A travels. The one thing said about travel is information:
	/// <paramref name="reason"/> when the statement says the A-button is not shown (the guest will not travel from
	/// here now). <paramref name="ranks"/> receives one rank per body line (every line after the name), for
	/// <see cref="FitBody"/>.
	/// </summary>
	public static List<string> Lines(
		string name, Statement? statement, bool visited, bool here, string reason, Words say,
		PropertyTotals? property = null, List<int>? ranks = null)
	{
		var lines = new List<string>(8)
		{
			visited && statement is { Name.Length: > 0 } ? statement.Name : name,
		};
		if (!visited)
		{
			lines.Add(say("REFII_WORLDMAP_NOT_VISITED"));
			ranks?.Add(RankReason);
			return lines;
		}

		if (statement is null)
		{
			return lines;
		}

		if (here)
		{
			lines.Add(say("REFII_WORLDMAP_HERE"));
			ranks?.Add(RankHere);
		}

		if (statement.Stars > 0)
		{
			lines.Add(say("REFII_WORLDMAP_ECONOMY", statement.Stars));
			ranks?.Add(RankEconomy);
		}

		if (statement.Buildings is { } owned)
		{
			lines.Add(say("REFII_WORLDMAP_BUILDINGS", owned));
			ranks?.Add(RankBuildings);
		}

		foreach (Count count in Unfinished(statement.Collectibles))
		{
			lines.Add(say(KeyOf(count.Kind)!, count.Found, count.Total));
			ranks?.Add(RankCollectible);
		}

		int before = lines.Count;
		PropertyLines(property, statement.Buildings, lines, say);
		for (int i = before; i < lines.Count; ++i)
		{
			// The owned line, then the repair line.
			ranks?.Add(i == before ? RankProperty : RankRepair);
		}

		if (!statement.TravelShown)
		{
			lines.Add(reason);
			ranks?.Add(RankReason);
		}

		return lines;
	}

	// How readily a body line is left out when the panel cannot hold them all: the higher goes first.
	public const int RankReason = 0;
	public const int RankRepair = 1;
	public const int RankProperty = 2;
	public const int RankEconomy = 3;
	public const int RankBadge = 4;
	public const int RankCollectible = 5;

	/// <summary>The medallion's ring already marks where the hero is.</summary>
	public const int RankHere = 6;

	/// <summary>The property lines say what is owned.</summary>
	public const int RankBuildings = 7;

	/// <summary>
	/// The body cut to the lines that fit <paramref name="room"/>: while it is taller, the line with the highest rank
	/// is left out (the last of equals first; a line with no rank counts as rank 0). Empty when not even one fits.
	/// </summary>
	/// <param name="body">The lines, joined by newlines.</param>
	/// <param name="ranks">One rank per line.</param>
	/// <param name="room">The height there is.</param>
	/// <param name="heightOf">The height a text takes, wrapped.</param>
	public static string FitBody(string body, IReadOnlyList<int>? ranks, float room, System.Func<string, float> heightOf)
	{
		if (body.Length == 0 || heightOf(body) <= room)
		{
			return body;
		}

		var lines = new List<string>(body.Split('\n'));
		var kept = new List<int>(lines.Count);
		for (int i = 0; i < lines.Count; ++i)
		{
			kept.Add(ranks is not null && i < ranks.Count ? ranks[i] : 0);
		}

		while (lines.Count > 0)
		{
			int drop = 0;
			for (int i = 1; i < kept.Count; ++i)
			{
				if (kept[i] >= kept[drop])
				{
					drop = i;
				}
			}

			lines.RemoveAt(drop);
			kept.RemoveAt(drop);
			string cut = string.Join("\n", lines);
			if (lines.Count > 0 && heightOf(cut) <= room)
			{
				return cut;
			}
		}

		return string.Empty;
	}

	/// <summary>
	/// The extra lines a place's badges state, moved out of the list into the panel: Quest ("Quest here", or
	/// "Quests here: N" when <paramref name="quests"/> is above one), Family, and Repair, which is an owned property
	/// there that needs repair (the badge is raised from the property totals' repair count). A badge is worded only
	/// where the card does not already say it: silver keys are in the statement's own counts, and the repair line
	/// is left out when <paramref name="repairStated"/> (the property lines already say how many need repair and
	/// what it costs).
	/// </summary>
	/// <param name="quest">The place has a quest.</param>
	/// <param name="quests">How many quests, when known; zero or one says "Quest here".</param>
	/// <param name="repair">The place has an owned property that needs repair.</param>
	/// <param name="repairStated">The property lines already state the repair.</param>
	/// <param name="family">The player's family lives there.</param>
	/// <param name="say">The words.</param>
	/// <param name="into">The lines the badges add to (appended).</param>
	public static void BadgeLines(
		bool quest, int quests, bool repair, bool repairStated, bool family, Words say, List<string> into)
	{
		if (quest)
		{
			into.Add(quests > 1 ? say("REFII_WORLDMAP_BADGE_QUESTS", quests) : say("REFII_WORLDMAP_BADGE_QUEST"));
		}

		if (repair && !repairStated)
		{
			into.Add(say("REFII_WORLDMAP_BADGE_REPAIR"));
		}

		if (family)
		{
			into.Add(say("REFII_WORLDMAP_BADGE_FAMILY"));
		}
	}

	/// <summary>
	/// The badge lines appended to the card <see cref="Lines"/> made, with their ranks. The repair counts as stated only
	/// when the card holds a repair line (<see cref="RankRepair"/>): the property lines are left out when the guest's
	/// building count differs from ours, and the badge must say it then.
	/// </summary>
	/// <param name="quest">The place has a quest.</param>
	/// <param name="repair">The place has an owned property that needs repair.</param>
	/// <param name="family">The player's family lives there.</param>
	/// <param name="say">The words.</param>
	/// <param name="lines">The card's lines, its title first (appended to).</param>
	/// <param name="ranks">One rank per body line (appended to).</param>
	public static void AddBadgeLines(
		bool quest, bool repair, bool family, Words say, List<string> lines, List<int> ranks)
	{
		BadgeLines(quest, 0, repair, ranks.Contains(RankRepair), family, say, lines);
		while (ranks.Count < lines.Count - 1)
		{
			ranks.Add(RankBadge);
		}
	}
}
