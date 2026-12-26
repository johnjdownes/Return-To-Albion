using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace Refii.Core;

/// <summary>
/// WHAT OUR ENGINE ADDS: NVIDIA DLSS, DLSS Frame Generation, AMD's current FSR and ray tracing. Stock Godot has none of
/// them, and most graphics cards have only some, so everything here answers "no" by itself: DLSS and FSR 4 become FSR 2.2, no frames
/// are generated, and light and shadow are drawn as they are without rays. All of it is off by default.
/// </summary>
/// <remarks>
/// The engine reads four switches before any of our code runs (<see cref="LaunchSettings"/>), so turning one of
/// these on in a game that started without it waits for the next launch (<see cref="WaitsForLaunch"/>). While
/// they are off, the engine does not open NVIDIA's or AMD's files.
/// </remarks>
public static partial class Engine_Rtx
{
	/// <summary>The <c>render_scaler</c> value for NVIDIA DLSS.</summary>
	public const string DlssScaler = "dlss";

	/// <summary>
	/// <c>Viewport.SCALING_3D_MODE_DLSS</c>, which the official C# bindings do not have. A stock engine rejects
	/// it, so it is only set while <see cref="DlssAvailable"/>.
	/// </summary>
	public const Viewport.Scaling3DModeEnum DlssMode = (Viewport.Scaling3DModeEnum)6;

	/// <summary>The <c>render_scaler</c> value for AMD's current FSR: FSR 4, or FSR 3.1 on the cards that cannot run it.</summary>
	public const string Fsr4Scaler = "fsr4";

	/// <summary><c>Viewport.SCALING_3D_MODE_FSR4</c>, for which <see cref="DlssMode"/>'s words hold; only set while <see cref="Fsr4Available"/>.</summary>
	public const Viewport.Scaling3DModeEnum Fsr4Mode = (Viewport.Scaling3DModeEnum)7;

	/// <summary>The refii.toml key: <c>off</c>, <c>2x</c>, <c>3x</c> or <c>4x</c>, DLSS Frame Generation.</summary>
	public const string FrameGenerationKey = "frame_generation";

	/// <summary>
	/// The refii.toml key: whether DLSS cleans up the ray-traced effects itself (Ray Reconstruction), in place of the
	/// engine's own filters. Only with <see cref="DlssScaler"/> and a ray-traced effect.
	/// </summary>
	public const string RayReconstructionKey = "ray_reconstruction";

	/// <summary>The refii.toml key: whether bloom, depth of field and tone mapping run after DLSS or FSR, on the full-size picture.</summary>
	public const string LatePostKey = "post_effects_after_upscaling";

	/// <summary>The refii.toml key: <c>off</c>, <c>low</c>, <c>medium</c> or <c>high</c>, the sun's shadow by tracing rays.</summary>
	public const string SunShadowsKey = "ray_traced_sun_shadows";

	/// <summary>The refii.toml key: <c>off</c>, <c>low</c>, <c>medium</c> or <c>high</c>, the shade in corners and under things by tracing rays.</summary>
	public const string AmbientOcclusionKey = "ray_traced_ambient_occlusion";

	/// <summary>The refii.toml key: <c>off</c>, <c>low</c>, <c>medium</c> or <c>high</c>, the live shadows of lamps, torches and spells by tracing rays.</summary>
	public const string LampShadowsKey = "ray_traced_lamp_shadows";

	/// <summary>The refii.toml key: <c>off</c>, <c>low</c>, <c>medium</c> or <c>high</c>, reflections on metal, glass, polished and wet surfaces by tracing rays.</summary>
	public const string ReflectionsKey = "ray_traced_reflections";

	/// <summary>The refii.toml key: <c>off</c>, <c>low</c>, <c>medium</c> or <c>high</c>, light bounced from one surface to the next by tracing rays.</summary>
	public const string BouncedLightKey = "ray_traced_bounced_light";

	/// <summary>The refii.toml key: whether water reflects by tracing rays.</summary>
	public const string WaterKey = "ray_traced_water";

	/// <summary>The refii.toml key: whether rays find the sun's shadow of leaves, fences and other cut-outs too.</summary>
	public const string LeafShadowsKey = "ray_traced_leaf_shadows";

	/// <summary>The refii.toml key: whether rays find what blocks the light in the air around lamps.</summary>
	public const string LightShaftsKey = "ray_traced_light_shafts";

	/// <summary>
	/// The refii.toml key of the one setting over all of these (<c>RayTracingPresets</c>). The settings pages keep it in
	/// step with the eight below; the engine reads only those.
	/// </summary>
	public const string PresetKey = "ray_tracing_preset";

	/// <summary>Every ray tracing effect's setting, in the order the pages show them.</summary>
	public static readonly string[] RayTracingKeys =
	{
		SunShadowsKey, LeafShadowsKey, LampShadowsKey, LightShaftsKey, AmbientOcclusionKey, BouncedLightKey, ReflectionsKey, WaterKey,
	};

	/// <summary>What the player chose of ray tracing: a quality from 0 (off) to 3, or a switch.</summary>
	public readonly record struct RayTracing(
		int SunShadows, bool LeafShadows, int LampShadows, bool LightShafts,
		int AmbientOcclusion, int BouncedLight, int Reflections, bool Water)
	{
		/// <summary>Whether a material or one of our own passes sends rays of its own: water, lamp shafts, and glass for its reflections.</summary>
		public bool ShaderRays => Water || LightShafts || Reflections > 0;

		/// <summary>Whether any effect has noise for Ray Reconstruction to take out. What materials trace for themselves has none.</summary>
		public bool Noisy => SunShadows > 0 || LampShadows > 0 || AmbientOcclusion > 0 || BouncedLight > 0 || Reflections > 0;

		/// <summary>Whether anything needs the engine's scene for rays; the sun's shadow alone has its own.</summary>
		public bool Scene => LeafShadows && SunShadows > 0 || LampShadows > 0 || AmbientOcclusion > 0 ||
			BouncedLight > 0 || Reflections > 0 || ShaderRays;

		/// <summary>The choices in <paramref name="config"/>; none with the Classic lighting, which keeps the original's look. Pure.</summary>
		public static RayTracing From(IReadOnlyDictionary<string, string> config, bool classicLighting)
		{
			if (classicLighting)
			{
				return default;
			}

			int Quality(string key) => ParseRayQuality(Engine_RefiiConfig.String(config, key, string.Empty));
			bool On(string key) => Engine_RefiiConfig.Bool(config, key, false);
			return new RayTracing(
				Quality(SunShadowsKey), On(LeafShadowsKey), Quality(LampShadowsKey), On(LightShaftsKey),
				Quality(AmbientOcclusionKey), Quality(BouncedLightKey), Quality(ReflectionsKey), On(WaterKey));
		}
	}

	/// <summary>The canvas layer the game's interface starts at; generated frames leave it and everything above it still.</summary>
	public const int HudLayer = 5;

	/// <summary>Above every canvas layer there is: no picture from before the interface is taken.</summary>
	public const int NoHudLayer = 100_000;

	private const string SunShadowSettings = "rendering/lights_and_shadows/directional_shadow/ray_traced/";

	private const string RaySettings = "rendering/ray_tracing/";

	/// <summary>How far from the camera things are in the scene that rays see.</summary>
	private const float RayMetres = 120f;

	/// <summary>The same while water reflects by rays: as far as its mirror draws on Balanced, for a lake's other shore.</summary>
	private const float WaterRayMetres = 300f;

	/// <summary>The library the engine loads first, and with it NVIDIA's other files beside it.</summary>
	public const string LibraryName = "sl.interposer.dll";

	/// <summary>AMD's library that the engine loads, which loads the upscaler beside it.</summary>
	public const string FsrLibraryName = "amd_fidelityfx_loader_dx12.dll";

	private static Lazy<GodotObject?> Streamline = new(FindStreamline);
	private static Lazy<GodotObject?> FidelityFx = new(FindFidelityFx);
	private static bool _fsrFilesJustInstalled;
	private static bool _filesJustInstalled;

	private static int _generated;
	private static bool _reconstructAsked;
	private static bool _reconstructs;
	private static int _reflexAsked;
	private static bool _paused;
	private static int _hudLayer = -1;
	private static RayTracing? _rays;
	private const ulong ReportEveryMsec = 2000;

	private static bool _dlssAsked;
	private static bool _fsr4Asked;
	private static int _framesAsked;
	private static ulong _reportedAt;
	private static string _reported = string.Empty;

	/// <summary>
	/// Whether this is our Windows engine with NVIDIA's files beside it, whatever the graphics card can do. No package
	/// has them: a player installs them from the launcher (<c>DlssFiles</c>), and until then no DLSS is offered.
	/// </summary>
	public static bool EngineBuilt => Streamline.Value is not null;

	/// <summary>Whether this engine runs DLSS once NVIDIA's files are there: ours, on Windows x86_64.</summary>
	public static bool TakesLibrary =>
		!Engine_AppRoot.IsTestHost && OperatingSystem.IsWindows() &&
		System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.X64 &&
		Engine.HasSingleton("Streamline");

	/// <summary>The executable's folder, the only place the engine loads NVIDIA's files from.</summary>
	public static string LibraryDirectory => Path.GetDirectoryName(OS.GetExecutablePath()) ?? string.Empty;

	/// <summary>Looks for NVIDIA's files again after they were installed. This process started without them, so they start with the next one.</summary>
	public static void LibraryInstalled()
	{
		Streamline = new(FindStreamline);
		_filesJustInstalled = true;
	}

	/// <summary><see cref="EngineBuilt"/> for AMD's files (<c>FsrFiles</c>): until they are there, no FSR 4 is offered.</summary>
	public static bool FsrBuilt => FidelityFx.Value is not null;

	/// <summary>Whether this engine runs FSR 4 once AMD's files are there: ours, on Windows x86_64.</summary>
	public static bool TakesFsrLibrary => TakesLibrary && Engine.HasSingleton("FidelityFX");

	/// <summary><see cref="LibraryInstalled"/> for AMD's files.</summary>
	public static void FsrLibraryInstalled()
	{
		FidelityFx = new(FindFidelityFx);
		_fsrFilesJustInstalled = true;
	}

	/// <summary>Whether the engine upscales with AMD's current FSR when asked: the switch was on at launch and the card can.</summary>
	public static bool Fsr4Available => FidelityFx.Value is { } engine && engine.Call(Names.IsUpscalerAvailable).AsBool();

	/// <summary>Whether this engine can trace rays at all, whatever the graphics card can do. True on every system our engine runs on.</summary>
	public static bool RayTracingBuilt => !Engine_AppRoot.IsTestHost && ProjectSettings.HasSetting(RaySettings + "enabled");

	/// <summary>Whether materials find reflections by rays now (<see cref="ReflectionsKey"/>).</summary>
	public static bool ReflectionsTraced { get; private set; }

	/// <summary>Whether water finds its reflections by rays now, so it needs no mirror pass (<see cref="WaterKey"/>).</summary>
	public static bool WaterTraced { get; private set; }

	/// <summary>Whether the lamp shafts send rays now (<see cref="LightShaftsKey"/>).</summary>
	public static bool LightShaftsTraced { get; private set; }

	/// <summary>Whether the engine's rays give the ambient occlusion now, in place of <c>Engine_ScreenSpaceAoEffect</c>.</summary>
	public static bool AmbientOcclusionTraced { get; private set; }

	/// <summary>Whether lamps, fires and spells get their shadows from rays now (<see cref="LampShadowsKey"/>).</summary>
	public static bool LampShadowsTraced { get; private set; }

	/// <summary>Whether something traced now shows what lights shine on off camera: bounced light, reflections or water.</summary>
	public static bool OffCameraLightTraced { get; private set; }

	/// <summary>Raised on the main thread when one of the <c>…Traced</c> answers changes.</summary>
	public static event Action? TracedChanged;

	/// <summary>Whether the engine is upscaling with DLSS when asked: the switch was on at launch and the card can.</summary>
	public static bool DlssAvailable => Streamline.Value is { } engine && engine.Call(Names.IsDlssAvailable).AsBool();

	/// <summary>Whether DLSS can clean up ray-traced effects here: the switch was on at launch, the card can, and NVIDIA's two files for it are there.</summary>
	public static bool RayReconstructionAvailable =>
		Streamline.Value is { } engine && engine.HasMethod(Names.IsRayReconstructionAvailable) && engine.Call(Names.IsRayReconstructionAvailable).AsBool();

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

	/// <summary>A ray tracing quality as the engine's number: 0 is off, and so is anything unknown. Pure.</summary>
	public static int ParseRayQuality(string? value) => Token(value) switch
	{
		"low" => 1,
		"medium" => 2,
		"high" => 3,
		_ => 0,
	};

	/// <summary>Whether <paramref name="key"/> at <paramref name="value"/> needs a switch the engine reads at launch. Pure.</summary>
	public static bool NeedsLaunchSwitch(string key, string? value) => key switch
	{
		"render_scaler" => Token(value) is DlssScaler or Fsr4Scaler,
		FrameGenerationKey => ParseGeneratedFrames(value) > 0,
		Engine_LowLatency.Key => Engine_LowLatency.ReflexMode(value) > 0,
		PresetKey or SunShadowsKey or LampShadowsKey or AmbientOcclusionKey or BouncedLightKey or ReflectionsKey => ParseRayQuality(value) > 0,
		LeafShadowsKey or LightShaftsKey or WaterKey or RayReconstructionKey => Token(value) is "true" or "1" or "yes" or "on",
		_ => false,
	};

	private static bool IsFsr4(string key, string? value) => key == "render_scaler" && Token(value) == Fsr4Scaler;

	private static bool IsRayTracing(string key) => key == PresetKey || Array.IndexOf(RayTracingKeys, key) >= 0;

	/// <summary>
	/// Whether <paramref name="key"/> at <paramref name="value"/> only starts at the next launch: it needs a
	/// switch this process started without. The launcher has no game running, so there it is always so. Never on an
	/// engine without these features, where no launch starts them.
	/// </summary>
	public static bool WaitsForLaunch(string key, string? value) =>
		NeedsLaunchSwitch(key, value) &&
		(Launcher.Core.SettingMetadata.ActiveCapabilities & (IsRayTracing(key)
			? Launcher.Core.SettingCapabilities.RayTracingEngine
			: IsFsr4(key, value) ? Launcher.Core.SettingCapabilities.FsrEngine
			: Launcher.Core.SettingCapabilities.RtxEngine)) != 0 &&
		!(key == SunShadowsKey ? SunShadowsStarted
			: key == PresetKey ? SunShadowsStarted && RaySceneStarted
			: IsRayTracing(key) ? RaySceneStarted
			: IsFsr4(key, value) ? FidelityFxStarted : StreamlineStarted);

	/// <summary>
	/// The engine's launch switches for <paramref name="config"/>, as lines of the <c>[rendering]</c> section, or
	/// nothing when none of them is on. A stock engine ignores them. Pure.
	/// </summary>
	public static string LaunchSettings(IReadOnlyDictionary<string, string> config, bool classicLighting)
	{
		string lines = string.Empty;
		string scaler = Token(Engine_RefiiConfig.String(config, "render_scaler", string.Empty));
		if (scaler == Fsr4Scaler)
		{
			lines += "fidelityfx/enabled=true\n";
		}

		if (scaler == DlssScaler ||
			Array.Exists(new[] { FrameGenerationKey, Engine_LowLatency.Key }, key => NeedsLaunchSwitch(key, Engine_RefiiConfig.String(config, key, string.Empty))))
		{
			lines += "streamline/enabled=true\n";
		}

		RayTracing rays = RayTracing.From(config, classicLighting);
		if (rays.SunShadows > 0)
		{
			lines += "lights_and_shadows/directional_shadow/ray_traced/enabled=true\n" +
				$"lights_and_shadows/directional_shadow/ray_traced/quality={rays.SunShadows}\n";
		}

		// What each effect is set to follows in Apply; the engine only has to know there will be a scene for rays.
		if (rays.Scene)
		{
			lines += "ray_tracing/enabled=true\n";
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
	/// <param name="fsr4Asked">The same for FSR 4.</param>
	/// <param name="framesAsked">The generated frames the player chose.</param>
	/// <param name="frames">The generated frames of those that are possible here (<c>GameWindowSettings.ForEngine</c>).</param>
	/// <param name="rays">The ray tracing choices, all off with the Classic lighting.</param>
	/// <param name="reconstruct">Whether the player chose Ray Reconstruction.</param>
	/// <param name="latePost">Whether the player chose <see cref="LatePostKey"/>.</param>
	/// <param name="reflex">What NVIDIA Reflex is asked for (<see cref="Engine_LowLatency.ReflexMode"/>).</param>
	public static void Apply(
		bool dlssAsked, bool fsr4Asked, int framesAsked, int frames, RayTracing rays, bool reconstruct = false, bool latePost = false, int reflex = 0)
	{
		ApplyRays(rays);
		_reconstructAsked = reconstruct && dlssAsked;
		bool reconstructs = _reconstructAsked && rays.Noisy && RayReconstructionAvailable;
		if (reconstructs != _reconstructs && Streamline.Value is { } reconstructor)
		{
			_reconstructs = reconstructs;
			reconstructor.Call(Names.SetRayReconstruction, reconstructs);
		}

		// Ray Reconstruction works on light, not on a tone mapped picture.
		Lighting.Engine_PostFxAfterUpscale.Wanted = latePost || reconstructs;
		_dlssAsked = dlssAsked;
		_fsr4Asked = fsr4Asked;
		_framesAsked = framesAsked;
		if (Streamline.Value is { } engine && frames != _generated)
		{
			_generated = frames;
			engine.Call(Names.SetGeneratedFrames, frames);
		}

		if (reflex != _reflexAsked && ReflexBuilt)
		{
			_reflexAsked = reflex;
			Streamline.Value!.Call(Names.SetLowLatency, reflex);
		}

		Report();
	}

	/// <summary>
	/// Which of our own effects make way for rays. None unless the engine says that its ray scene is on: its
	/// <c>enabled</c> setting stays true on a card without ray tracing, where what is switched off here would be missing. Pure.
	/// </summary>
	internal static (bool Reflections, bool Water, bool LightShafts, bool AmbientOcclusion) Traced(RayTracing rays, string sceneStatus)
	{
		bool runs = sceneStatus == "on";
		return (runs && rays.Reflections > 0, runs && rays.Water, runs && rays.LightShafts, runs && rays.AmbientOcclusion > 0);
	}

	/// <summary>The same for our lights: whether rays cast their shadows, and whether rays see what they light off camera. Pure.</summary>
	internal static (bool LampShadows, bool OffCamera) TracedLights(RayTracing rays, string sceneStatus)
	{
		bool runs = sceneStatus == "on";
		return (runs && rays.LampShadows > 0, runs && (rays.BouncedLight > 0 || rays.Reflections > 0 || rays.Water));
	}

	/// <summary>Hands the ray tracing choices to the engine and to our shaders, when they changed.</summary>
	private static void ApplyRays(RayTracing rays)
	{
		if (!RayTracingBuilt || rays == _rays)
		{
			return;
		}

		_rays = rays;
		ProjectSettings.SetSetting(SunShadowSettings + "quality", rays.SunShadows);
		ProjectSettings.SetSetting(RaySettings + "leaf_shadows", rays.LeafShadows);
		ProjectSettings.SetSetting(RaySettings + "lamp_shadows/quality", rays.LampShadows);
		ProjectSettings.SetSetting(RaySettings + "ambient_occlusion/quality", rays.AmbientOcclusion);
		ProjectSettings.SetSetting(RaySettings + "bounced_light/quality", rays.BouncedLight);
		ProjectSettings.SetSetting(RaySettings + "reflections/quality", rays.Reflections);
		ProjectSettings.SetSetting(RaySettings + "shader_rays", rays.ShaderRays);

		ProjectSettings.SetSetting(RaySettings + "distance", rays.Water ? WaterRayMetres : RayMetres);

		(bool reflections, bool water, bool shafts, bool occlusion) = Traced(rays, RaySceneStatus);
		if (reflections != ReflectionsTraced)
		{
			RenderingServer.GlobalShaderParameterSet(ReflectionsGlobal, reflections);
		}

		if (water != WaterTraced)
		{
			RenderingServer.GlobalShaderParameterSet(WaterGlobal, water);
		}

		ReflectionsTraced = reflections;
		WaterTraced = water;
		LightShaftsTraced = shafts;
		AmbientOcclusionTraced = occlusion;
		(LampShadowsTraced, OffCameraLightTraced) = TracedLights(rays, RaySceneStatus);
		TracedChanged?.Invoke();
	}

	/// <summary>
	/// The log line: for each feature asked for, what it does now or why it does nothing. Pure.
	/// </summary>
	internal static string Describe(
		bool dlssAsked, string dlssStatus, int framesAsked, int frames, string framesStatus,
		RayTracing rays, string sunStatus, string sceneStatus, string fsr4Status = "", string reconstructStatus = "",
		string reflexStatus = "")
	{
		string generation = framesAsked == 0 ? "off"
			: frames == framesAsked ? $"{frames + 1}x, {framesStatus}"
			: frames == 0 ? $"{framesAsked + 1}x asked, {framesStatus}"
			: $"{framesAsked + 1}x asked, {frames + 1}x is the most this card does, {framesStatus}";
		return $"[rtx] {(fsr4Status.Length != 0 ? $"FSR 4 {fsr4Status}" : $"DLSS {(dlssAsked ? dlssStatus : "not chosen")}")}" +
			(reconstructStatus.Length != 0 ? $"; ray reconstruction {reconstructStatus}" : string.Empty) + $"; frame generation {generation}; " +
			(reflexStatus.Length != 0 ? $"Reflex {reflexStatus}; " : string.Empty) +
			$"ray-traced sun shadows {(rays.SunShadows == 0 ? "off" : $"{rays.SunShadows}, {sunStatus}")}" +
			(rays.Scene ? $"; other ray tracing {DescribeScene(rays)}, {sceneStatus}" : string.Empty);
	}

	private static string DescribeScene(RayTracing rays)
	{
		var chosen = new List<string>();
		void Add(string name, int quality)
		{
			if (quality > 0)
			{
				chosen.Add($"{name} {quality}");
			}
		}

		Add("lamp shadows", rays.LampShadows);
		Add("ambient occlusion", rays.AmbientOcclusion);
		Add("bounced light", rays.BouncedLight);
		Add("reflections", rays.Reflections);
		if (rays.Water)
		{
			chosen.Add("water");
		}

		if (rays.LeafShadows && rays.SunShadows > 0)
		{
			chosen.Add("leaf shadows");
		}

		if (rays.LightShafts)
		{
			chosen.Add("lamp shafts");
		}

		return string.Join(", ", chosen);
	}

	/// <summary>Logs <see cref="Describe"/> when it says something new.</summary>
	private static void Report()
	{
		GodotObject? engine = Streamline.Value;
		if (engine is null && !FsrBuilt && !RayTracingBuilt)
		{
			return;
		}

		const string Missing = "not in this engine";
		_reportedAt = Time.GetTicksMsec();
		string line = Describe(
			_dlssAsked, engine?.Call(Names.GetStatus).AsString() ?? Missing,
			_framesAsked, _generated, engine?.Call(Names.GetFrameGenerationStatus).AsString() ?? Missing,
			_rays ?? default, SunShadowStatus, RaySceneStatus, _fsr4Asked ? Fsr4Status ?? Missing : string.Empty,
			_reconstructAsked ? RayReconstructionStatus : string.Empty, _reflexAsked > 0 ? ReflexStatus : string.Empty);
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
	/// while DLSS, FSR 4, frame generation or Reflex is chosen.
	/// </summary>
	public static void Follow(bool worldShown, bool menuUp, bool splitScreen, bool filtered)
	{
		if (!_dlssAsked && !_fsr4Asked && _framesAsked == 0 && _reflexAsked == 0)
		{
			return;
		}

		if (Time.GetTicksMsec() - _reportedAt >= ReportEveryMsec)
		{
			Report();
		}

		if (_generated == 0 || Streamline.Value is not { } engine)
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

	/// <summary>A scaling mode by name, for logs: the bindings print ours as a number.</summary>
	public static string ModeName(Viewport.Scaling3DModeEnum mode) => mode switch
	{
		DlssMode => "Dlss",
		Fsr4Mode => "Fsr4",
		_ => mode.ToString(),
	};

	private static bool StreamlineStarted => !_filesJustInstalled && Streamline.Value is { } engine && engine.Call(Names.GetStatus).AsString() != "off";

	private static bool FidelityFxStarted => !_fsrFilesJustInstalled && Fsr4Status is { } status && status != "off";

	/// <summary>The engine's word on AMD's FSR, with the version once it draws ("on, FSR 3.1.6"); null without the files.</summary>
	private static string? Fsr4Status
	{
		get
		{
			if (FidelityFx.Value is not { } engine)
			{
				return null;
			}

			string status = engine.Call(Names.GetStatus).AsString();
			return status == Running ? $"{Running}, FSR {engine.Call(Names.GetUpscalerVersion).AsString()}" : status;
		}
	}

	/// <summary>The engine's word on Ray Reconstruction; one engine of ours did not have it yet.</summary>
	private static string RayReconstructionStatus =>
		Streamline.Value is not { } engine || !engine.HasMethod(Names.GetRayReconstructionStatus) ? NotBuilt
			: engine.Call(Names.GetRayReconstructionStatus).AsString();

	/// <summary>Whether the engine runs Reflex apart from frame generation; engines of ours up to December 2026 did not.</summary>
	private static bool ReflexBuilt => Streamline.Value is { } engine && engine.HasMethod(Names.SetLowLatency);

	/// <summary>The engine's word on Reflex. It has none of its own on why the card cannot.</summary>
	private static string ReflexStatus =>
		!ReflexBuilt ? NotBuilt
			: Streamline.Value!.Call(Names.IsLowLatencyRunning).AsBool() ? Running
			: Streamline.Value!.Call(Names.IsLowLatencyAvailable).AsBool() ? "starting"
			: Streamline.Value!.Call(Names.GetStatus).AsString() is "off" ? "off"
			: "needs an NVIDIA card and Direct3D 12";

	private static bool SunShadowsStarted => RayTracingBuilt && ProjectSettings.GetSetting(SunShadowSettings + "enabled", false).AsBool();

	private static bool RaySceneStarted => RayTracingBuilt && ProjectSettings.GetSetting(RaySettings + "enabled", false).AsBool();

	private static string SunShadowStatus => ProjectSettings.GetSetting(SunShadowSettings + "status", "off").AsString();

	private static string RaySceneStatus => ProjectSettings.GetSetting(RaySettings + "status", "off").AsString();

	private static StringName? _reflectionsGlobal;
	private static StringName ReflectionsGlobal => _reflectionsGlobal ??= "fable_traced_reflections";

	private static StringName? _waterGlobal;
	private static StringName WaterGlobal => _waterGlobal ??= "fable_traced_water";

	private static string Token(string? value) => (value ?? string.Empty).Trim().Trim('"').ToLowerInvariant();

	/// <summary>The engine's own object, which only the patched engine registers; it does its work on Windows alone.</summary>
	private static GodotObject? FindStreamline() =>
		TakesLibrary && File.Exists(Path.Combine(LibraryDirectory, LibraryName))
			? Engine.GetSingleton("Streamline")
			: null;

	private static GodotObject? FindFidelityFx() =>
		TakesFsrLibrary && File.Exists(Path.Combine(LibraryDirectory, FsrLibraryName))
			? Engine.GetSingleton("FidelityFX")
			: null;

	/// <summary>
	/// The engine's method names. A <see cref="StringName"/> needs a running engine, and the settings code asks this
	/// class questions without one, so they are only made once there is a method to call.
	/// </summary>
	private static class Names
	{
		public static readonly StringName IsDlssAvailable = "is_dlss_available";
		public static readonly StringName IsRayReconstructionAvailable = "is_ray_reconstruction_available";
		public static readonly StringName SetRayReconstruction = "set_ray_reconstruction";
		public static readonly StringName GetRayReconstructionStatus = "get_ray_reconstruction_status";
		public static readonly StringName IsUpscalerAvailable = "is_upscaler_available";
		public static readonly StringName GetUpscalerVersion = "get_upscaler_version";
		public static readonly StringName GetStatus = "get_status";
		public static readonly StringName GetFrameGenerationMax = "get_frame_generation_max";
		public static readonly StringName GetFrameGenerationStatus = "get_frame_generation_status";
		public static readonly StringName IsVsyncSupported = "is_frame_generation_vsync_supported";
		public static readonly StringName GetDisplayedFrames = "get_displayed_frames";
		public static readonly StringName SetGeneratedFrames = "set_generated_frames";
		public static readonly StringName SetLowLatency = "set_low_latency";
		public static readonly StringName IsLowLatencyAvailable = "is_low_latency_available";
		public static readonly StringName IsLowLatencyRunning = "is_low_latency_running";
		public static readonly StringName SetPaused = "set_frame_generation_paused";
		public static readonly StringName SetHudLayer = "set_hud_layer";
	}
}
