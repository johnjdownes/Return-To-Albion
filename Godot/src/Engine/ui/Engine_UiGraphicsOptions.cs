using System.Collections.Generic;
using System.Linq;

namespace Refii.Ui;

/// <summary>
/// THE GRAPHICS ROWS IN GAME (9B-1a AAA-25): the launcher's graphics settings a player reaches for most, on
/// <see cref="Engine_UiSettingsPage"/>, as three short pages. <see cref="Page"/> has the preset, light, shadows,
/// surfaces and picture; <see cref="Upscaling"/> the upscaler, frame generation, the 3D render scale, dynamic
/// resolution (9B-4 AAA-29) and anti-aliasing; <see cref="RayTracing"/> ray tracing as one setting and effect by effect.
/// The same pages for every title; a row the renderer cannot use (TAA, MSAA, SDFGI on the Mobile renderer) is not
/// shown. A preset changes its members on all three pages as the launcher's does, and a changed member makes the
/// preset Custom. HDR output asks "Keep these changes?" for 15 s. Opened from Fable 2's Options › Video and Fable 3's
/// Display tab and settings hub.
/// </summary>
public sealed class Engine_UiGraphicsOptions : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:graphics";

	/// <summary>Opens <see cref="Upscaling"/>.</summary>
	public const string UpscalingCommand = "options:upscaling";

	/// <summary>Opens <see cref="RayTracing"/>.</summary>
	public const string RayTracingCommand = "options:ray-tracing";

	/// <summary>The preset, light, shadows, surfaces and picture.</summary>
	public static Engine_UiGraphicsOptions Page { get; } = new("Graphics", "REFII_GRAPHICS", MainRows());

	/// <summary>The upscaler, frame generation, render scale, dynamic resolution and anti-aliasing.</summary>
	public static Engine_UiGraphicsOptions Upscaling { get; } = new("Upscaling", "REFII_UPSCALING", UpscalingRows());

	/// <summary>Ray tracing as one setting, then each effect. It has no rows on an engine without ray tracing.</summary>
	public static Engine_UiGraphicsOptions RayTracing { get; } = new("RayTracing", "REFII_SET_RAY_TRACING_PRESET", RayTracingRows());

	/// <summary>The pages that have rows here, in the order menus list them, each with the command that opens it.</summary>
	public static IEnumerable<(Engine_UiGraphicsOptions Page, string Command)> Shown() =>
		new[] { (Page, OpenCommand), (Upscaling, UpscalingCommand), (RayTracing, RayTracingCommand) }.Where(one => one.Item1.Count > 0);

	private Engine_UiGraphicsOptions(string name, string titleKey, IReadOnlyList<RowSpec> rows)
		: base(name, titleKey, rows)
	{
	}

	/// <summary>The video memory line shows under each row (9B-1b AAA-26).</summary>
	protected override bool ShowsVram => true;

	/// <summary>A clash with a row of another of the three pages is named too: the player can reach it from here.</summary>
	protected override IReadOnlyList<RowSpec> ReachableSpecs { get; } = PageRows();

	private static RowSpec Spec(string key) => new(key, "REFII_SET_" + Token(key), "REFII_SET_" + Token(key) + "_DESC");

	/// <summary>The rows of all three pages, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => MainRows().Concat(UpscalingRows()).Concat(RayTracingRows()).ToList();

	/// <summary>The rows of <see cref="Page"/>, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> MainRows() => new[]
	{
		Spec(Refii.Launcher.Core.GraphicsPresets.Key),
		Spec("sdfgi_enabled"),
		Spec("volumetric_fog"),
		Spec("sun_shadows"),
		Spec("placed_light_shadows"),
		Spec("placed_shadow_limit"),
		Spec("screen_space_ao"),
		Spec(Refii.Lighting.Engine_ScreenSpaceAoEffect.QualityKey),
		Spec(Refii.Hero.Engine_SkinSurfaces.Key),
		Spec(Refii.Models.Engine_ParallaxQuality.Key),
		Spec("anisotropic_filtering"),
		Spec("water_quality"),
		Spec("bloom_scale") with { Step = 0.25 },
		Spec(Refii.Lighting.Engine_ColourGrade.Key),
		Spec("hdr_output") with { Revertable = true },
	};

	/// <summary>The rows of <see cref="Upscaling"/>, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> UpscalingRows() => new[]
	{
		Spec("render_scaler"),
		Spec("fsr_quality"),
		Spec(Refii.Core.Engine_Rtx.FrameGenerationKey),
		Spec(Refii.Core.Engine_Rtx.RayReconstructionKey),
		Spec("render_scale_percent") with { Step = 5 },
		Spec(Refii.Core.Engine_DynamicResolution.EnabledKey),
		Spec(Refii.Core.Engine_DynamicResolution.TargetKey),
		Spec(Refii.Core.Engine_DynamicResolution.MinKey),
		Spec(Refii.Core.Engine_DynamicResolution.MaxKey),
		Spec("taa"),
		Spec("screen_space_aa"),
		Spec("msaa"),
	};

	/// <summary>The rows of <see cref="RayTracing"/>, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> RayTracingRows() => new[]
	{
		Spec(Refii.Core.Engine_Rtx.PresetKey) with { Stored = Refii.Launcher.Core.RayTracingPresets.Current },
		Spec(Refii.Core.Engine_Rtx.SunShadowsKey),
		Spec(Refii.Core.Engine_Rtx.LeafShadowsKey),
		Spec(Refii.Core.Engine_Rtx.LampShadowsKey),
		Spec(Refii.Core.Engine_Rtx.LightShaftsKey),
		Spec(Refii.Core.Engine_Rtx.AmbientOcclusionKey),
		Spec(Refii.Core.Engine_Rtx.BouncedLightKey),
		Spec(Refii.Core.Engine_Rtx.ReflectionsKey),
		Spec(Refii.Core.Engine_Rtx.WaterKey),
	};
}
