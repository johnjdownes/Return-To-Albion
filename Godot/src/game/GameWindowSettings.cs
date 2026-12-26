using System;
using System.Collections.Generic;
using Godot;
using Refii.Core;

namespace Refii.Game;

/// <summary>
/// The game window's size and display settings, read from <c>refii.toml</c>.
///
/// Godot renders the game now, but the settings did not move: <c>refii.toml</c> is still
/// what the launcher writes and what a player edits, and the other renderers already
/// honour these keys. A window sized by a constant in C# would mean the resolution
/// controls silently stopped working the moment Godot took over drawing — the settings
/// panel would still offer them and nothing would happen.
/// </summary>
public readonly partial struct GameWindowSettings
{
	/// <summary>Fallback when the file says nothing. Matches the guest's own default mode.</summary>
	public static readonly Vector2I DefaultSize = new(1280, 720);

	public Vector2I Size { get; init; }

	public bool Fullscreen { get; init; }

	public int Monitor { get; init; }

	public bool Vsync { get; init; }

	/// <summary>`vsync_mode`: mailbox, on or adaptive; only read when <see cref="Vsync"/> is true.</summary>
	public string VsyncMode { get; init; }

	/// <summary>Frame cap; 0 is uncapped. The sim's fixed step is unaffected.</summary>
	public int MaxFps { get; init; }

	/// <summary>Frame cap when window is unfocused; 0 leaves background rendering uncapped.</summary>
	public int UnfocusedMaxFps { get; init; }

	/// <summary>pause_on_focus_loss: pause an offline single-player game when the window loses focus (<see cref="Engine_FocusPause"/>).</summary>
	public bool PauseOnFocusLoss { get; init; }

	/// <summary>
	/// `draw_latency_ticks`: above 0, the most the drawn world may trail the newest stated tick for
	/// late arrivals, in game ticks (at most 0.40); 0 follows <see cref="LowLatencyMode"/>.
	/// </summary>
	public float DrawLatencyTicks { get; init; }

	/// <summary>`low_latency_mode`: standard, low or ultra (<see cref="Refii.Core.Engine_LowLatency"/>).</summary>
	public string LowLatencyMode
	{
		get => _lowLatencyMode ?? Refii.Core.Engine_LowLatency.Standard;
		init => _lowLatencyMode = value;
	}

	private readonly string? _lowLatencyMode;

	/// <summary>`mesh_lod_pixels`: the viewport's mesh LOD threshold in pixels.</summary>
	public float MeshLodPixels { get; init; }

	/// <summary><c>sun_shadow_map</c>: the directional shadow atlas size in pixels.</summary>
	public const string SunShadowMapKey = "sun_shadow_map";

	/// <summary><c>sun_shadow_filter</c>: directional soft-shadow filter quality (`0` Hard .. `5` Soft Ultra).</summary>
	public const string SunShadowFilterKey = "sun_shadow_filter";

	/// <summary>`sun_shadow_map`: the directional shadow atlas size in pixels.</summary>
	public int SunShadowMap { get; init; }

	/// <summary>`sun_shadow_filter`: directional soft-shadow filter quality (`0` Hard .. `5` Soft Ultra).</summary>
	public int SunShadowFilter { get; init; }

	/// <summary>Default directional shadow atlas size when omitted in config (1024 on Mobile renderer, 4096 on Forward+).</summary>
	public static int ResolveDefaultSunShadowMap(bool isMobileRenderer) => isMobileRenderer ? 1024 : 4096;

	private static int ResolveConfiguredSunShadowMap(System.Collections.Generic.IReadOnlyDictionary<string, string> values)
	{
		int raw = Engine_RefiiConfig.Int(values, SunShadowMapKey, 0);
		return raw > 0 ? Math.Clamp(raw, 512, 16384) : ResolveDefaultSunShadowMap(Refii.Core.Engine_Platform.IsMobileRenderer);
	}

	/// <summary>`placed_light_shadows`: dynamic shadow maps on non-authored placed fixtures.</summary>
	public bool PlacedLightShadows { get; init; }

	/// <summary>Default positional shadow atlas size (pixels) when positional shadow casters are active.</summary>
	public const int DefaultPositionalShadowAtlasSize = 4096;

	/// <summary>
	/// Resolves the viewport positional shadow atlas allocation. When <c>placed_light_shadows</c> is disabled
	/// and the active shadow budget is zero, avoids pre-allocating an unused 4096x4096 GPU depth atlas
	/// (restored lazily if an authored spot fixture activates a shadow).
	/// </summary>
	public static int ResolvePositionalShadowAtlasSize(
		bool placedLightShadows,
		int shadowBudget = 0,
		int configuredSize = DefaultPositionalShadowAtlasSize) =>
		!placedLightShadows && shadowBudget <= 0 ? 0 : Math.Clamp(configuredSize, 256, 16384);

	/// <summary>3D render scale as a percentage of the window; the UI stays native.</summary>
	public int RenderScalePercent { get; init; }

	/// <summary>MSAA samples on the 3D world: 0, 2, 4 or 8.</summary>
	public int Msaa { get; init; }

	/// <summary>`render_scaler`: bilinear, fsr, fsr2, fsr4, dlss or nearest — how the 3D world is scaled to the window.</summary>
	public string Scaler { get; init; }

	/// <summary><c>frame_generation</c>: the frames DLSS puts between two drawn ones, 0 for none (<see cref="Engine_Rtx"/>).</summary>
	public int GeneratedFrames { get; init; }

	/// <summary>What the file asks for in <see cref="GeneratedFrames"/>, before <see cref="ForEngine"/>.</summary>
	public int GeneratedFramesAsked { get; init; }

	/// <summary>Whether the file asks for DLSS, before <see cref="ForEngine"/>.</summary>
	public bool DlssAsked { get; init; }

	/// <summary>The same for FSR 4.</summary>
	public bool Fsr4Asked { get; init; }

	/// <summary><c>ray_reconstruction</c>, as the file has it (<see cref="Engine_Rtx.RayReconstructionKey"/>).</summary>
	public bool RayReconstruction { get; init; }

	/// <summary><c>post_effects_after_upscaling</c> (<see cref="Engine_Rtx.LatePostKey"/>).</summary>
	public bool LatePost { get; init; }

	/// <summary>The <c>ray_traced_…</c> settings; none with the Classic lighting.</summary>
	public Engine_Rtx.RayTracing Rays { get; init; }

	/// <summary><c>drs_enabled</c>: dynamic resolution sets the 3D scale (<see cref="DynamicScalePercent"/>), Forward+ only.</summary>
	public bool DrsEnabled { get; init; }

	/// <summary><c>drs_target_fps</c>: the frame rate dynamic resolution holds; 0 follows the frame limit or the display.</summary>
	public int DrsTargetFps { get; init; }

	/// <summary><c>drs_min_scale</c>: dynamic resolution's lowest scale in percent.</summary>
	public int DrsMinScale { get; init; }

	/// <summary><c>drs_max_scale</c>: dynamic resolution's highest scale in percent.</summary>
	public int DrsMaxScale { get; init; }

	/// <summary>
	/// The scale dynamic resolution chose (<see cref="Engine_DynamicResolution"/>), in percent; 0 when it is
	/// off. Above 0 it replaces <see cref="RenderScale"/> on Forward+. Set by the window, never read from the file.
	/// </summary>
	public int DynamicScalePercent { get; init; }

	/// <summary>`fsr_quality`: the FSR or DLSS quality mode, or custom for <see cref="RenderScalePercent"/>.</summary>
	public string FsrQuality { get; init; }

	/// <summary>`fsr_sharpness`: 0 is the sharpest, up to 2.</summary>
	public float FsrSharpness { get; init; }

	/// <summary>`texture_mipmap_bias`: added to Godot's own log2(scale) bias.</summary>
	public float MipmapBias { get; init; }

	/// <summary>`screen_space_aa`: off, fxaa or smaa.</summary>
	public string ScreenSpaceAa { get; init; }

	/// <summary>`taa`: temporal anti-aliasing; never with FSR 2.2 or DLSS, which are their own.</summary>
	public bool Taa { get; init; }

	/// <summary>`anisotropic_filtering`: 0, 2, 4, 8 or 16 samples.</summary>
	public int Anisotropic { get; init; }

	/// <summary>`debanding`: noise over smooth gradients.</summary>
	public bool Debanding { get; init; }

	/// <summary>`hdr_output`: request HDR output; SDR where the display has none.</summary>
	public bool Hdr { get; init; }

	/// <summary>`hdr_reference_nits`: white in HDR, in nits; 0 follows the OS.</summary>
	public float HdrReferenceNits { get; init; }

	/// <summary>`hdr_peak_nits`: the display's peak in nits; 0 takes what it reports.</summary>
	public float HdrPeakNits { get; init; }

	/// <summary>Whether the window drops its title bar and border.</summary>
	public bool Borderless { get; init; }

	/// <summary>
	/// True when <c>display_resolution</c> is set to <c>"native"</c>, allowing 3D internal resolution
	/// to grow with maximized or resized OS windows instead of anchoring to <see cref="Size"/>.
	/// </summary>
	public bool MatchWindowResolution { get; init; }

	/// <summary><c>hdr_2d</c>: keeps the 2D and composition color target in half floats (Godot default); off uses lower-bandwidth buffers.</summary>
	public bool Hdr2D { get; init; }

	/// <summary>
	/// Resolves effective viewport <c>UseHdr2D</c>. Keeps half-float 2D/composition active whenever
	/// <c>hdr_output</c> is enabled on an HDR-capable display so Ultra Low's SDR bandwidth trim
	/// (<c>hdr_2d = false</c>) never disables HDR output.
	/// </summary>
	public static bool ResolveEffectiveHdr2D(bool configuredHdr2D, bool hdrOutputEnabled, float outputMaxLinearValue) =>
		configuredHdr2D || (hdrOutputEnabled && outputMaxLinearValue > 1.001f);

	/// <summary><c>canvas_lean</c>: enables same-picture 2D canvas pass optimizations (<see cref="Refii.Ui.Engine_CanvasLean"/>).</summary>
	public bool CanvasLean { get; init; }

	/// <summary>Where the values came from, for the log line that explains the window.</summary>
	public string Source { get; init; }

	/// <summary>Loads the conventional runtime configuration using the shared path and read cache.</summary>
	/// <returns>The configured settings, or the existing no-file defaults.</returns>
	/// <summary>
	/// Whether the world is drawn with motion vectors (TAA, FSR 2, DLSS or frame generation) once it is in
	/// play, whatever the root does under a load cover (<see cref="ResolveRoot3DQuality(Vector2I, bool, bool)"/>
	/// turns AA off while no world is active). Pure.
	/// </summary>
	public bool TemporalInWorld(bool isMobileRenderer) =>
		AccumulatesInWorld(isMobileRenderer) || (!isMobileRenderer && GeneratedFrames > 0);

	/// <summary>
	/// Whether the world's picture is averaged over frames (TAA, FSR 2 or DLSS) once it is in play, so that a pattern
	/// that moves each frame smooths out. Frame generation only shows frames and does not. Pure.
	/// </summary>
	public bool AccumulatesInWorld(bool isMobileRenderer) =>
		!isMobileRenderer && (Taa || Scaler is "fsr2" or Engine_Rtx.DlssScaler or Engine_Rtx.Fsr4Scaler);

	/// <summary>
	/// The MSAA the world draws with once it is in play. Off while dynamic resolution runs (Forward+ only):
	/// every step of the scale rebuilds the multisampled buffers, which is most of what a step costs. Pure.
	/// </summary>
	public Viewport.Msaa MsaaInWorld(bool isMobileRenderer) =>
		DrsEnabled && !isMobileRenderer ? Viewport.Msaa.Disabled : Msaa switch
		{
			>= 8 => Viewport.Msaa.Msaa8X,
			>= 4 => Viewport.Msaa.Msaa4X,
			>= 2 => Viewport.Msaa.Msaa2X,
			_ => Viewport.Msaa.Disabled,
		};

	public static GameWindowSettings Load()
	{
		string path = Engine_RefiiConfig.ResolvePath();
		IReadOnlyDictionary<string, string> values = path.Length == 0
			? new Dictionary<string, string>()
			: Engine_RefiiConfig.Read(out _);
		return FromValues(values, path).ForEngine(Engine_Rtx.DlssAvailable, Engine_Rtx.GeneratedFramesMax, Engine_Rtx.Fsr4Available);
	}

	/// <summary>
	/// These settings as this engine and graphics card can carry them out: FSR 2.2 where DLSS or FSR 4 is not
	/// available, and no more generated frames than the card makes. Both smooth edges themselves, so MSAA and the
	/// post-process anti-aliasing are off with them; and dynamic resolution is off with them and with frame generation,
	/// because each change of size makes them start over. Pure.
	/// </summary>
	/// <param name="dlssAvailable">Whether the engine upscales with DLSS (<see cref="Engine_Rtx.DlssAvailable"/>).</param>
	/// <param name="generatedFramesMax">The most generated frames (<see cref="Engine_Rtx.GeneratedFramesMax"/>).</param>
	/// <param name="fsr4Available">Whether the engine upscales with AMD's current FSR (<see cref="Engine_Rtx.Fsr4Available"/>).</param>
	public GameWindowSettings ForEngine(bool dlssAvailable, int generatedFramesMax, bool fsr4Available = false)
	{
		bool temporal = Scaler is Engine_Rtx.DlssScaler or Engine_Rtx.Fsr4Scaler;
		int frames = Math.Min(GeneratedFrames, generatedFramesMax);
		if (temporal && !(Scaler == Engine_Rtx.DlssScaler ? dlssAvailable : fsr4Available))
		{
			return this with { Scaler = "fsr2", GeneratedFrames = frames, DrsEnabled = DrsEnabled && frames == 0 };
		}

		return this with
		{
			GeneratedFrames = frames,
			DrsEnabled = DrsEnabled && !temporal && frames == 0,
			Msaa = temporal ? 0 : Msaa,
			ScreenSpaceAa = temporal ? "off" : ScreenSpaceAa,
		};
	}

	/// <summary>Parses the shared runtime settings without locating files or calling native Godot APIs.</summary>
	/// <param name="values">Values read by the runtime TOML parser.</param>
	/// <param name="path">The source configuration path; empty preserves the historical no-file defaults.</param>
	/// <returns>The same normalized settings used by the window and render-scale policy.</returns>
	public static GameWindowSettings FromValues(IReadOnlyDictionary<string, string> values, string path)
	{
		ArgumentNullException.ThrowIfNull(values);
		ArgumentNullException.ThrowIfNull(path);
		if (path.Length == 0)
		{
			return new GameWindowSettings
			{
				Size = DefaultSize,
				Vsync = true,
				SunShadowFilter = 3,
				PlacedLightShadows = true,
				RenderScalePercent = 100,
				Scaler = "bilinear",
				FsrQuality = "custom",
				FsrSharpness = 0.2f,
				ScreenSpaceAa = "off",
				Anisotropic = 4,
				Hdr2D = true,
				CanvasLean = true,
				Source = "defaults (no " + Refii.Core.Engine_Title.Active.ConfigFileName + " found)",
			};
		}

		// `display_resolution` IS THE SIZE — one "WIDTHxHEIGHT" string chosen from the launcher's
		// aspect and resolution dropdowns, rather than a width and a height typed separately and
		// free to disagree.
		//
		// The old keys are still read underneath it, in order, so a `refii.toml` written before
		// the dropdowns existed still opens the window it asks for: `window_width`/`_height`
		// were the window, `video_mode_*` the guest's video mode.
		int width = 0;
		int height = 0;
		string chosen = Engine_RefiiConfig.String(values, "display_resolution", string.Empty).Trim();
		bool matchWindow = chosen.Equals("native", StringComparison.OrdinalIgnoreCase);
		int cross = chosen.IndexOf('x');
		if (!matchWindow && cross > 0 &&
			int.TryParse(chosen[..cross], out int pickedWidth) &&
			int.TryParse(chosen[(cross + 1)..], out int pickedHeight))
		{
			width = pickedWidth;
			height = pickedHeight;
		}

		if (width <= 0 || height <= 0)
		{
			width = Engine_RefiiConfig.Int(values, "window_width", 0);
			height = Engine_RefiiConfig.Int(values, "window_height", 0);
		}

		if (width <= 0 || height <= 0)
		{
			width = Engine_RefiiConfig.Int(values, "video_mode_width", 0);
			height = Engine_RefiiConfig.Int(values, "video_mode_height", 0);
		}

		string source = path;
		if (width <= 0 || height <= 0)
		{
			width = DefaultSize.X;
			height = DefaultSize.Y;
			source = "defaults (unset in " + System.IO.Path.GetFileName(path) + ")";
		}

		string scaler = Engine_RefiiConfig.String(values, "render_scaler", "bilinear").Trim().ToLowerInvariant();
		int generatedFrames = Engine_Rtx.ParseGeneratedFrames(
			Engine_RefiiConfig.String(values, Engine_Rtx.FrameGenerationKey, "off"));
		return new GameWindowSettings
		{
			// Clamped, not trusted. A zero or negative size makes a window that cannot be
			// found on screen, and the file is user-editable.
			Size = new Vector2I(Math.Max(320, width), Math.Max(240, height)),
			Fullscreen = Engine_RefiiConfig.Bool(values, "fullscreen", false),
			Monitor = Math.Max(0, Engine_RefiiConfig.Int(values, "monitor", 0)),
			// One switch in the panel: vsync_mode = "off". The runtime's `vsync` bool is no
			// longer offered, but a file that already says false is still honoured.
			Vsync = Engine_RefiiConfig.Bool(values, "vsync", true)
				&& !Engine_RefiiConfig.String(values, "vsync_mode", "mailbox").Trim()
					.Equals("off", StringComparison.OrdinalIgnoreCase),
			VsyncMode = Engine_RefiiConfig.String(values, "vsync_mode", "mailbox").Trim().ToLowerInvariant(),
			MaxFps = Math.Max(0, Engine_RefiiConfig.Int(values, "max_fps", 0)),
			UnfocusedMaxFps = ParseUnfocusedMaxFps(Engine_RefiiConfig.Int(values, "unfocused_max_fps", 0)),
			PauseOnFocusLoss = Engine_RefiiConfig.Bool(values, Engine_FocusPause.Key, false),
			DrawLatencyTicks = Engine_RefiiConfig.Float(values, "draw_latency_ticks", 0f),
			LowLatencyMode = Refii.Core.Engine_LowLatency.Normalize(
				Engine_RefiiConfig.String(values, Refii.Core.Engine_LowLatency.Key, Refii.Core.Engine_LowLatency.Standard),
				Refii.Core.Engine_Platform.IsMobileOs),
			MeshLodPixels = Math.Clamp(Engine_RefiiConfig.Float(values, "mesh_lod_pixels", 1f), 0f, 64f),
			SunShadowMap = ResolveConfiguredSunShadowMap(values),
			SunShadowFilter = Math.Clamp(Engine_RefiiConfig.Int(values, "sun_shadow_filter", 3), 0, 5),
			PlacedLightShadows = Engine_RefiiConfig.Bool(values, "placed_light_shadows", true),

			// Clamped to what Godot's 3D scaling accepts. A zero here would render nothing at
			// all, and the file is user-editable.
			RenderScalePercent = Math.Clamp(
				Engine_RefiiConfig.Int(values, "render_scale_percent", 100), 25, 200),
			Msaa = Engine_RefiiConfig.Int(values, "msaa", 0),
			Scaler = scaler,
			DlssAsked = scaler == Engine_Rtx.DlssScaler,
			Fsr4Asked = scaler == Engine_Rtx.Fsr4Scaler,
			GeneratedFrames = generatedFrames,
			GeneratedFramesAsked = generatedFrames,
			RayReconstruction = Engine_RefiiConfig.Bool(values, Engine_Rtx.RayReconstructionKey, false),
			LatePost = Engine_RefiiConfig.Bool(values, Engine_Rtx.LatePostKey, false),
			Rays = Engine_Rtx.RayTracing.From(values, Refii.Models.Engine_ClassicMaterial.Active),
			FsrQuality = Engine_RefiiConfig.String(values, "fsr_quality", "custom").Trim().ToLowerInvariant(),
			FsrSharpness = Math.Clamp(Engine_RefiiConfig.Float(values, "fsr_sharpness", 0.2f), 0f, 2f),
			MipmapBias = Math.Clamp(Engine_RefiiConfig.Float(values, "texture_mipmap_bias", 0f), -2f, 2f),
			ScreenSpaceAa = Engine_RefiiConfig.String(values, "screen_space_aa", "off").Trim().ToLowerInvariant(),
			Taa = Engine_RefiiConfig.Bool(values, "taa", false),
			DrsEnabled = Engine_RefiiConfig.Bool(values, Engine_DynamicResolution.EnabledKey, false),
			DrsTargetFps = Math.Max(0, Engine_RefiiConfig.Int(values, Engine_DynamicResolution.TargetKey, Engine_DynamicResolution.DefaultTarget)),
			DrsMinScale = Engine_RefiiConfig.Int(values, Engine_DynamicResolution.MinKey, Engine_DynamicResolution.DefaultMinScale),
			DrsMaxScale = Engine_RefiiConfig.Int(values, Engine_DynamicResolution.MaxKey, Engine_DynamicResolution.DefaultMaxScale),
			Anisotropic = Engine_RefiiConfig.Int(values, "anisotropic_filtering", 4),
			Debanding = Engine_RefiiConfig.Bool(values, "debanding", false),
			Hdr = Engine_RefiiConfig.Bool(values, "hdr_output", false),
			HdrReferenceNits = Math.Max(0f, Engine_RefiiConfig.Float(values, "hdr_reference_nits", 0f)),
			HdrPeakNits = Math.Max(0f, Engine_RefiiConfig.Float(values, "hdr_peak_nits", 0f)),
			Borderless = Engine_RefiiConfig.Bool(values, "borderless", false),
			MatchWindowResolution = matchWindow,
			Hdr2D = Engine_RefiiConfig.Bool(values, "hdr_2d", true),
			CanvasLean = Engine_RefiiConfig.Bool(values, Refii.Ui.Engine_CanvasLean.Key, true),
			Source = source,
		};
	}

	/// <summary>The smallest share of the window FSR 2.2, FSR 4 and DLSS (Ultra Performance) scale up from.</summary>
	internal const float TemporalUpscalerMinScale = 1.0f / 3.0f;

	/// <summary>
	/// Computes the 3D internal resolution scale and mesh LOD threshold for the live OS window size,
	/// keeping 3D pixel count anchored to <see cref="Size"/> when maximized, resized larger, or fullscreen
	/// unless <see cref="MatchWindowResolution"/> is enabled.
	/// </summary>
	/// <param name="actualWindowSize">Live root viewport / OS window dimensions in pixels.</param>
	/// <remarks>
	/// The upscalers that rebuild the picture from several frames take a third of the window at least. A smaller share, as
	/// Performance at 1080p on a 4K screen comes to, is raised to that.
	/// </remarks>
	/// <returns>Clamped <c>Scaling3DScale</c> and height-proportional <c>MeshLodThreshold</c>.</returns>
	public (float Scaling3D, float MeshLodThreshold) ComputeViewport3DParameters(Vector2I actualWindowSize) =>
		ComputeViewport3DParameters(actualWindowSize, isMobileRenderer: false);

	private (float Scaling3D, float MeshLodThreshold) ComputeViewport3DParameters(
		Vector2I actualWindowSize,
		bool isMobileRenderer)
	{
		float windowScale = !MatchWindowResolution
			&& actualWindowSize.Y > 0
			&& Size.Y > 0
			&& actualWindowSize.Y > Size.Y
			? (float)Size.Y / actualWindowSize.Y
			: 1f;
		float baseScale = isMobileRenderer ? (RenderScalePercent / 100.0f)
			: DynamicScalePercent > 0 ? DynamicScalePercent / 100.0f
			: RenderScale;
		bool temporalUpscaler = !isMobileRenderer && Scaler is "fsr2" or Engine_Rtx.DlssScaler or Engine_Rtx.Fsr4Scaler;
		float scaling3D = Mathf.Clamp(baseScale * windowScale, temporalUpscaler ? TemporalUpscalerMinScale : 0.25f, 2.0f);
		float hostHeight = actualWindowSize.Y > 0 ? actualWindowSize.Y : Size.Y;
		float effective3DHeight = !MatchWindowResolution && Size.Y > 0 && hostHeight > Size.Y
			? Size.Y
			: hostHeight;
		float lodThreshold = MeshLodPixels * (effective3DHeight / Refii.Models.Engine_MdlLods.ReferenceHeight);
		return (scaling3D, lodThreshold);
	}

	/// <summary>
	/// Effective 3D quality configuration for the root viewport given whether a 3D world is active.
	/// When no 3D world is mounted (startup videos, title, main menu), root 3D scalers/MSAA/SSAA/TAA
	/// stay disabled so the root viewport does not allocate or run extra full-screen passes.
	/// Pure logic safe for headless unit tests.
	/// </summary>
	public (
		Viewport.Scaling3DModeEnum ScalingMode,
		float ScalingScale,
		float MeshLodThreshold,
		Viewport.Msaa MsaaMode,
		Viewport.ScreenSpaceAAEnum SsaaMode,
		bool UseTaa) ResolveRoot3DQuality(Vector2I actualWindowSize, bool activeWorld) =>
		ResolveRoot3DQuality(actualWindowSize, activeWorld, Engine_Platform.IsMobileRenderer);

	/// <summary>
	/// Overload specifying whether the active renderer is the Forward Mobile path (which supports
	/// Bilinear/Nearest scaling only, without FSR/FSR2 or TAA).
	/// </summary>
	public (
		Viewport.Scaling3DModeEnum ScalingMode,
		float ScalingScale,
		float MeshLodThreshold,
		Viewport.Msaa MsaaMode,
		Viewport.ScreenSpaceAAEnum SsaaMode,
		bool UseTaa) ResolveRoot3DQuality(Vector2I actualWindowSize, bool activeWorld, bool isMobileRenderer)
	{
		if (!activeWorld)
		{
			return (
				Viewport.Scaling3DModeEnum.Bilinear,
				1.0f,
				MeshLodPixels,
				Viewport.Msaa.Disabled,
				Viewport.ScreenSpaceAAEnum.Disabled,
				false);
		}

		Viewport.Msaa msaaMode = MsaaInWorld(isMobileRenderer);

		Viewport.Scaling3DModeEnum scalingMode = Scaler switch
		{
			"fsr" => isMobileRenderer ? Viewport.Scaling3DModeEnum.Bilinear : Viewport.Scaling3DModeEnum.Fsr,
			"fsr2" => isMobileRenderer ? Viewport.Scaling3DModeEnum.Bilinear : Viewport.Scaling3DModeEnum.Fsr2,
			Engine_Rtx.DlssScaler => isMobileRenderer ? Viewport.Scaling3DModeEnum.Bilinear : Engine_Rtx.DlssMode,
			Engine_Rtx.Fsr4Scaler => isMobileRenderer ? Viewport.Scaling3DModeEnum.Bilinear : Engine_Rtx.Fsr4Mode,
			"nearest" => Viewport.Scaling3DModeEnum.Nearest,
			_ => Viewport.Scaling3DModeEnum.Bilinear,
		};

		(float scaling3D, float lodThreshold) = ComputeViewport3DParameters(actualWindowSize, isMobileRenderer);
		if (scaling3D > 1.0f && scalingMode is Viewport.Scaling3DModeEnum.Fsr or Viewport.Scaling3DModeEnum.Fsr2 or Engine_Rtx.DlssMode or Engine_Rtx.Fsr4Mode or Viewport.Scaling3DModeEnum.Nearest)
		{
			scalingMode = Viewport.Scaling3DModeEnum.Bilinear;
		}
		else if (scalingMode == Viewport.Scaling3DModeEnum.Nearest && scaling3D >= 1.0f)
		{
			scalingMode = Viewport.Scaling3DModeEnum.Bilinear;
		}

		Viewport.ScreenSpaceAAEnum ssaaMode = ScreenSpaceAa switch
		{
			"fxaa" => Viewport.ScreenSpaceAAEnum.Fxaa,
			"smaa" => Viewport.ScreenSpaceAAEnum.Smaa,
			_ => Viewport.ScreenSpaceAAEnum.Disabled,
		};

		bool useTaa = !isMobileRenderer && Taa && scalingMode is not (Viewport.Scaling3DModeEnum.Fsr2 or Engine_Rtx.DlssMode or Engine_Rtx.Fsr4Mode);
		return (scalingMode, scaling3D, lodThreshold, msaaMode, ssaaMode, useTaa);
	}

	/// <summary>
	/// Cancels Godot's automatic negative <c>log2(scale)</c> mipmap bias when scaling below 100% without
	/// temporal reconstruction (FSR2, DLSS or TAA), avoiding texel shimmer and memory traffic, and adds the
	/// player's configured <paramref name="configuredBias"/> on top.
	/// </summary>
	public static float ResolveTextureMipmapBias(
		float configuredBias,
		float scaling3DScale,
		Viewport.Scaling3DModeEnum scalingMode,
		bool useTaa)
	{
		bool temporalReconstruction = useTaa || scalingMode is Viewport.Scaling3DModeEnum.Fsr2 or Engine_Rtx.DlssMode or Engine_Rtx.Fsr4Mode;
		float compensation = !temporalReconstruction && scaling3DScale < 1f && scaling3DScale > 0f
			? -MathF.Log2(scaling3DScale)
			: 0f;
		return compensation + configuredBias;
	}

	/// <summary>
	/// The 3D render scale: AMD's ratio for the chosen FSR or DLSS quality mode (1.3x Ultra Quality,
	/// 1.5x Quality, 1.7x Balanced, 2x Performance, 3x Ultra Performance), else
	/// <see cref="RenderScalePercent"/>.
	/// </summary>
	public float RenderScale =>
		UpscalerScale(Scaler, FsrQuality) ?? RenderScalePercent / 100.0f;

	/// <summary>The share of the window's width and height that an upscaler draws in a quality mode; null where the render scale says it. Pure.</summary>
	internal static float? UpscalerScale(string scaler, string quality) =>
		scaler is "fsr" or "fsr2" or Engine_Rtx.DlssScaler or Engine_Rtx.Fsr4Scaler ? quality switch
		{
			"native" => 1.0f,
			"ultra_quality" => 1.0f / 1.3f,
			"quality" => 1.0f / 1.5f,
			"balanced" => 1.0f / 1.7f,
			"performance" => 0.5f,
			"ultra_performance" => 1.0f / 3.0f,
			_ => null,
		}
		: null;

	private static int ParseUnfocusedMaxFps(int raw) =>
		raw <= 0 ? 0 : Math.Clamp(raw, 1, 500);

	public override string ToString() =>
		$"{Size.X}x{Size.Y} fullscreen={Fullscreen} borderless={Borderless} monitor={Monitor} " +
		$"vsync={Vsync}/{VsyncMode} maxFps={MaxFps} unfocusedMaxFps={UnfocusedMaxFps} renderScale={RenderScale * 100f:0}% scaler={Scaler}/{FsrQuality} msaa={Msaa}x " +
		$"ssaa={ScreenSpaceAa} taa={Taa} aniso={Anisotropic}x hdr={Hdr} ({Source})";
}
