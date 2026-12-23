using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Core;

/// <summary>
/// WHAT THE PATCHED ENGINE ADDS: NVIDIA DLSS, DLSS Frame Generation and ray-traced sun shadows
/// (<c>tools/windows/godot-patches</c>). Stock Godot has none of them, and most graphics cards have only some,
/// so everything here answers "no" by itself: DLSS becomes FSR 2.2, no frames are generated, and the sun keeps
/// its shadow maps. All three are off by default.
/// </summary>
/// <remarks>
/// The engine reads two switches before any of our code runs (<see cref="LaunchSettings"/>), so turning one of
/// these on in a game that started without it waits for the next launch (<see cref="WaitsForLaunch"/>). While
/// they are off, the engine does not open NVIDIA's files.
/// </remarks>
public static class Engine_Rtx
{
	/// <summary>The <c>render_scaler</c> value for NVIDIA DLSS.</summary>
	public const string DlssScaler = "dlss";

	/// <summary>
	/// <c>Viewport.SCALING_3D_MODE_DLSS</c>, which the official C# bindings do not have. A stock engine rejects
	/// it, so it is only set while <see cref="DlssAvailable"/>.
	/// </summary>
	public const Viewport.Scaling3DModeEnum DlssMode = (Viewport.Scaling3DModeEnum)6;

	/// <summary>The refii.toml key: <c>off</c>, <c>2x</c>, <c>3x</c> or <c>4x</c>, DLSS Frame Generation.</summary>
	public const string FrameGenerationKey = "frame_generation";

	/// <summary>The refii.toml key: <c>off</c>, <c>low</c>, <c>medium</c> or <c>high</c>, the sun's shadow by tracing rays.</summary>
	public const string SunShadowsKey = "ray_traced_sun_shadows";

	/// <summary>The canvas layer the game's interface starts at; generated frames leave it and everything above it still.</summary>
	public const int HudLayer = 5;

	/// <summary>Above every canvas layer there is: no picture from before the interface is taken.</summary>
	public const int NoHudLayer = 100_000;

	private const string SunShadowSettings = "rendering/lights_and_shadows/directional_shadow/ray_traced/";

	private static readonly Lazy<GodotObject?> Streamline = new(FindStreamline);

	private static int _generated;
	private static bool _paused;
	private static int _hudLayer = -1;
	private static int _sunShadows = -1;
	private const ulong ReportEveryMsec = 2000;

	private static bool _dlssAsked;
	private static int _framesAsked;
	private static bool _hdrOutput;
	private static ulong _reportedAt;
	private static string _reported = string.Empty;

	/// <summary>Whether this is the patched Windows engine, whatever the graphics card can do.</summary>
	public static bool EngineBuilt => Streamline.Value is not null;

	/// <summary>Whether the engine is upscaling with DLSS when asked: the switch was on at launch and the card can.</summary>
	public static bool DlssAvailable => Streamline.Value is { } engine && engine.Call(Names.IsDlssAvailable).AsBool();

	/// <summary>The most frames the card puts between two drawn ones: 0 without frame generation, 3 for 4x.</summary>
	public static int GeneratedFramesMax => Streamline.Value is { } engine ? engine.Call(Names.GetFrameGenerationMax).AsInt32() : 0;

	/// <summary>The frames asked for between two drawn ones now, 0 when none.</summary>
	public static int GeneratedFrames => _generated;

	/// <summary>
	/// Every frame shown since the start, generated ones too, or 0 where the engine does not count them
	/// (<see cref="GeneratedFrames"/> is 0 then).
	/// </summary>
	public static ulong DisplayedFrames => Streamline.Value is { } engine ? engine.Call(Names.GetDisplayedFrames).AsUInt64() : 0UL;

	/// <summary>The <c>frame_generation</c> value as frames between two drawn ones: 0 for off and anything unknown. Pure.</summary>
	public static int ParseGeneratedFrames(string? value) => Token(value) switch
	{
		"2x" => 1,
		"3x" => 2,
		"4x" => 3,
		_ => 0,
	};

	/// <summary>The <c>ray_traced_sun_shadows</c> value as the engine's quality: 0 is the shadow maps. Pure.</summary>
	public static int ParseSunShadows(string? value) => Token(value) switch
	{
		"low" => 1,
		"medium" => 2,
		"high" => 3,
		_ => 0,
	};

	/// <summary>Whether <paramref name="key"/> at <paramref name="value"/> needs a switch the engine reads at launch. Pure.</summary>
	public static bool NeedsLaunchSwitch(string key, string? value) => key switch
	{
		"render_scaler" => Token(value) == DlssScaler,
		FrameGenerationKey => ParseGeneratedFrames(value) > 0,
		SunShadowsKey => ParseSunShadows(value) > 0,
		_ => false,
	};

	/// <summary>
	/// Whether <paramref name="key"/> at <paramref name="value"/> only starts at the next launch: it needs a
	/// switch this process started without. The launcher has no game running, so there it is always so. Never on an
	/// engine without these features, where no launch starts them.
	/// </summary>
	public static bool WaitsForLaunch(string key, string? value) =>
		NeedsLaunchSwitch(key, value) &&
		(Launcher.Core.SettingMetadata.ActiveCapabilities & Launcher.Core.SettingCapabilities.RtxEngine) != 0 &&
		!(key == SunShadowsKey ? SunShadowsStarted : StreamlineStarted);

	/// <summary>
	/// The engine's launch switches for <paramref name="config"/>, as lines of the <c>[rendering]</c> section, or
	/// nothing when none of the three is on. A stock engine ignores them. Pure.
	/// </summary>
	public static string LaunchSettings(IReadOnlyDictionary<string, string> config, bool classicLighting)
	{
		string lines = string.Empty;
		if (NeedsLaunchSwitch("render_scaler", Engine_RefiiConfig.String(config, "render_scaler", string.Empty)) ||
			NeedsLaunchSwitch(FrameGenerationKey, Engine_RefiiConfig.String(config, FrameGenerationKey, string.Empty)))
		{
			lines += "streamline/enabled=true\n";
		}

		int sun = ParseSunShadows(Engine_RefiiConfig.String(config, SunShadowsKey, string.Empty));
		if (sun > 0 && !classicLighting)
		{
			lines += "lights_and_shadows/directional_shadow/ray_traced/enabled=true\n" +
				$"lights_and_shadows/directional_shadow/ray_traced/quality={sun}\n";
		}

		return lines;
	}

	/// <summary>
	/// Whether frames are generated between drawn ones: only while the world is on screen at its own quality and one
	/// camera draws the whole window. Menus stand still, loading screens and videos have no motion to follow, and a
	/// split screen has two cameras. Pure.
	/// </summary>
	public static bool GeneratesNow(int frames, bool worldShown, bool menuUp, bool splitScreen) =>
		frames > 0 && worldShown && !menuUp && !splitScreen;

	/// <summary>
	/// The settings, taken by the engine, and one log line that says what became of them.
	/// </summary>
	/// <param name="dlssAsked">Whether the player chose DLSS, whether or not the card can do it.</param>
	/// <param name="framesAsked">The generated frames the player chose.</param>
	/// <param name="frames">The generated frames of those that are possible here (<c>GameWindowSettings.ForEngine</c>).</param>
	/// <param name="hdrOutput">Whether HDR output is on, which frame generation does not work with.</param>
	/// <param name="sunShadows">The sun's shadow quality. Classic lighting always keeps its own shadow maps.</param>
	/// <param name="classicLighting">Whether the Classic lighting is on.</param>
	public static void Apply(
		bool dlssAsked, int framesAsked, int frames, bool hdrOutput, int sunShadows, bool classicLighting)
	{
		if (Streamline.Value is not { } engine)
		{
			return;
		}

		if (frames != _generated)
		{
			_generated = frames;
			engine.Call(Names.SetGeneratedFrames, frames);
		}

		int quality = classicLighting ? 0 : sunShadows;
		if (quality != _sunShadows)
		{
			_sunShadows = quality;
			ProjectSettings.SetSetting(SunShadowSettings + "quality", quality);
		}

		_dlssAsked = dlssAsked;
		_framesAsked = framesAsked;
		_hdrOutput = hdrOutput;
		Report(engine);
	}

	/// <summary>
	/// The log line: for each feature asked for, what it does now or why it does nothing. Pure.
	/// </summary>
	internal static string Describe(
		bool dlssAsked, string dlssStatus, int framesAsked, int frames, bool hdrOutput, string framesStatus,
		int sunShadows, string sunStatus)
	{
		string generation = framesAsked == 0 ? "off"
			: hdrOutput ? $"{framesAsked + 1}x asked, off: it does not work with HDR output"
			: frames == framesAsked ? $"{frames + 1}x, {framesStatus}"
			: frames == 0 ? $"{framesAsked + 1}x asked, {framesStatus}"
			: $"{framesAsked + 1}x asked, {frames + 1}x is the most this card does, {framesStatus}";
		return $"[rtx] DLSS {(dlssAsked ? dlssStatus : "not chosen")}; frame generation {generation}; " +
			$"ray-traced sun shadows {(sunShadows == 0 ? "off" : $"{sunShadows}, {sunStatus}")}";
	}

	/// <summary>Logs <see cref="Describe"/> when it says something new.</summary>
	private static void Report(GodotObject engine)
	{
		_reportedAt = Time.GetTicksMsec();
		string line = Describe(
			_dlssAsked, engine.Call(Names.GetStatus).AsString(),
			_framesAsked, _generated, _hdrOutput, engine.Call(Names.GetFrameGenerationStatus).AsString(),
			_sunShadows, SunShadowStatus);
		if (line != _reported)
		{
			_reported = line;
			GD.Print(line);
		}
	}

	/// <summary>
	/// Main thread, each frame: pauses and resumes frame generation (<see cref="GeneratesNow"/>). With
	/// <paramref name="filtered"/>, an effect covers the interface too (the colour-blind filter), so the picture from
	/// before the interface would not match the finished one and is not used. Calls the engine only on a change, but
	/// for the log line, whose reasons can change while the game runs: that is looked at every two seconds, and only
	/// while DLSS or frame generation is chosen.
	/// </summary>
	public static void Follow(bool worldShown, bool menuUp, bool splitScreen, bool filtered)
	{
		if ((!_dlssAsked && _framesAsked == 0) || Streamline.Value is not { } engine)
		{
			return;
		}

		if (Time.GetTicksMsec() - _reportedAt >= ReportEveryMsec)
		{
			Report(engine);
		}

		if (_generated == 0)
		{
			return;
		}

		bool paused = !GeneratesNow(_generated, worldShown, menuUp, splitScreen);
		if (paused != _paused)
		{
			_paused = paused;
			engine.Call(Names.SetPaused, paused);
		}

		int layer = filtered ? NoHudLayer : HudLayer;
		if (layer != _hudLayer)
		{
			_hudLayer = layer;
			engine.Call(Names.SetHudLayer, layer);
		}
	}

	/// <summary>Whether V-Sync has to be off for frame generation: frames are asked for and the driver cannot do both.</summary>
	public static bool NeedsVsyncOff => _generated > 0 && Streamline.Value is { } engine && !engine.Call(Names.IsVsyncSupported).AsBool();

	/// <summary>
	/// The picture in <paramref name="view"/> does not continue its last one (a camera cut, a view that starts
	/// drawing again): DLSS and frame generation start over instead of blending the two. Nothing on a stock engine.
	/// </summary>
	public static void DropPictureHistory(Viewport view)
	{
		if (EngineBuilt && (view.Scaling3DMode == DlssMode || _generated > 0))
		{
			RenderingServer.Singleton.Call(Names.DropHistory, view.GetViewportRid());
		}
	}

	/// <summary>A scaling mode by name, for logs: the bindings print DLSS as a number.</summary>
	public static string ModeName(Viewport.Scaling3DModeEnum mode) => mode == DlssMode ? "Dlss" : mode.ToString();

	private static bool StreamlineStarted => Streamline.Value is { } engine && engine.Call(Names.GetStatus).AsString() != "off";

	private static bool SunShadowsStarted => EngineBuilt && ProjectSettings.GetSetting(SunShadowSettings + "enabled", false).AsBool();

	private static string SunShadowStatus => ProjectSettings.GetSetting(SunShadowSettings + "status", "off").AsString();

	private static string Token(string? value) => (value ?? string.Empty).Trim().Trim('"').ToLowerInvariant();

	/// <summary>The engine's own object, which only the patched engine registers; it does its work on Windows alone.</summary>
	private static GodotObject? FindStreamline() =>
		!Engine_AppRoot.IsTestHost && OperatingSystem.IsWindows() && Engine.HasSingleton("Streamline")
			? Engine.GetSingleton("Streamline")
			: null;

	/// <summary>
	/// The engine's method names. A <see cref="StringName"/> needs a running engine, and the settings code asks this
	/// class questions without one, so they are only made once there is a method to call.
	/// </summary>
	private static class Names
	{
		public static readonly StringName IsDlssAvailable = "is_dlss_available";
		public static readonly StringName GetStatus = "get_status";
		public static readonly StringName GetFrameGenerationMax = "get_frame_generation_max";
		public static readonly StringName GetFrameGenerationStatus = "get_frame_generation_status";
		public static readonly StringName IsVsyncSupported = "is_frame_generation_vsync_supported";
		public static readonly StringName GetDisplayedFrames = "get_displayed_frames";
		public static readonly StringName SetGeneratedFrames = "set_generated_frames";
		public static readonly StringName SetPaused = "set_frame_generation_paused";
		public static readonly StringName SetHudLayer = "set_hud_layer";
		public static readonly StringName DropHistory = "viewport_drop_temporal_history";
	}
}
