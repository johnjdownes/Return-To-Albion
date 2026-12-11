using System.Collections.Generic;

namespace Refii.Launcher.Core;

public static partial class RuntimeCVarsGodot
{
    /// <summary>The Audio tab's own settings (9B-3 AAA-31, AAA-17); audio_mute is the runtime's own.</summary>
    public const string AudioCategory = "Audio";

    private static IEnumerable<RuntimeCVarDefinition> AudioDefinitions() =>
    [
        new(Refii.Audio.Engine_AudioSettings.DeviceKey, AudioCategory, RuntimeCVarType.String,
            Refii.Audio.Engine_AudioSettings.DefaultDevice,
            "The speakers or headphones the game plays through. 'Default' follows the system's choice; a "
            + "device that is unplugged falls back to it and comes back when it returns. Applies at once."),
        new(Refii.Audio.Engine_AudioSettings.MasterVolumeKey, AudioCategory, RuntimeCVarType.Int, "100",
            "Every sound together, in percent, on top of the game's own music, effects and speech sliders. "
            + "Applies at once."),
        new(Refii.Audio.Engine_AudioSettings.MuteUnfocusedKey, AudioCategory, RuntimeCVarType.Bool, "false",
            "Silences the game while its window is in the background. Applies at once.",
            Capabilities: SettingCapabilities.DesktopWindow),
        new(Refii.Audio.Engine_AudioSettings.MonoKey, AudioCategory, RuntimeCVarType.Bool, "false",
            "Plays the left and right channels together in both ears, for one-sided hearing or a single "
            + "earbud. On a surround system each speaker keeps its own sound. Applies at once."),
        new(Refii.Audio.Engine_AudioSettings.DynamicRangeKey, AudioCategory, RuntimeCVarType.String, "home_theater",
            "How far apart quiet and loud sounds are. Home theatre keeps the game's full range; Headphones "
            + "narrows it a little; Night mode keeps speech clear and explosions down for playing quietly. "
            + "Applies at once.",
            "home_theater|Home theatre,headphones|Headphones,night|Night mode"),
    ];
}
