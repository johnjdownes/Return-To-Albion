namespace Refii.Tests.Lighting;

using System;
using System.IO;
using GdUnit4;
using static GdUnit4.Assertions;
using System.Linq;
using System.Text.RegularExpressions;
using Refii.Launcher.Core;
using Refii.Lighting;

/// <summary>
/// The colour grading looks: Original is the identity and enables nothing, every other look stays within
/// sane ranges, the packing matches what the composite reads, and the grade keeps white and HDR highlights.
/// </summary>
[TestSuite]
public class ColourGradeTests
{
    [TestCase]
    public void OriginalIsDisabledAndTheDefaultForUnknownNames()
    {
        foreach (string name in new[] { "original", "Original", "", "  ", "nonsense" })
        {
            Engine_ColourGrade.Parameters p = Engine_ColourGrade.For(name);
            AssertThat(p.Active).IsFalse();
            AssertThat(p).IsEqual(Engine_ColourGrade.Identity);
        }

        AssertThat(Engine_ColourGrade.For(null).Active).IsFalse();
    }

    [TestCase]
    public void OriginalPacksToAllZerosSoTheShaderSkipsTheGrade()
    {
        float[] packed = Enumerable.Repeat(9f, 8).ToArray();
        Engine_ColourGrade.Pack(Engine_ColourGrade.For("original"), packed, 0);
        AssertThat(packed).IsEqual(new float[8]);
    }

    [TestCase]
    public void OriginalLeavesEveryColourExactlyAsItIs()
    {
        Engine_ColourGrade.Parameters p = Engine_ColourGrade.For("original");
        foreach ((float, float, float) c in new[] { (0f, 0f, 0f), (0.18f, 0.18f, 0.18f), (0.9f, 0.2f, 0.05f), (1f, 1f, 1f), (3f, 1.5f, 0.2f) })
        {
            AssertThat(Engine_ColourGrade.Apply(p, c)).IsEqual(c);
        }
    }

    [TestCase]
    public void AnActiveLookAtIdentityValuesIsTheIdentityToo()
    {
        // The generator at identity parameters: the grade maths itself must be a no-op there.
        Engine_ColourGrade.Parameters p = Engine_ColourGrade.Identity with { Active = true };
        for (int i = 0; i <= 20; i++)
        {
            float v = i / 20f;
            (float r, float g, float b) = Engine_ColourGrade.Apply(p, (v, v * 0.5f, v * 0.25f));
            AssertThat(MathF.Abs(r - v)).IsLess(1e-4f);
            AssertThat(MathF.Abs(g - v * 0.5f)).IsLess(1e-4f);
            AssertThat(MathF.Abs(b - v * 0.25f)).IsLess(1e-4f);
        }
    }

    [TestCase]
    public void EachPresetIsActiveAndWithinSaneRanges()
    {
        foreach (string look in new[] { "natural", "storybook", "muted" })
        {
            Engine_ColourGrade.Parameters p = Engine_ColourGrade.For(look);
            AssertThat(p.Active).IsTrue();
            AssertThat(p.Saturation).IsBetween(0.5f, 1.3f);
            AssertThat(p.Contrast).IsBetween(0.9f, 1.2f);
            foreach (float gain in new[] { p.GainR, p.GainG, p.GainB })
            {
                AssertThat(gain).IsBetween(0.85f, 1.15f);
            }

            AssertThat(p.ShadowDepth).IsBetween(0f, 0.5f);
            AssertThat(p.Rolloff).IsBetween(0f, 1f);
        }
    }

    [TestCase]
    public void ThePresetsHaveTheirCharacter()
    {
        Engine_ColourGrade.Parameters natural = Engine_ColourGrade.For("natural");
        Engine_ColourGrade.Parameters story = Engine_ColourGrade.For("storybook");
        Engine_ColourGrade.Parameters muted = Engine_ColourGrade.For("muted");
        AssertThat(natural.Saturation).IsLess(1f);
        AssertThat(natural.GainR).IsEqual(natural.GainB);
        AssertThat(story.Saturation).IsGreater(1f);
        AssertThat(story.GainR).IsGreater(story.GainB);
        AssertThat(story.Rolloff).IsGreater(0f);
        AssertThat(muted.Saturation).IsLess(natural.Saturation);
        AssertThat(muted.GainB).IsGreater(muted.GainR);
        AssertThat(muted.ShadowDepth).IsGreater(0f);
    }

    [TestCase]
    public void EveryLookKeepsBlackAndWhiteAndHdrHighlights()
    {
        foreach (string look in Engine_ColourGrade.Looks)
        {
            Engine_ColourGrade.Parameters p = Engine_ColourGrade.For(look);
            (float r, float g, float b) = Engine_ColourGrade.Apply(p, (0f, 0f, 0f));
            AssertThat(MathF.Max(r, MathF.Max(g, b))).IsLess(1e-5f);

            // Neutral white stays at white to within a hair (a tint plus extra saturation can push one channel
            // a fraction over, which the composite's ceiling clamp removes).
            (r, g, b) = Engine_ColourGrade.Apply(p, (1f, 1f, 1f));
            AssertThat(MathF.Max(r, MathF.Max(g, b))).IsLessEqual(1.02f);

            // What is above white (HDR highlights) is carried over, not squashed.
            (r, _, _) = Engine_ColourGrade.Apply(p, (4f, 4f, 4f));
            AssertThat(r).IsGreaterEqual(3f);
        }
    }

    [TestCase]
    public void TheShoulderKeepsEndpointsAndIsMonotonic()
    {
        AssertThat(Engine_ColourGrade.Shoulder(0f)).IsEqual(0f);
        AssertThat(MathF.Abs(Engine_ColourGrade.Shoulder(1f) - 1f)).IsLess(1e-5f);
        float last = -1f;
        for (int i = 0; i <= 100; i++)
        {
            float v = Engine_ColourGrade.Shoulder(i / 100f);
            AssertThat(v).IsGreaterEqual(last);
            last = v;
        }

        // It eases in: the slope at white is gentler than the slope below the knee.
        AssertThat(Engine_ColourGrade.Shoulder(1f) - Engine_ColourGrade.Shoulder(0.99f)).IsLess(0.01f);
    }

    [TestCase]
    public void PackingMatchesTheShaderLayout()
    {
        float[] packed = new float[12];
        Engine_ColourGrade.Parameters p = Engine_ColourGrade.For("storybook");
        Engine_ColourGrade.Pack(p, packed, 1);
        AssertThat(packed[0]).IsEqual(0f);
        AssertThat(packed[4]).IsEqual(1f);
        AssertThat(packed[5]).IsEqual(p.Saturation);
        AssertThat(packed[6]).IsEqual(p.Contrast);
        AssertThat(packed[7]).IsEqual(p.ShadowDepth);
        AssertThat(packed[8]).IsEqual(p.GainR);
        AssertThat(packed[9]).IsEqual(p.GainG);
        AssertThat(packed[10]).IsEqual(p.GainB);
        AssertThat(packed[11]).IsEqual(p.Rolloff);
    }

    [TestCase]
    public void TheCompositeShaderReadsTheSameLayoutAndSkipsOriginal()
    {
        string shader = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src/Engine/Lighting/fable_postfx_composite.glsl"));
        AssertThat(shader.Contains("vec4 grade0;", StringComparison.Ordinal)).IsTrue();
        AssertThat(shader.Contains("vec4 grade1;", StringComparison.Ordinal)).IsTrue();
        AssertThat(shader.Contains("if (params.grade0.x > 0.5)", StringComparison.Ordinal)).IsTrue();
        AssertThat(Engine_PostFxEffect.ParamsFloats).IsEqual(72);
    }

    [TestCase]
    public void AGreyRampStaysStrictlyIncreasingForEveryLook()
    {
        foreach (string look in Engine_ColourGrade.Looks)
        {
            Engine_ColourGrade.Parameters p = Engine_ColourGrade.For(look);
            (float R, float G, float B) last = (-1f, -1f, -1f);
            for (int i = 0; i <= 255; i++)
            {
                float v = i / 255f;
                (float R, float G, float B) c = Engine_ColourGrade.Apply(p, (v, v, v));
                AssertThat(c.R).OverrideFailureMessage($"{look} red at {i}").IsGreater(last.R);
                AssertThat(c.G).OverrideFailureMessage($"{look} green at {i}").IsGreater(last.G);
                AssertThat(c.B).OverrideFailureMessage($"{look} blue at {i}").IsGreater(last.B);
                last = c;
            }

            // The curve alone, per channel, over the same ramp.
            float prev = -1f;
            for (int i = 0; i <= 255; i++)
            {
                float v = Engine_ColourGrade.Curve(i / 255f, p);
                AssertThat(v).OverrideFailureMessage($"{look} curve at {i}").IsGreater(prev);
                prev = v;
            }
        }
    }

    [TestCase]
    public void TheCurveFixesBlackPivotAndWhite()
    {
        foreach (string look in Engine_ColourGrade.Looks)
        {
            Engine_ColourGrade.Parameters p = Engine_ColourGrade.For(look);
            AssertThat(Engine_ColourGrade.Curve(0f, p)).IsEqual(0f);
            AssertThat(MathF.Abs(Engine_ColourGrade.Curve(1f, p) - 1f)).IsLess(1e-6f);
        }

        AssertThat(MathF.Abs(Engine_ColourGrade.Contrast(Engine_ColourGrade.ContrastPivot, 1.4f) - Engine_ColourGrade.ContrastPivot)).IsLess(1e-6f);
    }

    [TestCase]
    public void TheGradedValueAndItsSlopeAreContinuousAtReferenceWhite()
    {
        const float eps = 1e-3f;
        foreach (string look in new[] { "natural", "storybook", "muted" })
        {
            Engine_ColourGrade.Parameters p = Engine_ColourGrade.For(look) with { ShadowDepth = 0f, GainR = 1f, GainG = 1f, GainB = 1f, Saturation = 1f };
            float Grade(float x) => Engine_ColourGrade.Apply(p, (x, x, x)).R;
            AssertThat(MathF.Abs(Grade(1f) - 1f)).IsLess(1e-5f);
            float below = (Grade(1f) - Grade(1f - eps)) / eps;
            float above = (Grade(1f + eps) - Grade(1f)) / eps;
            AssertThat(MathF.Abs(above - 1f)).IsLess(1e-3f);
            AssertThat(MathF.Abs(below - above)).OverrideFailureMessage($"{look} slope {below} vs {above}").IsLess(0.02f);
        }
    }

    [TestCase]
    public void TheShaderConstantsAreTheCSharpConstants()
    {
        string shader = Shader();
        AssertThat(Constant(shader, "GRADE_PIVOT")).IsEqual(Engine_ColourGrade.ContrastPivot);
        AssertThat(Constant(shader, "GRADE_KNEE")).IsEqual(Engine_ColourGrade.RolloffKnee);
        AssertThat(Constant(shader, "GRADE_SHARPNESS")).IsEqual(Engine_ColourGrade.RolloffSharpness);
        AssertThat(Constant(shader, "GRADE_BLEND")).IsEqual(Engine_ColourGrade.IdentityBlendStart);
        AssertThat(Constant(shader, "GRADE_SHADOW_END")).IsEqual(Engine_ColourGrade.ShadowEnd);
        AssertThat(Constant(shader, "GRADE_CONTRAST_TOE")).IsEqual(Engine_ColourGrade.ContrastToe);
        AssertThat(Constant(shader, "GRADE_SHADOW_FLOOR")).IsEqual(Engine_ColourGrade.ShadowFloor);
        AssertThat(Constant(shader, "GRADE_SHADOW_FULL")).IsEqual(Engine_ColourGrade.ShadowFull);
        AssertThat(shader.Contains("smoothstep(GRADE_SHADOW_FLOOR, GRADE_SHADOW_FULL, lum) * (1.0 - smoothstep(GRADE_SHADOW_FULL, GRADE_SHADOW_END, lum))", StringComparison.Ordinal)).IsTrue();
        AssertThat(shader.Contains("step(vec3(GRADE_CONTRAST_TOE), low)", StringComparison.Ordinal)).IsTrue();
    }

    [TestCase]
    public void TheParamsBlockFitsTheBufferAndTheGradeLandsInSlots16And17()
    {
        string shader = Shader();
        Match block = Regex.Match(shader, @"uniform PostFxParams \{(?<body>.*?)\} params;", RegexOptions.Singleline);
        AssertThat(block.Success).IsTrue();
        string body = Regex.Replace(block.Groups["body"].Value, @"//[^\n]*", string.Empty);
        string[] vec4s = Regex.Matches(body, @"vec4\s+(\w+);").Select(m => m.Groups[1].Value).ToArray();
        AssertThat(vec4s.Length * 16).IsLessEqual(Engine_PostFxEffect.ParamsBytes);
        AssertThat(Array.IndexOf(vec4s, "grade0")).IsEqual(16);
        AssertThat(Array.IndexOf(vec4s, "grade1")).IsEqual(17);
    }

    [TestCase]
    public void MutedKeepsTheDarkestGreysOffBlack()
    {
        Engine_ColourGrade.Parameters p = Engine_ColourGrade.For("muted");
        foreach ((int input, int atLeast) in new[] { (2, 1), (4, 3) })
        {
            float v = input / 255f / 12.92f;
            (float r, float g, float b) = Engine_ColourGrade.Apply(p, (v, v, v));
            float brightest = MathF.Max(r, MathF.Max(g, b));
            AssertThat((int)MathF.Round(ToSrgb(brightest) * 255f))
                .OverrideFailureMessage($"sRGB {input}").IsGreaterEqual(atLeast);
            AssertThat(0.2125f * r + 0.7154f * g + 0.0721f * b).IsGreater(0f);
        }
    }

    [TestCase]
    public void TheContrastToeKeepsASlopeAtBlackAndIsContinuous()
    {
        // Below the toe the curve is a straight line; the plain power curve's slope keeps falling toward black.
        float slope = Engine_ColourGrade.Contrast(Engine_ColourGrade.ContrastToe, 1.08f) / Engine_ColourGrade.ContrastToe;
        foreach (float x in new[] { 1e-6f, 1e-4f, 0.005f })
        {
            float at = Engine_ColourGrade.Contrast(x, 1.08f) / x;
            AssertThat(MathF.Abs(at / slope - 1f)).OverrideFailureMessage($"slope at {x}: {at}").IsLess(1e-3f);
        }

        AssertThat(Engine_ColourGrade.Contrast(1e-6f, 1.08f) / 1e-6f).IsGreater(0.75f);
        const float eps = 1e-6f;
        float below = Engine_ColourGrade.Contrast(Engine_ColourGrade.ContrastToe - eps, 1.08f);
        float above = Engine_ColourGrade.Contrast(Engine_ColourGrade.ContrastToe + eps, 1.08f);
        AssertThat(above).IsGreater(below);
        AssertThat(above - below).IsLess(1e-5f);
    }

    private static float ToSrgb(float linear) =>
        linear <= 0.0031308f ? linear * 12.92f : 1.055f * MathF.Pow(linear, 1f / 2.4f) - 0.055f;

    [TestCase]
    public void TheLooksAreTheSettingsAllowedValues()
    {
        RuntimeCVarDefinition row = RuntimeCVarSet.All.Single(d => d.Name == Engine_ColourGrade.Key);
        string[] allowed = row.AllowedValues!.Split(',').Select(v => v.Split('|')[0]).ToArray();
        AssertThat(allowed).IsEqual(Engine_ColourGrade.Looks.ToArray());
        AssertThat(row.DefaultValue).IsEqual(Engine_ColourGrade.Original);
    }

    private static string Shader() =>
        File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src/Engine/Lighting/fable_postfx_composite.glsl"));

    private static float Constant(string shader, string name)
    {
        Match m = Regex.Match(shader, @"const float " + name + @" = ([0-9.]+);");
        AssertThat(m.Success).OverrideFailureMessage(name).IsTrue();
        return float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }
}
