#if TOOLS
using Godot;

namespace Refii.Assets;

/// <summary>Switches the editor's main screen between the Mod Studio workspace and Godot's own 3D view.</summary>
/// <remarks>The Mod Studio also has a side dock with the same title, and a dock is looked up by title,
/// so the workspace is kept here instead of being searched for.</remarks>
internal static class EditorScreens
{
    /// <summary>The Mod Studio's main screen dock, while the plugin is enabled.</summary>
    internal static EditorDock? ModStudio { get; set; }

    /// <summary>Shows the Mod Studio workspace. Does nothing while it does not exist.</summary>
    internal static void ShowModStudio()
    {
        if (ModStudio is not null && GodotObject.IsInstanceValid(ModStudio))
        {
            ModStudio.MakeVisible();
        }
    }

    /// <summary>Shows the editor's 3D view.</summary>
    internal static void Show3D() => EditorInterface.Singleton.GetDockByName("3D")?.MakeVisible();
}
#endif
