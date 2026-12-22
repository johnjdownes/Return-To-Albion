namespace Refii.Tests;

using System;
using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Text;
using Refii.Titles.Fable2;

/// <summary>
/// The shop's comparison with what the hero has equipped (Engine_UiItemCompare): which item is the
/// target, how a difference prints and is coloured, lines missing on either side, and the caption's
/// words in every language. All pure: no GDB, no Godot objects.
/// </summary>
[TestSuite]
public class ShopCompareTests
{
	private const uint Sword = 100u;
	private const uint Axe = 101u;
	private const uint Rifle = 200u;
	private const uint Hat = 300u;
	private const uint OtherHat = 301u;
	private const uint Boots = 400u;
	private const uint Pie = 500u;

	private static int CategoryOf(uint record) => record switch
	{
		Hat or OtherHat => 17,
		Boots => 19,
		_ => 0,
	};

	private static Engine_UiItemCompare.Equipped Wearing(uint melee, uint ranged, params uint[] worn) =>
		new(melee, ranged, worn);

	private static Engine_UiItemStats.Line Whole(string label, int value, bool lower = false) =>
		new(label, value.ToString(System.Globalization.CultureInfo.InvariantCulture), value, false, lower);

	private static Engine_UiItemStats.Line Fraction(string label, float value, bool lower = false) =>
		new(label, (value * 100f).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%",
			value, true, lower);

	private static Engine_UiItemStats.Stats StatsOf(params Engine_UiItemStats.Line[] lines) =>
		new(lines, Array.Empty<string>(),
			lines.Length > 0 ? lines[0] : new Engine_UiItemStats.Line(string.Empty, string.Empty),
			0, false, true);

	[TestCase]
	public void AMeleeWeaponIsComparedWithTheEquippedMeleeWeapon()
	{
		var held = Wearing(Sword, Rifle);
		AssertThat(Engine_UiItemCompare.TargetFor(Axe, 1, 1, held, CategoryOf)).IsEqual(Sword);
		AssertThat(Engine_UiItemCompare.TargetFor(Axe, 2, 1, held, CategoryOf)).IsEqual(Rifle);
	}

	[TestCase]
	public void NothingEquippedInTheSlotMeansNoComparison()
	{
		var held = Wearing(0u, 0u);
		AssertThat(Engine_UiItemCompare.TargetFor(Axe, 1, 1, held, CategoryOf)).IsEqual(0u);
		AssertThat(Engine_UiItemCompare.TargetFor(Axe, 2, 1, held, CategoryOf)).IsEqual(0u);
		AssertThat(Engine_UiItemCompare.TargetFor(Hat, 0, 17, held, CategoryOf)).IsEqual(0u);
	}

	[TestCase]
	public void TheItemAlreadyEquippedHasNothingToCompareWith()
	{
		AssertThat(Engine_UiItemCompare.TargetFor(Sword, 1, 1, Wearing(Sword, 0u), CategoryOf)).IsEqual(0u);
		AssertThat(Engine_UiItemCompare.TargetFor(Hat, 0, 17, Wearing(0u, 0u, Hat, Boots), CategoryOf)).IsEqual(0u);
	}

	[TestCase]
	public void AGarmentIsComparedWithTheWornPieceOfItsSlot()
	{
		var held = Wearing(Sword, 0u, Boots, OtherHat);
		AssertThat(Engine_UiItemCompare.TargetFor(Hat, 0, 17, held, CategoryOf)).IsEqual(OtherHat);
		AssertThat(Engine_UiItemCompare.TargetFor(Hat, 0, 18, held, CategoryOf)).IsEqual(0u);
	}

	[TestCase]
	public void ANonWeaponNonGarmentIsNeverCompared()
	{
		AssertThat(Engine_UiItemCompare.TargetFor(Pie, 0, 5, Wearing(Sword, Rifle, Hat), CategoryOf)).IsEqual(0u);
		AssertThat(Engine_UiItemCompare.TargetFor(0u, 1, 1, Wearing(Sword, Rifle), CategoryOf)).IsEqual(0u);
	}

	[TestCase]
	public void ADifferencePrintsInTheLinesOwnFormat()
	{
		AssertThat(Engine_UiItemCompare.FormatDiff(12f, false)).IsEqual("+12");
		AssertThat(Engine_UiItemCompare.FormatDiff(-2.5f, false)).IsEqual("-2.5");
		AssertThat(Engine_UiItemCompare.FormatDiff(-0.05f, true)).IsEqual("-5%");
		AssertThat(Engine_UiItemCompare.FormatDiff(0.125f, true)).IsEqual("+12.5%");
		AssertThat(Engine_UiItemCompare.FormatDiff(0f, false)).IsNull();
		AssertThat(Engine_UiItemCompare.FormatDiff(-0.001f, false)).IsNull();
		AssertThat(Engine_UiItemCompare.FormatDiff(0.00001f, true)).IsNull();
	}

	[TestCase]
	public void AHigherNumberIsGreenAndALowerOneCrimsonUnlessLowerIsBetter()
	{
		AssertThat(Engine_UiItemCompare.Annotate("48", 12f, false, false)).IsEqual("48 <s2>(+12)</s2>");
		AssertThat(Engine_UiItemCompare.Annotate("30%", -0.05f, true, false)).IsEqual("30% <s1>(-5%)</s1>");
		AssertThat(Engine_UiItemCompare.Annotate("2.5", -0.5f, false, true)).IsEqual("2.5 <s2>(-0.5)</s2>");
		AssertThat(Engine_UiItemCompare.Annotate("3", 0.5f, false, true)).IsEqual("3 <s1>(+0.5)</s1>");
		AssertThat(Engine_UiItemCompare.Annotate("7", 0f, false, false)).IsEqual("7");
	}

	[TestCase]
	public void EachLineIsDiffedAgainstTheSameLabelAndAMissingOneCountsAsZero()
	{
		var shop = StatsOf(Whole("Damage", 48), Whole("Range", 10), Fraction("Block", 0.3f), Whole("Same", 5));
		var target = StatsOf(Whole("Damage", 36), Fraction("Block", 0.35f), Whole("Same", 5));
		(IReadOnlyList<Engine_UiItemStats.Line> lines, Engine_UiItemStats.Line primary) =
			Engine_UiItemCompare.Compare(shop, target, 8);
		AssertThat(lines[0].Value).IsEqual("48 <s2>(+12)</s2>");
		AssertThat(lines[1].Value).IsEqual("10 <s2>(+10)</s2>");
		AssertThat(lines[2].Value).IsEqual("30% <s1>(-5%)</s1>");
		AssertThat(lines[3].Value).IsEqual("5");
		AssertThat(primary.Value).IsEqual("48 <s2>(+12)</s2>");
		AssertThat(lines.Count).IsEqual(4);
	}

	[TestCase]
	public void LinesOnlyTheEquippedItemHasAreAddedWhileThereIsRoom()
	{
		var shop = StatsOf(Whole("Damage", 48));
		var target = StatsOf(Whole("Damage", 36), Whole("Range", 8), Fraction("Block", 0.25f), Whole("Zero", 0));
		(IReadOnlyList<Engine_UiItemStats.Line> lines, _) = Engine_UiItemCompare.Compare(shop, target, 8);
		AssertThat(lines.Count).IsEqual(3);
		AssertThat(lines[1].Label).IsEqual("Range");
		AssertThat(lines[1].Value).IsEqual("0 <s1>(-8)</s1>");
		AssertThat(lines[2].Value).IsEqual("0% <s1>(-25%)</s1>");

		(IReadOnlyList<Engine_UiItemStats.Line> capped, _) = Engine_UiItemCompare.Compare(shop, target, 2);
		AssertThat(capped.Count).IsEqual(2);
	}

	[TestCase]
	public void ALowerIsBetterLineThatTheShopItemLacksIsGreenWhenTheEquippedOneHasIt()
	{
		var shop = StatsOf(Whole("Damage", 48));
		var target = StatsOf(Whole("Damage", 48), Whole("Reload", 3, lower: true));
		(IReadOnlyList<Engine_UiItemStats.Line> lines, _) = Engine_UiItemCompare.Compare(shop, target, 8);
		AssertThat(lines[1].Value).IsEqual("0 <s2>(-3)</s2>");
	}

	[TestCase]
	public void ALineThatIsWordsOrHasNoNumberIsLeftAlone()
	{
		var shop = StatsOf(new Engine_UiItemStats.Line("Speed", "Fast"), Whole("Damage", 5));
		var target = StatsOf(new Engine_UiItemStats.Line("Speed", "Slow"), new Engine_UiItemStats.Line("Damage", "five"));
		(IReadOnlyList<Engine_UiItemStats.Line> lines, _) = Engine_UiItemCompare.Compare(shop, target, 8);
		AssertThat(lines[0].Value).IsEqual("Fast");
		AssertThat(lines[1].Value).IsEqual("5");
	}

	[TestCase]
	public void TheEquipmentSignatureChangesWithAnyWeaponOrWornPiece()
	{
		long baseline = Engine_UiItemCompare.Signature(Wearing(Sword, Rifle, Hat));
		AssertThat(Engine_UiItemCompare.Signature(Wearing(Sword, Rifle, Hat))).IsEqual(baseline);
		AssertThat(Engine_UiItemCompare.Signature(Wearing(Axe, Rifle, Hat))).IsNotEqual(baseline);
		AssertThat(Engine_UiItemCompare.Signature(Wearing(Sword, Rifle, OtherHat))).IsNotEqual(baseline);
		AssertThat(Engine_UiItemCompare.Signature(Wearing(Sword, Rifle))).IsNotEqual(baseline);
	}

	[TestCase]
	public void OnlyBuyRowsOfPlayerOneGetAComparison()
	{
		AssertThat(Engine_UiItemCompare.Applies(true, false, 0)).IsTrue();
		AssertThat(Engine_UiItemCompare.Applies(true, true, 1)).IsTrue();
		AssertThat(Engine_UiItemCompare.Applies(true, true, 2)).IsFalse();
		AssertThat(Engine_UiItemCompare.Applies(true, true, 0)).IsFalse();
		AssertThat(Engine_UiItemCompare.Applies(false, false, 1)).IsFalse();
	}

	[TestCase]
	public void SlotsWornAlongsideAreNotCompared()
	{
		AssertThat(Engine_UiItemCompare.IsComparableCategory(17)).IsTrue();
		AssertThat(Engine_UiItemCompare.IsComparableCategory(11)).IsTrue();
		foreach (int category in new[] { 12, 13, 23, 1, 25 })
		{
			AssertThat(Engine_UiItemCompare.IsComparableCategory(category)).IsFalse();
		}

		AssertThat(Engine_UiItemCompare.TargetFor(Hat, 0, 23, Wearing(0u, 0u, OtherHat), _ => 23)).IsEqual(0u);
	}

	[TestCase]
	public void ReloadTimeIsLowerIsBetterAndDamageIsNot()
	{
		AssertThat(Engine_UiItemStats.LowerIsBetterProperties.Contains("ReloadTime")).IsTrue();
		AssertThat(Engine_UiItemStats.LowerIsBetterProperties.Contains("DamageMultiplier")).IsFalse();
	}

	[TestCase]
	public void ALongNameIsCutToTheCaptionsWidth()
	{
		AssertThat(Engine_UiItemCompare.ShortName("Steel Longsword")).IsEqual("Steel Longsword");
		string cut = Engine_UiItemCompare.ShortName("The Magnificent Blade of Ten Thousand Dawns");
		AssertThat(cut.Length <= Engine_UiItemCompare.MaxNameChars).IsTrue();
		AssertThat(cut.EndsWith("...")).IsTrue();
	}

	[TestCase]
	public void TheCaptionIsSaidInEveryLanguage()
	{
		const string key = "REFII_SHOP_STATS_COMPARED";
		AssertThat(Engine_OwnWords.Shared.Has(key)).IsTrue();
		string english = Engine_OwnWords.Shared.Get(key, "en-uk") ?? string.Empty;
		foreach (string culture in Engine_OwnWords.Cultures)
		{
			string? line = Engine_OwnWords.Shared.Get(key, culture);
			AssertThat(string.IsNullOrWhiteSpace(line)).OverrideFailureMessage($"{key} {culture}").IsFalse();
			AssertThat(line!.Contains("{0}")).OverrideFailureMessage($"{key} {culture} lacks {{0}}").IsTrue();
			if (culture != "en-uk")
			{
				AssertThat(line).OverrideFailureMessage($"{key} {culture} is the English").IsNotEqual(english);
			}
		}
	}

	[TestCase]
	public void TheCachedNamesAreDroppedWhenTheLanguageChanges()
	{
		const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
		var targets = (System.Collections.IDictionary)typeof(Engine_UiItemCompare).GetField("Targets", Hidden)!.GetValue(null)!;
		System.Reflection.MethodInfo forget = typeof(Engine_UiItemCompare).GetMethod("ForgetTargetsUnlessFor", Hidden)!;
		var strings = new object();
		string before = Engine_GameCulture.Current;
		try
		{
			Engine_GameCulture.Set("en-us");
			forget.Invoke(null, new object?[] { strings, null });
			targets.Add(1u, (default(Engine_UiItemStats.Stats), "Sword"));

			forget.Invoke(null, new object?[] { strings, null });
			AssertThat(targets.Count).IsEqual(1);

			AssertThat(Engine_GameCulture.Set("fr-fr")).IsTrue();
			forget.Invoke(null, new object?[] { strings, null });
			AssertThat(targets.Count).IsEqual(0);
		}
		finally
		{
			Engine_GameCulture.Set(before);
			targets.Clear();
		}
	}
}
