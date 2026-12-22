using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Refii.Core;

public sealed class Engine_PhotoMode
{
    /// <summary>The config key for how many times the screen's size a photo is rendered at.</summary>
    public const string SupersampleKey = "photo_supersample";

    /// <summary>The supersample factors offered, smallest first.</summary>
    public static readonly int[] SupersampleFactors = { 1, 2, 4 };

    /// <summary>The longest side a supersampled photo may have on a desktop GPU: 8K.</summary>
    public const int DesktopMaxSide = 8192;

    /// <summary>The longest side on a phone or handheld GPU (the mobile renderer): 4K.</summary>
    public const int MobileMaxSide = 4096;

    /// <summary>The filters' and settings' names, as our own words' keys (<see cref="Refii.Text.Engine_OwnWords"/>).</summary>
    public static readonly string[] Filters = { "REFII_PHOTO_FILTER_ORIGINAL", "REFII_PHOTO_FILTER_VIVID", "REFII_PHOTO_FILTER_WARM",
        "REFII_PHOTO_FILTER_COOL", "REFII_PHOTO_FILTER_SEPIA", "REFII_PHOTO_FILTER_MONOCHROME", "REFII_PHOTO_FILTER_NOIR" };

    /// <summary>The composition guides, in the order the Guides row cycles through them.</summary>
    public static readonly string[] Guides = { "REFII_PHOTO_GUIDE_OFF", "REFII_PHOTO_GUIDE_THIRDS",
        "REFII_PHOTO_GUIDE_LETTERBOX", "REFII_PHOTO_GUIDE_BOTH" };

    public static readonly string[] Settings = { "REFII_PHOTO_FILTER", "REFII_PHOTO_FIELD_OF_VIEW", "REFII_PHOTO_CAMERA_TILT",
        "REFII_PHOTO_MOVE_SPEED", "REFII_PHOTO_EXPOSURE", "REFII_PHOTO_CONTRAST", "REFII_PHOTO_SATURATION", "REFII_PHOTO_VIGNETTE",
        "REFII_PHOTO_FOCUS", "REFII_PHOTO_DEPTH_OF_FIELD", "REFII_PHOTO_GUIDES", "REFII_PHOTO_SUPERSAMPLE", "REFII_PHOTO_CAMERA" };

    public const int FilterRow = 0, FovRow = 1, TiltRow = 2, SpeedRow = 3, ExposureRow = 4, ContrastRow = 5,
        SaturationRow = 6, VignetteRow = 7, FocusRow = 8, BlurRow = 9, GuidesRow = 10, SupersampleRow = 11, CameraRow = 12;

    /// <summary>The camera's two ways of moving: free flight, or orbiting the hero.</summary>
    public static readonly string[] Cameras = { "REFII_PHOTO_CAMERA_FREE", "REFII_PHOTO_CAMERA_ORBIT" };

    /// <summary>The farthest the focus distance reaches, in metres.</summary>
    public const float MaxFocus = 200f;

    private static readonly float[] Minimum = { 0, 15, -180, 0.25f, -3, 0.5f, 0, 0, 0, 0, 0, 0, 0 };
    private static readonly float[] Maximum = { Filters.Length - 1, 110, 180, 20, 3, 2, 2, 1, MaxFocus, 1, Guides.Length - 1, SupersampleFactors.Length - 1, Cameras.Length - 1 };
    private static readonly float[] Steps = { 1, 2, 2, 0.25f, 0.1f, 0.05f, 0.1f, 0.05f, 0, 0.05f, 1, 1, 1 };
    private readonly float[] _values = new float[Settings.Length];
    private bool _toggleHeld;
    public int Selected { get; private set; }
    public float this[int setting] => _values[setting];
    public int Filter => (int)_values[FilterRow];

    /// <summary>The composition guide shown: an index into <see cref="Guides"/>.</summary>
    public int Guide => (int)_values[GuidesRow];

    /// <summary>Whether the rule-of-thirds lines are drawn.</summary>
    public bool ThirdsShown => Guide is 1 or 3;

    /// <summary>Whether the 2.39:1 letterbox bars are drawn.</summary>
    public bool LetterboxShown => Guide is 2 or 3;

    /// <summary>The focus distance in metres; 0 is no depth of field at all.</summary>
    public float Focus => _values[FocusRow];

    /// <summary>How strongly what is off the focus distance blurs, 0 to 1.</summary>
    public float Blur => _values[BlurRow];

    /// <summary>Whether depth of field is on: a focus distance and some blur.</summary>
    public bool DepthOfField => Focus > 0 && Blur > 0.001f;

    /// <summary>Whether the camera orbits the hero instead of flying free.</summary>
    public bool Orbit => _values[CameraRow] >= 1;

    /// <summary>The supersample factor: 1, 2 or 4.</summary>
    public int Supersample => SupersampleFactors[(int)_values[SupersampleRow]];

    public Engine_PhotoMode() => Reset(60);

    public bool TogglePressed(bool keyboard, bool leftStick, bool rightStick)
    {
        bool held = keyboard || (leftStick && rightStick);
        bool pressed = held && !_toggleHeld;
        _toggleHeld = held;
        return pressed;
    }

    /// <summary>
    /// Back to the camera as it was. The guides and the supersample factor are how the player
    /// likes to work, not part of the shot, so they stay.
    /// </summary>
    public void Reset(float fov)
    {
        _values[FilterRow] = 0;
        _values[FovRow] = float.IsFinite(fov) ? Math.Clamp(fov, Minimum[FovRow], Maximum[FovRow]) : 60;
        _values[TiltRow] = 0;
        _values[SpeedRow] = 3;
        _values[ExposureRow] = 0;
        _values[ContrastRow] = 1;
        _values[SaturationRow] = 1;
        _values[VignetteRow] = 0;
        _values[FocusRow] = 0;
        _values[BlurRow] = 0.5f;
        _values[CameraRow] = 0;
        Selected = 0;
    }

    /// <summary>Sets the supersample factor from the config's value (1, 2 or 4; anything else is 1).</summary>
    public void SetSupersample(int factor)
    {
        int index = Array.IndexOf(SupersampleFactors, factor);
        _values[SupersampleRow] = index < 0 ? 0 : index;
    }

    public void Select(int direction) => Selected = (Selected + Math.Sign(direction) + Settings.Length) % Settings.Length;

    public void Adjust(int setting, int direction)
    {
        if ((uint)setting >= _values.Length || direction == 0) return;
        int sign = Math.Sign(direction);
        if (setting == FocusRow)
        {
            _values[setting] = NextFocus(_values[setting], sign);
            return;
        }

        // Rounded so float steps do not drift: ten presses down from 0.5 must read 0, not 1e-8. To the
        // thousandth rather than to the step's grid, since the field of view starts at the camera's own.
        float next = MathF.Round(_values[setting] + Steps[setting] * sign, 3);
        _values[setting] = setting is FilterRow or GuidesRow or CameraRow
            ? ((int)next + (int)Maximum[setting] + 1) % ((int)Maximum[setting] + 1)
            : Math.Clamp(next, Minimum[setting], Maximum[setting]);
    }

    /// <summary>
    /// The focus distance one step on: a quarter metre at a time up close, then ever bigger
    /// steps (a tenth of the distance), so both a face and a far castle are a few presses away.
    /// Off (0) sits below the nearest, half a metre.
    /// </summary>
    public static float NextFocus(float focus, int direction)
    {
        if (direction > 0)
            return focus <= 0 ? 0.5f : Math.Min(MaxFocus, RoundFocus(focus + Math.Max(0.25f, focus * 0.1f)));
        if (focus <= 0.5f)
            return 0;
        return Math.Max(0.5f, RoundFocus(focus - Math.Max(0.25f, focus / 1.1f * 0.1f)));
    }

    private static float RoundFocus(float focus) => focus < 10 ? MathF.Round(focus * 4) / 4 : MathF.Round(focus);

    public string Display(int setting) => setting switch
    {
        FilterRow => Refii.Text.Engine_OwnWords.Say(Filters[Filter]),
        FovRow or TiltRow => $"{_values[setting]:0}°",
        SpeedRow => $"{_values[setting]:0.##} m/s",
        ExposureRow => $"{_values[setting]:+0.0;-0.0;0.0} EV",
        FocusRow => Focus <= 0 ? Refii.Text.Engine_OwnWords.Say("REFII_PHOTO_FOCUS_OFF")
            : Focus < 10 ? $"{Focus:0.##} m" : $"{Focus:0} m",
        BlurRow => $"{_values[setting] * 100:0}%",
        GuidesRow => Refii.Text.Engine_OwnWords.Say(Guides[Guide]),
        SupersampleRow => $"{Supersample}x",
        CameraRow => Refii.Text.Engine_OwnWords.Say(Cameras[Orbit ? 1 : 0]),
        _ => $"{_values[setting]:0.00}"
    };

    /// <summary>The supersample factor the config states: 1, 2 or 4, anything else 1.</summary>
    public static int SupersampleOf(IReadOnlyDictionary<string, string> config) =>
        config.TryGetValue(SupersampleKey, out string? text) &&
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int factor) &&
        Array.IndexOf(SupersampleFactors, factor) >= 0
            ? factor
            : 1;

    /// <summary>
    /// The size a photo is rendered at: the screen's times the factor, shrunk as a whole (the
    /// aspect kept) until its longer side is at most <paramref name="maxSide"/> — the GPU's
    /// render-target limit, and what a phone's memory stands.
    /// </summary>
    public static (int Width, int Height) CaptureSize(int width, int height, int factor, int maxSide)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        factor = Array.IndexOf(SupersampleFactors, factor) >= 0 ? factor : 1;
        long w = (long)width * factor;
        long h = (long)height * factor;
        long longest = Math.Max(w, h);
        if (maxSide > 0 && longest > maxSide)
        {
            double scale = (double)maxSide / longest;
            w = Math.Max(1, (long)Math.Floor(w * scale));
            h = Math.Max(1, (long)Math.Floor(h * scale));
        }

        return ((int)w, (int)h);
    }

    /// <summary>The file a photo of <paramref name="titleFolder"/> taken at <paramref name="when"/> is saved as.</summary>
    public static string PhotoName(string titleFolder, DateTime when, string unique) =>
        $"{titleFolder}_{when.ToString("yyyy-MM-dd_HH-mm-ss-fff", CultureInfo.InvariantCulture)}_{unique}.png";

    /// <summary>
    /// The photos the gallery shows: this title's PNGs in <paramref name="folder"/>, newest first.
    /// A photo's name begins with the title's folder (<see cref="PhotoName"/>), which keeps one
    /// title's gallery from showing the other's; its time is the name's own, then the file's.
    /// </summary>
    public static IReadOnlyList<string> Gallery(string folder, string titleFolder)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            return Array.Empty<string>();
        string prefix = titleFolder + "_";
        try
        {
            return Directory.EnumerateFiles(folder, "*.png", SearchOption.TopDirectoryOnly)
                .Where(path => Path.GetFileName(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Select(path => (Path: path, Name: Path.GetFileName(path), Written: File.GetLastWriteTimeUtc(path)))
                .OrderByDescending(photo => photo.Name, StringComparer.Ordinal)
                .ThenByDescending(photo => photo.Written)
                .Select(photo => photo.Path)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }
}
