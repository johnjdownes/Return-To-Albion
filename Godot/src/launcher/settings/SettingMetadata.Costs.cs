using System;
using System.Collections.Generic;

namespace Refii.Launcher.Core;

/// <summary>How much a setting costs when it is turned up.</summary>
public enum CostLevel
{
    /// <summary>Nothing worth measuring.</summary>
    None,

    /// <summary>Under about a tenth of a millisecond or a few megabytes.</summary>
    Low,

    /// <summary>A visible share of a frame or tens to a few hundred megabytes.</summary>
    Medium,

    /// <summary>One of the largest costs in the game.</summary>
    High,
}

/// <summary>
/// A setting's cost on the processor, the graphics card and video memory, shown as badges beside it
/// in the launcher and the in-game Display and Graphics pages (9B-1b AAA-26).
/// </summary>
public readonly record struct SettingCost(CostLevel Cpu, CostLevel Gpu, CostLevel Vram)
{
    /// <summary>Whether any part costs anything.</summary>
    public bool Any => Cpu != CostLevel.None || Gpu != CostLevel.None || Vram != CostLevel.None;

    /// <summary>The launcher's compact badge ("GPU ●●● · VRAM ●●"), naming only the parts that cost something.</summary>
    public string Badge()
    {
        var parts = new List<string>(3);
        Add(parts, "CPU", Cpu);
        Add(parts, "GPU", Gpu);
        Add(parts, "VRAM", Vram);
        return string.Join(" · ", parts);
    }

    /// <summary>The launcher's sentence for the tooltip.</summary>
    public string Describe() =>
        Any
            ? $"Cost when turned up: processor {Word(Cpu)}, graphics card {Word(Gpu)}, video memory {Word(Vram)}."
            : "No performance cost.";

    /// <summary>Dots for a level: none, one, two or three.</summary>
    public static string Dots(CostLevel level) => level switch
    {
        CostLevel.Low => "●",
        CostLevel.Medium => "●●",
        CostLevel.High => "●●●",
        _ => string.Empty,
    };

    private static void Add(List<string> parts, string name, CostLevel level)
    {
        if (level != CostLevel.None)
        {
            parts.Add(name + " " + Dots(level));
        }
    }

    private static string Word(CostLevel level) => level.ToString().ToLowerInvariant();
}

public static partial class SettingMetadata
{
    private const CostLevel N = CostLevel.None;
    private const CostLevel L = CostLevel.Low;
    private const CostLevel M = CostLevel.Medium;
    private const CostLevel H = CostLevel.High;

    /// <summary>
    /// THE COST TABLE: every Essential Display and Graphics setting on the desktop, and every row of
    /// the in-game Display and Graphics pages, rated for processor, graphics card and video memory as
    /// they cost when turned up. Advanced settings show a badge only when they are listed here.
    /// </summary>
    private static readonly Dictionary<string, SettingCost> Costs = new(StringComparer.Ordinal)
    {
        // Display: window and monitor.
        ["fullscreen"] = new(N, N, N),
        ["borderless"] = new(N, N, N),
        ["monitor"] = new(N, N, N),
        ["display_aspect"] = new(N, N, N),
        ["display_resolution"] = new(N, H, M),
        ["ui_text_style"] = new(N, N, N),

        // Display: frame rate and sync.
        ["max_fps"] = new(M, M, N),
        ["unfocused_max_fps"] = new(L, L, N),
        ["vsync_mode"] = new(N, N, L),
        [Refii.Core.Engine_LowLatency.Key] = new(L, N, N),
        ["fps_counter"] = new(N, N, N),
        [Refii.Game.GamePerfOverlay.ModeKey] = new(L, N, N),
        [Refii.Game.GamePerfOverlay.CornerKey] = new(N, N, N),
        [Refii.Core.Engine_Handheld.BatteryBadgeKey] = new(N, N, N),

        // Display: interface (9B-2a). Where the HUD sits and how big it is: no cost.
        [Refii.Core.Engine_Accessibility.HudScaleKey] = new(N, N, N),
        [Refii.Core.Engine_Accessibility.HudSafeZoneKey] = new(N, N, N),
        [Refii.Core.Engine_Accessibility.MenuTextScaleKey] = new(N, N, N),
        [LauncherScale.UserScaleKey] = new(N, N, N),

        // Display: upscaling and anti-aliasing.
        ["render_scale_percent"] = new(N, H, M),
        // Dynamic resolution (9B-4 AAA-29) saves GPU time; its buffers are sized for the top of its range.
        [Refii.Core.Engine_DynamicResolution.EnabledKey] = new(N, L, M),
        [Refii.Core.Engine_DynamicResolution.TargetKey] = new(N, L, N),
        [Refii.Core.Engine_DynamicResolution.MinKey] = new(N, M, N),
        [Refii.Core.Engine_DynamicResolution.MaxKey] = new(N, H, M),
        ["render_scaler"] = new(N, M, L),
        ["fsr_quality"] = new(N, M, L),
        ["fsr_sharpness"] = new(N, L, N),
        [Refii.Core.Engine_Rtx.RayReconstructionKey] = new(L, M, M),
        [Refii.Core.Engine_Rtx.LatePostKey] = new(N, L, L),
        [Refii.Core.Engine_Rtx.FrameGenerationKey] = new(L, M, M),
        [Refii.Core.Engine_Rtx.PresetKey] = new(L, H, M),
        [Refii.Core.Engine_Rtx.SunShadowsKey] = new(L, H, M),
        [Refii.Core.Engine_Rtx.LeafShadowsKey] = new(L, H, M),
        [Refii.Core.Engine_Rtx.LampShadowsKey] = new(L, H, M),
        [Refii.Core.Engine_Rtx.LightShaftsKey] = new(L, M, M),
        [Refii.Core.Engine_Rtx.AmbientOcclusionKey] = new(L, H, M),
        [Refii.Core.Engine_Rtx.BouncedLightKey] = new(L, H, M),
        [Refii.Core.Engine_Rtx.ReflectionsKey] = new(L, H, M),
        [Refii.Core.Engine_Rtx.WaterKey] = new(L, H, M),
        ["msaa"] = new(N, H, H),
        ["screen_space_aa"] = new(N, L, L),
        ["taa"] = new(N, L, M),

        // Graphics: preset, textures and materials.
        [GraphicsPresets.Key] = new(H, H, H),
        ["anisotropic_filtering"] = new(N, L, N),
        ["texture_upscaling_enabled"] = new(M, N, H),
        ["texture_orm_enabled"] = new(L, L, M),
        [Refii.Hero.Engine_SkinSurfaces.Key] = new(N, L, N),
        [Refii.Models.Engine_ParallaxQuality.Key] = new(N, M, N),
        ["texture_compression_quality"] = new(L, N, M),

        // Graphics: lighting and shadows.
        ["lighting_preset"] = new(M, H, M),
        ["hdr_output"] = new(N, L, L),
        ["sun_shadows"] = new(M, H, M),
        ["placed_light_shadows"] = new(M, M, L),
        ["placed_shadow_limit"] = new(M, M, L),
        ["sdfgi_enabled"] = new(L, H, M),
        ["sdfgi_quality"] = new(L, M, L),
        ["shaft_quality"] = new(N, L, N),
        ["screen_space_ao"] = new(N, M, L),
        [Refii.Lighting.Engine_ScreenSpaceAoEffect.QualityKey] = new(N, M, L),
        [Refii.Lighting.Engine_BakePolicy.Key] = new(M, L, M),
        ["bloom_scale"] = new(N, L, N),
        ["colour_grading"] = new(N, L, N),
        ["volumetric_fog"] = new(N, M, L),

        // Graphics: world detail and atmosphere.
        ["water_quality"] = new(L, M, L),
        ["dynamic_sky_and_weather"] = new(L, M, L),
        ["dynamic_sky_lighting_override"] = new(N, L, N),
        ["dynamic_sky_cloud_shadows"] = new(N, L, N),
        ["dynamic_sky_volumetric_clouds"] = new(N, H, L),
        ["dynamic_sky_weather"] = new(L, L, L),
        ["dynamic_sky_time_of_day"] = new(L, L, N),
        ["dynamic_sky_aurora"] = new(N, L, N),
        ["dynamic_sky_surface_weather"] = new(L, L, L),
        ["prop_draw_distance_scale"] = new(H, M, M),
        ["entity_draw_distance_scale"] = new(H, M, L),
        ["cloth_distance_scale"] = new(M, L, N),
        ["corpse_lifetime_seconds"] = new(L, L, L),
        ["fx_weapon_augment_always_active"] = new(L, L, N),
    };

    /// <summary>The setting's cost, or null for a setting the table does not rate.</summary>
    public static SettingCost? CostOf(string key) => Costs.TryGetValue(key, out SettingCost cost) ? cost : null;

    /// <summary>The rated settings (tests).</summary>
    internal static IEnumerable<string> CostedKeys => Costs.Keys;
}
