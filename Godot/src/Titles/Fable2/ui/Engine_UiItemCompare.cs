using System;
using System.Collections.Generic;
using System.Globalization;
using Refii.Core;
using Refii.Equipment;
using Refii.Gdb;

namespace Refii.Titles.Fable2;

/// <summary>
/// THE SHOP'S "COMPARED WITH WHAT YOU WEAR" — a Buy row's stat lines with the difference to the
/// hero's equipped item of the same kind printed after each value, in the game's own colour runs:
/// `48 &lt;s2&gt;(+12)&lt;/s2&gt;` (green, better) or `30% &lt;s1&gt;(-5%)&lt;/s1&gt;` (crimson, worse).
///
/// The target is picked by kind: a melee weapon against the equipped melee weapon, a ranged one
/// against the equipped ranged weapon, a garment against the worn piece in the same slot (the
/// slot IS the inventory `Category`, 17 hats .. 23 accessories, the same number the clothing
/// book's "none" rows are keyed on; tattoos, makeup and accessories are left out, since a new one
/// is worn alongside the old, not instead of it). The equipped weapon is read at its BASE stats: the code that reads
/// an item's socketed augments needs the live instance's pairs, which the host-side kit does not
/// carry, and augments are listed as names, not numbers, so they would add no line to compare.
///
/// The pure part (<see cref="TargetFor"/>, <see cref="Compare"/>) takes values and returns values.
/// <see cref="For"/> adds the cache: it recomputes only when the highlighted item, the equipment
/// or the string book changes, and keeps each target's stats by record id.
/// </summary>
public static class Engine_UiItemCompare
{
	/// <summary>The guest's green colour tag (`s2`): a better number.</summary>
	public const string BetterTag = "s2";

	/// <summary>The guest's crimson colour tag (`s1`): a worse number.</summary>
	public const string WorseTag = "s1";

	/// <summary>
	/// The sign of a worse difference. Plain ASCII on purpose: the game's font was authored for
	/// its own strings, and a minus sign it has no glyph for would draw as a hole.
	/// </summary>
	public const char Minus = '-';

	/// <summary>The hero's equipped state: both weapon record ids (0 for none) and the worn items.</summary>
	public readonly record struct Equipped(uint Melee, uint Ranged, IReadOnlyList<uint> Worn);

	/// <summary>One item's comparison: the target's display name and the annotated lines.</summary>
	public sealed record Comparison(
		string TargetName, string Caption, IReadOnlyList<Engine_UiItemStats.Line> Lines,
		Engine_UiItemStats.Line Primary);

	/// <summary>Tattoo, makeup and accessory: several are worn at once, so none is "the" one to compare.</summary>
	private static bool WornAlongside(int category) => category is 12 or 13 or 23;

	/// <summary>Whether an inventory category is a slot where one piece replaces another.</summary>
	public static bool IsComparableCategory(int category) =>
		Engine_UiItemStats.IsClothingCategory(category) && !WornAlongside(category);

	/// <summary>
	/// Whether a row gets a comparison at all: Buy rows only, and in local co-op only when the
	/// menu is player one's (an unstated owner has no per-player read either).
	/// </summary>
	public static bool Applies(bool buyRow, bool localCoop, int menuOwner) =>
		buyRow && (!localCoop || menuOwner == 1);

	/// <summary>The longest item name the caption carries, ellipsis included.</summary>
	public const int MaxNameChars = 22;

	/// <summary>The name cut to <see cref="MaxNameChars"/> visible characters, ended with dots.</summary>
	public static string ShortName(string name) =>
		name.Length <= MaxNameChars ? name : name[..(MaxNameChars - 3)].TrimEnd() + "...";

	/// <summary>
	/// The record <paramref name="item"/> is compared with, or 0 for no comparison: nothing is
	/// equipped in that slot, the item itself is what is equipped, or it is neither a weapon nor
	/// a garment. <paramref name="weaponClass"/> is 1 melee, 2 ranged, 0 neither;
	/// <paramref name="categoryOf"/> reads a worn record's inventory category.
	/// </summary>
	public static uint TargetFor(
		uint item, int weaponClass, int category, Equipped equipped, Func<uint, int> categoryOf)
	{
		if (item == 0u)
		{
			return 0u;
		}

		if (weaponClass is 1 or 2)
		{
			uint held = weaponClass == 1 ? equipped.Melee : equipped.Ranged;
			return held == item ? 0u : held;
		}

		if (!IsComparableCategory(category) || equipped.Worn is not { Count: > 0 } worn)
		{
			return 0u;
		}

		uint found = 0u;
		foreach (uint piece in worn)
		{
			if (piece == item)
			{
				return 0u;
			}

			if (found == 0u && piece != 0u && categoryOf(piece) == category)
			{
				found = piece;
			}
		}

		return found;
	}

	/// <summary>
	/// <paramref name="diff"/> as the line prints its own value: `+12`, `-5%`. Null when it rounds
	/// to nothing at the printed precision, so a zero difference shows no bracket.
	/// </summary>
	public static string? FormatDiff(float diff, bool percent)
	{
		string text = (percent ? diff * 100f : diff).ToString("0.##", CultureInfo.InvariantCulture);
		if (text is "0" or "-0")
		{
			return null;
		}

		return (text[0] == '-' ? text : "+" + text) + (percent ? "%" : string.Empty);
	}

	/// <summary>The value followed by its coloured difference; the value alone for none.</summary>
	public static string Annotate(string value, float diff, bool percent, bool lowerIsBetter)
	{
		if (FormatDiff(diff, percent) is not { } text)
		{
			return value;
		}

		string tag = (lowerIsBetter ? diff < 0f : diff > 0f) ? BetterTag : WorseTag;
		return $"{value} <{tag}>({text})</{tag}>";
	}

	private static Engine_UiItemStats.Line? Match(
		IReadOnlyList<Engine_UiItemStats.Line> lines, string label)
	{
		foreach (Engine_UiItemStats.Line line in lines)
		{
			if (string.Equals(line.Label, label, StringComparison.Ordinal))
			{
				return line;
			}
		}

		return null;
	}

	private static Engine_UiItemStats.Line Diffed(
		Engine_UiItemStats.Line line, IReadOnlyList<Engine_UiItemStats.Line> against)
	{
		if (line.Number is not { } number)
		{
			return line;
		}

		float other = 0f;
		if (Match(against, line.Label) is { } match)
		{
			if (match.Number is not { } matched)
			{
				return line;
			}

			other = matched;
		}

		return line with { Value = Annotate(line.Value, number - other, line.Percent, line.LowerIsBetter) };
	}

	/// <summary>
	/// The shop item's lines with each difference against <paramref name="target"/>'s line of the
	/// same label (a missing line is 0), then the lines only the target has as `Label 0 (-X)`,
	/// while the page has room (<paramref name="maxRows"/>). A line with no number (the
	/// attack-speed band is words) is left as it is. The primary line is annotated the same way.
	/// </summary>
	public static (IReadOnlyList<Engine_UiItemStats.Line> Lines, Engine_UiItemStats.Line Primary) Compare(
		Engine_UiItemStats.Stats shop, Engine_UiItemStats.Stats target, int maxRows)
	{
		var lines = new List<Engine_UiItemStats.Line>(shop.Lines.Count);
		foreach (Engine_UiItemStats.Line line in shop.Lines)
		{
			lines.Add(Diffed(line, target.Lines));
		}

		foreach (Engine_UiItemStats.Line line in target.Lines)
		{
			if (lines.Count >= maxRows)
			{
				break;
			}

			if (line.Number is not { } number || number == 0f || Match(shop.Lines, line.Label) is not null)
			{
				continue;
			}

			lines.Add(new Engine_UiItemStats.Line(
				line.Label, Annotate(line.Percent ? "0%" : "0", -number, line.Percent, line.LowerIsBetter),
				0f, line.Percent, line.LowerIsBetter));
		}

		return (lines, shop.Primary.Label.Length == 0 ? shop.Primary : Diffed(shop.Primary, target.Lines));
	}

	/// <summary>The inventory `Category` of a record, 0 when it has none or does not resolve.</summary>
	public static int CategoryOf(uint record)
	{
		GdbMulti? multi = Engine_GameGdb.Database;
		return multi is not null && record != 0u && multi.TryLookup(record, out GdbCursor at) &&
			Engine_AbilityRecords.TryRef(multi, at, "InventoryItemComponent", out GdbCursor inv)
				? Engine_AbilityRecords.IntOrEnumOn(inv, "Category")
				: 0;
	}

	private static (uint Item, long Signature, object? Strings, object? Database, string Culture) _key;
	private static Comparison? _last;
	private static readonly Dictionary<uint, (Engine_UiItemStats.Stats Stats, string Name)> Targets = new();
	private static (object? Strings, object? Database, string Culture) _targetsFor;

	/// <summary>A cheap signature of the equipment: changes when a weapon or a worn piece does.</summary>
	public static long Signature(in Equipped equipped)
	{
		long sum = ((long)equipped.Melee << 32) ^ equipped.Ranged;
		if (equipped.Worn is { } worn)
		{
			foreach (uint piece in worn)
			{
				sum = unchecked((sum * 1099511628211L) ^ piece);
			}
		}

		return sum;
	}

	/// <summary>
	/// The comparison for a shop Buy row's item, or null for none. Cached on (item, equipment,
	/// string book, database): the walk over the GDB runs when one of those changes, never per
	/// frame. <paramref name="equipped"/> null means the equipment is unknown, or is not this
	/// hero's to read (player two's live slots have no per-player read).
	/// </summary>
	public static Comparison? For(
		uint item, Engine_UiItemStats.Stats shop, Equipped? equipped,
		Refii.Text.Engine_BabelDatabase? strings, int maxRows)
	{
		if (equipped is not { } held || item == 0u || !shop.Any)
		{
			return null;
		}

		GdbMulti? multi = Engine_GameGdb.Database;
		var key = (item, Signature(held), (object?)strings, (object?)multi, Refii.Text.Engine_GameCulture.Current);
		if (key == _key)
		{
			return _last;
		}

		_key = key;
		_last = Build(item, shop, held, strings, multi, maxRows);
		return _last;
	}

	private static Comparison? Build(
		uint item, Engine_UiItemStats.Stats shop, Equipped held,
		Refii.Text.Engine_BabelDatabase? strings, GdbMulti? multi, int maxRows)
	{
		if (multi is null)
		{
			return null;
		}

		uint target = TargetFor(
			item, Engine_UiInventorySource.WeaponClassOf(item), CategoryOf(item), held, CategoryOf);
		if (target == 0u)
		{
			return null;
		}

		ForgetTargetsUnlessFor(strings, multi);

		if (!Targets.TryGetValue(target, out var known))
		{
			known = (Engine_UiItemStats.For(target, strings, null), NameOf(multi, target, strings));
			Targets[target] = known;
		}

		if (known.Name.Length == 0 || known.Stats.Lines.Count == 0)
		{
			return null;
		}

		(IReadOnlyList<Engine_UiItemStats.Line> lines, Engine_UiItemStats.Line primary) =
			Compare(shop, known.Stats, maxRows);
		return new Comparison(
			known.Name, Refii.Text.Engine_OwnWords.Say("REFII_SHOP_STATS_COMPARED", ShortName(known.Name)),
			lines, primary);
	}

	/// <summary>Drops the cached names and lines made from another string book, database or language.</summary>
	private static void ForgetTargetsUnlessFor(object? strings, object? database)
	{
		var made = (strings, database, Refii.Text.Engine_GameCulture.Current);
		if (_targetsFor != made)
		{
			Targets.Clear();
			_targetsFor = made;
		}
	}

	/// <summary>The item's name the way the shop row names it: its name tag in the game's strings.</summary>
	private static string NameOf(GdbMulti multi, uint record, Refii.Text.Engine_BabelDatabase? strings)
	{
		if (Engine_ItemDetails.BuildOne(multi, record) is not { } detail)
		{
			return string.Empty;
		}

		string name = Engine_ItemNames.DisplayNameOf(detail);
		if ((string.IsNullOrEmpty(name) || name == detail.Label) && strings is { } book &&
			book.TryGetString(detail.NameTagName, out string tagged) && tagged.Length != 0)
		{
			name = tagged;
		}

		return name ?? string.Empty;
	}
}
