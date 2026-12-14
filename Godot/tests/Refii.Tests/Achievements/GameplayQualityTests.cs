namespace Refii.Tests.Achievements;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Achievements;
using Refii.Core;
using Refii.Launcher.Core;
using Refii.Text;
using Refii.Titles.Fable3;
using Refii.Ui;

/// <summary>
/// 9B-6a AAA-36: the focus pause's decision, the screenshot key and its RenderDoc fallback, the unlock
/// notice's modes and chime, the achievements lists' filter, order, search and secret rules (shared by
/// both titles' pages and the launcher), the launcher's reading of the game's XDBF copy, and the words
/// and settings behind them.
/// </summary>
[TestSuite]
public class GameplayQualityTests
{
	private static readonly AchievementDefinition Open1 = new(1, 1, 10, Engine_AchievementFilter.ShowUnachievedFlag, "Bravo", "Did it.", "Do it.");
	private static readonly AchievementDefinition Open2 = new(2, 2, 50, Engine_AchievementFilter.ShowUnachievedFlag, "alpha", "Won.", string.Empty);
	private static readonly AchievementDefinition Secret3 = new(3, 3, 30, 0, "Charlie", "Found the cave.", string.Empty);
	private static readonly AchievementDefinition Open4 = new(4, 4, 20, Engine_AchievementFilter.ShowUnachievedFlag, "Delta", "Sailed.", "Sail.");

	private static List<Engine_AchievementFilter.Entry> Sample() => new()
	{
		new(Open1, true, new DateTime(2026, 1, 2)),
		new(Open2, false, null),
		new(Secret3, false, null),
		new(Open4, true, new DateTime(2026, 3, 4)),
	};

	private static string Ids(IEnumerable<Engine_AchievementFilter.Entry> entries) =>
		string.Join(",", entries.Select(e => e.Definition.Id));

	[TestCase]
	public void TheFocusPausePausesOnceOnTheWayOutOfAnOfflineGame()
	{
		var pause = new Engine_FocusPause();
		AssertThat(pause.Changed(false, enabled: true, nativeWindow: false, coop: false, inPlay: true)).IsTrue();
		// A second report of the same loss (window and application both say it) does not pause again.
		AssertThat(pause.Changed(false, true, false, false, true)).IsFalse();
		AssertThat(pause.Changed(true, true, false, false, true)).IsFalse();
		AssertThat(pause.Changed(false, enabled: false, nativeWindow: false, coop: false, inPlay: true)).IsFalse();
		pause.Changed(true, true, false, false, true);
		AssertThat(pause.Changed(false, true, false, coop: true, inPlay: true)).IsFalse();
		pause.Changed(true, true, false, false, true);
		AssertThat(pause.Changed(false, true, nativeWindow: true, coop: false, inPlay: true)).IsFalse();
		pause.Changed(true, true, false, false, true);
		AssertThat(pause.Changed(false, true, false, false, inPlay: false)).IsFalse();
		AssertThat(Refii.Game.GameWindow.RelevantWindowConfigKeys).Contains(Engine_FocusPause.Key);
	}

	[TestCase]
	public void TheScreenshotKeyStandsDownForRenderDoc()
	{
		AssertThat(Engine_Screenshot.Takes(true, Godot.Key.F12, renderDocArmed: false)).IsTrue();
		AssertThat(Engine_Screenshot.Takes(false, Godot.Key.F7, renderDocArmed: false)).IsFalse();
		// Armed: F12 and Print Screen are RenderDoc's; F7 takes the screenshot; another bound key still works.
		AssertThat(Engine_Screenshot.Takes(true, Godot.Key.F12, renderDocArmed: true)).IsFalse();
		AssertThat(Engine_Screenshot.Takes(true, Godot.Key.Print, renderDocArmed: true)).IsFalse();
		AssertThat(Engine_Screenshot.Takes(false, Godot.Key.F7, renderDocArmed: true)).IsTrue();
		AssertThat(Engine_Screenshot.Takes(true, Godot.Key.F10, renderDocArmed: true)).IsTrue();
		AssertThat(Engine_Screenshot.FileName("Fable2", new DateTime(2026, 12, 10, 9, 8, 7, 6), "abc123"))
			.IsEqual("Fable2_2026-12-10_09-08-07-006_abc123.png");
	}

	[TestCase]
	public void TheScreenshotKeyIsF12InBothTitles()
	{
		AssertThat(Refii.Game.GameInput.ScreenshotAction.Defaults).IsEqual("F12");
		AssertThat(Array.Exists(Refii.Game.GameInput.DefaultKeyActions, a => a.Name == "screenshot")).IsTrue();
		AssertThat(Array.Exists(Engine_TitleGame.For(Engine_Title.Fable3).Input.KeyActions, a => a.Name == "screenshot")).IsTrue();
		AssertThat(SettingMetadata.Classify(new RuntimeCVarDefinition("key_screenshot", "Keybindings", RuntimeCVarType.String, "F12", "x"))
			.Label).IsEqual("Screenshot");
	}

	[TestCase]
	public void TheNoticeModeIsOneSetting()
	{
		AssertThat(Engine_AchievementToastMode.Normalize(null)).IsEqual(Engine_AchievementToastMode.Full);
		AssertThat(Engine_AchievementToastMode.Normalize(" Silent ")).IsEqual(Engine_AchievementToastMode.Silent);
		AssertThat(Engine_AchievementToastMode.Normalize("loud")).IsEqual(Engine_AchievementToastMode.Full);
		AssertThat(Engine_AchievementToastMode.ShowsToast("full") && Engine_AchievementToastMode.PlaysChime("full")).IsTrue();
		AssertThat(Engine_AchievementToastMode.ShowsToast("silent")).IsTrue();
		AssertThat(Engine_AchievementToastMode.PlaysChime("silent")).IsFalse();
		AssertThat(Engine_AchievementToastMode.ShowsToast("off")).IsFalse();
		AssertThat(Engine_AchievementToastMode.Of(new Dictionary<string, string> { ["achievement_toast_mode"] = "off" })).IsEqual("off");
	}

	[TestCase]
	public void TheChimeIsShortAndQuietAndFades()
	{
		byte[] pcm = Engine_AchievementToastMode.ChimeSamples();
		int samples = pcm.Length / 2;
		AssertThat(samples).IsEqual((int)(Engine_AchievementToastMode.ChimeRate * Engine_AchievementToastMode.ChimeSeconds));
		short Sample(int i) => (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8));
		int peak = Enumerable.Range(0, samples).Max(i => Math.Abs((int)Sample(i)));
		AssertThat(peak).IsGreater(4000);
		AssertThat(peak).IsLess(short.MaxValue / 2);
		int tail = Enumerable.Range(samples - 200, 200).Max(i => Math.Abs((int)Sample(i)));
		AssertThat(tail).IsLess(peak / 10);
	}

	[TestCase]
	public void TheListFiltersAndOrders()
	{
		List<Engine_AchievementFilter.Entry> all = Sample();
		var show = Engine_AchievementFilter.Show.All;
		var title = Engine_AchievementFilter.Order.Title;
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, show, title, "", false))).IsEqual("1,2,3,4");
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, Engine_AchievementFilter.Show.Unlocked, title, "", false))).IsEqual("1,4");
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, Engine_AchievementFilter.Show.Locked, title, "", false))).IsEqual("2,3");
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, show, Engine_AchievementFilter.Order.Gamerscore, "", false))).IsEqual("2,3,4,1");
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, show, Engine_AchievementFilter.Order.Recent, "", false))).IsEqual("4,1,2,3");
		// By name, case ignored; a secret one still hidden sorts last, revealed it takes its place.
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, show, Engine_AchievementFilter.Order.Name, "", false))).IsEqual("2,1,4,3");
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, show, Engine_AchievementFilter.Order.Name, "", true))).IsEqual("2,1,3,4");
	}

	[TestCase]
	public void SecretOnesStayHiddenUntilEarnedOrRevealed()
	{
		List<Engine_AchievementFilter.Entry> all = Sample();
		AssertThat(Engine_AchievementFilter.IsSecret(Secret3)).IsTrue();
		AssertThat(Engine_AchievementFilter.IsSecret(Open2)).IsFalse();
		AssertThat(Engine_AchievementFilter.Hidden(all[2], spoilers: false)).IsTrue();
		AssertThat(Engine_AchievementFilter.Hidden(all[2], spoilers: true)).IsFalse();
		AssertThat(Engine_AchievementFilter.Hidden(new(Secret3, true, null), spoilers: false)).IsFalse();
		// Search finds by name or text, case ignored, and never finds a hidden one by its real words.
		var show = Engine_AchievementFilter.Show.All;
		var title = Engine_AchievementFilter.Order.Title;
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, show, title, "SAIL", false))).IsEqual("4");
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, show, title, "cave", false))).IsEqual(string.Empty);
		AssertThat(Ids(Engine_AchievementFilter.Apply(all, show, title, "cave", true))).IsEqual("3");
		// The locked text shows until earned, then the unlocked text.
		AssertThat(Engine_AchievementFilter.TextOf(all[1])).IsEqual("Won.");
		AssertThat(Engine_AchievementFilter.TextOf(new(Open4, false, null))).IsEqual("Sail.");
	}

	[TestCase]
	public void ThePagesControlsCycle()
	{
		Engine_AchievementFilter.ResetChoice();
		try
		{
			int generation = Engine_AchievementFilter.Generation;
			AssertThat(Engine_AchievementFilter.Step(Engine_AchievementFilter.ShowControl)).IsTrue();
			AssertThat(Engine_AchievementFilter.CurrentShow).IsEqual(Engine_AchievementFilter.Show.Unlocked);
			Engine_AchievementFilter.Step(Engine_AchievementFilter.ShowControl);
			Engine_AchievementFilter.Step(Engine_AchievementFilter.ShowControl);
			AssertThat(Engine_AchievementFilter.CurrentShow).IsEqual(Engine_AchievementFilter.Show.All);
			Engine_AchievementFilter.Step(Engine_AchievementFilter.SortControl);
			AssertThat(Engine_AchievementFilter.CurrentOrder).IsEqual(Engine_AchievementFilter.Order.Name);
			Engine_AchievementFilter.Step(Engine_AchievementFilter.SpoilersControl);
			AssertThat(Engine_AchievementFilter.Spoilers).IsTrue();
			AssertThat(Engine_AchievementFilter.Step("nonsense")).IsFalse();
			AssertThat(Engine_AchievementFilter.Generation).IsEqual(generation + 5);

			foreach (string control in Engine_AchievementFilter.Controls)
			{
				(string label, string value) = Engine_AchievementFilter.Words(control);
				AssertThat(Engine_OwnWords.Find(label)).OverrideFailureMessage(label).IsNotNull();
				AssertThat(Engine_OwnWords.Find(value)).OverrideFailureMessage(value).IsNotNull();
			}
		}
		finally
		{
			Engine_AchievementFilter.ResetChoice();
		}
	}

	[TestCase]
	public void FableThreesPageCarriesTheControlsAndHidesSecrets()
	{
		AchievementDefinition[] definitions = { Open1, Open2, Secret3 };
		static string Say(string key, object[] args) => args.Length == 0 ? "<" + key + ">" : "<" + key + ":" + string.Join(",", args) + ">";
		List<Fable3AchievementsModel.Entry> rows = Fable3AchievementsModel.Rows(definitions, id => id == 1, _ => null,
			new[] { "tally" }, Say, Engine_AchievementFilter.Show.All, Engine_AchievementFilter.Order.Title, spoilers: false, controls: true);
		AssertThat(string.Join(",", rows.Select(r => r.Name))).IsEqual(
			"Summary,AchievementsList:show,AchievementsList:sort,AchievementsList:spoilers,Achievement:1,Achievement:2,Achievement:3");
		AssertThat(rows[1].Line).IsEqual("<REFII_ACH_SHOW_LABEL:<REFII_ACH_SHOW_ALL>>");
		AssertThat(rows[6].Line).IsEqual("<REFII_ACH_SECRET>    30 G");
		AssertThat(rows[6].Description).IsEqual("<REFII_ACH_SECRET_DESC>\n<REFII_ACH_LOCKED>");
	}

	[TestCase]
	public void EveryNewWordIsInEveryCulture()
	{
		string[] keys =
		{
			"REFII_GAMEPLAY", "REFII_SET_PAUSE_ON_FOCUS_LOSS", "REFII_SET_PAUSE_ON_FOCUS_LOSS_DESC",
			"REFII_SET_SCREENSHOT_HIDE_HUD", "REFII_SET_SCREENSHOT_HIDE_HUD_DESC", "REFII_SET_ACHIEVEMENT_TOAST_MODE",
			"REFII_SET_ACHIEVEMENT_TOAST_MODE_DESC", "REFII_SET_ACHIEVEMENT_TOAST_MODE_FULL", "REFII_SET_ACHIEVEMENT_TOAST_MODE_SILENT",
			"REFII_SET_ACHIEVEMENT_TOAST_MODE_OFF", "REFII_CONTROLS_KEY_SCREENSHOT", "REFII_ACH_SHOW_LABEL", "REFII_ACH_SHOW_ALL",
			"REFII_ACH_SHOW_UNLOCKED", "REFII_ACH_SHOW_LOCKED", "REFII_ACH_SORT_LABEL", "REFII_ACH_SORT_TITLE", "REFII_ACH_SORT_NAME",
			"REFII_ACH_SORT_GAMERSCORE", "REFII_ACH_SORT_RECENT", "REFII_ACH_SPOILERS_LABEL", "REFII_ACH_SPOILERS_HIDDEN",
			"REFII_ACH_SPOILERS_SHOWN", "REFII_ACH_SECRET", "REFII_ACH_SECRET_DESC", "REFII_SET_AUTO_REPAIR_PROPERTIES",
			"REFII_SET_AUTO_REPAIR_PROPERTIES_DESC",
		};
		foreach (string key in keys)
		{
			foreach (string culture in Engine_OwnWords.Cultures)
			{
				string? word = Engine_OwnWords.Find(key, culture);
				AssertThat(word).OverrideFailureMessage($"{key} in {culture}").IsNotNull();
				AssertThat(word!.Length).OverrideFailureMessage($"{key} in {culture} is too long").IsLessEqual(220);
			}
		}
	}

	[TestCase]
	public void TheThreeSettingsAreDefinedAndPlaced()
	{
		foreach (string key in new[] { Engine_FocusPause.Key, Engine_Screenshot.HideHudKey, Engine_AchievementToastMode.Key })
		{
			AssertThat(RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? definition)).OverrideFailureMessage(key).IsTrue();
			AssertThat(definition!.ApplyTiming).IsEqual(SettingApplyTiming.Live);
			AssertThat(SettingMetadata.Classify(definition).Tier).IsEqual(SettingTier.Essential);
		}

		RuntimeCVarSet.TryGet(Engine_FocusPause.Key, out RuntimeCVarDefinition? focus);
		AssertThat(focus!.Capabilities).IsEqual(SettingCapabilities.DesktopWindow);
		AssertThat(focus.DefaultValue).IsEqual("false");
		RuntimeCVarSet.TryGet(Engine_AchievementToastMode.Key, out RuntimeCVarDefinition? toast);
		AssertThat(toast!.DefaultValue).IsEqual("full");
		AssertThat(string.Join(",", RuntimeSettingsModel.ParseAllowedValues(toast.AllowedValues).Select(o => o.Value)))
			.IsEqual("full,silent,off");
	}

	[TestCase]
	public void AWornBuildingIsRepairableEvenWhenItsBillIsZero()
	{
		Refii.Host.HostBridge.Property Building(ulong uid, float condition, int cost) => new(uid, "B", 0, 0, 0, condition, cost);

		AssertThat(Refii.Titles.Fable2.Engine_UiPropertySource.IsRepairable(Building(1, 0f, 0))).IsTrue();
		AssertThat(Refii.Titles.Fable2.Engine_UiPropertySource.IsRepairable(Building(1, 0.5f, 0))).IsTrue();
		AssertThat(Refii.Titles.Fable2.Engine_UiPropertySource.IsRepairable(Building(1, 0.5f, 80))).IsTrue();
		AssertThat(Refii.Titles.Fable2.Engine_UiPropertySource.IsRepairable(Building(1, 1f, 0))).IsFalse();
		AssertThat(Refii.Titles.Fable2.Engine_UiPropertySource.IsRepairable(Building(1, 1f, 80))).IsFalse();

		// The auto-repair rule sees a worn building with no bill too, and Repair All is only idle when none is below 1.
		AssertThat(Refii.Titles.Fable2.Fable2AutoRepairRule.Worn(new[] { Building(2, 0f, 0) })).IsEqual("0000000000000002:0;");
		AssertThat(Refii.Titles.Fable2.Fable2AutoRepairRule.Worn(new[] { Building(2, 1f, 0), Building(3, 1f, 0) })).IsEqual(string.Empty);
		AssertThat(new Refii.Titles.Fable2.Fable2AutoRepairRule().Due(new[] { Building(2, 0f, 0) }, 10, true, true, false)).IsTrue();
	}

	[TestCase]
	public void AutoRepairRunsOncePerWornSetAndNotTooOften()
	{
		var rule = new Refii.Titles.Fable2.Fable2AutoRepairRule();
		Refii.Host.HostBridge.Property Building(ulong uid, float condition, int cost) => new(uid, "B", 0, 0, 1000, condition, cost);
		var whole = new[] { Building(1, 1f, 0), Building(2, 1f, 0) };
		var worn = new[] { Building(1, 0.8f, 100), Building(2, 1f, 0) };
		var worse = new[] { Building(1, 0.7f, 150), Building(2, 1f, 0) };

		AssertThat(rule.Due(worn, 0, enabled: false, inPlay: true, onlineClient: false)).IsFalse();
		AssertThat(rule.Due(worn, 0, true, inPlay: false, onlineClient: false)).IsFalse();
		AssertThat(rule.Due(worn, 0, true, true, onlineClient: true)).IsFalse();
		AssertThat(rule.Due(whole, 0, true, true, false)).IsFalse();
		AssertThat(rule.Due(worn, 10, true, true, false)).IsTrue();
		// Not enough gold: the same worn set does not run again; a changed bill does, but not within MinSeconds.
		AssertThat(rule.Due(worn, 500, true, true, false)).IsFalse();
		AssertThat(rule.Due(worse, 20, true, true, false)).IsFalse();
		AssertThat(rule.Due(worse, 10 + Refii.Titles.Fable2.Fable2AutoRepairRule.MinSeconds, true, true, false)).IsTrue();
		AssertThat(Refii.Titles.Fable2.Fable2AutoRepairRule.Worn(worn)).IsEqual("0000000000000001:100;");
		AssertThat(Refii.Titles.Fable2.Fable2AutoRepairRule.Worn(whole)).IsEqual(string.Empty);

		RuntimeCVarSet.TryGet(Refii.Titles.Fable2.Fable2AutoRepairRule.Key, out RuntimeCVarDefinition? definition);
		AssertThat(definition!.OwnerTitle).IsEqual(Engine_Title.Fable2.Folder);
		AssertThat(definition.DefaultValue).IsEqual("false");
	}

	[TestCase]
	public void TheLauncherReadsTheGamesCopyOfTheDefinitions()
	{
		string folder = Path.Combine(TestTemp.Root, "refii-achievements-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(folder);
		try
		{
			string store = Path.Combine(folder, Engine_Achievements.FileName);
			(List<Engine_AchievementFilter.Entry> none, Engine_XdbfDatabase? noDatabase) = Engine_AchievementFilter.Read(store);
			AssertThat(none).IsEmpty();
			AssertThat(noDatabase).IsNull();

			File.WriteAllBytes(Engine_Achievements.DefinitionsPathFor(store), Xdbf(
				(7, 20, 8u, "First steps", "Took them."),
				(9, 50, 0u, "Hidden thing", "Found it.")));
			var unlocks = new Engine_AchievementStore();
			unlocks.Add(0, 9, new DateTimeOffset(2026, 5, 6, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds());
			unlocks.Save(store);

			(List<Engine_AchievementFilter.Entry> entries, Engine_XdbfDatabase? database) = Engine_AchievementFilter.Read(store);
			AssertThat(database).IsNotNull();
			AssertThat(Ids(entries)).IsEqual("7,9");
			AssertThat(entries[0].Definition.Name).IsEqual("First steps");
			AssertThat(entries[0].Unlocked).IsFalse();
			AssertThat(entries[1].Unlocked).IsTrue();
			AssertThat(entries[1].When!.Value.Year).IsEqual(2026);
			AssertThat(Engine_AchievementFilter.IsSecret(entries[1].Definition)).IsTrue();
		}
		finally
		{
			Directory.Delete(folder, true);
		}
	}

	/// <summary>A minimal XDBF: one XACH section and an English string table.</summary>
	private static byte[] Xdbf(params (ushort Id, ushort Score, uint Flags, string Name, string Text)[] achievements)
	{
		var xach = new List<byte>();
		Be(xach, 0x58414348u, 4);
		Be(xach, 1, 4);
		Be(xach, 0, 4);
		Be(xach, (uint)achievements.Length, 2);
		var strings = new List<(ushort Id, string Text)>();
		ushort next = 1;
		foreach ((ushort id, ushort score, uint flags, string name, string text) in achievements)
		{
			ushort label = next++;
			ushort description = next++;
			strings.Add((label, name));
			strings.Add((description, text));
			var record = new byte[0x24];
			var r = new List<byte>();
			Be(r, id, 2);
			Be(r, label, 2);
			Be(r, description, 2);
			Be(r, description, 2);
			Be(r, id, 4);
			Be(r, score, 2);
			Be(r, 0, 2);
			Be(r, flags, 4);
			r.CopyTo(record);
			xach.AddRange(record);
		}

		var xstr = new List<byte>();
		Be(xstr, 0x58535452u, 4);
		Be(xstr, 1, 4);
		Be(xstr, 0, 4);
		Be(xstr, (uint)strings.Count, 2);
		foreach ((ushort id, string text) in strings)
		{
			byte[] utf8 = Encoding.UTF8.GetBytes(text);
			Be(xstr, id, 2);
			Be(xstr, (uint)utf8.Length, 2);
			xstr.AddRange(utf8);
		}

		var file = new List<byte>();
		Be(file, 0x58444246u, 4);
		Be(file, 0x10000, 4);
		Be(file, 2, 4);
		Be(file, 2, 4);
		Be(file, 0, 4);
		Be(file, 0, 4);
		Be(file, 1, 2);
		Be(file, 0, 4);
		Be(file, 0x58414348u, 4);
		Be(file, 0, 4);
		Be(file, (uint)xach.Count, 4);
		Be(file, 3, 2);
		Be(file, 0, 4);
		Be(file, 1, 4);
		Be(file, (uint)xach.Count, 4);
		Be(file, (uint)xstr.Count, 4);
		file.AddRange(xach);
		file.AddRange(xstr);
		return file.ToArray();
	}

	private static void Be(List<byte> to, uint value, int bytes)
	{
		for (int shift = (bytes - 1) * 8; shift >= 0; shift -= 8)
		{
			to.Add((byte)(value >> shift));
		}
	}
}
