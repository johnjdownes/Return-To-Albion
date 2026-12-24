using System;
using System.Collections.Generic;

namespace Refii.Launcher.Core;

public static partial class RuntimeCVarsGodot
{
    private static IEnumerable<RuntimeCVarDefinition> DisplayDefinitions() =>
    [
        new("display_aspect", DisplayCategory, RuntimeCVarType.String, "16:9",
            "The shape of the window. Picking one narrows the resolution list below to the "
            + "sizes that match it, the way a modern game's video options do.",
            "16:9,16:10,4:3,21:9,32:9",
            Capabilities: SettingCapabilities.DesktopWindow),

        new("display_resolution", DisplayCategory, RuntimeCVarType.String, "1280x720",
            "The window size, chosen from the sizes that fit the aspect ratio above. This "
            + "replaces typing a width and a height by hand.",
            Capabilities: SettingCapabilities.DesktopWindow),

        new(GraphicsPresets.Key, DisplayCategory, RuntimeCVarType.String, GraphicsPresets.DefaultPreset,
            "Overall graphics preset: Ultra Low, Low, Balanced, High, Ultra, or Custom. "
            + "Adjusts shaders, resolution scaling, global illumination, sun and lamp shadow budgets, "
            + "and draw detail together without changing your chosen Look or texture enhancement. "
            + "Changing any preset setting afterwards reads as Custom.",
            "ultra_low|Ultra Low,low|Low,balanced|Balanced,high|High,ultra|Ultra,custom|Custom"),

        new(GraphicsPresets.RevisionKey, DisplayCategory, RuntimeCVarType.Int, "1",
            "The preset revision these settings were last written from; a configuration still on a "
            + "named preset takes that preset's newer values once on its next start."),

        new(GraphicsPresets.BaseKey, DisplayCategory, RuntimeCVarType.String, GraphicsPresets.DefaultPreset,
            "The named graphics preset these settings were last set from; resets go back to it "
            + "while the preset reads as Custom."),

        new("max_fps", DisplayCategory, RuntimeCVarType.Int, "0",
            "Frame rate cap. 0 is uncapped, which with vsync off will run the GPU as hard "
            + "as it can. The SIMULATION is not affected: the guest advances on its own "
            + "fixed step and only the drawing rate changes."),

        new("unfocused_max_fps", DisplayCategory, RuntimeCVarType.Int, "0",
            "Frame rate cap while the game window is unfocused. 0 keeps the configured FPS "
            + "uncapped even in the background; set e.g. 30 to save GPU power when alt-tabbed.",
            Capabilities: SettingCapabilities.DesktopWindow),

        new(Refii.Game.GameFpsCounter.Key, DisplayCategory, RuntimeCVarType.Bool, "false",
            "Show the frame rate, small, in the top left corner of the screen."),

        new("ui_text_style", DisplayCategory, RuntimeCVarType.String, "console",
            "How menu and HUD text is drawn. 'Xbox 360' draws it as thin as the console did: "
            + "each glyph on whole pixels and its edges blended as the 360 blended them. "
            + "'Smooth' draws the font's own antialiased edges, softer and slightly heavier. "
            + "Takes effect the next time the game starts.",
            "console|Xbox 360,smooth|Smooth",
            OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder,
            ApplyTiming: SettingApplyTiming.NextLaunch),

        new("vsync_mode", DisplayCategory, RuntimeCVarType.String, "mailbox",
            "How frames meet the display. 'mailbox' shows the newest finished frame at each "
            + "refresh with no tearing and no cap at a fraction of the refresh rate; 'on' "
            + "waits for every refresh, so a frame that misses one shows at half the rate; "
            + "'adaptive' waits when the frame is fast and tears when it is slow; 'off' "
            + "draws as fast as it can and may tear. Where the driver has no mailbox it falls "
            + "back to 'adaptive', and to 'on' only if that is missing too. Direct3D 12 has no "
            + "'adaptive' (it is 'on' there), and uses 'on' for 'mailbox' on Intel Arc GPUs.",
            "mailbox|Mailbox,on|On,adaptive|Adaptive,off|Off",
            Capabilities: SettingCapabilities.DesktopWindow),

        new(Refii.Core.Engine_LowLatency.Key, DisplayCategory, RuntimeCVarType.String,
            Refii.Core.Engine_LowLatency.Standard,
            "How close the picture is drawn to the game's simulation. The world is drawn between "
            + "the simulation's last two steps, and when a step arrives late a small margin "
            + "absorbs it so motion keeps gliding. 'Standard' allows up to 27 ms of margin; "
            + "'Low' 13 ms; 'Ultra' 7 ms, and from the next launch also draws on the main thread, "
            + "saving up to one more frame where the processor has headroom (it overrides "
            + "render_thread). With less margin a late step is not absorbed: motion carries on "
            + "along its last direction for up to half a step (33 ms) and holds only past that. "
            + "Costs nothing while steps arrive on time.",
            "standard|Standard,low|Low,ultra|Ultra"),
        new("draw_latency_ticks", DisplayCategory, RuntimeCVarType.Double, "0",
            "Overrides low_latency_mode's margin: the most the picture may trail the newest "
            + "simulation step to absorb a late one, in 1/15 s ticks, at most 0.4. 0 follows "
            + "low_latency_mode. With lower values a late step carries motion on along its last "
            + "direction for up to half a step, then holds, instead of gliding through it."),

        new("rendering_driver", DisplayCategory, RuntimeCVarType.String,
            OperatingSystem.IsWindows() ? "d3d12" : "vulkan",
            "The graphics API Godot draws the game with. Windows offers Direct3D 12 (required for HDR) "
            + "or Vulkan; everywhere else it is Vulkan. Takes effect at the next launch.",
            "d3d12|Direct3D 12,vulkan|Vulkan",
            Capabilities: SettingCapabilities.DesktopWindow,
            ApplyTiming: SettingApplyTiming.NextLaunch),

        new("render_thread", DisplayCategory, RuntimeCVarType.Bool, "true",
            "Run Godot's renderer on its own thread, so the frame costs the longer of the "
            + "game update and the draw rather than their sum. Godot marks this mode "
            + "experimental; off follows Godot's default. low_latency_mode 'ultra' turns it off "
            + "whatever this says. Takes effect at the next launch.",
            Capabilities: SettingCapabilities.DesktopWindow,
            ApplyTiming: SettingApplyTiming.NextLaunch),

        new("gpu_profile", DisplayCategory, RuntimeCVarType.Bool, "false",
            "Print Godot's own per-pass GPU profile once a second to the log: shadows, "
            + "opaque, sky, transparent, SDFGI, fog and tonemap, each with its GPU and CPU "
            + "milliseconds. The engine's `--gpu-profile`; costs a little per frame while "
            + "on. Takes effect at the next launch.",
            ApplyTiming: SettingApplyTiming.NextLaunch),

        new("perf_overlay", DisplayCategory, RuntimeCVarType.Bool, "false",
            "Show the live performance overlay from the start: frame rate, frame time, the "
            + "main thread, the render thread's CPU and GPU time, draw calls, video memory, "
            + "and Godot's per-pass GPU split when gpu_profile is on. F5 (key_perf_overlay) "
            + "toggles it in game either way. Costs nothing measurable; it redraws its text four "
            + "times a second."),

        new(Refii.Game.GamePerfOverlay.ModeKey, DisplayCategory, RuntimeCVarType.String, Refii.Game.GamePerfOverlay.Detailed,
            "What the performance overlay shows. 'compact' is one line: frame rate, frame time "
            + "and the 1% low. 'detailed' is every reading. 'graph' is the frame time over the "
            + "last seconds with the average, 1% low and 0.1% low frame rates. Applies at once.",
            "compact|Compact,detailed|Detailed,graph|Graph"),

        new(Refii.Game.GamePerfOverlay.CornerKey, DisplayCategory, RuntimeCVarType.String, Refii.Game.GamePerfOverlay.TopLeft,
            "The screen corner the performance overlay stands in, inside the display's safe "
            + "area. Applies at once.",
            "top_left|Top Left,top_right|Top Right,bottom_left|Bottom Left,bottom_right|Bottom Right"),

        new(Refii.Core.Engine_Handheld.BatteryBadgeKey, DisplayCategory, RuntimeCVarType.Bool, "false",
            "Shows the battery's charge in the top right corner while playing, on a machine with a "
            + "battery. The first run turns it on for a Steam Deck, ROG Ally, Legion Go or MSI Claw. "
            + "Applies at once."),

        // The launcher's own size, a launcher setting: the game never reads it.
        new(LauncherScale.UserScaleKey, DisplayCategory, RuntimeCVarType.Int, "100",
            "How big the launcher's text and controls are, 85 to 150 percent. 100% fits the window; raise it on "
            + "a large or high-DPI screen. Only the launcher uses it: the game itself ignores it. Applies at once."),

        new("renderdoc", DisplayCategory, RuntimeCVarType.Bool, "false",
            "Arm RenderDoc's Vulkan capture layer for the game: F12 or the debug channel's "
            + "`capture` op writes a frame capture (.rdc) into the user data folder's "
            + "captures/. Needs a RenderDoc install (renderdoc_path, or renderdoccmd on PATH, "
            + "or one under ~/.local/share/refii/renderdoc). NOT FOR PLAY: the layer costs most of "
            + "the render thread even when nothing is being captured (measured 66 -> 15 fps), so "
            + "turn it on for a capture session only. Takes effect at the next launch.",
            ApplyTiming: SettingApplyTiming.NextLaunch),

        new("renderdoc_path", DisplayCategory, RuntimeCVarType.String, "",
            "The unpacked RenderDoc directory (the one holding bin/ and lib/), when it is "
            + "not on PATH or under ~/.local/share/refii/renderdoc. Empty searches those."),

        new("render_scale_percent", DisplayCategory, RuntimeCVarType.Int, "100",
            "Renders the 3D world at this percentage of the window and scales it up, "
            + "leaving the UI and text at full resolution. Below 100 buys frame rate on a "
            + "GPU-bound machine; above 100 is supersampling."),

        new(Refii.Core.Engine_DynamicResolution.EnabledKey, DisplayCategory, RuntimeCVarType.Bool, "false",
            "Dynamic resolution: lowers the 3D render scale, 5% at a time and at most once every two "
            + "seconds, when the GPU cannot hold the target frame rate, and raises it again when it has "
            + "room. While it is on it sets the scale between drs_min_scale and drs_max_scale in place of "
            + "render_scale_percent and the FSR quality mode. MSAA is turned off while it is on. "
            + "Menus and text stay sharp. Forward+ only.",
            Capabilities: SettingCapabilities.ForwardPlus),

        new(Refii.Core.Engine_DynamicResolution.TargetKey, DisplayCategory, RuntimeCVarType.Int, "0",
            "The frame rate dynamic resolution holds. Auto (0) uses the frame limit (max_fps) when "
            + "there is one, else the display's refresh rate.",
            "0|Auto,30|30,40|40,45|45,50|50,60|60,72|72,75|75,90|90,100|100,120|120,144|144,165|165,180|180,200|200,240|240",
            Capabilities: SettingCapabilities.ForwardPlus),

        new(Refii.Core.Engine_DynamicResolution.MinKey, DisplayCategory, RuntimeCVarType.Int, "70",
            "The lowest 3D render scale dynamic resolution goes to, in percent of the screen (50-100). "
            + "Above drs_max_scale it is lowered to it.",
            Capabilities: SettingCapabilities.ForwardPlus),

        new(Refii.Core.Engine_DynamicResolution.MaxKey, DisplayCategory, RuntimeCVarType.Int, "100",
            "The highest 3D render scale dynamic resolution goes to, in percent of the screen (70-100). "
            + "It starts here and comes back here when the GPU has room.",
            Capabilities: SettingCapabilities.ForwardPlus),

        new("msaa", DisplayCategory, RuntimeCVarType.Int, "0",
            "Multisample anti-aliasing on the 3D world. Costs memory bandwidth rather than "
            + "shading, so it is usually cheaper than supersampling for the same edge "
            + "quality. It smooths geometry edges only, not shimmer inside a surface.",
            "0|Off,2|2x,4|4x,8|8x",
            Capabilities: SettingCapabilities.ForwardPlus),

        new("screen_space_aa", DisplayCategory, RuntimeCVarType.String, "off",
            "Post-process anti-aliasing: smooths every edge, including shimmer MSAA cannot "
            + "reach, at a small cost. FXAA is the cheapest and the softest; SMAA keeps more "
            + "detail.",
            "off|Off,fxaa|FXAA,smaa|SMAA"),

        new("taa", DisplayCategory, RuntimeCVarType.Bool, "false",
            "Temporal anti-aliasing: accumulates jittered frames, which removes shimmer that "
            + "no other method does, at the price of softness and some ghosting in motion. "
            + "Not applied with FSR 2.2, which is temporal anti-aliasing itself.",
            Capabilities: SettingCapabilities.ForwardPlus),

        new("render_scaler", DisplayCategory, RuntimeCVarType.String, "bilinear",
            "How the 3D world is scaled to the window when it renders below 100%. FSR 1.0 "
            + "sharpens each frame on its own; FSR 2.2 accumulates detail over frames and, at "
            + "Native, is anti-aliasing at full resolution. Nearest is a crisp pixel scale. "
            + "Off by default: the game reaches its frame rate at native resolution.",
            "bilinear|Bilinear,fsr|FSR 1.0,fsr2|FSR 2.2,dlss|NVIDIA DLSS,fsr4|AMD FSR 4,nearest|Nearest",
            Capabilities: SettingCapabilities.ForwardPlus),

        new("fsr_quality", DisplayCategory, RuntimeCVarType.String, "custom",
            "The upscaler's quality mode: the resolution the 3D world renders at before the "
            + "upscaler enlarges it. Custom uses render_scale_percent. Bilinear and Nearest do not "
            + "read it. FSR 1.0 at Native does nothing; the others smooth edges at full resolution.",
            "custom|Custom (render_scale_percent),native|Native (100%),"
            + "ultra_quality|Ultra Quality (77%),quality|Quality (67%),"
            + "balanced|Balanced (59%),performance|Performance (50%),"
            + "ultra_performance|Ultra Performance (33%)",
            Capabilities: SettingCapabilities.ForwardPlus),

        new("fsr_sharpness", DisplayCategory, RuntimeCVarType.Double, "0.2",
            "Sharpening for FSR 1.0, FSR 2.2 and FSR 4: 0 is the sharpest, and sharpness halves "
            + "with each whole step up to 2. 0.2 is Godot's default.",
            Capabilities: SettingCapabilities.ForwardPlus),

        new(Refii.Core.Engine_Rtx.RayReconstructionKey, DisplayCategory, RuntimeCVarType.Bool, "false",
            "DLSS Ray Reconstruction: NVIDIA's trained filter cleans up the ray-traced effects and upscales "
            + "in one step, in place of the engine's own filters. Shadows and reflections keep more "
            + "detail in motion; it costs more than DLSS alone. Works on every RTX card, with the DLSS "
            + "upscaler and at least one ray-traced effect. Post effects then run after the upscaler.",
            Capabilities: SettingCapabilities.ForwardPlus | SettingCapabilities.RtxEngine | SettingCapabilities.RayTracingEngine),

        new(Refii.Core.Engine_Rtx.LatePostKey, DisplayCategory, RuntimeCVarType.Bool, "false",
            "Runs bloom, sun rays, depth of field and tone mapping after DLSS, FSR 4 or FSR 2.2, on the "
            + "full-size picture, instead of before it. Highlights and edges against bright light are "
            + "cleaner; it costs a little more. Always so with Ray Reconstruction. Not with the Classic look.",
            Capabilities: SettingCapabilities.ForwardPlus | SettingCapabilities.RayTracingEngine),

        new(Refii.Core.Engine_Rtx.FrameGenerationKey, DisplayCategory, RuntimeCVarType.String, "off",
            "DLSS Frame Generation: the graphics card makes 1, 2 or 3 extra frames between two drawn "
            + "ones, which smooths motion. The game does not answer the controls any faster, and it "
            + "looks best from about 60 drawn frames a second. 2x needs an RTX 40 card, 3x and 4x an "
            + "RTX 50 card; the game never makes more than the card can. It pauses in menus, loading "
            + "screens, videos and split screen. max_fps counts the drawn frames, before the extra ones.",
            "off|Off,2x|2x,3x|3x,4x|4x",
            Capabilities: SettingCapabilities.ForwardPlus | SettingCapabilities.RtxEngine),

        new("texture_mipmap_bias", DisplayCategory, RuntimeCVarType.Double, "0",
            "Texture sharpness at a distance. Below 100% render scale the bias already "
            + "follows the scale, so an upscaled frame keeps native texture detail; this is "
            + "added to that. Negative is sharper and grainier, positive is softer; -0.75 to "
            + "0 is the useful range."),

        new("anisotropic_filtering", DisplayCategory, RuntimeCVarType.Int, "4",
            "Texture sharpness on surfaces seen at a slant — roads and floors running away "
            + "from the camera. 4x is Godot's default.",
            "0|Off,2|2x,4|4x,8|8x,16|16x"),

        new("debanding", DisplayCategory, RuntimeCVarType.Bool, "false",
            "Adds a trace of noise to hide banding in smooth gradients such as the sky, fog "
            + "and dark interiors."),

        new("borderless", DisplayCategory, RuntimeCVarType.Bool, "false",
            "Drops the window's title bar and border. With a window sized to the monitor "
            + "this is the usual 'borderless fullscreen', which alt-tabs faster than "
            + "exclusive fullscreen.",
            Capabilities: SettingCapabilities.DesktopWindow),

        new("hdr_2d", DisplayCategory, RuntimeCVarType.Bool, "true",
            "World and 2D colour in half floats (on) or 10 bits (off). Off halves the "
            + "colour bandwidth for highlights that clip a little sooner; a change pauses the game "
            + "a few seconds while the GPU's pipelines are rebuilt."),

        new(Refii.Game.GameCanvasResolution.Key, DisplayCategory, RuntimeCVarType.Bool, "false",
            "Touch devices: the window's 2D, and the world's finished image under it, drawn at the game's "
            + "layout size (about 1560 x 739) and stretched to the screen by the copy that shows the "
            + "frame, instead of at the screen's own pixels; the world keeps as many pixels as "
            + "render_scale_percent gives. The tone-map pass and every 2D pass touch about half the "
            + "pixels on a 2280 x 1080 display. The HUD is drawn at that size already; the stretch "
            + "repeats pixels rather than blending them, so text and the touch controls' edges are a "
            + "little uneven, and the target outline is thinner. Takes effect live.",
            Capabilities: SettingCapabilities.Touch),
    ];
}
