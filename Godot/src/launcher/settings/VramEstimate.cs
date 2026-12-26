using System;
using System.Collections.Generic;
using System.Globalization;

namespace Refii.Launcher.Core;

/// <summary>An estimate's parts, in bytes.</summary>
/// <param name="Base">The engine, meshes, sky, effects and UI: what every setting leaves.</param>
/// <param name="Textures">The world's textures, with texture enhancement and modernized (ORM) materials.</param>
/// <param name="RenderTargets">Per-pixel buffers: colour, depth, normals, anti-aliasing history, glow, the 2D layer.</param>
/// <param name="Shadows">Sun shadow map, lamp shadows and the baked static and ground-AO maps.</param>
/// <param name="Lighting">Global illumination (SDFGI), screen-space AO, volumetric fog and water reflections.</param>
public readonly record struct VramBreakdown(long Base, long Textures, long RenderTargets, long Shadows, long Lighting)
{
    /// <summary>All of it.</summary>
    public long Total => Base + Textures + RenderTargets + Shadows + Lighting;
}

/// <summary>How an estimate sits against the GPU's video memory.</summary>
public enum VramFit
{
    /// <summary>The GPU's memory is not known (Android, an unknown driver).</summary>
    Unknown,

    /// <summary>Under <see cref="VramEstimate.TightShare"/> of the budget.</summary>
    Fits,

    /// <summary>Between <see cref="VramEstimate.TightShare"/> and all of the budget: may page in busy places.</summary>
    Tight,

    /// <summary>Over the budget: expect stutter as textures page.</summary>
    Over,
}

/// <summary>An estimate against the GPU's budget, for the bar.</summary>
/// <param name="EstimateBytes">The settings' estimate.</param>
/// <param name="BudgetBytes">The GPU's budget (<see cref="Refii.Core.GpuMemoryInfo.PlanBytes"/>), 0 when unknown.</param>
/// <param name="Fit">How the one sits against the other.</param>
public readonly record struct VramReading(long EstimateBytes, long BudgetBytes, VramFit Fit)
{
    /// <summary>The bar's fill, 0 to 1 (full when over).</summary>
    public double Share => BudgetBytes > 0 ? Math.Clamp((double)EstimateBytes / BudgetBytes, 0, 1) : 0;
}

/// <summary>
/// THE VRAM ESTIMATE (9B-1b S-7): roughly how much video memory a set of settings needs at a given
/// output size, for the budget bar (AAA-26) and the first-run preset (AAA-28). Pure: no GPU, no files.
/// </summary>
/// <remarks>
/// <para>
/// It is an estimate, built from the size of what each setting allocates (a shadow map is its side
/// squared at 4 bytes; a render target is its bytes per pixel times the pixels) plus a fixed
/// footprint for the engine and the world's textures. The fixed figures (<see cref="BaseBytes"/>,
/// <see cref="TextureBytes"/>, <see cref="SdfgiBytes"/>) are first readings, to be replaced with
/// the measured ones from the per-preset check on the Manual Test Log (1080p, 1440p, 4K).
/// </para>
/// <para>
/// Every term grows with its setting, so turning anything up never lowers the estimate, and the
/// named presets come out in order. Dynamic resolution (9B-4) and
/// <c>texture_compression_quality</c> (9B-8, BC7 colour maps) are part of it.
/// </para>
/// </remarks>
public static class VramEstimate
{
    private const long Mb = 1L << 20;

    /// <summary>The engine, meshes, sky, effects, fonts and UI books.</summary>
    public const long BaseBytes = 700 * Mb;

    /// <summary>A region's textures at their shipped size, block-compressed.</summary>
    public const long TextureBytes = 900 * Mb;

    /// <summary>Texture enhancement doubles each side of most colour and normal maps (with mipmaps, about 2.5x the bytes).</summary>
    public const double EnhancedTextureFactor = 2.5;

    /// <summary>
    /// BC7 colour maps (texture_compression_quality = high) double the opaque colour maps among the
    /// enhanced textures, about a third of their bytes. A first reading, to be replaced by T-59's
    /// measurement.
    /// </summary>
    public const double HighCompressionColourShare = 0.35;

    /// <summary>Modernized materials add one packed ORM map per material; a varying height alpha forces the larger block format.</summary>
    public const double OrmWithHeightFactor = 0.25;

    /// <summary>The ORM map without height: half the bytes.</summary>
    public const double OrmWithoutHeightFactor = 0.125;

    /// <summary>SDFGI's cascades and probes at four cascades, before its per-pixel buffers.</summary>
    public const long SdfgiBytes = 192 * Mb;

    /// <summary>Volumetric fog's froxel volumes.</summary>
    public const long VolumetricFogBytes = 24 * Mb;

    /// <summary>One lamp's shadow in the positional atlas (a cube's six 512 faces at 32-bit depth).</summary>
    public const long LampShadowBytes = 6 * 512 * 512 * 4;

    /// <summary>
    /// Bytes per 3D pixel before multisampling: HDR colour (8), depth (4), normals and roughness (4)
    /// and the glow chain (about 6).
    /// </summary>
    public const int SceneBytesPerPixel = 22;

    /// <summary>The part of <see cref="SceneBytesPerPixel"/> that multisampling multiplies (colour, depth, normals).</summary>
    public const int MultisampledBytesPerPixel = 16;

    /// <summary>Temporal AA: motion vectors (4) and the history (8).</summary>
    public const int TemporalBytesPerPixel = 12;

    /// <summary>The 2D layer at the output size: 8 bytes in HDR 2D, 4 otherwise.</summary>
    public const int Hdr2DBytesPerPixel = 8;

    /// <summary>Ray tracing whatever the resolution: its textures (53 MB measured) and the shapes of the meshes nearby.</summary>
    public const long RayTracingBytes = 250 * Mb;

    /// <summary>Per 3D pixel: what every ray tracing effect needs, then lamp shadows, then the light and the reflections at full and at half size.</summary>
    public const int RaysBytesPerPixel = 33, LampRaysBytesPerPixel = 60, FullRaysBytesPerPixel = 42, HalfRaysBytesPerPixel = 25;

    /// <summary>The last frame's picture, which bounced light, reflections and water look at.</summary>
    public const int LastFrameBytesPerPixel = 16;

    /// <summary>Above this share of the budget the bar reads Tight.</summary>
    public const double TightShare = 0.85;

    /// <summary><paramref name="estimate"/> against <paramref name="gpu"/>'s budget.</summary>
    public static VramReading Read(VramBreakdown estimate, Refii.Core.GpuMemoryInfo gpu)
    {
        long budget = gpu.PlanBytes;
        VramFit fit = budget <= 0 ? VramFit.Unknown
            : estimate.Total > budget ? VramFit.Over
            : estimate.Total > budget * TightShare ? VramFit.Tight
            : VramFit.Fits;
        return new VramReading(estimate.Total, Math.Max(0, budget), fit);
    }

    /// <summary>Gigabytes to one decimal, for the bar's words.</summary>
    public static string Gigabytes(long bytes) => (bytes / (double)(1L << 30)).ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>
    /// The estimate for <paramref name="values"/> drawn at <paramref name="width"/> x <paramref name="height"/>
    /// (the window). Missing keys read as the setting's default.
    /// </summary>
    public static VramBreakdown Estimate(IReadOnlyDictionary<string, string> values, int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        double scale = Math.Clamp(Number(values, "render_scale_percent", 100) / 100.0, 0.25, 2.0);

        // Dynamic resolution (9B-4 AAA-29) takes the scale's place while it is on, between its minimum and
        // maximum; the buffers are rebuilt at each step, so the most they hold is at the maximum.
        if (Bool(values, Refii.Core.Engine_DynamicResolution.EnabledKey, false))
        {
            scale = Refii.Core.Engine_DynamicResolution.ClampRange(
                (int)Number(values, Refii.Core.Engine_DynamicResolution.MinKey, Refii.Core.Engine_DynamicResolution.DefaultMinScale),
                (int)Number(values, Refii.Core.Engine_DynamicResolution.MaxKey, Refii.Core.Engine_DynamicResolution.DefaultMaxScale)).Max / 100.0;
        }

        else if (Refii.Game.GameWindowSettings.UpscalerScale(Text(values, "render_scaler", "bilinear"), Text(values, "fsr_quality", "custom")) is { } share)
        {
            scale = share;
        }

        long outputPixels = (long)width * height;
        long scenePixels = (long)Math.Round(outputPixels * scale * scale);

        // Textures.
        bool enhanced = Bool(values, "texture_upscaling_enabled", false) && Text(values, "texture_upscaling_when", "boot") != "off";
        double colour = TextureBytes * (enhanced ? EnhancedTextureFactor : 1.0);
        double textures = colour;
        if (Bool(values, "texture_orm_enabled", true))
        {
            textures += colour * (Bool(values, "texture_orm_height_enabled", true) ? OrmWithHeightFactor : OrmWithoutHeightFactor);
        }

        // BC7 only re-encodes the enhanced output, so it adds nothing while enhancement is off.
        if (enhanced && Text(values, "texture_compression_quality", "standard") == "high")
        {
            textures += colour * HighCompressionColourShare;
        }

        // Render targets.
        // Dynamic resolution turns the world's MSAA off (GameWindowSettings.MsaaInWorld), Forward+ only.
        bool msaaOff = !Refii.Core.Engine_Platform.IsMobileRenderer &&
            Bool(values, Refii.Core.Engine_DynamicResolution.EnabledKey, false);
        int msaa = msaaOff ? 0 : (int)Math.Clamp(Number(values, "msaa", 0), 0, 8);
        long perScenePixel = SceneBytesPerPixel + (msaa > 1 ? (msaa - 1) * MultisampledBytesPerPixel : 0);
        if (Bool(values, "taa", false))
        {
            perScenePixel += TemporalBytesPerPixel;
        }

        long renderTargets = scenePixels * perScenePixel +
            outputPixels * (Bool(values, "hdr_2d", true) ? Hdr2DBytesPerPixel : 4);

        // Shadows.
        long shadows = 0;
        if (Bool(values, "sun_shadows", true))
        {
            long sun = (long)Number(values, "sun_shadow_map", 2048);
            shadows += sun * sun * 4;
        }

        if (Bool(values, "placed_light_shadows", true))
        {
            shadows += (long)Math.Max(0, Number(values, "placed_shadow_limit", 2)) * LampShadowBytes;
        }

        long staticShadow = (long)Number(values, "static_shadow_resolution", 2048);
        long groundAo = (long)Number(values, "terrain_ao_resolution", 4096);
        shadows += staticShadow * staticShadow * 4 + groundAo * groundAo;

        // Lighting.
        long lighting = 0;
        if (Bool(values, "sdfgi_enabled", false))
        {
            long giPixels = Bool(values, "gi_half_resolution", true) ? scenePixels / 4 : scenePixels;
            lighting += SdfgiBytes + giPixels * 16;
        }

        if (Bool(values, "screen_space_ao", true) && Text(values, "ssao_quality", "auto") != "off")
        {
            lighting += scenePixels / 4 * 8;
        }

        lighting += RayTracingMemory(values, scenePixels);
        if (Bool(values, "volumetric_fog", true))
        {
            lighting += VolumetricFogBytes;
        }

        lighting += scenePixels * WaterBytesPerPixel(Text(values, "water_quality", "balanced"));

        return new VramBreakdown(BaseBytes, (long)textures, renderTargets, shadows, lighting);
    }

    /// <summary>The estimate at the size <c>display_resolution</c> names, else <paramref name="fallbackWidth"/> x <paramref name="fallbackHeight"/>.</summary>
    public static VramBreakdown EstimateAtChosenSize(IReadOnlyDictionary<string, string> values, int fallbackWidth, int fallbackHeight)
    {
        (int width, int height) = Resolution(values, fallbackWidth, fallbackHeight);
        return Estimate(values, width, height);
    }

    /// <summary>The "WIDTHxHEIGHT" in <c>display_resolution</c>, else the fallback (for "native" or unset).</summary>
    public static (int Width, int Height) Resolution(IReadOnlyDictionary<string, string> values, int fallbackWidth, int fallbackHeight)
    {
        string chosen = Text(values, "display_resolution", string.Empty);
        int cross = chosen.IndexOf('x');
        return cross > 0 &&
            int.TryParse(chosen[..cross], NumberStyles.None, CultureInfo.InvariantCulture, out int width) &&
            int.TryParse(chosen[(cross + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out int height) &&
            width > 0 && height > 0
            ? (width, height)
            : (fallbackWidth, fallbackHeight);
    }

    /// <summary>
    /// What the ray tracing effects that are on hold: what they share, then the pictures each remembers, a quarter of the
    /// pixels on Low for those that trace at half size. Measured in the engine's own test scene, but for the shapes of the
    /// world's meshes, which are part of <see cref="RayTracingBytes"/> as a first reading.
    /// </summary>
    private static long RayTracingMemory(IReadOnlyDictionary<string, string> values, long pixels)
    {
        bool On(string key) => Refii.Core.Engine_Rtx.NeedsLaunchSwitch(key, Text(values, key, "off"));
        bool Low(string key) => Text(values, key, "off") == "low";
        if (!Array.Exists(Refii.Core.Engine_Rtx.RayTracingKeys, On))
        {
            return 0;
        }

        bool bounced = On(Refii.Core.Engine_Rtx.BouncedLightKey), reflections = On(Refii.Core.Engine_Rtx.ReflectionsKey);
        bool occlusion = On(Refii.Core.Engine_Rtx.AmbientOcclusionKey);
        long perPixel = RaysBytesPerPixel;
        perPixel += On(Refii.Core.Engine_Rtx.LampShadowsKey) ? LampRaysBytesPerPixel : 0;
        if (bounced || occlusion)
        {
            bool half = (!bounced || Low(Refii.Core.Engine_Rtx.BouncedLightKey)) && (!occlusion || Low(Refii.Core.Engine_Rtx.AmbientOcclusionKey));
            perPixel += half ? HalfRaysBytesPerPixel : FullRaysBytesPerPixel;
        }

        perPixel += !reflections ? 0 : Low(Refii.Core.Engine_Rtx.ReflectionsKey) ? HalfRaysBytesPerPixel : FullRaysBytesPerPixel;
        perPixel += bounced || reflections || On(Refii.Core.Engine_Rtx.WaterKey) ? LastFrameBytesPerPixel : 0;
        return RayTracingBytes + (pixels * perPixel);
    }

    /// <summary>Water reflection and refraction buffers per 3D pixel: none on Low, a quarter-size reflection on Balanced, half on High, full with refraction on Ultra.</summary>
    public static int WaterBytesPerPixel(string quality) => quality switch
    {
        "balanced" => 2,
        "high" => 8,
        "ultra" => 16,
        _ => 0,
    };

    private static string Text(IReadOnlyDictionary<string, string> values, string key, string fallback) =>
        values.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value.Trim().ToLowerInvariant()
            : RuntimeCVarSet.DefaultOf(key) is { Length: > 0 } stated ? stated.Trim().ToLowerInvariant() : fallback;

    private static bool Bool(IReadOnlyDictionary<string, string> values, string key, bool fallback) =>
        Text(values, key, fallback ? "true" : "false") switch
        {
            "true" or "1" or "on" or "yes" => true,
            "false" or "0" or "off" or "no" => false,
            _ => fallback,
        };

    private static double Number(IReadOnlyDictionary<string, string> values, string key, double fallback) =>
        double.TryParse(Text(values, key, string.Empty), NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            ? number
            : fallback;
}
