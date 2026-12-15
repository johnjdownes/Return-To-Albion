using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GdUnit4;
using Godot;
using Refii.Core;
using Refii.Entities;
using Refii.Game;
using Refii.Launcher.Core;
using Refii.Level;
using Refii.Models;
using Refii.Save;
using Refii.Titles.Fable2;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>
/// Regression tests for the follow-up audit fixes across config caching, in-game/launcher UI,
/// gameplay state machines, exit cleanup, and lossless interop/shader optimizations.
/// </summary>
[TestSuite]
public sealed class AuditFollowupFixesTests
{
	private sealed class DynamicAspectHostPage : Engine_UiHostOptionsPage
	{
		private int _aspect;

		public override string Name => "DynamicAspectTest";
		public override string Title => "Dynamic aspect test";
		public override int Count => 3;
		public override string RowTitle(int row) => $"row{row}";
		public override int Choices(int row) => row switch
		{
			0 => 2,
			1 => _aspect == 0 ? 5 : 2,
			_ => 2,
		};
		public override string Caption(int row, int index) => $"{row}:{index}";
		public override int[] Read() => new[] { 0, 0, -1 };
		public override void Changed(int row, int index)
		{
			if (row == 0)
			{
				_aspect = index;
			}
		}
	}

	[TestCase]
	public void NotifySavedClearsStatThrottleDropsRemovedOverridesAndNotifiesListeners()
	{
		const string testKey = "volumetric_fog";
		string path = Engine_RefiiConfig.ResolvePath();
		AssertThat(path.Length).IsGreater(0);

		var heard = new List<(string Key, string Value)>();
		void Listen(string key, string value)
		{
			if (string.Equals(key, testKey, StringComparison.OrdinalIgnoreCase))
			{
				heard.Add((key, value));
			}
		}

		Engine_RefiiConfig.InvalidateCache();
		IReadOnlyDictionary<string, string> initial = Engine_RefiiConfig.Read(out _);
		IReadOnlyDictionary<string, string> throttled = Engine_RefiiConfig.Read(out _);
		AssertThat(ReferenceEquals(initial, throttled)).IsTrue();

		string diskValue = Engine_RefiiConfig.Bool(initial, testKey, true) ? "true" : "false";
		string flipped = diskValue == "true" ? "false" : "true";

		Engine_RefiiConfig.OnConfigChanged += Listen;
		try
		{
			AssertThat(Engine_RefiiConfig.TrySetGodotCvar(testKey, flipped)).IsTrue();
			IReadOnlyDictionary<string, string> overridden = Engine_RefiiConfig.Read(out _);
			AssertThat(Engine_RefiiConfig.Bool(overridden, testKey, true) ? "true" : "false").IsEqual(flipped);

			heard.Clear();
			int genBefore = Engine_Switches.Generation;
			Engine_RefiiConfig.NotifySaved(
				new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
				new[] { testKey });

			AssertThat(Engine_Switches.Generation).IsNotEqual(genBefore);
			AssertThat(heard.Count).IsEqual(1);
			AssertThat(heard[0]).IsEqual((testKey, "true"));

			// Bypassed the 500 ms stat throttle immediately and removed the stale override.
			IReadOnlyDictionary<string, string> after = Engine_RefiiConfig.Read(out _);
			AssertThat(ReferenceEquals(initial, after)).IsFalse();
			AssertThat(ReferenceEquals(overridden, after)).IsFalse();
			AssertThat(Engine_RefiiConfig.Bool(after, testKey, true) ? "true" : "false").IsEqual(diskValue);
		}
		finally
		{
			Engine_RefiiConfig.NotifySaved(
				new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
				new[] { testKey });
			Engine_RefiiConfig.OnConfigChanged -= Listen;
		}
	}

	[TestCase]
	public void InGameSavePathsInvalidateCachedConfigAndControls()
	{
		string screenActions = RepoSourceHelper.ReadGodotFile("src/Engine/ui/Engine_UiScreenActions.cs");
		AssertThat(screenActions).Contains("Engine_RefiiConfig.NotifySaved(settings, remove);");

		string sticks = RepoSourceHelper.ReadGodotFile("src/Titles/Fable2/ui/Engine_UiControllerSticksOptions.cs");
		int saveIdx = sticks.IndexOf("_model.Save();", StringComparison.Ordinal);
		int notifyIdx = sticks.IndexOf("Engine_RefiiConfig.NotifySaved(values);", StringComparison.Ordinal);
		int rereadIdx = sticks.IndexOf("GameInput.RereadControlSettings();", StringComparison.Ordinal);
		AssertThat(saveIdx).IsGreater(0);
		AssertThat(notifyIdx).IsGreater(saveIdx);
		AssertThat(rereadIdx).IsGreater(notifyIdx);

		string devModel = RepoSourceHelper.ReadGodotFile("src/game/GameDevSettingsModel.cs");
		AssertThat(devModel).Contains("Engine_RefiiConfig.InvalidateCache();");
		AssertThat(devModel).NotContains("Engine_RefiiConfig.PollReload();");

		string texSettings = RepoSourceHelper.ReadGodotFile("src/Engine/tex/Engine_TexSettings.cs");
		AssertThat(texSettings).Contains("Engine_RefiiConfig.NotifySaved(set);");
	}

	[TestCase]
	public void HostOptionsAndSettingsPageReconcileDependentRowChoices()
	{
		Engine_UiOptionsPending.Leave();
		try
		{
			var page = new DynamicAspectHostPage();
			Engine_UiOptionsPending.EnterHost(page);

			// Move to row 1 and advance to its last choice (index 4 out of 5).
			Engine_UiOptionsPending.Track(Engine_UiScreenInput.Down);
			for (int i = 0; i < 4; i++)
			{
				Engine_UiOptionsPending.Track(Engine_UiScreenInput.Right);
			}
			AssertThat(Engine_UiOptionsPending.IndexOf(1)).IsEqual(4);

			// Switch row 0 to aspect 1: row 1 shrinks to 2 choices, so index clamps immediately to 1.
			Engine_UiOptionsPending.Track(Engine_UiScreenInput.Up);
			Engine_UiOptionsPending.Track(Engine_UiScreenInput.Right);
			AssertThat(Engine_UiOptionsPending.IndexOf(1)).IsEqual(1);
			AssertThat(Engine_UiOptionsPending.IndexOf(2)).IsEqual(-1);

			// Stepping left on row 1 moves cleanly 1 -> 0 instead of decrypting out-of-range indices.
			Engine_UiOptionsPending.Track(Engine_UiScreenInput.Down);
			Engine_UiOptionsPending.Track(Engine_UiScreenInput.Left);
			AssertThat(Engine_UiOptionsPending.IndexOf(1)).IsEqual(0);

			// Switch row 0 back to aspect 0: row 1 grows back to 5 choices and all 5 are reachable.
			Engine_UiOptionsPending.Track(Engine_UiScreenInput.Up);
			Engine_UiOptionsPending.Track(Engine_UiScreenInput.Left);
			Engine_UiOptionsPending.Track(Engine_UiScreenInput.Down);
			for (int i = 0; i < 4; i++)
			{
				Engine_UiOptionsPending.Track(Engine_UiScreenInput.Right);
			}
			AssertThat(Engine_UiOptionsPending.IndexOf(1)).IsEqual(4);
			AssertThat(Engine_UiOptionsPending.IndexOf(2)).IsEqual(-1);
		}
		finally
		{
			Engine_UiOptionsPending.Leave();
		}

		// Engine_UiSettingsPage preserves matching values across rebuilds and clamps missing ones.
		var specs = new[]
		{
			new Engine_UiSettingsPage.RowSpec("display_aspect", "REFII_SET_DISPLAY_ASPECT", "REFII_SET_DISPLAY_ASPECT_DESC")
			{
				Choices = _ => new[]
				{
					new Engine_UiSettingsPage.Choice("wide", "Wide"),
					new Engine_UiSettingsPage.Choice("tall", "Tall"),
				},
			},
			new Engine_UiSettingsPage.RowSpec("display_resolution", "REFII_DISPLAY_RESOLUTION", "REFII_DISPLAY_RESOLUTION_DESC")
			{
				Choices = ctx =>
				{
					bool tall = ctx.Pending.TryGetValue("display_aspect", out string? a)
						? a == "tall"
						: ctx.Values.TryGetValue("display_aspect", out string? sv) && sv == "tall";
					return tall
						? new[]
						{
							new Engine_UiSettingsPage.Choice("b", "B"),
							new Engine_UiSettingsPage.Choice("x", "X"),
						}
						: new[]
						{
							new Engine_UiSettingsPage.Choice("a", "A"),
							new Engine_UiSettingsPage.Choice("b", "B"),
							new Engine_UiSettingsPage.Choice("c", "C"),
							new Engine_UiSettingsPage.Choice("d", "D"),
						};
				},
			},
		};
		var settingsPage = new Engine_UiSettingsPage("TestDisplay", "REFII_DISPLAY", specs);
		int[] initial = settingsPage.Read();
		AssertThat(initial[1]).IsEqual(settingsPage.Choices(1) - 1);

		// Pick "b" (index 1 in wide), then switch aspect to tall where "b" moves to index 0.
		settingsPage.Changed(1, 1);
		settingsPage.Changed(0, 1);
		AssertThat(settingsPage.ReconcileIndex(1, 1)).IsEqual(0);
		AssertThat(settingsPage.ReconcileIndex(-1, -1)).IsEqual(-1);

		// When aspect changes back to wide and user picks "d" (index 3, missing from tall),
		// switching back to tall clamps out-of-range index 3 into 0..Choices(1)-1.
		settingsPage.Changed(0, 0);
		settingsPage.Changed(1, 3);
		settingsPage.Changed(0, 1);
		int clamped = settingsPage.ReconcileIndex(1, 3);
		AssertThat(clamped).IsEqual(settingsPage.Choices(1) - 1);
	}

	[TestCase]
	public void SavesManagerLocksHeroCardsAndResetsWorkingInFinally()
	{
		string manager = RepoSourceHelper.ReadGodotFile("src/launcher/saves/SavesPanel.Manager.cs");
		AssertThat(manager).Contains("catch (Exception exception)");
		AssertThat(manager).Contains("finally");
		AssertThat(manager).Contains("bool locked = gameRunning || _working;");
		AssertThat(manager).Contains("Editable = !locked");
		AssertThat(manager).Contains("Disabled = locked || slot.Header is null");
		AssertThat(manager).Contains("Disabled = locked || used >= title.SaveSlots");
		AssertThat(manager).Contains("if (_gameRunning || _working)");

		string panel = RepoSourceHelper.ReadGodotFile("src/launcher/saves/SavesPanel.cs");
		AssertThat(panel).Contains("bool locked = gameRunning || _working;");
		AssertThat(panel).Contains("Disabled = locked");
		AssertThat(panel).Contains("if (_gameRunning || _working)");
	}

	[TestCase]
	public void EntityStillReconcileScaleIsClampedAndWired()
	{
		AssertThat(GameEntities.ClampStillReconcileScale(-5)).IsEqual(1);
		AssertThat(GameEntities.ClampStillReconcileScale(0)).IsEqual(1);
		AssertThat(GameEntities.ClampStillReconcileScale(1)).IsEqual(1);
		AssertThat(GameEntities.ClampStillReconcileScale(4)).IsEqual(4);
		AssertThat(GameEntities.ClampStillReconcileScale(8)).IsEqual(8);
		AssertThat(GameEntities.ClampStillReconcileScale(99)).IsEqual(8);

		string entities = RepoSourceHelper.ReadGodotFile("src/game/GameEntities.cs");
		AssertThat(entities).Contains("case StillReconcileScaleKey:");
		AssertThat(entities).Contains("_stillReconcileScale = ClampStillReconcileScale(StillReconcileScale);");
		AssertThat(entities).Contains("int entityReconcileTicks = isStillScenery ? StillReconcileTicks : ReconcileTicks;");
		AssertThat(entities).Contains("bool dueReconcile = Due(entity.Address, stillForReconcile ? StillReconcileTicks : ReconcileTicks);");

		string diag = RepoSourceHelper.ReadGodotFile("src/game/GameEntities.Diagnostics.cs");
		AssertThat(diag).Contains("Due(entity.Address, StillReconcileTicks)");
	}

	[TestCase]
	public void QuickLoadTimesOutInPhaseLoading()
	{
		string src = RepoSourceHelper.ReadGodotFile("src/Titles/Fable2/game/Fable2QuickSave.cs");
		AssertThat(src).Contains("_machine.PressLoad(now);");

		// Explicit timestamp path.
		var machine = new Engine_QuickSave(new StubQuickSaveHost());
		machine.PressLoad(10.0);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Loading);
		machine.Tick(10.0 + Engine_QuickSave.LoadTimeoutSeconds - 1.0);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Loading);
		machine.Tick(10.0 + Engine_QuickSave.LoadTimeoutSeconds + 1.0);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);

		// Legacy zero-arg overload anchors on the first Tick.
		machine.PressLoad();
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Loading);
		machine.Tick(200.0);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Loading);
		machine.Tick(200.0 + Engine_QuickSave.LoadTimeoutSeconds + 1.0);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);
	}

	[TestCase]
	public void GoldenCockAndExitPathsCleanUpProperly()
	{
		string cock = RepoSourceHelper.ReadGodotFile("src/Titles/Fable2/game/GameGoldenCock.cs");
		int failIdx = cock.IndexOf("private void TransitionFailed", StringComparison.Ordinal);
		AssertThat(failIdx).IsGreater(0);
		string failBody = cock.Substring(failIdx, cock.IndexOf('}', failIdx) - failIdx);
		AssertThat(failBody).Contains("_attempted = false;");

		string window = RepoSourceHelper.ReadGodotFile("src/game/GameWindow.cs");
		int exitIdx = window.IndexOf("public override void _ExitTree()", StringComparison.Ordinal);
		AssertThat(exitIdx).IsGreater(0);
		string exitBody = window.Substring(exitIdx, 900);
		AssertThat(exitBody).Contains("GameInput.PlayerPadLost -= PauseIfIdleInWorld;");

		string input = RepoSourceHelper.ReadGodotFile("src/game/GameInput.cs");
		AssertThat(input).Contains("RetireMotion();");
		string motion = RepoSourceHelper.ReadGodotFile("src/game/GameInput.Motion.cs");
		AssertThat(motion).Contains("private static void RetireMotion()");
		AssertThat(motion).Contains("Input.SetJoyMotionSensorsEnabled(_gyroJoypad, false);");
		AssertThat(motion).Contains("Input.SetJoyLight(_lightJoypad, Engine_ControllerOptions.SystemLight);");
	}

	[TestCase]
	public void LosslessShaderAndInteropOptimizationsHoldContracts()
	{
		string waterRefl = RepoSourceHelper.ReadGodotFile("src/Engine/level/water/Engine_WaterReflection.cs");
		int reprojIdx = waterRefl.IndexOf("using Variant reprojVar = reproj;", StringComparison.Ordinal);
		int readersLoopIdx = waterRefl.IndexOf("for (int r = 0; r < chosenBody.Readers.Count; r++)", StringComparison.Ordinal);
		AssertThat(reprojIdx).IsGreater(0);
		AssertThat(readersLoopIdx).IsGreater(reprojIdx);
		AssertThat(waterRefl).Contains("reader.SetShaderParameter(reprojParam, reprojVar);");

		string weather = RepoSourceHelper.ReadGodotFile("src/Engine/level/environment/dynamic/Engine_DynamicSurfaceWeather.cs");
		AssertThat(weather).Contains("if (enabled && (!_hasPublished || _lastTime != time))");
		AssertThat(weather).Contains("if (!_hasPublished || _lastWeather != weather)");
		AssertThat(weather).Contains("_hasPublished = true;");

		string treeMotion = RepoSourceHelper.ReadGodotFile("src/Engine/material/Engine_TreeMotion.cs");
		AssertThat(treeMotion).Contains("_pendingRate = Vector2.Zero;");
		AssertThat(treeMotion).Contains("_pendingRate = rate;");
		int commitIdx = treeMotion.IndexOf("private static void Commit()", StringComparison.Ordinal);
		AssertThat(commitIdx).IsGreater(0);
		string commitBody = treeMotion.Substring(commitIdx, 350);
		AssertThat(commitBody).Contains("if (Enabled)");
		AssertThat(commitBody).Contains("Publish(_pendingRate);");

		string wind = RepoSourceHelper.ReadGodotFile("src/Engine/material/Engine_SceneWind.cs");
		AssertThat(wind).Contains("if (treeWind != _treeWind)");
		AssertThat(wind).Contains("if (treeClockVec != _treeClock)");

		string magic = RepoSourceHelper.ReadGodotFile("src/Engine/fx/Engine_RemasterMagicCircle.cs");
		AssertThat(Regex.IsMatch(magic, @"\.SetShaderParameter\s*\(\s*""")).IsFalse();

		string highlight = RepoSourceHelper.ReadGodotFile("src/Engine/entities/Engine_MobileHighlight.cs");
		AssertThat(Regex.IsMatch(highlight, @"\.SetShaderParameter\s*\(\s*""")).IsFalse();
		AssertThat(highlight).Contains("Engine_ArrayParam");
		AssertThat(highlight).Contains("public override void _ExitTree()");
		AssertThat(highlight).Contains("_coloursParam.Dispose();");
		AssertThat(highlight).Contains("_rectsParam.Dispose();");
	}

	private sealed class StubQuickSaveHost : IQuickSaveHost
	{
		public bool InPlay => true;
		public bool InCoop => false;
		public bool InCutscene => false;
		public long SnapshotTime(string key) => 1_700_000_000;
		public bool AskCanSave() => true;
		public void SaveGame() { }
		public bool TakeSnapshot(string key) => true;
		public bool LoadSnapshot(string key) => true;
		public void Notice(string wordKey, string? argument = null) { }
	}
}
