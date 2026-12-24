using System.Collections.Generic;

namespace Refii.Ui;

/// <summary>
/// THE GRAPHICS ROWS IN GAME (9B-1a AAA-25): the launcher's graphics preset and the settings a
/// player reaches for most, on <see cref="Engine_UiSettingsPage"/> — the upscaler, its quality,
/// frame generation and the 3D render scale, dynamic resolution with its target and range (9B-4 AAA-29), temporal, post-process and multisample anti-aliasing, anisotropic
/// filtering, skin scattering, parallax quality, screen-space ambient occlusion and its quality, global illumination (SDFGI),
/// volumetric fog, sun shadows, ray tracing as one setting and effect by effect, lamp shadows and how many lamps cast them, water quality, bloom, colour grading
/// and HDR output. One page for every title; a row the renderer cannot use (TAA, MSAA, SDFGI on the Mobile
/// renderer) is not shown. A preset changes its members as the launcher's does, and a changed
/// member makes the preset Custom. HDR output asks "Keep these changes?" for 15 s. Opened from
/// Fable 2's Options › Video and Fable 3's Display tab and settings hub.
/// </summary>
public sealed class Engine_UiGraphicsOptions : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:graphics";

	public static Engine_UiGraphicsOptions Page { get; } = new();

	private Engine_UiGraphicsOptions()
		: base("Graphics", "REFII_GRAPHICS", PageRows())
	{
	}

	/// <summary>The video memory line shows under each row (9B-1b AAA-26).</summary>
	protected override bool ShowsVram => true;

	private static RowSpec Spec(string key) => new(key, "REFII_SET_" + Token(key), "REFII_SET_" + Token(key) + "_DESC");

	/// <summary>The page's rows, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => new[]
	{
		Spec(Refii.Launcher.Core.GraphicsPresets.Key),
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
		Spec("anisotropic_filtering"),
		Spec(Refii.Hero.Engine_SkinSurfaces.Key),
		Spec(Refii.Models.Engine_ParallaxQuality.Key),
		Spec("screen_space_ao"),
		Spec(Refii.Lighting.Engine_ScreenSpaceAoEffect.QualityKey),
		Spec("sdfgi_enabled"),
		Spec("volumetric_fog"),
		Spec("sun_shadows"),
		Spec(Refii.Core.Engine_Rtx.PresetKey) with { Stored = Refii.Launcher.Core.RayTracingPresets.Current },
		Spec(Refii.Core.Engine_Rtx.SunShadowsKey),
		Spec(Refii.Core.Engine_Rtx.LeafShadowsKey),
		Spec(Refii.Core.Engine_Rtx.LampShadowsKey),
		Spec(Refii.Core.Engine_Rtx.LightShaftsKey),
		Spec(Refii.Core.Engine_Rtx.AmbientOcclusionKey),
		Spec(Refii.Core.Engine_Rtx.BouncedLightKey),
		Spec(Refii.Core.Engine_Rtx.ReflectionsKey),
		Spec(Refii.Core.Engine_Rtx.WaterKey),
		Spec("placed_light_shadows"),
		Spec("placed_shadow_limit"),
		Spec("water_quality"),
		Spec("bloom_scale") with { Step = 0.25 },
		Spec(Refii.Lighting.Engine_ColourGrade.Key),
		Spec("hdr_output") with { Revertable = true },
	};
}
