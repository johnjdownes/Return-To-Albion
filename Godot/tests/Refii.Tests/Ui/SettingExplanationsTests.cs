using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Refii.Text;
using Refii.Titles.Fable2;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests.Ui;

/// <summary>
/// Every in-game setting says what it does: the options template gives the cursor's row an explanation
/// in its last slot, and every Fable 2 host page row, the Controls page's rows, the dynamic sky's rows
/// and the game's own option rows have one in all thirteen languages. Also the Controller Sticks page's
/// stored values.
/// </summary>
[TestSuite]
public class SettingExplanationsTests
{
	/// <summary>A key's line in every culture the tables state, or the cultures it is missing from.</summary>
	private static List<string> Missing(IEnumerable<string> keys)
	{
		var missing = new List<string>();
		foreach (string key in keys)
		{
			foreach (string culture in Engine_OwnWords.Cultures)
			{
				if (string.IsNullOrWhiteSpace(Engine_OwnWords.Find(key, culture)))
				{
					missing.Add($"{key} [{culture}]");
				}
			}
		}

		return missing;
	}

	private static void AsFable2(System.Action body)
	{
		Refii.Core.Engine_Title was = Refii.Core.Engine_Title.Active;
		try
		{
			Refii.Core.Engine_Title.Active = Refii.Core.Engine_Title.Fable2;
			body();
		}
		finally
		{
			Refii.Core.Engine_Title.Active = was;
		}
	}

	[TestCase]
	public void TheExplanationSlotIsKeptOnlyWhileThePageIsOpen()
	{
		Engine_UiOptionsPageModel Model(bool open, string description) => new()
		{
			Page = "P", Heading = "H", Count = 9, Row = _ => Engine_UiOptionsRow.Pick("L", "C"), Open = open,
			Description = description,
		};

		AssertThat(Model(true, "Explains").RowSlots(5, describes: true)).IsEqual(4);
		AssertThat(Model(true, "Explains").RowSlots(5, describes: false)).IsEqual(5);
		// A row with no explanation keeps the slot, so the window holds still as the cursor walks.
		AssertThat(Model(true, string.Empty).RowSlots(5, describes: true)).IsEqual(4);
		AssertThat(Model(false, "Explains").RowSlots(5, describes: true)).IsEqual(5);
		AssertThat(Model(true, "Explains").RowSlots(1, describes: true)).IsEqual(1);

		// The window scrolls over the slots that are left: the cursor on row 4 of four row slots.
		Engine_UiOptionsPageModel open = new()
		{
			Page = "P", Heading = "H", Count = 9, Row = _ => Engine_UiOptionsRow.Pick("L", "C"), Open = true,
			Cursor = 4, Description = "Explains",
		};
		AssertThat(open.First(open.RowSlots(5, describes: true))).IsEqual(1);
	}

	[TestCase]
	public void AHostPageExplainsTheCursorsRowAndThePreviewExplainsNothing()
	{
		AsFable2(() =>
		{
			Engine_UiControllerSticksOptions page = Engine_UiControllerSticksOptions.Page;
			Engine_UiOptionsPageModel open = page.Model(_ => 0, open: true, cursor: Engine_UiControllerSticksOptions.CurveRow);
			AssertThat(open.Description).IsEqual(Engine_OwnWords.Say("REFII_F2_STICKS_CURVE_DESC"));
			AssertThat(open.Description.Length).IsGreater(20);
			AssertThat(page.Model(_ => 0, open: false, cursor: 2).Description).IsEqual(string.Empty);
		});
	}

	[TestCase]
	public void EveryFable2HostRowHasAnExplanationInEveryLanguage()
	{
		AsFable2(() =>
		{
			var keys = new List<string> { "REFII_F2_VIBRATION_DESC" };
			for (int row = 0; row < Engine_UiControllerSticksOptions.Page.Count; row++)
			{
				AssertThat(Engine_UiControllerSticksOptions.Page.Description(row).Length).IsGreater(20);
			}

			keys.AddRange(new[]
			{
				"REFII_F2_STICKS_TITLE", "REFII_F2_STICKS_CAMERA", "REFII_F2_STICKS_LEFT_DEADZONE",
				"REFII_F2_STICKS_RIGHT_DEADZONE", "REFII_F2_STICKS_CURVE", "REFII_F2_STICKS_GAME_DEFAULT",
				"REFII_F2_STICKS_LINEAR", "REFII_F2_STICKS_CAMERA_DESC", "REFII_F2_STICKS_LEFT_DEADZONE_DESC",
				"REFII_F2_STICKS_RIGHT_DEADZONE_DESC", "REFII_F2_STICKS_CURVE_DESC",
			});
			foreach (string setting in new[] { "window_mode", "display_resolution", "vsync_mode", "max_fps", Refii.Core.Engine_LowLatency.Key })
			{
				keys.Add(Engine_UiDisplayOptions.DescriptionKey(setting));
			}

			keys.Add("REFII_DISPLAY_LOW_LATENCY");
			keys.Add("REFII_DISPLAY_LOW_LATENCY_DESC");
			keys.Add("REFII_DISPLAY_LOW_LATENCY_REFLEX_DESC");
			keys.AddRange(Engine_UiDisplayOptions.LowLatencyModes.Select(mode => mode.CaptionKey));
			AssertThat(string.Join("\n", Missing(keys))).IsEqual(string.Empty);
		});
	}

	[TestCase]
	public void TheGamesOwnOptionRowsHaveExplanations()
	{
		AsFable2(() =>
		{
			var keys = new List<string>();
			foreach ((string page, int rows) in new[] { ("Game", 5), ("Controls", 1), ("Video", 1), ("Audio", 4) })
			{
				for (int row = 0; row < rows; row++)
				{
					string key = Engine_UiOptionsPage.DescriptionKey(page, row);
					AssertThat(key.Length).IsGreater(0);
					keys.Add(key);
				}

				AssertThat(Engine_UiOptionsPage.DescriptionKey(page, rows)).IsEqual(string.Empty);
			}

			AssertThat(keys.Distinct().Count()).IsEqual(keys.Count);
			AssertThat(string.Join("\n", Missing(keys))).IsEqual(string.Empty);
		});
	}

	[TestCase]
	public void EveryControlsPageSettingAndBindingRowIsExplained()
	{
		var lines = new Engine_UiControlsPage.Line[]
		{
			new Engine_UiControlsPage.ChoiceLine("x", "glyph_style", new[] { ("auto", "Auto") }),
			new Engine_UiControlsPage.ChoiceLine("x", "glyph_pack", new[] { (string.Empty, "Built-in") }),
			new Engine_UiControlsPage.ChoiceLine("x", "mouse_sensitivity", new[] { ("1.0", "1.0") }),
			new Engine_UiControlsPage.ChoiceLine("x", "camera_invert_x", new[] { ("false", "Off") }),
			new Engine_UiControlsPage.ChoiceLine("x", "mouse_lock", new[] { ("true", "On") }),
			new Engine_UiControlsPage.ResetLine("x", "all"),
			new Engine_UiControlsPage.KeyLine("jump", "space", new[] { "space" }),
		};
		foreach (Engine_UiControlsPage.Line line in lines)
		{
			AssertThat(line.DescriptionKey.Length).IsGreater(0);
		}

		AssertThat(new Engine_UiControlsPage.Header("x").DescriptionKey).IsEqual(string.Empty);
		var keys = lines.Select(line => line.DescriptionKey).ToList();
		keys.AddRange(new[] { "REFII_CONTROLS_PAD_DESC", "REFII_CONTROLS_PAD_ACTION_DESC" });
		AssertThat(string.Join("\n", Missing(keys))).IsEqual(string.Empty);
	}

	[TestCase]
	public void EveryDynamicSkyRowNamesAnExplanation()
	{
		string[] rows =
		{
			"dynamic_sky_and_weather", "dynamic_sky_volumetric_clouds", "dynamic_sky_cloud_shadows", "dynamic_sky_weather",
			"dynamic_sky_lighting_override", "dynamic_sky_time_of_day", "dynamic_sky_aurora", "dynamic_sky_surface_weather",
		};
		var keys = new List<string>();
		foreach (string row in rows)
		{
			int at = Engine_UiWeatherOptions.Description.IndexOf("\"" + row + "\"", System.StringComparison.Ordinal);
			AssertThat(at).IsGreaterEqual(0);
			int end = Engine_UiWeatherOptions.Description.IndexOf('\n', at);
			string line = Engine_UiWeatherOptions.Description[at..end];
			var found = System.Text.RegularExpressions.Regex.Match(line, "\"description\": \"\\{(REFII_[A-Z_]+_DESC)\\}\"");
			AssertThat(found.Success).IsTrue();
			keys.Add(found.Groups[1].Value);
		}

		AssertThat(string.Join("\n", Missing(keys))).IsEqual(string.Empty);
	}

	[TestCase]
	public void ExplanationsStayShortEnoughForTheBox()
	{
		var tooLong = new List<string>();
		foreach (Engine_OwnWords.Table table in new[] { Engine_OwnWords.Shared, Engine_OwnWords.Fable2 })
		{
			foreach (string key in table.Keys.Where(key => key.EndsWith("_DESC", System.StringComparison.Ordinal)))
			{
				foreach (string culture in Engine_OwnWords.Cultures)
				{
					string line = table.Get(key, culture) ?? string.Empty;
					if (line.Length > 220)
					{
						tooLong.Add($"{key} [{culture}] {line.Length}");
					}
				}
			}
		}

		AssertThat(string.Join("\n", tooLong)).IsEqual(string.Empty);
	}

	[TestCase]
	public void TheSticksPageReadsAndWritesTheLaunchersKeys()
	{
		AssertThat(Engine_UiControllerSticksOptions.Indices(new Dictionary<string, string>()))
			.IsEqual(new[] { 1, 0, 0, 0 });

		var stored = new Dictionary<string, string>
		{
			[Refii.Game.GameInput.GamepadHostCameraKey] = "false",
			[Refii.Game.GameInput.LeftDeadzoneKey] = "12",
			[Refii.Game.GameInput.RightDeadzoneKey] = "55",
			[Refii.Game.GameInput.CameraCurveKey] = "1.7",
		};
		int[] indices = Engine_UiControllerSticksOptions.Indices(stored);
		AssertThat(indices).IsEqual(new[] { 0, 12, Engine_UiControllerSticksOptions.DeadzoneTop, 7 });

		var written = new Dictionary<string, string>();
		Engine_UiControllerSticksOptions.Store(row => indices[row], written);
		AssertThat(written[Refii.Game.GameInput.GamepadHostCameraKey]).IsEqual("false");
		AssertThat(written[Refii.Game.GameInput.LeftDeadzoneKey]).IsEqual("12");
		AssertThat(written[Refii.Game.GameInput.RightDeadzoneKey]).IsEqual("40");
		AssertThat(written[Refii.Game.GameInput.CameraCurveKey]).IsEqual("1.7");
		AssertThat(Engine_UiControllerSticksOptions.Indices(written)).IsEqual(indices);

		// What GameInput then reads: the same fractions and curve.
		AssertThat(Refii.Game.GameInput.DeadzoneFraction(12f)).IsEqualApprox(0.12, 1e-6);
		AssertThat(Engine_UiControllerSticksOptions.CurveAt(indices[3])).IsEqualApprox(1.7, 1e-9);
	}

	[TestCase]
	public void TheSticksPageCaptionsSayTheGamesOwnDeadZones()
	{
		AsFable2(() =>
		{
			Engine_UiControllerSticksOptions page = Engine_UiControllerSticksOptions.Page;
			AssertThat(Engine_UiControllerSticksOptions.GuestLeftPercent).IsEqual(24);
			AssertThat(Engine_UiControllerSticksOptions.GuestRightPercent).IsEqual(27);
			AssertThat(page.Caption(Engine_UiControllerSticksOptions.LeftDeadzoneRow, 0)).Contains("24");
			AssertThat(page.Caption(Engine_UiControllerSticksOptions.RightDeadzoneRow, 0)).Contains("27");
			AssertThat(page.Caption(Engine_UiControllerSticksOptions.RightDeadzoneRow, 15)).IsEqual("15%");
			AssertThat(page.Caption(Engine_UiControllerSticksOptions.CurveRow, 0)).IsEqual(Engine_OwnWords.Say("REFII_F2_STICKS_LINEAR"));
			AssertThat(page.Caption(Engine_UiControllerSticksOptions.CurveRow, 5)).IsEqual("1.5x");
			AssertThat(page.Choices(Engine_UiControllerSticksOptions.LeftDeadzoneRow)).IsEqual(41);
			AssertThat(page.Choices(Engine_UiControllerSticksOptions.CurveRow)).IsEqual(21);
		});
	}
}
