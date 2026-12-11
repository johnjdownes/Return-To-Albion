namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Launcher.Core;

/// <summary>
/// The hardware auto-detect preset (9B-1b AAA-28): the classification table for an integrated GPU,
/// a mid-range and a high-end card and an unknown one; the VRAM check stepping down a preset that
/// would not fit; and the first run seeding that preset, and a handheld's 1280x800 and 40 FPS.
/// </summary>
[TestSuite]
public class HardwarePresetTests
{
	private const long Gb = 1L << 30;
	private const long Mb = 1L << 20;

	private static GpuMemoryInfo Discrete(long bytes) => new("Card", GpuKind.Discrete, bytes, bytes, 0, "test");

	private static GpuMemoryInfo Integrated(long bytes) => new("iGPU", GpuKind.Integrated, bytes, bytes, 0, "test");

	[TestCase]
	public void TheTableSortsIntegratedMidHighAndUnknown()
	{
		AssertThat(GraphicsPresets.CeilingFor(GpuMemoryInfo.Unknown, 1920, 1080)).IsEqual(GraphicsPresets.Balanced);
		AssertThat(GraphicsPresets.CeilingFor(Integrated(1 * Gb), 1920, 1080)).IsEqual(GraphicsPresets.UltraLow);
		AssertThat(GraphicsPresets.CeilingFor(Integrated(8 * Gb), 1280, 800)).IsEqual(GraphicsPresets.Low);
		AssertThat(GraphicsPresets.CeilingFor(Discrete(3 * Gb), 1920, 1080)).IsEqual(GraphicsPresets.Low);
		AssertThat(GraphicsPresets.CeilingFor(Discrete(4 * Gb), 1920, 1080)).IsEqual(GraphicsPresets.Balanced);
		AssertThat(GraphicsPresets.CeilingFor(Discrete(8 * Gb), 1920, 1080)).IsEqual(GraphicsPresets.High);
		AssertThat(GraphicsPresets.CeilingFor(Discrete(8 * Gb), 3840, 2160)).IsEqual(GraphicsPresets.Balanced);
		AssertThat(GraphicsPresets.CeilingFor(Discrete(12 * Gb), 2560, 1440)).IsEqual(GraphicsPresets.Ultra);
		AssertThat(GraphicsPresets.CeilingFor(Discrete(12 * Gb), 3840, 2160)).IsEqual(GraphicsPresets.High);
		AssertThat(GraphicsPresets.CeilingFor(Discrete(16 * Gb), 3840, 2160)).IsEqual(GraphicsPresets.Ultra);
	}

	[TestCase]
	public void APresetThatWouldNotFitStepsDown()
	{
		SettingCapabilities desktop = SettingMetadata.DesktopForwardPlus;
		AssertThat(GraphicsPresets.ForHardware(GpuMemoryInfo.Unknown, 1920, 1080, desktop)).IsEqual(GraphicsPresets.Balanced);
		AssertThat(GraphicsPresets.ForHardware(Discrete(24 * Gb), 3840, 2160, desktop)).IsEqual(GraphicsPresets.Ultra);

		// High's ceiling, but a budget the High estimate does not fit inside with room to spare.
		var values = new Dictionary<string, string>(GraphicsPresets.Values(GraphicsPresets.High, desktop)!, StringComparer.Ordinal);
		long high = VramEstimate.Estimate(values, 1920, 1080).Total;
		GpuMemoryInfo tight = Discrete(high) with { BudgetBytes = high, TotalBytes = 11 * Gb };
		string picked = GraphicsPresets.ForHardware(tight, 1920, 1080, desktop);
		AssertThat(picked).IsNotEqual(GraphicsPresets.High);
		AssertThat(picked).IsNotEqual(GraphicsPresets.Ultra);

		AssertThat(GraphicsPresets.ForHardware(Discrete(256 * Mb), 1920, 1080, desktop)).IsEqual(GraphicsPresets.UltraLow);
	}

	[TestCase]
	public void TheFirstRunSeedsThePresetAndAHandheldsScreen()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		try
		{
			RuntimeConfig.HardwareProbe = () => (Discrete(16 * Gb), 2560, 1440);
			var desk = new Dictionary<string, string>(StringComparer.Ordinal);
			GraphicsPresets.ApplyInitialPresetOnce(desk);
			RuntimeConfig.DetectAndApplyHardwarePreset(desk);
			AssertThat(desk[GraphicsPresets.Key]).IsEqual(GraphicsPresets.Ultra);
			AssertThat(desk.ContainsKey("display_resolution")).IsFalse();
			AssertThat(RuntimeConfig.LastHardwarePick.Contains("Ultra")).IsTrue();

			RuntimeConfig.HardwareProbe = () => (Integrated(8 * Gb), 1280, 800);
			var deck = new Dictionary<string, string>(StringComparer.Ordinal);
			GraphicsPresets.ApplyInitialPresetOnce(deck);
			RuntimeConfig.DetectAndApplyHardwarePreset(deck);
			AssertThat(deck[GraphicsPresets.Key]).IsEqual(GraphicsPresets.Low);
			AssertThat(deck["display_resolution"]).IsEqual("1280x800");
			AssertThat(deck["max_fps"]).IsEqual(GraphicsPresets.HandheldFrameCap);

			RuntimeConfig.HardwareProbe = () => (GpuMemoryInfo.Unknown, 1920, 1080);
			var unknown = new Dictionary<string, string>(StringComparer.Ordinal);
			GraphicsPresets.ApplyInitialPresetOnce(unknown);
			RuntimeConfig.DetectAndApplyHardwarePreset(unknown);
			AssertThat(unknown[GraphicsPresets.Key]).IsEqual(GraphicsPresets.Balanced);
		}
		finally
		{
			RuntimeConfig.HardwareProbe = null;
			SettingMetadata.CapabilitiesOverride = null;
		}
	}
}
