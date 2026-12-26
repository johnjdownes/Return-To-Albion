using System;
using System.Collections.Generic;
using System.Globalization;
using Refii.Launcher.Core;
using Refii.Text;

namespace Refii.Ui;

/// <summary>
/// THE DISPLAY ROWS IN GAME — the launcher's own Display settings, ONE PAGE FOR EVERY TITLE
/// (9B-1a AAA-25), built on <see cref="Engine_UiSettingsPage"/>: the window mode (the launcher's
/// composite of <c>fullscreen</c> and <c>borderless</c>), the monitor, the aspect ratio, the
/// resolution (the launcher's sizes for the aspect the page holds, <see cref="RuntimeSettingsModel.OptionsFor"/>),
/// vertical sync, the frame rate limit, the low latency mode (<see cref="Refii.Core.Engine_LowLatency"/>,
/// Ultra offered only where <see cref="Refii.Core.Engine_LowLatency.ModesFor"/> offers it), the
/// background frame rate limit, the FPS counter, and the performance overlay's layout and corner
/// (<see cref="Refii.Game.GamePerfOverlay"/>, AAA-30). A commit writes them and the open window takes them at
/// once (<see cref="Refii.Game.GameWindow.ApplyDisplaySettings"/>); a change of window mode, monitor,
/// aspect or resolution asks "Keep these changes?" for 15 s. Fable 2 shows the page under Options ›
/// Video; Fable 3 inlines its rows on its Game Settings' Display tab (the PC layout) and lists it in
/// its settings hub. A row a platform cannot use (a window on a phone) is not shown.
/// </summary>
public sealed class Engine_UiDisplayOptions : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:display";

	public static Engine_UiDisplayOptions Page { get; } = new();

	private Engine_UiDisplayOptions()
		: base("Display", "REFII_DISPLAY", PageRows())
	{
	}

	/// <summary>The video memory line shows under each row (9B-1b AAA-26).</summary>
	protected override bool ShowsVram => true;

	/// <summary>The window modes, as the launcher's composite names them.</summary>
	public static readonly string[] WindowModes = { "windowed", "borderless", "fullscreen" };

	/// <summary>The low latency modes, in the order the row steps through them, and their captions' keys.</summary>
	public static readonly (string Value, string CaptionKey)[] LowLatencyModes =
	{
		(Refii.Core.Engine_LowLatency.Standard, "REFII_DISPLAY_LATENCY_STANDARD"),
		(Refii.Core.Engine_LowLatency.Low, "REFII_DISPLAY_LATENCY_LOW"),
		(Refii.Core.Engine_LowLatency.Ultra, "REFII_DISPLAY_LATENCY_ULTRA"),
	};

	/// <summary>The frame limits the row steps through after Uncapped; the monitor's refresh rate joins them.</summary>
	public static readonly IReadOnlyList<int> FrameLimitSteps = new[] { 30, 40, 45, 50, 60, 72, 75, 90, 100, 120, 144, 165, 240 };

	/// <summary>The background frame limits after Uncapped: low ones too, where the point is to save power.</summary>
	public static readonly IReadOnlyList<int> BackgroundFrameLimitSteps = new[] { 5, 10, 15, 20, 30, 40, 45, 50, 60, 90, 120 };

	/// <summary>How long a read of the monitor's refresh rate is kept: the list level's preview rebuilds the rows every frame.</summary>
	private const ulong RefreshRateKeptMs = 5000;

	private static int _refreshRate;
	private static bool _refreshRateRead;
	private static ulong _refreshRateAt;

	/// <summary>The refresh rate of the window's monitor in Hz, -1 where the system states none; 0 where it cannot ask (a test host).</summary>
	public static Func<int> RefreshRate { get; set; } = () =>
	{
		if (Refii.Core.Engine_AppRoot.IsTestHost)
		{
			return 0;
		}

		ulong now = Godot.Time.GetTicksMsec();
		if (!_refreshRateRead || now - _refreshRateAt > RefreshRateKeptMs)
		{
			_refreshRate = (int)Math.Round(Godot.DisplayServer.ScreenGetRefreshRate(Godot.DisplayServer.WindowGetCurrentScreen()));
			_refreshRateAt = now;
			_refreshRateRead = true;
		}

		return _refreshRate;
	};

	/// <summary>The key of a row's explanation (<see cref="Engine_UiHostOptionsPage.Description"/>), by the setting it stores.</summary>
	public static string DescriptionKey(string settingKey) => settingKey switch
	{
		"window_mode" => "REFII_DISPLAY_WINDOW_MODE_DESC",
		"display_resolution" => "REFII_DISPLAY_RESOLUTION_DESC",
		"vsync_mode" => "REFII_DISPLAY_VSYNC_DESC",
		"max_fps" => "REFII_DISPLAY_FRAME_LIMIT_DESC",
		Refii.Core.Engine_LowLatency.Key => Refii.Launcher.Core.SettingMetadata.HasReflex
			? "REFII_DISPLAY_LOW_LATENCY_REFLEX_DESC" : "REFII_DISPLAY_LOW_LATENCY_DESC",
		_ => "REFII_SET_" + Token(settingKey) + "_DESC",
	};

	/// <summary>How many monitors the window can go to; 1 where it cannot ask (a test host).</summary>
	public static Func<int> ScreenCount { get; set; } = () =>
		Refii.Core.Engine_AppRoot.IsTestHost ? 1 : Math.Max(1, Godot.DisplayServer.GetScreenCount());

	/// <summary>The page's rows, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => new[]
	{
		new RowSpec("window_mode", "REFII_DISPLAY_WINDOW_MODE", DescriptionKey("window_mode"))
		{
			DefinitionKey = "fullscreen",
			Revertable = true,
			Writes = new[] { "fullscreen", "borderless" },
			Stored = values => On(values, "fullscreen") ? "fullscreen" : On(values, "borderless") ? "borderless" : "windowed",
			Write = (mode, values) =>
			{
				values["fullscreen"] = mode == "fullscreen" ? "true" : "false";
				values["borderless"] = mode == "borderless" ? "true" : "false";
			},
			Choices = _ => new[]
			{
				new Choice("windowed", Engine_OwnWords.Say("REFII_DISPLAY_WINDOWED")),
				new Choice("borderless", Engine_OwnWords.Say("REFII_DISPLAY_BORDERLESS")),
				new Choice("fullscreen", Engine_OwnWords.Say("REFII_DISPLAY_FULLSCREEN")),
			},
		},
		new RowSpec("monitor", "REFII_SET_MONITOR", DescriptionKey("monitor"))
		{
			Revertable = true,
			Choices = _ => MonitorChoices(ScreenCount()),
		},
		new RowSpec("display_aspect", "REFII_SET_DISPLAY_ASPECT", DescriptionKey("display_aspect"))
		{
			Revertable = true,
		},
		new RowSpec("display_resolution", "REFII_DISPLAY_RESOLUTION", DescriptionKey("display_resolution"))
		{
			Revertable = true,
			Choices = context => ResolutionChoices(context),
		},
		new RowSpec("vsync_mode", "REFII_DISPLAY_VSYNC", DescriptionKey("vsync_mode"))
		{
			Stored = values => Value(values, "vsync_mode", "mailbox").ToLowerInvariant(),
			Choices = context => VsyncChoices(),
		},
		new RowSpec("max_fps", "REFII_DISPLAY_FRAME_LIMIT", DescriptionKey("max_fps"))
		{
			Choices = _ => FrameLimits(FrameLimitSteps, RefreshRate()),
		},
		new RowSpec(Refii.Core.Engine_LowLatency.Key, "REFII_DISPLAY_LOW_LATENCY", DescriptionKey(Refii.Core.Engine_LowLatency.Key))
		{
			// Normalised: a hand-edited value the launcher would read as Standard shows as Standard,
			// and a saved Ultra on a phone, which offers none, as Low.
			Stored = values => Refii.Core.Engine_LowLatency.Normalize(
				Value(values, Refii.Core.Engine_LowLatency.Key, Refii.Core.Engine_LowLatency.Standard),
				Refii.Core.Engine_Platform.IsMobileOs),
			Choices = _ => LowLatencyChoices(Refii.Core.Engine_Platform.IsMobileOs),
		},
		new RowSpec("unfocused_max_fps", "REFII_SET_UNFOCUSED_MAX_FPS", DescriptionKey("unfocused_max_fps"))
		{
			Choices = _ => FrameLimits(BackgroundFrameLimitSteps, 0),
		},
		new RowSpec("fps_counter", "REFII_SET_FPS_COUNTER", DescriptionKey("fps_counter")),
		new RowSpec(Refii.Game.GamePerfOverlay.ModeKey, "REFII_SET_PERF_OVERLAY_MODE", DescriptionKey(Refii.Game.GamePerfOverlay.ModeKey)),
		new RowSpec(Refii.Game.GamePerfOverlay.CornerKey, "REFII_SET_PERF_OVERLAY_CORNER", DescriptionKey(Refii.Game.GamePerfOverlay.CornerKey)),
		new RowSpec(Refii.Core.Engine_Handheld.BatteryBadgeKey, "REFII_SET_HANDHELD_BATTERY_BADGE",
			DescriptionKey(Refii.Core.Engine_Handheld.BatteryBadgeKey)),
	};

	/// <summary>The low latency modes a platform offers, in our words (<see cref="Refii.Core.Engine_LowLatency.ModesFor"/>).</summary>
	public static List<Choice> LowLatencyChoices(bool mobileOs)
	{
		var choices = new List<Choice>();
		string[] offered = Refii.Core.Engine_LowLatency.ModesFor(mobileOs);
		foreach ((string value, string captionKey) in LowLatencyModes)
		{
			if (Array.IndexOf(offered, value) >= 0)
			{
				choices.Add(new Choice(value, Engine_OwnWords.Say(captionKey)));
			}
		}

		return choices;
	}

	/// <summary>
	/// Uncapped (stored 0), then <paramref name="steps"/> ascending, with <paramref name="refreshHz"/> put in
	/// its place when it is a believable monitor rate (20..1000) the steps lack.
	/// </summary>
	public static List<Choice> FrameLimits(IReadOnlyList<int> steps, int refreshHz)
	{
		var rates = new List<int>(steps);
		if (refreshHz is >= 20 and <= 1000 && !rates.Contains(refreshHz))
		{
			rates.Add(refreshHz);
			rates.Sort();
		}

		var limits = new List<Choice>(rates.Count + 1) { new("0", Engine_OwnWords.Say("REFII_DISPLAY_UNCAPPED")) };
		foreach (int fps in rates)
		{
			string value = fps.ToString(CultureInfo.InvariantCulture);
			limits.Add(new Choice(value, value + " FPS"));
		}

		return limits;
	}

	/// <summary>Monitors 1 to <paramref name="count"/> (stored from 0).</summary>
	public static List<Choice> MonitorChoices(int count)
	{
		var monitors = new List<Choice>();
		for (int index = 0; index < Math.Max(1, count); ++index)
		{
			monitors.Add(new Choice(index.ToString(CultureInfo.InvariantCulture), (index + 1).ToString(CultureInfo.InvariantCulture)));
		}

		return monitors;
	}

	/// <summary>The launcher's sizes for the aspect the page holds now (its pending value, else the stored one).</summary>
	public static List<Choice> ResolutionChoices(Context context)
	{
		var values = new Dictionary<string, string>(context.Values, StringComparer.Ordinal);
		foreach (string key in new[] { "display_aspect", "monitor" })
		{
			if (context.Pending.TryGetValue(key, out string? pending))
			{
				values[key] = pending;
			}
		}

		var resolutions = new List<Choice>();
		if (RuntimeCVarSet.TryGet("display_resolution", out RuntimeCVarDefinition? resolution))
		{
			foreach (RuntimeCVarOption option in RuntimeSettingsModel.OptionsFor(resolution, values))
			{
				resolutions.Add(new Choice(option.Value,
					option.Value == "native" ? Engine_OwnWords.Say("REFII_DISPLAY_MATCH_WINDOW") : option.Label));
			}
		}

		return resolutions;
	}

	/// <summary>The launcher's vsync modes in our words.</summary>
	public static List<Choice> VsyncChoices()
	{
		var vsyncs = new List<Choice>();
		if (RuntimeCVarSet.TryGet("vsync_mode", out RuntimeCVarDefinition? vsync))
		{
			foreach (RuntimeCVarOption option in RuntimeSettingsModel.ParseAllowedValues(vsync.AllowedValues))
			{
				vsyncs.Add(new Choice(option.Value.ToLowerInvariant(), option.Value.ToLowerInvariant() switch
				{
					"mailbox" => Engine_OwnWords.Say("REFII_DISPLAY_VSYNC_MAILBOX"),
					"on" => Engine_OwnWords.Say("REFII_DISPLAY_ON"),
					"adaptive" => Engine_OwnWords.Say("REFII_DISPLAY_VSYNC_ADAPTIVE"),
					"off" => Engine_OwnWords.Say("REFII_DISPLAY_OFF"),
					_ => option.Label,
				}));
			}
		}

		return vsyncs;
	}

	private static string Value(IReadOnlyDictionary<string, string> values, string key, string fallback) =>
		values.TryGetValue(key, out string? v) && v.Trim().Trim('"').Length > 0 ? v.Trim().Trim('"') : fallback;

	private static bool On(IReadOnlyDictionary<string, string> values, string key) =>
		RuntimeConfig.NormalizeBoolValue(Value(values, key, "false")) == "true";

	/// <summary>The window takes the saved Display settings at once: its shape as well as what the config listener re-reads.</summary>
	protected override void AfterSave(IReadOnlyDictionary<string, string> saved) =>
		Refii.Game.GameWindow.ApplyDisplaySettings();
}
