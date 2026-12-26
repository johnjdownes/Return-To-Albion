namespace Refii.Tests.Launcher;

using System.Linq;
using GdUnit4;
using Godot;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// The Launcher Size (<c>launcher_ui_scale</c>): its clamp and parse, how it scales the launcher's unit with the
/// floor and ceiling moving with it, and the setting's definition.
/// </summary>
[TestSuite]
public sealed class LauncherScaleTests
{
	private static readonly Vector2 Design = new(1440, 840);

	/// <summary>The scale is global state: put it back for the suites that follow.</summary>
	[AfterTest]
	public void ResetTheScale()
	{
		LauncherScale.SetUserScale(LauncherScale.UserScaleDefault);
		LauncherScale.Update(Design);
		SettingMetadata.CapabilitiesOverride = null;
	}

	[TestCase]
	public void TheChoiceIsHeldToTheRangeAndSnappedToFive()
	{
		AssertThat(LauncherScale.ClampUserScale(50)).IsEqual(85);
		AssertThat(LauncherScale.ClampUserScale(84)).IsEqual(85);
		AssertThat(LauncherScale.ClampUserScale(85)).IsEqual(85);
		AssertThat(LauncherScale.ClampUserScale(87)).IsEqual(85);
		AssertThat(LauncherScale.ClampUserScale(88)).IsEqual(90);
		AssertThat(LauncherScale.ClampUserScale(100)).IsEqual(100);
		AssertThat(LauncherScale.ClampUserScale(149)).IsEqual(150);
		AssertThat(LauncherScale.ClampUserScale(150)).IsEqual(150);
		AssertThat(LauncherScale.ClampUserScale(400)).IsEqual(150);
	}

	[TestCase]
	public void AConfigValueIsParsedOrFallsBackToTheDefault()
	{
		AssertThat(LauncherScale.ParseUserScale(null)).IsEqual(100);
		AssertThat(LauncherScale.ParseUserScale(string.Empty)).IsEqual(100);
		AssertThat(LauncherScale.ParseUserScale("abc")).IsEqual(100);
		AssertThat(LauncherScale.ParseUserScale("120")).IsEqual(120);
		AssertThat(LauncherScale.ParseUserScale(" 133 ")).IsEqual(135);
		AssertThat(LauncherScale.ParseUserScale("\"110\"")).IsEqual(110);
		AssertThat(LauncherScale.ParseUserScale("9999")).IsEqual(150);
	}

	[TestCase]
	public void SettingTheScaleSaysWhetherItChanged()
	{
		AssertThat(LauncherScale.SetUserScale(100)).IsFalse();
		AssertThat(LauncherScale.SetUserScale(120)).IsTrue();
		AssertThat(LauncherScale.UserScalePercent).IsEqual(120);
		AssertThat(LauncherScale.SetUserScale(121)).IsFalse();
		AssertThat(LauncherScale.SetUserScale(1000)).IsTrue();
		AssertThat(LauncherScale.UserScalePercent).IsEqual(150);
	}

	[TestCase]
	public void TheUnitFollowsTheChoice()
	{
		LauncherScale.SetUserScale(100);
		LauncherScale.Update(Design);
		AssertThat(LauncherScale.Unit).IsEqual(1.0f);

		LauncherScale.SetUserScale(150);
		LauncherScale.Update(Design);
		AssertThat(LauncherScale.Unit).IsEqualApprox(1.5f, 0.0001f);
		AssertThat(LauncherScale.Px(100)).IsEqual(150);
		AssertThat(LauncherScale.Font(20)).IsEqual(30);

		LauncherScale.SetUserScale(85);
		LauncherScale.Update(Design);
		AssertThat(LauncherScale.Unit).IsEqualApprox(0.85f, 0.0001f);
		AssertThat(LauncherScale.Px(100)).IsEqual(85);
		AssertThat(LauncherScale.Font(20)).IsEqual(17);
	}

	[TestCase]
	public void TheFloorAndTheCeilingMoveWithTheChoice()
	{
		LauncherScale.SetUserScale(85);
		LauncherScale.Update(new Vector2(200, 100));
		AssertThat(LauncherScale.Unit).IsEqualApprox(0.8f * 0.85f, 0.0001f);

		LauncherScale.SetUserScale(150);
		LauncherScale.Update(new Vector2(20000, 12000));
		AssertThat(LauncherScale.Unit).IsEqualApprox(2.2f * 1.5f, 0.0001f);

		LauncherScale.SetUserScale(100);
		LauncherScale.Update(new Vector2(200, 100));
		AssertThat(LauncherScale.Unit).IsEqualApprox(0.8f, 0.0001f);
		LauncherScale.Update(new Vector2(20000, 12000));
		AssertThat(LauncherScale.Unit).IsEqualApprox(2.2f, 0.0001f);
	}

	[TestCase]
	public void TheSettingIsALauncherSizeInTheDisplayTab()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		RuntimeCVarDefinition definition = RuntimeCVarSet.All.Single(d => d.Name == LauncherScale.UserScaleKey);
		AssertThat(LauncherScale.UserScaleKey).IsEqual("launcher_ui_scale");
		AssertThat(definition.Type).IsEqual(RuntimeCVarType.Int);
		AssertThat(definition.DefaultValue).IsEqual("100");
		AssertThat(definition.ApplyTiming).IsEqual(SettingApplyTiming.Live);
		AssertThat(definition.OwnerTitle is null).IsTrue();
		AssertThat(definition.Capabilities).IsEqual(SettingCapabilities.None);
		AssertThat(definition.Description).Contains("game itself ignores it");

		SettingPresentation meta = SettingMetadata.Classify(definition);
		AssertThat(meta.Tab).IsEqual(SettingsTab.Display);
		AssertThat(meta.Section).IsEqual(SettingMetadata.InterfaceSection);
		AssertThat(meta.Tier).IsEqual(SettingTier.Essential);
		AssertThat(meta.Label).IsEqual("Launcher Size");
		AssertThat(meta.Summary).Contains("bigger or smaller");
		NumericRange range = meta.Range!.Value;
		AssertThat(range.Min).IsEqual(85.0);
		AssertThat(range.Max).IsEqual(150.0);
		AssertThat(range.Step).IsEqual(5.0);
		AssertThat(range.Suffix).IsEqual("%");
		AssertThat(SettingMetadata.ApplyTimingOf(LauncherScale.UserScaleKey)).IsEqual(SettingApplyTiming.Live);
	}

	/// <summary>The launcher opens at its design size at 1080p, inside a small screen, and in proportion on a large one.</summary>
	[TestCase]
	public void TheLauncherOpensAtASizeThatSuitsTheScreen()
	{
		AssertThat(LauncherScale.OpeningWindow(new Vector2I(1920, 1040))).IsEqual(new Vector2I(1440, 840));
		AssertThat(LauncherScale.OpeningWindow(Vector2I.Zero)).IsEqual(new Vector2I(1440, 840));
		foreach (Vector2I screen in new Vector2I[] { new(1024, 728), new(1280, 680), new(1280, 760), new(1366, 728), new(1600, 860), new(2560, 1400), new(3440, 1400), new(3840, 2120), new(1080, 1880) })
		{
			Vector2I size = LauncherScale.OpeningWindow(screen);
			AssertThat(size.X < screen.X && size.Y < screen.Y * 0.93f).OverrideFailureMessage($"{size} on {screen}").IsTrue();
			AssertThat(size.X >= LauncherScale.MinWindow.X && size.Y >= LauncherScale.MinWindow.Y).OverrideFailureMessage($"{size} on {screen}").IsTrue();
			AssertThat(Mathf.Abs(((float)size.X / size.Y) - (1440f / 840f)) < 0.01f).IsTrue();
		}

		AssertThat(LauncherScale.OpeningWindow(new Vector2I(3840, 2120)).X).IsGreater(2700);
	}
}
