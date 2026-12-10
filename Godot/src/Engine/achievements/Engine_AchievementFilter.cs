using System;
using System.Collections.Generic;
using System.Linq;

namespace Refii.Achievements;

/// <summary>
/// WHICH ACHIEVEMENTS A LIST SHOWS, AND IN WHAT ORDER (9B-6a AAA-36): the in-game page's filter,
/// sort and spoiler rows and the launcher's achievements viewer read the same rules, so both lists
/// agree. Pure: definitions and unlocks in, entries out.
///
/// SECRET ACHIEVEMENTS: an XDBF achievement whose flags lack <see cref="ShowUnachievedFlag"/> is one
/// the console hid until earned (its name and text were not shown while locked). With spoilers off
/// (the default) a locked secret one shows as a secret, as the console did; spoilers on shows
/// everything.
/// </summary>
public static class Engine_AchievementFilter
{
	/// <summary>The XDBF flag that lets a locked achievement show its name and locked text.</summary>
	public const uint ShowUnachievedFlag = 0x8;

	/// <summary>Which achievements show.</summary>
	public enum Show
	{
		All,
		Unlocked,
		Locked,
	}

	/// <summary>The order they show in.</summary>
	public enum Order
	{
		/// <summary>The title's own order (the XDBF's).</summary>
		Title,

		/// <summary>By name, A to Z (secret ones still hidden sort last).</summary>
		Name,

		/// <summary>Most gamerscore first.</summary>
		Gamerscore,

		/// <summary>Most recently unlocked first, then the locked ones in the title's order.</summary>
		Recent,
	}

	/// <summary>One achievement as a list shows it: its definition, and whether and when it was unlocked.</summary>
	public readonly record struct Entry(AchievementDefinition Definition, bool Unlocked, DateTime? When);

	public static readonly Show[] Shows = { Show.All, Show.Unlocked, Show.Locked };

	public static readonly Order[] Orders = { Order.Title, Order.Name, Order.Gamerscore, Order.Recent };

	/// <summary>Whether the title hides this achievement until it is earned.</summary>
	public static bool IsSecret(AchievementDefinition definition) => (definition.Flags & ShowUnachievedFlag) == 0;

	/// <summary>Whether a list hides this entry's name and text: a locked secret one, with spoilers off.</summary>
	public static bool Hidden(Entry entry, bool spoilers) => !spoilers && !entry.Unlocked && IsSecret(entry.Definition);

	/// <summary>
	/// The entries <paramref name="show"/> keeps, ordered by <paramref name="order"/>, and when
	/// <paramref name="search"/> is not empty only those whose shown name or text contains it (case
	/// ignored). A hidden secret one is never found by its real words.
	/// </summary>
	public static List<Entry> Apply(IEnumerable<Entry> entries, Show show, Order order, string search, bool spoilers)
	{
		string needle = (search ?? string.Empty).Trim();
		var kept = new List<(Entry Entry, int Index)>();
		int index = 0;
		foreach (Entry entry in entries)
		{
			int at = index++;
			if ((show == Show.Unlocked && !entry.Unlocked) || (show == Show.Locked && entry.Unlocked))
			{
				continue;
			}

			if (needle.Length > 0 && (Hidden(entry, spoilers) ||
				(entry.Definition.Name.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) < 0 &&
				 TextOf(entry).IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) < 0)))
			{
				continue;
			}

			kept.Add((entry, at));
		}

		IEnumerable<(Entry Entry, int Index)> sorted = order switch
		{
			Order.Name => kept
				.OrderBy(e => Hidden(e.Entry, spoilers) ? 1 : 0)
				.ThenBy(e => e.Entry.Definition.Name, StringComparer.CurrentCultureIgnoreCase)
				.ThenBy(e => e.Index),
			Order.Gamerscore => kept
				.OrderByDescending(e => e.Entry.Definition.Gamerscore)
				.ThenBy(e => e.Index),
			Order.Recent => kept
				.OrderBy(e => e.Entry.Unlocked ? 0 : 1)
				.ThenByDescending(e => e.Entry.When ?? DateTime.MinValue)
				.ThenBy(e => e.Index),
			_ => kept.OrderBy(e => e.Index),
		};
		return sorted.Select(e => e.Entry).ToList();
	}

	/// <summary>The text an entry shows when not hidden: the unlocked text once earned, else the locked text if it has one.</summary>
	public static string TextOf(Entry entry) =>
		entry.Unlocked || entry.Definition.LockedDescription.Length == 0
			? entry.Definition.UnlockedDescription
			: entry.Definition.LockedDescription;

	/// <summary>
	/// THE PAGE'S CHOICE, kept for the session across opens and shared by the in-game pages of every
	/// title: which achievements show, their order, and whether secret ones are revealed.
	/// </summary>
	public static Show CurrentShow { get; set; } = Show.All;

	public static Order CurrentOrder { get; set; } = Order.Title;

	public static bool Spoilers { get; set; }

	/// <summary>Bumped on every change of the choice, so a page that caches its rows rebuilds them.</summary>
	public static int Generation { get; private set; }

	/// <summary>The command the page's three control rows run: <c>Achievements:list:show|sort|spoilers</c>.</summary>
	public const string ControlPrefix = "Achievements:list:";

	public const string ShowControl = "show";
	public const string SortControl = "sort";
	public const string SpoilersControl = "spoilers";

	/// <summary>The control rows, in the order the pages show them under the tally.</summary>
	public static readonly string[] Controls = { ShowControl, SortControl, SpoilersControl };

	/// <summary>Steps one control to its next value; false for a name that is not a control.</summary>
	public static bool Step(string control)
	{
		switch (control)
		{
			case ShowControl:
				CurrentShow = Next(Shows, CurrentShow);
				break;
			case SortControl:
				CurrentOrder = Next(Orders, CurrentOrder);
				break;
			case SpoilersControl:
				Spoilers = !Spoilers;
				break;
			default:
				return false;
		}

		Generation++;
		return true;
	}

	/// <summary>Back to everything, in the title's order, secrets hidden (a test's or a new session's start).</summary>
	public static void ResetChoice()
	{
		CurrentShow = Show.All;
		CurrentOrder = Order.Title;
		Spoilers = false;
		Generation++;
	}

	/// <summary>The word for a control row's label (<c>{0}</c> takes its value) and the word for its value now.</summary>
	public static (string Label, string Value) Words(string control) => control switch
	{
		ShowControl => ("REFII_ACH_SHOW_LABEL", "REFII_ACH_SHOW_" + CurrentShow.ToString().ToUpperInvariant()),
		SortControl => ("REFII_ACH_SORT_LABEL", "REFII_ACH_SORT_" + CurrentOrder.ToString().ToUpperInvariant()),
		_ => ("REFII_ACH_SPOILERS_LABEL", Spoilers ? "REFII_ACH_SPOILERS_SHOWN" : "REFII_ACH_SPOILERS_HIDDEN"),
	};

	/// <summary>A hero's entries in the title's order: <paramref name="unlocked"/> whether it has an id, <paramref name="when"/> since when.</summary>
	public static List<Entry> Entries(IEnumerable<AchievementDefinition> definitions, Func<uint, bool> unlocked,
		Func<uint, DateTime?> when)
	{
		var entries = new List<Entry>();
		foreach (AchievementDefinition definition in definitions)
		{
			bool has = unlocked(definition.Id);
			entries.Add(new Entry(definition, has, has ? when(definition.Id) : null));
		}

		return entries;
	}

	/// <summary>The entries the current choice shows.</summary>
	public static List<Entry> Current(IEnumerable<Entry> entries) =>
		Apply(entries, CurrentShow, CurrentOrder, string.Empty, Spoilers);

	/// <summary>The next value of a cycling row.</summary>
	public static T Next<T>(T[] values, T current)
	{
		int at = Array.IndexOf(values, current);
		return values[(at + 1 + values.Length) % values.Length];
	}

	/// <summary>
	/// A title's achievements as the launcher lists them with the game closed: the definitions from the
	/// XDBF copy the game keeps beside the store (<see cref="Engine_Achievements.DefinitionsFileName"/>)
	/// and the profile's unlocks from the store at <paramref name="storePath"/>. No copy yet (the game has
	/// not run with this build) gives no entries and no database.
	/// </summary>
	public static (List<Entry> Entries, Engine_XdbfDatabase? Database) Read(string storePath)
	{
		string definitionsPath = Engine_Achievements.DefinitionsPathFor(storePath);
		Engine_XdbfDatabase? database = null;
		try
		{
			if (System.IO.File.Exists(definitionsPath))
			{
				database = Engine_XdbfDatabase.TryParse(System.IO.File.ReadAllBytes(definitionsPath));
			}
		}
		catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException)
		{
			database = null;
		}

		if (database is null)
		{
			return (new List<Entry>(), null);
		}

		Engine_AchievementStore store = Engine_AchievementStore.Load(storePath);
		return (Entries(DefinitionsOf(database), store.IsUnlocked,
			id => store.Get(id) is { UnlockedUnixSeconds: > 0 } unlock
				? DateTimeOffset.FromUnixTimeSeconds(unlock.UnlockedUnixSeconds).LocalDateTime
				: null), database);
	}

	/// <summary>
	/// The definitions out of a title's XDBF in its default language (English when that language has no
	/// strings) — the one reading the game and the launcher share.
	/// </summary>
	public static List<AchievementDefinition> DefinitionsOf(Engine_XdbfDatabase database)
	{
		uint language = database.DefaultLanguage;
		if (!database.HasLanguage(language))
		{
			language = Engine_XdbfDatabase.LanguageEnglish;
		}

		var definitions = new List<AchievementDefinition>(database.Achievements.Count);
		foreach (Engine_XdbfDatabase.Achievement entry in database.Achievements)
		{
			definitions.Add(new AchievementDefinition(
				entry.Id, entry.ImageId, entry.Gamerscore, entry.Flags,
				database.String(language, entry.LabelId),
				database.String(language, entry.DescriptionId),
				database.String(language, entry.UnachievedId)));
		}

		return definitions;
	}
}
