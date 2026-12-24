using Godot;

namespace Refii.Lighting;

/// <summary>
/// The place after DLSS or FSR, for the part of <see cref="Engine_PostFxEffect"/> that works on a finished picture: bloom,
/// sun rays, depth of field and tone mapping. There they run on the full-size picture, and the upscaler gets the scene's
/// real light instead of tone mapped colours, which is what NVIDIA's Ray Reconstruction needs. The place exists only in this
/// project's own engine.
/// </summary>
[Tool]
public partial class Engine_PostFxAfterUpscale : CompositorEffect
{

    /// <summary>The engine's name for the place, and its number, which the stock C# library does not know.</summary>
    internal const string CallbackConstant = "EFFECT_CALLBACK_TYPE_POST_UPSCALE";

    internal const int CallbackType = 5;

    /// <summary>Where the engine keeps the upscaled picture.</summary>
    internal static readonly StringName BuffersContext = "render_buffers";

    internal static readonly StringName UpscaledTexture = "color_upscaled";

    private static volatile bool _wanted;

    private static bool? _supported;

    /// <summary>Whether the chain is to wait for the upscaler where it can. Read each frame; may change at any time.</summary>
    public static bool Wanted
    {
        get => _wanted;
        set => _wanted = value;
    }

    /// <summary>Whether the running engine has the place.</summary>
    public static bool Supported => _supported ??=
        ClassDB.ClassHasIntegerConstant("CompositorEffect", CallbackConstant) &&
        ClassDB.ClassGetIntegerConstant("CompositorEffect", CallbackConstant) == CallbackType;

    /// <summary>The chain whose second half runs here.</summary>
    internal Engine_PostFxEffect? Chain { get; init; }

    /// <summary>Creates the effect at its place.</summary>
    public Engine_PostFxAfterUpscale()
    {
        EffectCallbackType = (EffectCallbackTypeEnum)CallbackType;
    }

    /// <summary>
    /// Whether a viewport's scaling mode upscales over several frames, before tone mapping: FSR 2, MetalFX Temporal, DLSS
    /// and FSR 4, by the engine's numbers. The others scale the finished picture, so there is no place before them.
    /// </summary>
    internal static bool IsTemporalUpscaler(int scalingMode) => scalingMode is 2 or 4 or 6 or 7;

    /// <summary>Runs the waiting half of the chain on the upscaled picture.</summary>
    /// <param name="effectCallbackType">Godot's compositor stage.</param>
    /// <param name="renderData">Ephemeral native data, never retained outside this callback.</param>
    public override void _RenderCallback(int effectCallbackType, RenderData renderData) => Chain?.RunAfterUpscale(renderData);
}
