namespace Refii.Tests.Ui;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Launcher.Core;
using Refii.Text;
using Refii.Ui;

/// <summary>
/// In-game HDR calibration (9B-1b AAA-14): the page's two rows on their grids and where they start,
/// the patterns' light (the surround clips above any display, the sun at the pending peak, white at
/// 1.0, near-black steps rising from black), its words in every language, its menu entry, and the
/// overlay that stands only while the page is open.
/// </summary>
[TestSuite]
public class EngineUiHdrCalibrationTests
{
	[TestCase]
	public void ThePageHasPeakThenPaperWhiteOnTheirGrids()
	{
		IReadOnlyList<Engine_UiSettingsPage.RowSpec> rows = Engine_UiHdrCalibration.PageRows();
		AssertThat(rows.Select(row => row.Key).ToArray())
			.IsEqual(new[] { Engine_UiHdrCalibration.PeakKey, Engine_UiHdrCalibration.PaperKey });

		List<Engine_UiSettingsPage.Choice> peak = Engine_UiHdrCalibration.Nits(
			Engine_UiHdrCalibration.PeakMin, Engine_UiHdrCalibration.PeakMax, Engine_UiHdrCalibration.PeakStep);
		AssertThat(peak[0].Value).IsEqual("400");
		AssertThat(peak[^1].Value).IsEqual("4000");
		AssertThat(peak.Count).IsEqual(73);

		var values = new Dictionary<string, string>();
		AssertThat(Snap(values, peak: true)).IsEqual("1000");
		AssertThat(Snap(values, peak: false)).IsEqual("200");
		values[Engine_UiHdrCalibration.PeakKey] = "0";
		AssertThat(Snap(values, peak: true)).IsEqual("1000");
		values[Engine_UiHdrCalibration.PeakKey] = "1013";
		AssertThat(Snap(values, peak: true)).IsEqual("1000");
		values[Engine_UiHdrCalibration.PeakKey] = "9000";
		AssertThat(Snap(values, peak: true)).IsEqual("4000");
		values[Engine_UiHdrCalibration.PaperKey] = "37";
		AssertThat(Snap(values, peak: false)).IsEqual("80");

		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		try
		{
			AssertThat(Engine_UiSettingsPage.VisibleSpecs(rows, SettingMetadata.DesktopForwardPlus, Refii.Core.Engine_Title.Fable2).Count).IsEqual(2);
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = null;
		}
	}

	private static string Snap(IReadOnlyDictionary<string, string> values, bool peak) => peak
		? Engine_UiHdrCalibration.Snap(values, Engine_UiHdrCalibration.PeakKey, Engine_UiHdrCalibration.PeakMin,
			Engine_UiHdrCalibration.PeakMax, Engine_UiHdrCalibration.PeakStep, Engine_UiHdrCalibration.PeakStart)
		: Engine_UiHdrCalibration.Snap(values, Engine_UiHdrCalibration.PaperKey, Engine_UiHdrCalibration.PaperMin,
			Engine_UiHdrCalibration.PaperMax, Engine_UiHdrCalibration.PaperStep, Engine_UiHdrCalibration.PaperStart);

	[TestCase]
	public void ThePatternsLightIsInPaperWhiteUnits()
	{
		AssertThat(Engine_UiHdrCalibration.Linear(200f, 200f)).IsEqual(1f);
		AssertThat(Engine_UiHdrCalibration.SunValue(1000f, 200f)).IsEqual(5f);
		AssertThat(Engine_UiHdrCalibration.SurroundValue(200f)).IsEqual(50f);
		AssertThat(Engine_UiHdrCalibration.SurroundValue(200f) > Engine_UiHdrCalibration.SunValue(Engine_UiHdrCalibration.PeakMax, 200f)).IsTrue();
		AssertThat(Engine_UiHdrCalibration.BlackValue(0)).IsEqual(0f);
		for (int i = 1; i < Engine_UiHdrCalibration.BlackSteps.Length; ++i)
		{
			AssertThat(Engine_UiHdrCalibration.BlackValue(i) > Engine_UiHdrCalibration.BlackValue(i - 1)).IsTrue();
		}

		AssertThat(Engine_UiHdrCalibration.BlackValue(99)).IsEqual(Engine_UiHdrCalibration.BlackSteps[^1]);
	}

	[TestCase]
	public void ItsWordsAreInEveryLanguageAndFable2OpensIt()
	{
		string[] keys =
		{
			"REFII_HDR_CAL", "REFII_HDR_CAL_PEAK", "REFII_HDR_CAL_PEAK_DESC", "REFII_HDR_CAL_PAPER",
			"REFII_HDR_CAL_PAPER_DESC", "REFII_HDR_CAL_OFF", "REFII_SET_NITS",
		};
		foreach (string culture in Engine_OwnWords.Cultures)
		{
			foreach (string key in keys)
			{
				AssertThat(string.IsNullOrWhiteSpace(Engine_OwnWords.Find(key, culture)))
					.OverrideFailureMessage($"{key} has no {culture} line").IsFalse();
			}

			AssertThat(Engine_OwnWords.Find("REFII_SET_NITS", culture)!.Contains("{0}")).IsTrue();
		}

		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiHdrCalibration.OpenCommand)).IsSame(Engine_UiHdrCalibration.Page);
		string fable2 = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable2/ui/Fable2UiTemplates.cs"));
		AssertThat(fable2).Contains("Engine_UiHdrCalibration.OpenCommand");
	}

	[TestCase, RequireGodotRuntime]
	public async Task TheOverlayStandsOnlyWhileThePageIsOpen()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		Engine_UiHostOptionsPage.Current = Engine_UiHdrCalibration.Page;
		try
		{
			Engine_UiHdrCalibrationOverlay.Ensure();
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			Engine_UiHdrCalibrationOverlay? overlay = Engine_UiHdrCalibrationOverlay.Instance;
			AssertThat(overlay is not null && GodotObject.IsInstanceValid(overlay) && overlay.IsInsideTree()).IsTrue();
			AssertThat(overlay!.Visible).IsTrue();
			AssertThat(overlay.Layer).IsEqual(Engine_UiHdrCalibrationOverlay.OverlayLayer);
			AssertThat(overlay.GetChildCount()).IsEqual(1);
		}
		finally
		{
			Engine_UiHostOptionsPage.Current = null;
		}

		for (int i = 0; i < 4; ++i)
		{
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		}

		AssertThat(Engine_UiHdrCalibrationOverlay.Instance).IsNull();
	}
}
