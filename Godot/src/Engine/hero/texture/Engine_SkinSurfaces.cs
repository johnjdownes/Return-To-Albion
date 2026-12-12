using System;

namespace Refii.Hero;

/// <summary>
/// Which surfaces are human skin, for the Skin Scattering setting (<c>skin_scattering</c>). The game
/// has no skin material class (the .mdl ShaderType is 0 on every record and characters draw with
/// the same shader as props), so skin is told apart by its diffuse texture's path.
/// </summary>
/// <remarks>
/// Two sources of skin, both pure data. The hero's unclothed body sheets (the face, torso and legs
/// textures the tan slider repaints, <see cref="Engine_HeroTextureMorph.SkinLayers"/>), whose names live
/// here so the slider and this classifier cannot disagree; and <see cref="Rules"/>, path patterns for
/// other characters. Clothing and props match neither. Matching ignores case and treats a backslash
/// as a slash, and allocates nothing, so it may be asked per material build on any thread.
/// </remarks>
public static class Engine_SkinSurfaces
{
    /// <summary>The config key.</summary>
    public const string Key = "skin_scattering";

    /// <summary>The shader parameter a skin material carries (1) when the setting is on.</summary>
    public const string ShaderParameter = "skin_scatter";

    /// <summary>The folder every hero unclothed sheet lives under, lower case.</summary>
    public const string HeroRoot = "art/characters/heros/unclothed ";

    /// <summary>The hero's sheets: which sex's folder, and how its textures are named.</summary>
    /// <param name="Sex">"male" or "female"; the folder is <see cref="HeroRoot"/> + Sex + "/pictures/_sharedtextures/".</param>
    /// <param name="Prefix">The file name's start ("mhero_").</param>
    /// <param name="Suffix">The file name's end ("_01.tex").</param>
    /// <param name="Folder">The whole folder, lower case, ending in a slash.</param>
    public readonly record struct HeroSheet(string Sex, string Prefix, string Suffix, string Folder);

    /// <summary>The hero's two body sheets.</summary>
    public static readonly HeroSheet[] HeroSheets =
    {
        new("male", "mhero_", "_01.tex", HeroRoot + "male/pictures/_sharedtextures/"),
        new("female", "fhero_", "_02.tex", HeroRoot + "female/pictures/_sharedtextures/"),
    };

    /// <summary>The body parts that carry skin, in each hero sheet's file names.</summary>
    public static readonly string[] HeroParts = { "face", "torso", "legs" };

    /// <summary>
    /// One path pattern for skin: the path starts with <paramref name="Start"/>, contains
    /// <paramref name="Contains"/> and ends with <paramref name="End"/>; an empty part is not tested.
    /// Write them lower case with forward slashes (matching ignores case and slash direction).
    /// </summary>
    public readonly record struct SkinRule(string Start, string Contains, string End);

    /// <summary>
    /// Patterns for skin on characters other than the hero. Empty until a texture survey names them;
    /// a rule added here takes effect with no other change.
    /// </summary>
    public static readonly SkinRule[] Rules = Array.Empty<SkinRule>();

    /// <summary>Whether the setting is on in the config.</summary>
    public static bool Enabled => Refii.Core.Engine_Switches.Flag(Key, false);

    /// <summary>Whether a surface drawn with this diffuse is skin, by the hero sheets and <see cref="Rules"/>.</summary>
    public static bool IsSkin(string? diffusePath) => IsSkin(diffusePath, Rules);

    /// <summary>Whether a surface is skin by the hero sheets and the given rules (for tests and surveys).</summary>
    public static bool IsSkin(string? diffusePath, ReadOnlySpan<SkinRule> rules)
    {
        if (string.IsNullOrEmpty(diffusePath))
        {
            return false;
        }

        ReadOnlySpan<char> path = diffusePath;
        if (TryHeroSheet(path, out _, out _))
        {
            return true;
        }

        for (int i = 0; i < rules.Length; i++)
        {
            if (Matches(path, rules[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// What a surface's skin parameter is set to: 1 when the setting is on, the look supports it
    /// (<paramref name="shaderHasSkin"/>: false for the mobile lite builds, which compile it out) and
    /// the diffuse is skin; otherwise 0, meaning the material is left exactly as it is.
    /// </summary>
    public static float ParameterFor(bool enabled, bool shaderHasSkin, string? diffusePath) =>
        enabled && shaderHasSkin && IsSkin(diffusePath) ? 1f : 0f;

    /// <summary>
    /// Whether the shader a material gets has the skin code: not the PC Low and Ultra Low presets
    /// (lite builds compile it out), and not the Mobile renderer, whose sun-shadow skip assumes a light
    /// reads its shadow only where N.L is above about -0.1, which the wrap would break.
    /// </summary>
    public static bool ShaderHasSkin(bool liteBuild, bool mobileRenderer) => !liteBuild && !mobileRenderer;

    /// <summary>The shared-material key part: "s" for a skin surface with the setting on, so a toggle never reuses the other state's material; empty otherwise.</summary>
    public static string KeyPart(bool enabled, bool shaderHasSkin, string? diffusePath) =>
        ParameterFor(enabled, shaderHasSkin, diffusePath) > 0f ? "s" : string.Empty;

    /// <summary>Whether the path is one of the hero's face, torso or legs sheets; names the sheet and part.</summary>
    public static bool TryHeroSheet(ReadOnlySpan<char> path, out HeroSheet sheet, out string part)
    {
        for (int s = 0; s < HeroSheets.Length; s++)
        {
            HeroSheet candidate = HeroSheets[s];
            if (!Matches(path, 0, candidate.Folder))
            {
                continue;
            }

            // The old tan-slider rule: under the folder, the last path part names the file, so a
            // subfolder does not hide a sheet.
            ReadOnlySpan<char> name = path[(path.LastIndexOfAny('/', '\\') + 1)..];

            for (int p = 0; p < HeroParts.Length; p++)
            {
                string wanted = HeroParts[p];
                if (name.Length == candidate.Prefix.Length + wanted.Length + candidate.Suffix.Length &&
                    Matches(name, 0, candidate.Prefix) &&
                    Matches(name, candidate.Prefix.Length, wanted) &&
                    Matches(name, candidate.Prefix.Length + wanted.Length, candidate.Suffix))
                {
                    sheet = candidate;
                    part = wanted;
                    return true;
                }
            }
        }

        sheet = default;
        part = string.Empty;
        return false;
    }

    private static bool Matches(ReadOnlySpan<char> path, SkinRule rule)
    {
        if (rule.Start.Length != 0 && !Matches(path, 0, rule.Start))
        {
            return false;
        }

        if (rule.End.Length != 0 && (path.Length < rule.End.Length || !Matches(path, path.Length - rule.End.Length, rule.End)))
        {
            return false;
        }

        if (rule.Contains.Length == 0)
        {
            return true;
        }

        for (int at = 0; at + rule.Contains.Length <= path.Length; at++)
        {
            if (Matches(path, at, rule.Contains))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether <paramref name="pattern"/> (lower case, forward slashes) is at <paramref name="at"/>, ignoring case and slash direction.</summary>
    private static bool Matches(ReadOnlySpan<char> text, int at, string pattern)
    {
        if (at < 0 || at + pattern.Length > text.Length)
        {
            return false;
        }

        for (int i = 0; i < pattern.Length; i++)
        {
            char c = text[at + i];
            if (c == '\\')
            {
                c = '/';
            }
            else if (c >= 'A' && c <= 'Z')
            {
                c = (char)(c + 32);
            }

            if (c != pattern[i])
            {
                return false;
            }
        }

        return true;
    }
}
