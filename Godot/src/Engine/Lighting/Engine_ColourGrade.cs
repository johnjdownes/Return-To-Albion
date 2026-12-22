using System;
using System.Collections.Generic;

namespace Refii.Lighting;

/// <summary>
/// The "Colour Grading" look (<c>colour_grading</c>): a few presets applied as the last step of the
/// post-processing composite, after the tone curve, the display gamma toe and the HDR ceiling have
/// all done their work. Original is the shipped picture and enables nothing at all: the composite
/// never runs the grade and the parameters it reads are all zero. This file holds the pure parts: the
/// preset-to-parameters table, the packing the shader reads, and a CPU mirror of the shader's grade
/// that the tests use to prove Original is the identity.
/// </summary>
public static class Engine_ColourGrade
{
    /// <summary>The config key.</summary>
    public const string Key = "colour_grading";

    /// <summary>The shipped picture; nothing is applied.</summary>
    public const string Original = "original";

    /// <summary>Slightly desaturated, neutral white balance, gentle contrast.</summary>
    public const string Natural = "natural";

    /// <summary>Warmer, a little more colour, a soft highlight roll-off.</summary>
    public const string Storybook = "storybook";

    /// <summary>Desaturated, cooler, deeper shadows.</summary>
    public const string Muted = "muted";

    /// <summary>The preset names, in the order the settings show them.</summary>
    public static IReadOnlyList<string> Looks { get; } = new[] { Original, Natural, Storybook, Muted };

    /// <summary>The mid-grey the contrast pivots on, in linear light.</summary>
    public const float ContrastPivot = 0.18f;

    /// <summary>Where the highlight roll-off starts, in linear light.</summary>
    public const float RolloffKnee = 0.7f;

    /// <summary>How sharply the roll-off bends the top of the range.</summary>
    public const float RolloffSharpness = 1.5f;

    /// <summary>Where the blend back to the identity starts, so the grade meets the pass-through above 1 smoothly.</summary>
    public const float IdentityBlendStart = 0.75f;

    /// <summary>
    /// Linear value below which the contrast curve is a straight line through 0. A power curve with
    /// contrast above 1 has slope 0 at black, which crushes the darkest steps into one.
    /// </summary>
    public const float ContrastToe = 0.01f;

    /// <summary>Luminance below which there is no shadow deepening, so black detail is left alone.</summary>
    public const float ShadowFloor = 0.02f;

    /// <summary>Luminance at which the shadow deepening is at full strength.</summary>
    public const float ShadowFull = 0.08f;

    /// <summary>Luminance above which the shadow deepening has faded out.</summary>
    public const float ShadowEnd = 0.3f;

    /// <summary>One look's parameters.</summary>
    /// <param name="Active">False for Original: the composite skips the grade entirely.</param>
    /// <param name="Saturation">Colour multiplier around luminance; 1 leaves it.</param>
    /// <param name="Contrast">Power around <see cref="ContrastPivot"/>; 1 leaves it.</param>
    /// <param name="GainR">White-balance gain on red; 1 leaves it.</param>
    /// <param name="GainG">White-balance gain on green; 1 leaves it.</param>
    /// <param name="GainB">White-balance gain on blue; 1 leaves it.</param>
    /// <param name="ShadowDepth">0..1 how much the darkest tones are pulled down; 0 leaves them.</param>
    /// <param name="Rolloff">0..1 how much the top of the range is softened; 0 leaves it.</param>
    public readonly record struct Parameters(
        bool Active, float Saturation, float Contrast, float GainR, float GainG, float GainB,
        float ShadowDepth, float Rolloff);

    /// <summary>The identity: Original.</summary>
    public static Parameters Identity => new(false, 1f, 1f, 1f, 1f, 1f, 0f, 0f);

    /// <summary>
    /// The parameters of a look. An unknown or empty name is Original, so a hand-edited config can
    /// never leave the picture half-graded.
    /// </summary>
    /// <param name="look">The preset name, any case.</param>
    /// <returns>The look's parameters. White-balance gains keep their largest channel at 1, so warmth
    /// or coolness cuts the other channels instead of pushing white past the display's reference white.</returns>
    public static Parameters For(string? look) => (look ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        Natural => new Parameters(true, 0.92f, 1.05f, 1.00f, 1.00f, 1.00f, 0.00f, 0.00f),
        Storybook => new Parameters(true, 1.12f, 1.03f, 1.00f, 0.96f, 0.89f, 0.00f, 0.60f),
        Muted => new Parameters(true, 0.72f, 1.08f, 0.90f, 0.94f, 1.00f, 0.25f, 0.00f),
        _ => Identity,
    };

    /// <summary>
    /// Writes a look (all zeros when it is not active) into the two <c>vec4</c> slots the composite reads: (active, saturation, contrast,
    /// shadow depth) then (gain red, gain green, gain blue, roll-off).
    /// </summary>
    /// <param name="p">The parameters.</param>
    /// <param name="into">The parameter array.</param>
    /// <param name="slot">The first of the two <c>vec4</c> slots.</param>
    public static void Pack(in Parameters p, float[] into, int slot)
    {
        int at = slot * 4;
        if (!p.Active)
        {
            // Original packs all zeros: nothing for the composite to read, and it skips the grade.
            Array.Clear(into, at, 8);
            return;
        }

        into[at] = 1f;
        into[at + 1] = p.Saturation;
        into[at + 2] = p.Contrast;
        into[at + 3] = p.ShadowDepth;
        into[at + 4] = p.GainR;
        into[at + 5] = p.GainG;
        into[at + 6] = p.GainB;
        into[at + 7] = p.Rolloff;
    }

    /// <summary>
    /// The shoulder on [0, 1] that bends the top of the range: it keeps 0 and 1 where they are, gains a
    /// little slope at the knee and gives up most of it at white, so highlights ease into white.
    /// </summary>
    /// <param name="x">A linear value in [0, 1].</param>
    /// <returns>The rolled-off value.</returns>
    public static float Shoulder(float x)
    {
        if (x <= RolloffKnee)
        {
            return x;
        }

        float room = 1f - RolloffKnee;
        return RolloffKnee + room * MathF.Tanh(RolloffSharpness * (x - RolloffKnee) / room) / MathF.Tanh(RolloffSharpness);
    }

    /// <summary>
    /// A CPU mirror of the composite's grade for one linear colour; the shader and this stay the same
    /// maths. Anything above 1 (HDR highlights) is carried over unchanged by the contrast and roll-off.
    /// </summary>
    /// <param name="p">The look.</param>
    /// <param name="rgb">The linear colour after tone mapping and the display toe.</param>
    /// <returns>The graded colour; <paramref name="rgb"/> itself when the look is not active.</returns>
    public static (float R, float G, float B) Apply(in Parameters p, (float R, float G, float B) rgb)
    {
        if (!p.Active)
        {
            return rgb;
        }

        float r = MathF.Max(rgb.R * p.GainR, 0f);
        float g = MathF.Max(rgb.G * p.GainG, 0f);
        float b = MathF.Max(rgb.B * p.GainB, 0f);
        float lum = 0.2125f * r + 0.7154f * g + 0.0721f * b;
        r = MathF.Max(lum + (r - lum) * p.Saturation, 0f);
        g = MathF.Max(lum + (g - lum) * p.Saturation, 0f);
        b = MathF.Max(lum + (b - lum) * p.Saturation, 0f);
        float weight = SmoothStep(ShadowFloor, ShadowFull, lum) * (1f - SmoothStep(ShadowFull, ShadowEnd, lum));
        float shadow = 1f - p.ShadowDepth * weight;
        return (Channel(r, p, shadow), Channel(g, p, shadow), Channel(b, p, shadow));
    }

    /// <summary>
    /// The contrast curve on [0, 1]: it fixes 0, the pivot and 1, is strictly increasing, and has slope
    /// <paramref name="k"/> at the pivot. A power curve either side of the pivot, so nothing clips.
    /// Below <see cref="ContrastToe"/> it is a straight line from 0 to the curve, so black keeps a slope
    /// above 0 and the darkest steps stay apart.
    /// </summary>
    /// <param name="x">A linear value in [0, 1].</param>
    /// <param name="k">Contrast; 1 is the identity.</param>
    /// <returns>The curved value.</returns>
    public static float Contrast(float x, float k)
    {
        float p = ContrastPivot;
        if (x < ContrastToe)
        {
            return x * (Contrast(ContrastToe, k) / ContrastToe);
        }

        return x <= p
            ? p * MathF.Pow(x / p, k)
            : 1f - (1f - p) * MathF.Pow((1f - x) / (1f - p), k);
    }

    /// <summary>
    /// One channel's grade on [0, 1]: contrast, then the roll-off, then a blend back to the identity
    /// that reaches it at 1 with slope 1, so the value and slope are continuous with the pass-through
    /// above 1 (HDR highlights the look leaves as they are).
    /// </summary>
    /// <param name="x">A linear value in [0, 1].</param>
    /// <param name="p">The look.</param>
    /// <returns>The graded value.</returns>
    public static float Curve(float x, in Parameters p)
    {
        float h = Contrast(x, p.Contrast);
        h += (Shoulder(h) - h) * p.Rolloff;
        float w = SmoothStep(IdentityBlendStart, 1f, x);
        return h + (x - h) * w;
    }

    private static float Channel(float v, in Parameters p, float shadow)
    {
        float low = MathF.Min(v, 1f);
        float excess = v - low;
        return Curve(low, p) * shadow + excess;
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
