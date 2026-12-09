namespace Refii.Tests.Core;

using System.Collections.Generic;
using GdUnit4;
using Refii.Core;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// PC HANDHELDS (9B-2b AAA-37): which handheld the firmware and environment name, the screen and frame cap
/// its first run takes, and the battery read from Linux's and Windows' own words. Pure.
/// </summary>
[TestSuite]
public class HandheldTests
{
	private static readonly Dictionary<string, string?> NoEnvironment = new();

	private static GpuMemoryInfo Gpu(GpuKind kind) => new("test", kind, 4L << 30, 4L << 30, 0, "test");

	[TestCase]
	public void TheFirmwareNamesTheHandheld()
	{
		AssertThat(Engine_Handheld.Classify(NoEnvironment, "Valve", "Jupiter")).IsEqual(HandheldKind.SteamDeck);
		AssertThat(Engine_Handheld.Classify(NoEnvironment, "Valve", "Galileo")).IsEqual(HandheldKind.SteamDeck);
		AssertThat(Engine_Handheld.Classify(NoEnvironment, "ASUSTeK COMPUTER INC.", "ROG Ally RC71L_RC71L RC71L"))
			.IsEqual(HandheldKind.RogAlly);
		AssertThat(Engine_Handheld.Classify(NoEnvironment, "ASUSTeK COMPUTER INC.", "ROG Ally X RC72LA RC72LA"))
			.IsEqual(HandheldKind.RogAlly);
		AssertThat(Engine_Handheld.Classify(NoEnvironment, "LENOVO", "83E1 Legion Go 8APU1")).IsEqual(HandheldKind.LegionGo);
		AssertThat(Engine_Handheld.Classify(NoEnvironment, "Micro-Star International Co., Ltd.", "Claw A1M MS-1T41"))
			.IsEqual(HandheldKind.MsiClaw);
		AssertThat(Engine_Handheld.Classify(NoEnvironment, "ASUSTeK COMPUTER INC.", "ROG STRIX B650E-F")).IsEqual(HandheldKind.None);
		AssertThat(Engine_Handheld.Classify(NoEnvironment, "Micro-Star International Co., Ltd.", "MS-7D75")).IsEqual(HandheldKind.None);
		AssertThat(Engine_Handheld.Classify(NoEnvironment, null, null)).IsEqual(HandheldKind.None);
	}

	[TestCase]
	public void SteamAndGamescopeNameTheHandheldWhenTheFirmwareDoesNot()
	{
		AssertThat(Engine_Handheld.Classify(new Dictionary<string, string?> { ["SteamDeck"] = "1" }, "Unknown", "Unknown"))
			.IsEqual(HandheldKind.SteamDeck);
		AssertThat(Engine_Handheld.Classify(new Dictionary<string, string?> { ["SteamDeck"] = "0" }, null, null))
			.IsEqual(HandheldKind.None);
		AssertThat(Engine_Handheld.Classify(new Dictionary<string, string?> { ["XDG_CURRENT_DESKTOP"] = "gamescope" }, null, null))
			.IsEqual(HandheldKind.Gamescope);

		// A named model wins: SteamOS on an Ally is still an Ally.
		AssertThat(Engine_Handheld.Classify(new Dictionary<string, string?> { ["SteamDeck"] = "1" }, "ASUSTeK", "RC71L"))
			.IsEqual(HandheldKind.RogAlly);
	}

	[TestCase]
	public void AHandheldStartsAtAScreenItsPanelScalesEvenly()
	{
		AssertThat(Engine_Handheld.ScreenFor(1280, 800)).IsEqual((1280, 800));
		AssertThat(Engine_Handheld.ScreenFor(2560, 1600)).IsEqual((1280, 800));
		AssertThat(Engine_Handheld.ScreenFor(1920, 1200)).IsEqual((1280, 800));
		AssertThat(Engine_Handheld.ScreenFor(1920, 1080)).IsEqual((1280, 720));
		AssertThat(Engine_Handheld.ScreenFor(0, 0)).IsEqual((1280, 720));
	}

	[TestCase]
	public void TheFirstRunSetsUpANamedHandheldAndLeavesADesktopAlone()
	{
		AssertThat(GraphicsPresets.IsHandheld(Gpu(GpuKind.Integrated), 1920, 1080, HandheldKind.RogAlly)).IsTrue();
		AssertThat(GraphicsPresets.IsHandheld(Gpu(GpuKind.Integrated), 1280, 800, HandheldKind.None)).IsTrue();
		AssertThat(GraphicsPresets.IsHandheld(Gpu(GpuKind.Integrated), 1920, 1080, HandheldKind.None)).IsFalse();
		AssertThat(GraphicsPresets.IsHandheld(Gpu(GpuKind.Integrated), 1920, 1080, HandheldKind.Gamescope)).IsTrue();

		// A gamescope living-room PC with its own graphics card is not a handheld.
		AssertThat(GraphicsPresets.IsHandheld(Gpu(GpuKind.Discrete), 3840, 2160, HandheldKind.Gamescope)).IsFalse();

		var ally = new Dictionary<string, string>();
		RuntimeConfig.ApplyHandheld(ally, Gpu(GpuKind.Integrated), 1920, 1080, HandheldKind.RogAlly);
		AssertThat(ally["display_resolution"]).IsEqual("1280x720");
		AssertThat(ally["max_fps"]).IsEqual(GraphicsPresets.HandheldFrameCap);
		AssertThat(ally[Engine_Handheld.BatteryBadgeKey]).IsEqual("true");

		var deckWithoutNames = new Dictionary<string, string>();
		RuntimeConfig.ApplyHandheld(deckWithoutNames, Gpu(GpuKind.Integrated), 1280, 800, HandheldKind.None);
		AssertThat(deckWithoutNames["display_resolution"]).IsEqual("1280x800");
		AssertThat(deckWithoutNames.ContainsKey(Engine_Handheld.BatteryBadgeKey)).IsFalse();

		var desktop = new Dictionary<string, string>();
		RuntimeConfig.ApplyHandheld(desktop, Gpu(GpuKind.Discrete), 2560, 1440, HandheldKind.None);
		AssertThat(desktop.Count).IsEqual(0);
	}

	[TestCase]
	public void TheBatteryReadsLinuxAndWindowsWords()
	{
		AssertThat(Engine_Handheld.ParseLinuxBattery("64\n", "Discharging\n")).IsEqual(new BatteryReading(true, 64, false));
		AssertThat(Engine_Handheld.ParseLinuxBattery("80", "Charging")).IsEqual(new BatteryReading(true, 80, true));
		AssertThat(Engine_Handheld.ParseLinuxBattery("100", "Full")).IsEqual(new BatteryReading(true, 100, true));
		AssertThat(Engine_Handheld.ParseLinuxBattery("104", "Not charging").Percent).IsEqual(100);
		AssertThat(Engine_Handheld.ParseLinuxBattery(null, "Charging")).IsEqual(BatteryReading.None);
		AssertThat(Engine_Handheld.ParseLinuxBattery("abc", null)).IsEqual(BatteryReading.None);

		AssertThat(Engine_Handheld.ParseWindowsBattery(0, 0, 55)).IsEqual(new BatteryReading(true, 55, false));
		AssertThat(Engine_Handheld.ParseWindowsBattery(1, 8, 70)).IsEqual(new BatteryReading(true, 70, true));
		AssertThat(Engine_Handheld.ParseWindowsBattery(1, 128, 255)).IsEqual(BatteryReading.None);
		AssertThat(Engine_Handheld.ParseWindowsBattery(0, 255, 255)).IsEqual(BatteryReading.None);
	}

	[TestCase]
	public void TheBadgeWarnsLowOffTheChargerAndSaysNothingWithoutABattery()
	{
		AssertThat(new BatteryReading(true, 20, false).Low).IsTrue();
		AssertThat(new BatteryReading(true, 21, false).Low).IsFalse();
		AssertThat(new BatteryReading(true, 5, true).Low).IsFalse();
		AssertThat(BatteryReading.None.Low).IsFalse();
		AssertThat(Refii.Game.GameBatteryBadge.Line(BatteryReading.None)).IsEqual(string.Empty);
		AssertThat(Refii.Game.GameBatteryBadge.Line(new BatteryReading(true, 64, false))).Contains("64");
		AssertThat(Refii.Game.GameBatteryBadge.Line(new BatteryReading(true, 64, true)))
			.IsNotEqual(Refii.Game.GameBatteryBadge.Line(new BatteryReading(true, 64, false)));
	}
}
