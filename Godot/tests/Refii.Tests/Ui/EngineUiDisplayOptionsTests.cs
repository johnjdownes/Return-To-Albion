namespace Refii.Tests.Ui;

using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Launcher.Core;
using Refii.Ui;
using static Refii.Ui.Engine_UiSettingsPage;

/// <summary>
/// The Display rows in game (9B-1a AAA-25) read and write the launcher's own keys: the window mode
/// is the launcher's composite of `fullscreen` and `borderless`, the frame limits step through
/// common rates (and the monitor's own), a stored value no list offers is kept, a commit writes the keys the launcher
/// reads back, and the low latency row offers Ultra only where the platform does. One page for
/// every title.
/// </summary>
[TestSuite]
public class EngineUiDisplayOptionsTests
{
	private static Row RowOf(List<Row> rows, string key) => rows.Single(row => row.Spec.Key == key);

	private static string Chosen(Row row) => row.Choices[row.Index].Value;

	[TestCase]
	public void TheRowsAreTheLaunchersKeys()
	{
		var values = new Dictionary<string, string>
		{
			["fullscreen"] = "false", ["borderless"] = "true", ["vsync_mode"] = "\"off\"", ["max_fps"] = "120",
			["unfocused_max_fps"] = "30",
		};
		List<Row> rows = Build(Engine_UiDisplayOptions.PageRows(), values);
		AssertThat(Chosen(RowOf(rows, "window_mode"))).IsEqual("borderless");
		AssertThat(Chosen(RowOf(rows, "vsync_mode"))).IsEqual("off");
		AssertThat(Chosen(RowOf(rows, "max_fps"))).IsEqual("120");
		AssertThat(RowOf(rows, "max_fps").Choices.Count)
			.IsEqual(Engine_UiDisplayOptions.FrameLimitSteps.Count + 1);
		AssertThat(Chosen(RowOf(rows, "unfocused_max_fps"))).IsEqual("30");
		AssertThat(RowOf(rows, "unfocused_max_fps").Choices.Count)
			.IsEqual(Engine_UiDisplayOptions.BackgroundFrameLimitSteps.Count + 1);
		AssertThat(Chosen(RowOf(rows, "fps_counter"))).IsEqual("false");
		AssertThat(Chosen(RowOf(rows, Refii.Game.GamePerfOverlay.ModeKey))).IsEqual(Refii.Game.GamePerfOverlay.Detailed);
		AssertThat(Chosen(RowOf(rows, Refii.Game.GamePerfOverlay.CornerKey))).IsEqual(Refii.Game.GamePerfOverlay.TopLeft);

		// Fullscreen wins over borderless, as the launcher's GetWindowMode has it.
		values["fullscreen"] = "true";
		AssertThat(Chosen(RowOf(Build(Engine_UiDisplayOptions.PageRows(), values), "window_mode"))).IsEqual("fullscreen");
	}

	[TestCase]
	public void AStoredValueNoListOffersIsKept()
	{
		var values = new Dictionary<string, string> { ["max_fps"] = "37" };
		Row limit = RowOf(Build(Engine_UiDisplayOptions.PageRows(), values), "max_fps");
		AssertThat(Chosen(limit)).IsEqual("37");
		AssertThat(limit.Index).IsEqual(limit.Choices.Count - 1);
		AssertThat(limit.Choices.Count).IsEqual(Engine_UiDisplayOptions.FrameLimitSteps.Count + 2);

		// A stored rate the list offers is chosen where it stands.
		values["max_fps"] = "144";
		Row listed = RowOf(Build(Engine_UiDisplayOptions.PageRows(), values), "max_fps");
		AssertThat(Chosen(listed)).IsEqual("144");
		AssertThat(listed.Choices.Count).IsEqual(Engine_UiDisplayOptions.FrameLimitSteps.Count + 1);
	}

	private static string[] Limits(IReadOnlyList<int> steps, int refreshHz) =>
		Engine_UiDisplayOptions.FrameLimits(steps, refreshHz).Select(choice => choice.Value).ToArray();

	[TestCase]
	public void TheFrameLimitsStartAtThirtyNotFive()
	{
		string[] limits = Limits(Engine_UiDisplayOptions.FrameLimitSteps, 0);
		AssertThat(limits[0]).IsEqual("0");
		AssertThat(limits[1]).IsEqual("30");
		AssertThat(System.Array.IndexOf(limits, "60")).IsLessEqual(5);
		AssertThat(limits.Length).IsEqual(Engine_UiDisplayOptions.FrameLimitSteps.Count + 1);
		AssertThat(Limits(Engine_UiDisplayOptions.BackgroundFrameLimitSteps, 0)[1]).IsEqual("5");
	}

	[TestCase]
	public void TheMonitorsRefreshRateJoinsTheFrameLimits()
	{
		IReadOnlyList<int> steps = Engine_UiDisplayOptions.FrameLimitSteps;
		string[] plain = Limits(steps, 0);
		AssertThat(Limits(steps, 144)).IsEqual(plain);
		AssertThat(Limits(steps, 165)).IsEqual(plain);
		AssertThat(Limits(steps, -1)).IsEqual(plain);
		AssertThat(Limits(steps, 19)).IsEqual(plain);
		AssertThat(Limits(steps, 1001)).IsEqual(plain);

		string[] slow = Limits(steps, 59);
		int at = System.Array.IndexOf(slow, "59");
		AssertThat(slow[at - 1]).IsEqual("50");
		AssertThat(slow[at + 1]).IsEqual("60");
		AssertThat(Limits(steps, 360)[^1]).IsEqual("360");

		// The steps themselves are left as they are.
		AssertThat(steps.Count + 1).IsEqual(plain.Length);
	}

	[TestCase]
	public void TheFrameLimitRowAsksTheMonitorAndTheBackgroundRowDoesNot()
	{
		System.Func<int> before = Engine_UiDisplayOptions.RefreshRate;
		try
		{
			Engine_UiDisplayOptions.RefreshRate = () => 59;
			List<Row> rows = Build(Engine_UiDisplayOptions.PageRows(), new Dictionary<string, string>());
			AssertThat(RowOf(rows, "max_fps").Choices.Any(choice => choice.Value == "59")).IsTrue();
			AssertThat(RowOf(rows, "unfocused_max_fps").Choices.Any(choice => choice.Value == "59")).IsFalse();
		}
		finally
		{
			Engine_UiDisplayOptions.RefreshRate = before;
		}
	}

	[TestCase]
	public void ACommitWritesTheLaunchersKeys()
	{
		List<Row> rows = Build(Engine_UiDisplayOptions.PageRows(), new Dictionary<string, string>());
		int Pick(int row, string value) => rows[row].Choices.ToList().FindIndex(choice => choice.Value == value);
		int window = rows.FindIndex(row => row.Spec.Key == "window_mode");
		int vsync = rows.FindIndex(row => row.Spec.Key == "vsync_mode");
		int limit = rows.FindIndex(row => row.Spec.Key == "max_fps");
		Dictionary<string, string> values = Refii.Launcher.Core.RuntimeCVarSet.All.GroupBy(definition => definition.Name)
			.ToDictionary(group => group.Key, group => group.First().DefaultValue);
		Dictionary<string, string> changed = Apply(rows, row =>
			row == window ? Pick(row, "fullscreen") : row == vsync ? Pick(row, "on") : row == limit ? Pick(row, "60") : rows[row].Index,
			values);
		AssertThat(values["fullscreen"]).IsEqual("true");
		AssertThat(values["borderless"]).IsEqual("false");
		AssertThat(values["vsync_mode"]).IsEqual("on");
		AssertThat(values["max_fps"]).IsEqual("60");
		AssertThat(values.ContainsKey("window_mode")).IsFalse();
		// Only what changed is answered: an unchanged row is not, and the preset only when a member moved it.
		AssertThat(changed.Keys.Where(key => key != GraphicsPresets.Key).OrderBy(key => key).ToArray())
			.IsEqual(new[] { "fullscreen", "max_fps", "vsync_mode" });
	}

	[TestCase]
	public void TheLowLatencyRowOffersUltraOnlyOnTheDesktop()
	{
		AssertThat(Engine_UiDisplayOptions.LowLatencyChoices(mobileOs: false).Select(choice => choice.Value).ToArray())
			.IsEqual(new[] { "standard", "low", "ultra" });
		AssertThat(Engine_UiDisplayOptions.LowLatencyChoices(mobileOs: true).Select(choice => choice.Value).ToArray())
			.IsEqual(new[] { "standard", "low" });

		// A value the launcher reads as Standard shows as Standard, not as an extra choice.
		var values = new Dictionary<string, string> { [Refii.Core.Engine_LowLatency.Key] = "fastest" };
		Row latency = RowOf(Build(Engine_UiDisplayOptions.PageRows(), values), Refii.Core.Engine_LowLatency.Key);
		AssertThat(Chosen(latency)).IsEqual("standard");
		AssertThat(latency.Choices.Count).IsEqual(3);

		// A saved Ultra on a phone reads as Low; on the desktop it stays Ultra.
		AssertThat(Refii.Core.Engine_LowLatency.Normalize("\"ULTRA\"", mobileOs: true)).IsEqual("low");
		AssertThat(Refii.Core.Engine_LowLatency.Normalize("ultra", mobileOs: false)).IsEqual("ultra");
		AssertThat(Refii.Core.Engine_LowLatency.Normalize("low", mobileOs: true)).IsEqual("low");
	}

	[TestCase]
	public void TheWindowsShapeRowsAskToKeepTheirChange()
	{
		string[] revertable = Engine_UiDisplayOptions.PageRows().Where(spec => spec.Revertable).Select(spec => spec.Key).ToArray();
		AssertThat(revertable).IsEqual(new[] { "window_mode", "monitor", "display_aspect", "display_resolution" });
		AssertThat(Engine_UiGraphicsOptions.PageRows().Where(spec => spec.Revertable).Select(spec => spec.Key).ToArray())
			.IsEqual(new[] { "hdr_output" });
		// The window mode's snapshot holds both keys it writes.
		AssertThat(Engine_UiDisplayOptions.PageRows()[0].Writes.ToArray()).IsEqual(new[] { "fullscreen", "borderless" });
	}

	[TestCase]
	public void OnePageForEveryTitleAndAPhoneHasNoWindowRows()
	{
		const SettingCapabilities desktop = SettingCapabilities.DesktopWindow | SettingCapabilities.ForwardPlus;
		const SettingCapabilities phone = SettingCapabilities.MobileRenderer | SettingCapabilities.Touch | SettingCapabilities.AndroidOs;
		IReadOnlyList<RowSpec> specs = Engine_UiDisplayOptions.PageRows();
		string[] fable2 = VisibleSpecs(specs, desktop, Refii.Core.Engine_Title.Fable2).Select(spec => spec.Key).ToArray();
		string[] fable3 = VisibleSpecs(specs, desktop, Refii.Core.Engine_Title.Fable3).Select(spec => spec.Key).ToArray();
		AssertThat(fable3).IsEqual(fable2);
		AssertThat(fable2).Contains(Refii.Core.Engine_LowLatency.Key, "window_mode", "display_aspect");

		string[] onPhone = VisibleSpecs(specs, phone, Refii.Core.Engine_Title.Fable2).Select(spec => spec.Key).ToArray();
		AssertThat(onPhone).NotContains("display_aspect", "unfocused_max_fps");
		AssertThat(onPhone).Contains(Refii.Core.Engine_LowLatency.Key, "fps_counter");
	}
}
