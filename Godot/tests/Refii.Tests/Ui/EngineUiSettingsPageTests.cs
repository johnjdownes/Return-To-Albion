namespace Refii.Tests.Ui;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Launcher.Core;
using Refii.Text;
using Refii.Ui;
using static Refii.Ui.Engine_UiSettingsPage;

/// <summary>
/// THE SHARED SETTINGS PAGE (9B-1a AAA-25) and the Graphics page built on it: rows by setting key,
/// filtered by capability and title; the graphics preset sets its members and a changed member
/// makes it Custom; revision 32's temporal AA reads back; only Live and NextLevelLoad rows show
/// (the preset excepted); every row that claims Live has a listener in the running game; every
/// row's label, explanation and caption is in our words in every culture.
/// </summary>
[TestSuite]
public class EngineUiSettingsPageTests
{
	private const SettingCapabilities Desktop = SettingCapabilities.DesktopWindow | SettingCapabilities.ForwardPlus;

	private const SettingCapabilities Phone =
		SettingCapabilities.MobileRenderer | SettingCapabilities.Touch | SettingCapabilities.AndroidOs;

	private static Dictionary<string, string> Defaults() =>
		RuntimeCVarSet.All.GroupBy(definition => definition.Name)
			.ToDictionary(group => group.Key, group => group.First().DefaultValue, StringComparer.Ordinal);

	private static Row RowOf(List<Row> rows, string key) => rows.Single(row => row.Spec.Key == key);

	private static string Chosen(Row row) => row.Choices[row.Index].Value;

	private static IEnumerable<RowSpec> BothPages() => Engine_UiDisplayOptions.PageRows().Concat(Engine_UiGraphicsOptions.PageRows());

	/// <summary>Every page built on the shared settings page: Display, Graphics, Camera, Controller, Audio, Accessibility.</summary>
	private static IEnumerable<RowSpec> AllPages() => BothPages()
		.Concat(Engine_UiCameraOptions.PageRows()).Concat(Engine_UiControllerOptions.PageRows())
		.Concat(Engine_UiAudioOptions.PageRows())
		.Concat(Engine_UiAccessibilityOptions.PageRows()).Concat(Engine_UiSaveOptions.PageRows())
		.Concat(Engine_UiGameplayOptions.PageRows());

	[TestCase]
	public void APresetSetsItsMembersAndAChangedMemberMakesItCustom()
	{
		Dictionary<string, string> values = Defaults();
		List<Row> rows = Build(Engine_UiGraphicsOptions.PageRows(), values);
		int preset = rows.FindIndex(row => row.Spec.Key == GraphicsPresets.Key);
		int high = rows[preset].Choices.ToList().FindIndex(choice => choice.Value == GraphicsPresets.High);
		AssertThat(high).IsGreaterEqual(0);

		Dictionary<string, string> changed = Apply(rows, row => row == preset ? high : rows[row].Index, values);
		AssertThat(values[GraphicsPresets.Key]).IsEqual(GraphicsPresets.High);
		AssertThat(GraphicsPresets.Current(values)).IsEqual(GraphicsPresets.High);
		AssertThat(changed.ContainsKey(GraphicsPresets.Key)).IsTrue();

		// A member changed afterwards makes the preset Custom.
		rows = Build(Engine_UiGraphicsOptions.PageRows(), values);
		int water = rows.FindIndex(row => row.Spec.Key == "water_quality");
		int other = rows[water].Index == 0 ? 1 : 0;
		Apply(rows, row => row == water ? other : rows[row].Index, values);
		AssertThat(values[GraphicsPresets.Key]).IsEqual(GraphicsPresets.Custom);
	}

	[TestCase]
	public void TheRayTracingRowSetsTheRowsBelowItAndFollowsThem()
	{
		Dictionary<string, string> values = Defaults();
		List<Row> rows = Build(Engine_UiGraphicsOptions.PageRows(), values);
		int preset = rows.FindIndex(row => row.Spec.Key == Refii.Core.Engine_Rtx.PresetKey);
		int medium = rows[preset].Choices.ToList().FindIndex(choice => choice.Value == "medium");
		AssertThat(rows[preset].Choices[rows[preset].Index].Value).IsEqual(RayTracingPresets.Off);
		string graphics = GraphicsPresets.Current(values);

		Dictionary<string, string> changed = Apply(rows, row => row == preset ? medium : rows[row].Index, values);
		AssertThat(RayTracingPresets.Current(values)).IsEqual("medium");
		AssertThat(changed.ContainsKey(Refii.Core.Engine_Rtx.WaterKey)).IsTrue();
		AssertThat(GraphicsPresets.Current(values)).IsEqual(graphics);

		// One effect changed afterwards makes it Custom; changed back, it is Medium again.
		foreach ((string choice, string expected) in new[] { ("high", RayTracingPresets.Custom), ("medium", "medium") })
		{
			rows = Build(Engine_UiGraphicsOptions.PageRows(), values);
			int sun = rows.FindIndex(row => row.Spec.Key == Refii.Core.Engine_Rtx.SunShadowsKey);
			int other = rows[sun].Choices.ToList().FindIndex(one => one.Value == choice);
			Apply(rows, row => row == sun ? other : rows[row].Index, values);
			AssertThat(values[Refii.Core.Engine_Rtx.PresetKey]).IsEqual(expected);
		}

		// While editing before Apply, pending indices stay in step in both directions.
		Dictionary<string, string> fresh = Defaults();
		List<Row> editRows = Build(Engine_UiGraphicsOptions.PageRows(), fresh);
		int[] pending = editRows.Select(row => row.Index).ToArray();
		int editPreset = editRows.FindIndex(row => row.Spec.Key == Refii.Core.Engine_Rtx.PresetKey);
		int editWater = editRows.FindIndex(row => row.Spec.Key == Refii.Core.Engine_Rtx.WaterKey);
		int editSun = editRows.FindIndex(row => row.Spec.Key == Refii.Core.Engine_Rtx.SunShadowsKey);
		pending[editPreset] = editRows[editPreset].Choices.ToList().FindIndex(choice => choice.Value == "medium");
		SyncRayTracingPending(editRows, pending, editPreset, fresh);
		AssertThat(editRows[editWater].Choices[pending[editWater]].Value).IsEqual("true");
		AssertThat(editRows[editSun].Choices[pending[editSun]].Value).IsEqual("medium");

		pending[editSun] = editRows[editSun].Choices.ToList().FindIndex(choice => choice.Value == "high");
		SyncRayTracingPending(editRows, pending, editSun, fresh);
		AssertThat(editRows[editPreset].Choices[pending[editPreset]].Value).IsEqual(RayTracingPresets.Custom);
	}

	[TestCase]
	public void ARowNamesWhatItClashesWith()
	{
		IReadOnlyList<RowSpec> shown = Engine_UiGraphicsOptions.PageRows();
		Dictionary<string, string> values = Defaults();
		values["rendering_driver"] = "d3d12";
		values["render_scaler"] = "dlss";
		values["taa"] = "true";
		string Clash(string key) => ClashWords(key, values, shown, isWindows: true, isMobileRenderer: false);

		// Another row of the page is named in the game's words, from both sides of the clash.
		AssertThat(Clash("render_scaler")).IsEqual(Engine_OwnWords.Say("REFII_SET_CLASH", Engine_OwnWords.Say("REFII_SET_TAA"),
			Engine_OwnWords.Say("REFII_SET_VALUE_ON"), Engine_OwnWords.Say("REFII_SET_VALUE_OFF")));
		AssertThat(Clash("taa")).Contains(Engine_OwnWords.Say("REFII_SET_RENDER_SCALER"));
		values["taa"] = "false";
		values["msaa"] = "0";
		values["screen_space_aa"] = "off";
		values[Refii.Core.Engine_DynamicResolution.EnabledKey] = "false";
		AssertThat(Clash("render_scaler")).IsEmpty();
		AssertThat(Clash("taa")).IsEmpty();

		// What only the launcher shows is named as it is there; the preset speaks for the effects it sets.
		values["lighting_model"] = "classic";
		string launcher = Engine_OwnWords.Say("REFII_SET_CLASH_LAUNCHER", SettingConflictRules.LabelOf("lighting_model"),
			SettingConflictRules.FormatValue("lighting_model", "classic"), SettingConflictRules.FormatValue("lighting_model", "modern"));
		values[Refii.Core.Engine_Rtx.SunShadowsKey] = "high";
		AssertThat(Clash(Refii.Core.Engine_Rtx.SunShadowsKey)).IsEqual(launcher);
		values[Refii.Core.Engine_Rtx.PresetKey] = "high";
		AssertThat(Clash(Refii.Core.Engine_Rtx.PresetKey)).IsEqual(launcher);
		values["lighting_model"] = "modern";
		AssertThat(Clash(Refii.Core.Engine_Rtx.SunShadowsKey)).IsEmpty();
	}

	[TestCase]
	public void EveryClashOfARowHasItsWords()
	{
		// Each row at each of its values, against each other row at each of its values: no caption may be a bare word key.
		IReadOnlyList<RowSpec> shown = Engine_UiGraphicsOptions.PageRows();
		Dictionary<string, string> values = Defaults();
		int clashes = 0;
		foreach (string lighting in new[] { "classic", "modern" })
		{
			values["lighting_model"] = lighting;
			List<Row> rows = Build(shown, values);
			foreach (Row row in rows)
			{
				foreach (Choice choice in row.Choices)
				{
					foreach (Row other in rows.Where(one => one != row))
					{
						foreach (Choice against in other.Choices)
						{
							values[row.Spec.Key] = choice.Value;
							values[other.Spec.Key] = against.Value;
							string words = ClashWords(row.Spec.Key, values, shown, isWindows: true, isMobileRenderer: false);
							clashes += words.Length == 0 ? 0 : 1;
							AssertThat(words.Contains("REFII_")).OverrideFailureMessage($"{row.Spec.Key}={choice.Value}, {other.Spec.Key}={against.Value}: {words}").IsFalse();
							values[other.Spec.Key] = Chosen(other);
						}
					}
				}

				values[row.Spec.Key] = Chosen(row);
			}
		}

		AssertThat(clashes).IsGreater(0);
	}

	[TestCase]
	public void ARowChangedWithThePresetWinsOverIt()
	{
		Dictionary<string, string> values = Defaults();
		List<Row> rows = Build(Engine_UiGraphicsOptions.PageRows(), values);
		int preset = rows.FindIndex(row => row.Spec.Key == GraphicsPresets.Key);
		int ultra = rows[preset].Choices.ToList().FindIndex(choice => choice.Value == GraphicsPresets.Ultra);
		int water = rows.FindIndex(row => row.Spec.Key == "water_quality");
		int low = rows[water].Choices.ToList().FindIndex(choice => choice.Value == "low");
		Apply(rows, row => row == preset ? ultra : row == water ? low : rows[row].Index, values);
		AssertThat(values["water_quality"]).IsEqual("low");
		AssertThat(values[GraphicsPresets.Key]).IsEqual(GraphicsPresets.Custom);
	}

	[TestCase]
	public void RevisionThirtyTwosTemporalAaReadsBackOnThePage()
	{
		AssertThat(GraphicsPresets.Revision).IsGreaterEqual(32);
		foreach (string preset in GraphicsPresets.Order)
		{
			Dictionary<string, string> values = Defaults();
			AssertThat(GraphicsPresets.Apply(preset, values, Desktop)).IsTrue();
			List<Row> rows = Build(Engine_UiGraphicsOptions.PageRows(), values);
			AssertThat(Chosen(RowOf(rows, GraphicsPresets.Key))).IsEqual(preset);
			AssertThat(Chosen(RowOf(rows, "taa"))).IsEqual(values["taa"]);
			AssertThat(Chosen(RowOf(rows, Refii.Lighting.Engine_ScreenSpaceAoEffect.QualityKey)))
				.IsEqual(values[Refii.Lighting.Engine_ScreenSpaceAoEffect.QualityKey]);
			bool temporal = preset is GraphicsPresets.High or GraphicsPresets.Ultra;
			AssertThat(values["taa"]).IsEqual(temporal ? "true" : "false");
		}
	}

	[TestCase]
	public void OnlyLiveAndNextLevelRowsShowAndThePresetCarriesTheRestart()
	{
		foreach (RowSpec spec in BothPages())
		{
			AssertThat(RuntimeCVarSet.TryGet(spec.Definition, out RuntimeCVarDefinition? definition))
				.OverrideFailureMessage($"{spec.Key} has no definition").IsTrue();
			if (spec.Key != GraphicsPresets.Key)
			{
				AssertThat(definition!.ApplyTiming).OverrideFailureMessage($"{spec.Key} is next-launch")
					.IsNotEqual(SettingApplyTiming.NextLaunch);
			}
		}

		var spec2 = new RowSpec("prop_draw_distance_scale", "X", "Y");
		AssertThat(Visible(spec2, Desktop, Refii.Core.Engine_Title.Fable2)).IsFalse();

		// A next-level row says so; a live row says nothing.
		Dictionary<string, string> values = Defaults();
		List<Row> rows = Build(Engine_UiGraphicsOptions.PageRows(), values);
		foreach (Row row in rows.Where(row => row.Spec.Key != GraphicsPresets.Key))
		{
			string stored = Chosen(row);
			string note = NoteKey(row, stored, stored, values);
			AssertThat(note).IsEqual(row.Timing == SettingApplyTiming.NextLevelLoad ? "REFII_SET_NOTE_NEXT_LEVEL" : string.Empty);
		}
	}

	[TestCase]
	public void TheRendererFiltersTheGraphicsRows()
	{
		string[] desktop = VisibleSpecs(Engine_UiGraphicsOptions.PageRows(), Desktop, Refii.Core.Engine_Title.Fable3)
			.Select(spec => spec.Key).ToArray();
		AssertThat(desktop).Contains("taa", "sdfgi_enabled", "volumetric_fog", Refii.Lighting.Engine_ScreenSpaceAoEffect.QualityKey);
		AssertThat(VisibleSpecs(Engine_UiGraphicsOptions.PageRows(), Desktop, Refii.Core.Engine_Title.Fable2)
			.Select(spec => spec.Key).ToArray()).IsEqual(desktop);
		string[] phone = VisibleSpecs(Engine_UiGraphicsOptions.PageRows(), Phone, Refii.Core.Engine_Title.Fable2)
			.Select(spec => spec.Key).ToArray();
		AssertThat(phone).NotContains("taa", "sdfgi_enabled", "volumetric_fog");
		AssertThat(phone).Contains(GraphicsPresets.Key);
	}

	/// <summary>
	/// The readers that take a Live row's change at once, beyond the window's and the lamps' key
	/// lists: the file and what in it proves it listens.
	/// </summary>
	private static readonly Dictionary<string, (string File, string[] Proof)> Listeners = new(StringComparer.Ordinal)
	{
		["water_quality"] = ("src/Engine/level/water/Engine_WaterMaterial.cs", new[] { "OnConfigChanged", "Engine_WaterQuality.CVarName" }),
		[Refii.Lighting.Engine_ScreenSpaceAoEffect.QualityKey] =
			("src/Engine/Lighting/Engine_LevelBakedLighting.cs", new[] { "Engine_Switches.Generation", "Engine_LevelAmbientOcclusion.ReloadConfig()" }),
		["volumetric_fog"] = ("src/Engine/Lighting/Engine_LightingFrame.cs", new[] { "Engine_Switches.Generation", "\"volumetric_fog\"" }),
		["sun_shadows"] = ("src/Engine/Lighting/Engine_LightingFrame.cs", new[] { "Engine_Switches.Generation", "\"sun_shadows\"" }),
		["bloom_scale"] = ("src/Engine/Lighting/Engine_PostFxParams.cs", new[] { "Engine_Switches.Generation", "\"bloom_scale\"" }),
		[Refii.Lighting.Engine_ColourGrade.Key] = ("src/Engine/Lighting/Engine_PostFxParams.cs", new[] { "Engine_Switches.Generation", "Engine_ColourGrade.Key" }),
		[Refii.Models.Engine_ParallaxQuality.Key] = ("src/Engine/material/Engine_ParallaxQuality.cs", new[] { "OnConfigChanged", "IsRelevantKey(name)" }),
		[Refii.Game.GameFpsCounter.Key] = ("src/game/GameFpsCounter.cs", new[] { "OnConfigChanged" }),
		[Refii.Game.GamePerfOverlay.ModeKey] = ("src/game/GamePerfOverlay.cs", new[] { "OnConfigChanged", "ModeKey or CornerKey" }),
		[Refii.Game.GamePerfOverlay.CornerKey] = ("src/game/GamePerfOverlay.cs", new[] { "OnConfigChanged", "ModeKey or CornerKey" }),
		// The camera comfort and accessibility rows (9B-2a): each reader re-reads on its key.
		[Refii.Camera.Engine_CameraComfort.FovKey] = ("src/Engine/camera/Engine_CameraComfort.cs", new[] { "OnConfigChanged", "FovKey" }),
		[Refii.Camera.Engine_CameraComfort.DistanceKey] = ("src/Engine/camera/Engine_CameraComfort.cs", new[] { "OnConfigChanged", "DistanceKey" }),
		[Refii.Camera.Engine_CameraComfort.ShakeKey] = ("src/Engine/camera/Engine_CameraComfort.cs", new[] { "OnConfigChanged", "ShakeKey" }),
		[Refii.Core.Engine_Accessibility.HudScaleKey] = ("src/Engine/core/Engine_Accessibility.cs", new[] { "OnConfigChanged", "HudScaleKey, HudSafeZoneKey" }),
		[Refii.Core.Engine_Accessibility.HudSafeZoneKey] = ("src/Engine/core/Engine_Accessibility.cs", new[] { "OnConfigChanged", "HudScaleKey, HudSafeZoneKey" }),
		[Refii.Core.Engine_Accessibility.MenuTextScaleKey] = ("src/Engine/ui/Engine_UiPresentationHost.cs", new[] { "Engine_Accessibility.Generation", "ApplyMenuTextScale" }),
		[Refii.Core.Engine_Accessibility.ColorblindModeKey] = ("src/Engine/ui/Engine_ColorblindFilter.cs", new[] { "Engine_Accessibility.Generation" }),
		[Refii.Core.Engine_Accessibility.ColorblindStrengthKey] = ("src/Engine/ui/Engine_ColorblindFilter.cs", new[] { "Engine_Accessibility.Generation" }),
		[Refii.Core.Engine_Accessibility.ReduceFlashesKey] = ("src/Engine/core/Engine_Accessibility.cs", new[] { "OnConfigChanged", "ReduceFlashesKey," }),
		[Refii.Core.Engine_Accessibility.SubtitleSizeKey] = ("src/Engine/core/Engine_Accessibility.cs", new[] { "OnConfigChanged", "SubtitleSizeKey, SubtitleBackdropKey" }),
		[Refii.Core.Engine_Accessibility.SubtitleBackdropKey] = ("src/Engine/core/Engine_Accessibility.cs", new[] { "OnConfigChanged", "SubtitleSizeKey, SubtitleBackdropKey" }),
		[Refii.Core.Engine_Accessibility.HoldToggleSprintKey] = ("src/Engine/core/Engine_Accessibility.cs", new[] { "OnConfigChanged", "HoldToggleSprintKey," }),
		[Refii.Core.Engine_Accessibility.HoldToggleLockOnKey] = ("src/Engine/core/Engine_Accessibility.cs", new[] { "OnConfigChanged", "HoldToggleLockOnKey," }),
		[Refii.Core.Engine_Accessibility.HoldToggleAimKey] = ("src/Engine/core/Engine_Accessibility.cs", new[] { "OnConfigChanged", "HoldToggleAimKey," }),
		[Refii.Core.Engine_Accessibility.HoldToggleWheelsKey] = ("src/Engine/core/Engine_Accessibility.cs", new[] { "OnConfigChanged", "HoldToggleWheelsKey," }),
		// The controller rows (9B-2b): the options re-read on their keys; vibration strength with the control
		// settings' two-second read; the battery badge on its key.
		[Refii.Game.GameInput.VibrationStrengthKey] = ("src/game/GameInput.cs", new[] { "ReadVibrationStrength(values)", "ReadControlSettings(delta)" }),
		[Refii.Core.Engine_ControllerOptions.GyroModeKey] = ("src/Engine/core/Engine_ControllerOptions.cs", new[] { "OnConfigChanged", "GyroModeKey, GyroSensitivityKey" }),
		[Refii.Core.Engine_ControllerOptions.GyroSensitivityKey] = ("src/Engine/core/Engine_ControllerOptions.cs", new[] { "OnConfigChanged", "GyroModeKey, GyroSensitivityKey" }),
		[Refii.Core.Engine_ControllerOptions.LightbarKey] = ("src/Engine/core/Engine_ControllerOptions.cs", new[] { "OnConfigChanged", "LightbarKey, SouthpawKey" }),
		[Refii.Core.Engine_ControllerOptions.SouthpawKey] = ("src/Engine/core/Engine_ControllerOptions.cs", new[] { "OnConfigChanged", "LightbarKey, SouthpawKey" }),
		[Refii.Core.Engine_ControllerOptions.ConfirmSwapKey] = ("src/Engine/core/Engine_ControllerOptions.cs", new[] { "OnConfigChanged", "ConfirmSwapKey, PauseOnDisconnectKey" }),
		[Refii.Core.Engine_ControllerOptions.PauseOnDisconnectKey] = ("src/Engine/core/Engine_ControllerOptions.cs", new[] { "OnConfigChanged", "ConfirmSwapKey, PauseOnDisconnectKey" }),
		[Refii.Core.Engine_Handheld.BatteryBadgeKey] = ("src/game/GameBatteryBadge.cs", new[] { "OnConfigChanged", "Engine_Handheld.BatteryBadgeKey" }),
		// The audio rows (9B-3): the options re-read on their keys; the mixer applies each generation.
		[Refii.Audio.Engine_AudioSettings.DeviceKey] = ("src/Engine/audio/Engine_AudioSettings.cs", new[] { "OnConfigChanged", "DeviceKey, MuteKey, MuteUnfocusedKey, MonoKey, MasterVolumeKey, DynamicRangeKey" }),
		[Refii.Audio.Engine_AudioSettings.MuteKey] = ("src/Engine/audio/Engine_AudioSettings.cs", new[] { "OnConfigChanged", "DeviceKey, MuteKey, MuteUnfocusedKey, MonoKey, MasterVolumeKey, DynamicRangeKey" }),
		[Refii.Audio.Engine_AudioSettings.MuteUnfocusedKey] = ("src/Engine/audio/Engine_AudioSettings.cs", new[] { "OnConfigChanged", "DeviceKey, MuteKey, MuteUnfocusedKey, MonoKey, MasterVolumeKey, DynamicRangeKey" }),
		[Refii.Audio.Engine_AudioSettings.MonoKey] = ("src/Engine/audio/Engine_AudioSettings.cs", new[] { "OnConfigChanged", "DeviceKey, MuteKey, MuteUnfocusedKey, MonoKey, MasterVolumeKey, DynamicRangeKey" }),
		[Refii.Audio.Engine_AudioSettings.MasterVolumeKey] = ("src/Engine/audio/Engine_AudioSettings.cs", new[] { "OnConfigChanged", "DeviceKey, MuteKey, MuteUnfocusedKey, MonoKey, MasterVolumeKey, DynamicRangeKey" }),
		[Refii.Audio.Engine_AudioSettings.DynamicRangeKey] = ("src/Engine/audio/Engine_AudioSettings.cs", new[] { "OnConfigChanged", "DeviceKey, MuteKey, MuteUnfocusedKey, MonoKey, MasterVolumeKey, DynamicRangeKey" }),
		// The save rows (9B-5a): the backups node re-reads its key.
		[Refii.Save.Engine_SaveBackups.Key] = ("src/game/GameSaveBackups.cs", new[] { "OnConfigChanged", "Engine_SaveBackups.Key" }),
		// The gameplay rows (9B-6a): the screenshot node and the toast re-read their keys (the focus pause is the window's).
		[Refii.Core.Engine_Screenshot.HideHudKey] = ("src/game/GameScreenshot.cs", new[] { "OnConfigChanged", "Engine_Screenshot.HideHudKey" }),
		[Engine_AchievementToastMode.Key] = ("src/Engine/ui/Engine_AchievementToast.cs", new[] { "OnConfigChanged", "Engine_AchievementToastMode.Key" }),
		[Engine_UiGameplayOptions.AutoRepairKey] = ("src/Titles/Fable2/game/Fable2AutoRepair.cs", new[] { "OnConfigChanged", "Fable2AutoRepairRule.Key" }),
		[Refii.Net.Engine_CoopChat.Key] = ("src/Engine/net/Engine_CoopNet.cs", new[] { "OnConfigChanged", "Engine_CoopChat.Key" }),
		// The ray tracing preset only sets the rows below it, which are the window's.
		[Refii.Core.Engine_Rtx.PresetKey] = ("src/Engine/ui/Engine_UiSettingsPage.cs", new[] { "Engine_Rtx.PresetKey", "RayTracingPresets.Apply(chosen, values)" }),
		// The aspect only narrows the resolution list; the resolution it leads to is the window's.
		["display_aspect"] = ("src/Engine/ui/Engine_UiDisplayOptions.cs", new[] { "\"display_aspect\"", "ResolutionChoices" }),
	};

	[TestCase]
	public void EveryLiveRowHasAListenerInTheGame()
	{
		foreach (Row row in Build(AllPages().ToList(), Defaults()).Where(row => row.Timing == SettingApplyTiming.Live))
		{
			string key = row.Spec.Key == "window_mode" ? "fullscreen" : row.Spec.Key;
			if (Refii.Game.GameWindow.RelevantWindowConfigKeys.Contains(key) ||
				Refii.Lighting.Engine_LevelLights.RelevantConfigKeys.Contains(key))
			{
				continue;
			}

			AssertThat(Listeners.ContainsKey(key)).OverrideFailureMessage($"{key} is Live with no listener").IsTrue();
			string source = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot", Listeners[key].File));
			foreach (string proof in Listeners[key].Proof)
			{
				AssertThat(source.Contains(proof, StringComparison.Ordinal)).OverrideFailureMessage($"{key}: {proof}").IsTrue();
			}
		}
	}

	[TestCase]
	public void EveryRowIsInOurWordsInEveryCulture()
	{
		foreach (string culture in Engine_OwnWords.Cultures)
		{
			foreach (RowSpec spec in AllPages())
			{
				foreach (string key in new[] { spec.LabelKey, spec.DescriptionKey })
				{
					AssertThat(Engine_OwnWords.Shared.Get(key, culture) is { Length: > 0 })
						.OverrideFailureMessage($"{key} has no {culture} line").IsTrue();
				}
			}

			foreach (string key in new[]
			{
				"REFII_GRAPHICS", "REFII_UPSCALING", "REFII_SETTINGS", "REFII_SET_NOTE_RESTART", "REFII_SET_NOTE_NEXT_LEVEL",
				"REFII_SET_KEEP_BODY", "REFII_SET_KEEP", "REFII_SET_REVERT", "REFII_CONTROLS_KEY_PERF_OVERLAY",
				"REFII_CAMERA", "REFII_ACCESSIBILITY",
			})
			{
				AssertThat(Engine_OwnWords.Shared.Get(key, culture)).OverrideFailureMessage($"{key} {culture}").IsNotNull();
			}

			AssertThat(Engine_OwnWords.Shared.Get("REFII_SET_KEEP_BODY", culture)!).Contains("{0}");
		}

		// Every caption a row can show: a word of ours or a label with no word in it ("4x", "FXAA").
		foreach (Row row in Build(AllPages().ToList(), Defaults()))
		{
			foreach (Choice choice in row.Choices)
			{
				AssertThat(choice.Caption.StartsWith(Engine_OwnWords.KeyPrefix, StringComparison.Ordinal))
					.OverrideFailureMessage($"{row.Spec.Key}={choice.Value} shows {choice.Caption}").IsFalse();
			}
		}
	}

	[TestCase]
	public void TheGraphicsPageOpensFromBothTitles()
	{
		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiGraphicsOptions.OpenCommand)).IsSame(Engine_UiGraphicsOptions.Page);
		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiDisplayOptions.OpenCommand)).IsSame(Engine_UiDisplayOptions.Page);
		string fable2 = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable2/ui/Fable2UiTemplates.cs"));
		AssertThat(fable2).Contains("Engine_UiGraphicsOptions.OpenCommand");
		string hub = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable3/Fable3SettingsHub.cs"));
		AssertThat(hub).Contains("Engine_UiGraphicsOptions.Shown()");
	}

	/// <summary>The graphics rows are three pages of a readable length: every row on one of them, once.</summary>
	[TestCase]
	public void TheGraphicsRowsAreThreePages()
	{
		IReadOnlyList<RowSpec>[] pages =
		{
			Engine_UiGraphicsOptions.MainRows(), Engine_UiGraphicsOptions.UpscalingRows(), Engine_UiGraphicsOptions.RayTracingRows(),
		};
		foreach (IReadOnlyList<RowSpec> page in pages)
		{
			AssertThat(page.Count).IsBetween(1, 15);
		}

		string[] all = Engine_UiGraphicsOptions.PageRows().Select(row => row.Key).ToArray();
		AssertThat(all.Length).IsEqual(pages.Sum(page => page.Count));
		AssertThat(all.Distinct().Count()).IsEqual(all.Length);
		AssertThat(pages[0][0].Key).IsEqual(Refii.Launcher.Core.GraphicsPresets.Key);
		AssertThat(pages[2][0].Key).IsEqual(Refii.Core.Engine_Rtx.PresetKey);

		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiGraphicsOptions.UpscalingCommand)).IsSame(Engine_UiGraphicsOptions.Upscaling);
		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiGraphicsOptions.RayTracingCommand)).IsSame(Engine_UiGraphicsOptions.RayTracing);
		string fable2 = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable2/ui/Fable2UiTemplates.cs"));
		AssertThat(fable2).Contains("Engine_UiGraphicsOptions.UpscalingCommand");
		AssertThat(fable2).Contains("Engine_UiGraphicsOptions.RayTracingCommand");
	}

	/// <summary>An engine that cannot trace rays has no ray tracing page to open: no menu lists it.</summary>
	[TestCase]
	public void AMenuListsOnlyThePagesThatHaveRows()
	{
		AssertThat(VisibleSpecs(Engine_UiGraphicsOptions.RayTracingRows(), Phone, Refii.Core.Engine_Title.Fable2).Count).IsEqual(0);
		foreach ((Engine_UiGraphicsOptions page, string command) in Engine_UiGraphicsOptions.Shown())
		{
			AssertThat(page.Count).IsGreater(0);
			AssertThat(Engine_UiHostOptionsPage.For(command)).IsSame(page);
		}

		AssertThat(Engine_UiGraphicsOptions.Shown().Any(one => one.Page == Engine_UiGraphicsOptions.RayTracing))
			.IsEqual(Engine_UiGraphicsOptions.RayTracing.Count > 0);
	}

	/// <summary>The Gameplay page (9B-6a) opens from Fable 2's Options, with its three rows.</summary>
	[TestCase]
	public void TheGameplayPageOpensFromFableTwo()
	{
		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiGameplayOptions.OpenCommand)).IsSame(Engine_UiGameplayOptions.Page);
		string fable2 = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable2/ui/Fable2UiTemplates.cs"));
		AssertThat(fable2).Contains("Engine_UiGameplayOptions.OpenCommand");
		AssertThat(string.Join(",", Engine_UiGameplayOptions.PageRows().Select(row => row.Key)))
			.IsEqual("pause_on_focus_loss,screenshot_hide_hud,achievement_toast_mode,auto_repair_properties,coop_text_chat");
	}

	/// <summary>The Camera and Accessibility pages (9B-2a) open from Fable 2's Options. Fable 3's
	/// menu entries are its own title's work and are not added here.</summary>
	[TestCase]
	public void TheCameraAndAccessibilityPagesOpenFromFableTwo()
	{
		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiCameraOptions.OpenCommand)).IsSame(Engine_UiCameraOptions.Page);
		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiAccessibilityOptions.OpenCommand)).IsSame(Engine_UiAccessibilityOptions.Page);
		string fable2 = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable2/ui/Fable2UiTemplates.cs"));
		AssertThat(fable2).Contains("Engine_UiCameraOptions.OpenCommand");
		AssertThat(fable2).Contains("Engine_UiAccessibilityOptions.OpenCommand");
		AssertThat(Engine_UiCameraOptions.PageRows().Count).IsEqual(3);
		AssertThat(Engine_UiAccessibilityOptions.PageRows().Count).IsEqual(12);
	}

	[TestCase]
	public void TheAudioOutputPageOpensFromFableTwosAudioFold()
	{
		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiAudioOptions.OpenCommand)).IsSame(Engine_UiAudioOptions.Page);
		string fable2 = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable2/ui/Fable2UiTemplates.cs"));
		AssertThat(fable2).Contains("Engine_UiAudioOptions.OpenCommand");
		AssertThat(fable2).Contains("Name = \"AudioSettings\"");
		AssertThat(Engine_UiAudioOptions.PageRows().Count).IsEqual(6);
	}

	[TestCase]
	public void TheControllerPageOpensFromFableTwo()
	{
		AssertThat(Engine_UiHostOptionsPage.For(Engine_UiControllerOptions.OpenCommand)).IsSame(Engine_UiControllerOptions.Page);
		string fable2 = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable2/ui/Fable2UiTemplates.cs"));
		AssertThat(fable2).Contains("Engine_UiControllerOptions.OpenCommand");
		AssertThat(Engine_UiControllerOptions.PageRows().Count).IsEqual(7);
	}
}
