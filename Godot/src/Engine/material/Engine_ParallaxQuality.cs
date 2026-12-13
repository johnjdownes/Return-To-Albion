using System;
using Godot;

namespace Refii.Models;

/// <summary>
/// The Parallax Quality setting (<c>parallax_quality</c>): how the props' surface relief is drawn up
/// close. Off draws flat, Offset is the one-tap offset mapping the game has always used, POM marches
/// the height field for true occlusion, and POM + Shadow adds the sun's self-shadow inside the relief.
/// </summary>
/// <remarks>
/// Delivered as the global shader parameter <see cref="GlobalName"/>, so a change reaches every
/// material at once with no rebuild and no new shader variant (a uniform-driven branch). Modern look
/// only: the Classic shaders never read it. Heights exist only while <c>texture_orm_height_enabled</c>
/// is on, and the lite shader builds compile the parallax out, so there it does nothing either.
/// The Mobile renderer keeps offset mapping at most, so its published level is clamped to
/// <see cref="OffsetLevel"/>.
/// </remarks>
public static class Engine_ParallaxQuality
{
    /// <summary>The config key.</summary>
    public const string Key = "parallax_quality";

    /// <summary>The global shader parameter name (an int in project.godot, default <see cref="OffsetLevel"/>).</summary>
    public const string GlobalName = "fable_parallax_quality";

    /// <summary>No parallax at all.</summary>
    public const int OffLevel = 0;

    /// <summary>One-tap offset mapping, exactly the look before this setting existed.</summary>
    public const int OffsetLevel = 1;

    /// <summary>Parallax occlusion mapping.</summary>
    public const int PomLevel = 2;

    /// <summary>Parallax occlusion mapping plus sun self-shadowing.</summary>
    public const int PomShadowLevel = 3;

    private static int _published = -1;

    /// <summary>
    /// The shader level for a config value: off 0, offset 1, pom 2, pom_shadow 3; anything else
    /// (missing, misspelt) is 1 so a bad value keeps today's look rather than switching relief off.
    /// </summary>
    /// <param name="value">The setting's text, any case.</param>
    public static int Level(string? value) => (value ?? string.Empty).Trim().Trim('"').ToLowerInvariant() switch
    {
        "off" => OffLevel,
        "offset" => OffsetLevel,
        "pom" => PomLevel,
        "pom_shadow" => PomShadowLevel,
        _ => OffsetLevel,
    };

    /// <summary>
    /// The level the renderer may use: the Mobile renderer keeps offset mapping at most (it has no
    /// budget for a march), so a higher saved value is held at offset there; Off stays off.
    /// </summary>
    /// <param name="level">A level from <see cref="Level"/>.</param>
    /// <param name="mobileRenderer">Whether the Mobile renderer is running.</param>
    public static int Effective(int level, bool mobileRenderer) =>
        mobileRenderer ? Math.Min(level, OffsetLevel) : level;

    private static int _subscribed;

    /// <summary>
    /// Whether a changed config key can change the level: the setting itself, or the graphics preset
    /// that writes it. Pure, so the filter is testable without a renderer.
    /// </summary>
    /// <param name="name">The changed key as <see cref="Refii.Core.Engine_RefiiConfig.OnConfigChanged"/> reports it.</param>
    public static bool IsRelevantKey(string? name) =>
        string.Equals(name, Key, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, Refii.Launcher.Core.GraphicsPresets.Key, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Starts the setting's delivery: publishes the saved value now, and again whenever a save or a live
    /// change reports <see cref="Key"/> or the preset key. Call once where the game applies its config
    /// (the in-game settings page saves through <c>Engine_RefiiConfig.NotifySaved</c>, which raises that
    /// event per changed key). Safe to call again; it subscribes once.
    /// </summary>
    public static void Start()
    {
        if (System.Threading.Interlocked.Exchange(ref _subscribed, 1) == 0)
        {
            Refii.Core.Engine_RefiiConfig.OnConfigChanged += static (name, _) =>
            {
                if (!IsRelevantKey(name) || Refii.Core.Engine_AppRoot.IsTestHost)
                {
                    return;
                }

                // The rendering server is main-thread only: a change raised elsewhere is queued to it.
                if (Refii.Core.Engine_ServerSyncs.OnMainThread)
                {
                    Publish();
                }
                else
                {
                    Callable.From(Publish).CallDeferred();
                }
            };
        }

        Publish();
    }

    /// <summary>
    /// Writes the setting to the global shader parameter, only when the value changed since the last
    /// write. Called by <see cref="Start"/> and its config subscription. Does nothing in the test host
    /// (no rendering server there).
    /// </summary>
    public static void Publish()
    {
        if (Refii.Core.Engine_AppRoot.IsTestHost)
        {
            return;
        }

        int level = Effective(
            Level(Refii.Core.Engine_RefiiConfig.Read(out _).TryGetValue(Key, out string? text) ? text : null),
            Refii.Core.Engine_Platform.IsMobileRenderer);
        if (level == _published)
        {
            return;
        }

        _published = level;
        RenderingServer.GlobalShaderParameterSet(GlobalName, level);
    }
}
