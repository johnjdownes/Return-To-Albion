using System.Collections.Generic;
using System;
using System.Linq;

namespace Refii.Launcher.Core;

/// <summary>
/// Settings that belong to the GODOT side of the app, hand maintained.
/// </summary>
/// <remarks>
/// <see cref="RuntimeCVars"/> is generated from the native runtime's own cvar registry — 203 of
/// them — so it cannot describe anything Godot owns, and hand-editing it would last exactly until
/// the next regeneration. This is the other half.
///
/// The names are flat with a prefix rather than a <c>[texture_upscaling]</c> table, because
/// <c>ApplyTomlTable</c> on the native side flattens every table into <c>section_key</c> anyway,
/// so a table buys nothing and changes the key the reader sees.
///
/// The guest reads this same file — the running title's config, which the host bridge states —
/// so it logs <c>Config: unknown cvar</c> once per key for these: they are not in its registry.
///
/// Each says which title it applies to (<see cref="RuntimeCVarDefinition.OwnerTitle"/>): shared
/// code reads all but the few below that only Fable 2's own systems read.
/// </remarks>
public static partial class RuntimeCVarsGodot
{
    public const string Category = "Textures";

    public const string DeveloperCategory = "Developer";

    public const string LightingCategory = "Lighting";

    public const string VideoCategory = "Video";

    /// <summary>
    /// The picture: everything Godot can be asked for that the old GPU/UI categories used to
    /// pretend to offer. The window's own size, mode, monitor and vsync are generated entries
    /// re-homed here (see <c>RuntimeConfig.IsDisplayCVar</c>); these are the ones Godot owns
    /// outright and nothing else could have provided.
    /// </summary>
    public const string DisplayCategory = "Display";

    /// <summary>Discord Rich Presence: the game's name and the player's level, on their profile.</summary>
    public const string PresenceCategory = "Discord";

    /// <summary>The camera and the keyboard and mouse: how the player's hands reach the game.</summary>
    public const string ControlsCategory = "Controls";

    /// <summary>Co-op, beside the runtime's RexNet settings: the panel lists both as one group.</summary>
    public const string MultiplayerCategory = "Multiplayer";

    /// <summary>The HUD's size, the camera's comfort, colour, flashes, hold-to-toggle and subtitles.</summary>
    public const string AccessibilityCategory = "Accessibility";

    /// <summary>
    /// The pub games are Fable 2's (the SWF stack is <c>Titles/Fable2/pubgames</c>; Fable 3's disc
    /// has no .swf): their raster settings are read by the shared texture settings for that stack only.
    /// </summary>
    private static readonly string Fable2PubGames = Refii.Core.Engine_Title.Fable2.Folder;

    /// <summary>
    /// Player two's controller bindings are Fable 2's: its local co-op reads them (the couch screen
    /// settings, coop_screen_mode and its orientation, are both titles').
    /// </summary>
    private static readonly string Fable2LocalCoop = Refii.Core.Engine_Title.Fable2.Folder;

    public static readonly IReadOnlyList<RuntimeCVarDefinition> Definitions =
        [
            ..DisplayDefinitions(),
            ..GraphicsDefinitions(),
            ..ShaderDefinitions(),
            ..PerformanceDefinitions(),
            ..PlatformDefinitions(),
            ..AudioDefinitions(),
            new("decorate_mode_enabled", ControlsCategory, RuntimeCVarType.Bool, "false",
                "Enable free furniture placement through an owned home's Redecorate option. Furniture layouts are kept with the character's save.",
                // Read only by Titles/Fable2/game/GameDecorate.cs (Engine_DecorateCatalog.Setting).
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new("developer_menu_enabled", DeveloperCategory, RuntimeCVarType.Bool, "false",
                "Show the Refii debug overlay in game \u2014 guest state, the save loader and "
                + "the Lua console. Off is the shipping default; the overlay is a development "
                + "fixture and draws over the game's own UI.",
                // Read only by Titles/Fable2/game/GameUi.cs.
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new("video_skip", VideoCategory, RuntimeCVarType.Bool, "true",
                "Let a mouse click or the A button skip a full-screen movie. The game's own "
                + "rules still apply to the movies it marks unskippable."),
            new("video_skip_after", VideoCategory, RuntimeCVarType.Double, "0.35",
                "Seconds a movie has to be on screen before a click or A can skip it, so the "
                + "press that started it does not also end it."),
            new(Refii.Game.GameStartup.SkipVideosKey, VideoCategory, RuntimeCVarType.Bool, "false",
                "Skip the logo videos when the game starts."),
            new(Refii.Save.Engine_SaveBackups.Key, "Gameplay", RuntimeCVarType.Int, "3",
                "How many backups of each save to keep (0-10). Each time the game saves, a copy of that save "
                + "goes to Backups beside it and the oldest beyond this many is dropped. 0 takes no new backups "
                + "and keeps the ones already taken. The Saves page restores one."),
            new(Refii.Core.Engine_PhotoMode.SupersampleKey, "Gameplay", RuntimeCVarType.Int, "1",
                "How many times the screen's size Photo Mode renders a photo at (1, 2 or 4): 2 turns a 1080p "
                + "screen into a 4K photo. Capped at 8K on a desktop and 4K on a phone. Photo Mode's Photo size row sets it too.",
                "1|1x,2|2x,4|4x"),
            new(Refii.Core.Engine_FocusPause.Key, "Gameplay", RuntimeCVarType.Bool, "false",
                "Pause the game when its window loses focus (another window is clicked, or Alt+Tab), as if Start "
                + "were pressed. Offline single-player only: a co-op or online game never pauses. Desktop only.",
                Capabilities: SettingCapabilities.DesktopWindow),
            new(Refii.Core.Engine_Screenshot.HideHudKey, "Gameplay", RuntimeCVarType.Bool, "false",
                "Take screenshots (the Screenshot key, F12) without the HUD and menus. Photo Mode's photos never show them."),
            new(Refii.Ui.Engine_AchievementToastMode.Key, "Gameplay", RuntimeCVarType.String,
                Refii.Ui.Engine_AchievementToastMode.Full,
                "What an achievement unlock shows: the toast and a chime, the toast alone, or nothing. "
                + "Unlocks are kept and listed on the Achievements page either way.",
                Refii.Ui.Engine_AchievementToastMode.AllowedValues),
            new(Refii.Ui.Engine_UiGameplayOptions.AutoRepairKey, "Gameplay", RuntimeCVarType.Bool, "false",
                "Repair your worn buildings automatically, as the world map's Repair All does: cheapest first while "
                + "your gold lasts, with the same notice. Fable II only.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Ui.Engine_UiGameplayOptions.WorldMapPictureFirstKey, "Gameplay", RuntimeCVarType.Bool, "true",
                "Open Quests/Maps on the drawn map of Albion, where a region's medallion opens its stops. Off, the screen "
                + "opens on the plain lists as it did, and the Map row stays at the top of them. Fable II only.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Net.Engine_CoopChat.Key, "Gameplay", RuntimeCVarType.Bool, "false",
                "Text chat with your online co-op partner: a Send a message row on the Multiplayer page, and their "
                + "messages shown as notices. Both players need it on. Blocked players' messages are never shown."),
            new(Refii.Launcher.LauncherApp.SkipLauncherKey, VideoCategory, RuntimeCVarType.Bool, "false",
                "Skip the launcher window on startup when a ready installation exists and launch directly into the game."),
            new("fx_weapon_augment_always_active", "Gameplay", RuntimeCVarType.Bool, "true",
                "Keep weapon augmentation particle effects (sparkles, elemental glows) active and playing continuously "
                + "while moving (walking and running) rather than stopping like the original 2008 release. Default is on.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new("lighting_debug_view", DeveloperCategory, RuntimeCVarType.Int, "0",
                "Isolate one lighting term on every lit surface, to attribute a bad colour to "
                + "the term carrying it. Off draws the frame; every other mode replaces it with "
                + "one term.",
                "0|Off,1|Bake and ambient only,2|Direct light only,3|Raw albedo,"
                + "4|Normal-map darkening,5|Bake mode,6|Sun shadow term,7|Sun NdotL (signed),"
                + "8|View-space normal,9|Direct light on white,10|Front/back facing,11|Ambient occlusion"),
            new(Refii.Game.GameGcStress.Key, DeveloperCategory, RuntimeCVarType.Int, "0",
                "Testing: a background thread forces a garbage collection of the young "
                + "generations every this many milliseconds, to test race conditions under heavy GC pressure. "
                + "Slows the game; 0 is off. Takes effect at the next launch.",
                ApplyTiming: SettingApplyTiming.NextLaunch),
            new("hitch_log_ms", DeveloperCategory, RuntimeCVarType.Int, "200",
                "Testing: a frame slower than this many milliseconds is written to the log with "
                + "what moved during it and what it made for the first time (effect textures, "
                + "entity nodes, clip decodes). Takes effect at the next launch.",
                ApplyTiming: SettingApplyTiming.NextLaunch),
            new("debug_channel", DeveloperCategory, RuntimeCVarType.Bool, "false",
                "Open the loopback debug channel at launch and publish its handshake file, "
                + "the same as launching with REFII_DEBUG_PORT=1. Off for players."),
            new("tracy", DeveloperCategory, RuntimeCVarType.Bool, "false",
                "The game's own Tracy profiler: captures are started, read and saved in the dev "
                + "menu (F6). It records the game and its threads only, inside the game. Takes effect at the next launch.",
                ApplyTiming: SettingApplyTiming.NextLaunch),
            new("tracy_advanced", DeveloperCategory, RuntimeCVarType.Bool, "false",
                "Adds CPU sampling with call stacks and context switches for the game's threads "
                + "to Tracy captures (needs tracy). Takes effect at the next launch.",
                ApplyTiming: SettingApplyTiming.NextLaunch),
            new("postfx_dump_period", DeveloperCategory, RuntimeCVarType.Int, "0",
                "Print the tone-mapping histogram, the adapted bounds, the exposure and the "
                + "bloom coverage every N frames. 0 is off. This reads back from the GPU and "
                + "stalls the device, so it is a diagnostic, not something to leave on."),
            new("postfx_flicker_trap", DeveloperCategory, RuntimeCVarType.Double, "0",
                "Arm the flicker trap: keep the last 48 rendered frames on the GPU and write "
                + "them out as PNGs under user://flicker when the scene's mean luminance jumps "
                + "by more than this ratio between consecutive frames (0 is off)."),
            new("camera_invert_y", ControlsCategory, RuntimeCVarType.Bool, "false",
                "Invert the camera's up and down, as the console's own profile setting: a new " +
                "game starts from it, and the game's Controls page overrides it per save."),
            new("camera_invert_x", ControlsCategory, RuntimeCVarType.Bool, "false",
                "Invert the camera's left and right, on the stick and the mouse. The game has no " +
                "setting of its own for this."),
            new("first_person_view", ControlsCategory, RuntimeCVarType.Bool, "false",
                "Play in first person. Also switched in play from the controller's Back wheel or the keyboard's H; "
                + "the choice is kept for next time.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new("first_person_fov", ControlsCategory, RuntimeCVarType.Int, "80",
                "Field of view in first person, 50-120 degrees (the game's own first-person look is 75).",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new("first_person_aim_in_view", ControlsCategory, RuntimeCVarType.Bool, "true",
                "In first person, aim a gun from the eyes with a centre crosshair instead of switching to the "
                + "over-the-shoulder camera. Applies to the player this machine's mouse and first pad drive.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new("first_person_spell_aim", ControlsCategory, RuntimeCVarType.Bool, "true",
                "In first person, a spell charged while the game holds a target is aimed at the enemy nearest the "
                + "centre of the view instead of the one the game picked. Spells cast around you are left as they are.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Ui.Engine_FirstPersonCrosshair.Key, ControlsCategory, RuntimeCVarType.Bool, "true",
                "Show a small dot at the centre of the view while in first person and not aiming.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Ui.Engine_FirstPersonHitMarker.Key, ControlsCategory, RuntimeCVarType.Bool, "true",
                "Show a short arc at the edge of the view, pointing towards whoever hit you, while in first person.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Camera.Engine_FirstPersonEye.FollowKey, ControlsCategory, RuntimeCVarType.Int, "100",
                "How much the first-person view follows the hero's body when it ducks, rolls, kneels or falls, "
                + "0 to 100 percent. 0 keeps the eye where the game puts it."),
            new("first_person_keep_actions", ControlsCategory, RuntimeCVarType.Bool, "true",
                "In first person, opening a chest, picking something up, knocking on a door, pulling a switch or "
                + "reading stays in the first-person view instead of cutting to the game's own camera and back.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Camera.Engine_CameraTransition.SmoothKey, ControlsCategory, RuntimeCVarType.Bool, "true",
                "Blend the picture when the game cuts the camera into or out of first person (a ladder, a guild "
                + "door, a finisher) instead of jumping."),
            new(Refii.Camera.Engine_CameraComfort.FirstPersonShakeKey, ControlsCategory, RuntimeCVarType.Int, "40",
                "How much of the game's camera shake is shown in first person, 0 to 100 percent of the Camera "
                + "Shake setting."),
            new(Refii.Camera.Engine_FirstPersonEffectFade.Key, ControlsCategory, RuntimeCVarType.Double, "0.65",
                "How much particle effects within about a metre of the eye are thinned out in first person (ordinary, additive, "
                + "subtractive and darkening particles, the additive glow layer, spell particles and spell circles; not distortion "
                + "effects), so a spell cast around you can be seen through. 0 leaves them as the game draws them; effects are never removed."),
            new(Refii.Camera.Engine_PadAimTurn.TurnSpeedKey, ControlsCategory, RuntimeCVarType.Int, "100",
                "How fast the controller's right stick turns the first-person view, 50 to 200 percent of the game's "
                + "own speed. The mouse is unaffected.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Camera.Engine_CameraComfort.FovKey, AccessibilityCategory, RuntimeCVarType.Double, "0",
                "Widens (up to +20) or narrows (down to -10) the view in play, in degrees. Scripted shots and "
                + "cutscenes keep their own framing. Moves the picture only: the game's camera is unchanged."),
            new(Refii.Camera.Engine_CameraComfort.DistanceKey, AccessibilityCategory, RuntimeCVarType.Double, "0",
                "Pulls the camera back (up to 3 m) or brings it in (down to -1 m) in play. Indoors, while "
                + "aiming and in cutscenes it does not pull back, as nothing stops it at a wall."),
            new(Refii.Camera.Engine_CameraComfort.ShakeKey, AccessibilityCategory, RuntimeCVarType.Int, "100",
                "How much of the game's camera shake is shown, 0 to 100 percent."),
            new(Refii.Core.Engine_Accessibility.HudScaleKey, AccessibilityCategory, RuntimeCVarType.Int, "100",
                "The HUD's size, 75 to 150 percent. Each piece grows or shrinks about its own corner or edge."),
            new(Refii.Core.Engine_Accessibility.HudSafeZoneKey, AccessibilityCategory, RuntimeCVarType.Int, "100",
                "How much of the screen the HUD may use, 80 to 100 percent: lower pulls every piece in from "
                + "the edges, for a TV that crops its picture."),
            new(Refii.Core.Engine_Accessibility.MenuTextScaleKey, AccessibilityCategory, RuntimeCVarType.Int, "100",
                "The text size in the in-game menus (pause book, options, inventory, map, logbook), 75 to 125 "
                + "percent. The HUD, subtitles, loading screens and credits are not changed."),
            new(Refii.Core.Engine_Accessibility.ColorblindModeKey, AccessibilityCategory, RuntimeCVarType.String, "off",
                "Colour-blind correction over the whole screen: shifts colours so those a colour vision "
                + "deficiency confuses are easier to tell apart.",
                "off|Off,protanopia|Protanopia (red),deuteranopia|Deuteranopia (green),tritanopia|Tritanopia (blue)"),
            new(Refii.Core.Engine_Accessibility.ColorblindStrengthKey, AccessibilityCategory, RuntimeCVarType.Int, "100",
                "How strongly the colour-blind correction shifts colours, 0 to 100 percent."),
            new(Refii.Core.Engine_Accessibility.ReduceFlashesKey, AccessibilityCategory, RuntimeCVarType.Bool, "false",
                "Fewer screen flashes: no drunk screen warp, and lightning flashes at a quarter of their brightness."),
            new(Refii.Core.Engine_Accessibility.HoldToggleSprintKey, AccessibilityCategory, RuntimeCVarType.Bool, "false",
                "Press the sprint key once to start running and again to stop. Keyboard only: a controller's "
                + "sprint button is also its confirm button."),
            new(Refii.Core.Engine_Accessibility.HoldToggleLockOnKey, AccessibilityCategory, RuntimeCVarType.Bool, "false",
                "Press the target lock (left trigger, right mouse button) once to lock on and again to let go."),
            new(Refii.Core.Engine_Accessibility.HoldToggleAimKey, AccessibilityCategory, RuntimeCVarType.Bool, "false",
                "Press the first-person aim view (left bumper, middle mouse button) once to enter and again to leave."),
            new(Refii.Core.Engine_Accessibility.HoldToggleWheelsKey, AccessibilityCategory, RuntimeCVarType.Bool, "false",
                "Press the expression wheel or spell menu (Back, right trigger) once to open and again to close."),
            new(Refii.Core.Engine_Accessibility.SubtitleSizeKey, AccessibilityCategory, RuntimeCVarType.String, "default",
                "How large subtitles are drawn.",
                "small|Small,default|Default,large|Large,larger|Larger"),
            new(Refii.Core.Engine_Accessibility.SubtitleBackdropKey, AccessibilityCategory, RuntimeCVarType.String, "light",
                "The box behind subtitles: none, the HUD's see-through panel, or a nearly solid one.",
                "off|Off,light|See-through,solid|Solid"),
            new("controller_vibration", ControlsCategory, RuntimeCVarType.Bool, "true",
                "Rumble the controller as the console did: hits taken and landed, blocks, shots, " +
                "spells, landings and the near-death heartbeat."),
            new(Refii.Game.GameInput.VibrationStrengthKey, ControlsCategory, RuntimeCVarType.Int,
                Refii.Core.Engine_Platform.IsMobileOs ? "50" : "100",
                "How strong vibration is, as a percentage of what the game asks for, on a controller or handheld vibrator "
                + "(0-200; past 100 weak effects are felt harder). controller_vibration turns it off."),
            new(Refii.Core.Engine_ControllerOptions.GyroModeKey, ControlsCategory, RuntimeCVarType.String, "off",
                "Turns the camera by turning a controller that has a gyro: never, only while aiming, or always.",
                "off|Off,aim|While aiming,always|Always"),
            new(Refii.Core.Engine_ControllerOptions.GyroSensitivityKey, ControlsCategory, RuntimeCVarType.Double, "1",
                "Degrees the camera turns for each degree the controller turns (0.1-4)."),
            new(Refii.Core.Engine_ControllerOptions.LightbarKey, ControlsCategory, RuntimeCVarType.String, "health",
                "What a controller's light shows (DualSense, DualShock 4): the hero's health, their morality, or nothing.",
                "off|Off,health|Health,morality|Morality"),
            new(Refii.Core.Engine_ControllerOptions.SouthpawKey, ControlsCategory, RuntimeCVarType.Bool, "false",
                "Swaps the sticks: the right stick moves and the left stick turns the camera."),
            new(Refii.Core.Engine_ControllerOptions.ConfirmSwapKey, ControlsCategory, RuntimeCVarType.Bool, "false",
                "On a Nintendo controller, the button printed A confirms (the game reads the south button by default)."),
            new(Refii.Core.Engine_ControllerOptions.PauseOnDisconnectKey, ControlsCategory, RuntimeCVarType.Bool, "true",
                "Opens the pause menu when player one's controller goes away during play."),
            new(Refii.Game.GameInput.GamepadHostCameraKey, ControlsCategory, RuntimeCVarType.Bool, "true",
                "Turn the camera with the controller's right stick at the display's frame rate, the "
                + "way the mouse turns it: the turn shows the frame you push the stick, with no easing. "
                + "On while the controller is the device in use and the free camera is up; a target "
                + "lock, aiming, first person and menus keep the console's stick. Off keeps the "
                + "console's camera, which reads the stick 15 times a second and eases into turns.",
                // Engine_PadHostCamera posts SACCamera's turn: Fable 2's camera, read only there.
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Game.GameInput.LeftDeadzoneKey, ControlsCategory, RuntimeCVarType.Int, "0",
                "The left stick's dead zone, in percent of its travel. 0 keeps the game's own (24%). "
                + "Lower makes small pushes count on a pad that rests near the centre; full travel "
                + "still reaches full speed.",
                // Shaped onto the guest deadzones only Fable 2 states (Engine_TitleGame.GuestStickDeadzones).
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Game.GameInput.RightDeadzoneKey, ControlsCategory, RuntimeCVarType.Int, "0",
                "The right stick's dead zone, in percent of its travel. 0 keeps the game's own (27%). "
                + "Lower lets the camera answer smaller pushes.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new(Refii.Game.GameInput.CameraCurveKey, ControlsCategory, RuntimeCVarType.Double, "1.0",
                "The right stick's response curve. 1.0 is linear, as the console; higher values turn "
                + "slowly for small pushes and fast at full push, for finer aiming.",
                OwnerTitle: Refii.Core.Engine_Title.Fable2.Folder),
            new("mouse_sensitivity", ControlsCategory, RuntimeCVarType.Double, "1.0",
                "How far the camera turns for a given mouse movement. 1.0 is the default; 2.0 " +
                "turns twice as far."),
            new("mouse_zoom_sensitivity", ControlsCategory, RuntimeCVarType.Bool, "true",
                "Scale mouse aiming sensitivity with zoomed field of view so zoomed sights move at " +
                "the same screen speed as normal aiming."),
            new("mouse_input", ControlsCategory, RuntimeCVarType.Bool, "true",
                "Allow the mouse to control the camera, menus and actions. Off completely disables " +
                "mouse look, clicks and pointer navigation, keeping the cursor free and input on the " +
                "controller or keyboard."),
            new("mouse_lock", ControlsCategory, RuntimeCVarType.Bool, "true",
                "Lock the mouse cursor inside the game window during play. Off keeps the cursor visible " +
                "and free to move outside the window (convenient for multi-monitor setups or while developing)."),
            new(Refii.Camera.Engine_CameraScreens.ModeKey, MultiplayerCategory, RuntimeCVarType.String, "split",
                "The local co-op screen. Shared: one screen and one camera, and the players stay within "
                + "the camera's reach of each other, as the original game does. Split: each player gets "
                + "their own camera and their own half of the screen and HUD for the whole game, and both "
                + "roam freely. Split when apart: one shared screen while the players are close, a half "
                + "each as soon as they move past the shared camera's reach, and shared again when they "
                + "come back; both roam freely. Menus open over the whole screen and name their player. "
                + "Takes effect at once.",
                "shared|Shared screen,split|Split screen,hybrid|Split when apart"),
            new(Refii.Game.GameSplitView.OrientationKey, MultiplayerCategory, RuntimeCVarType.String, "vertical",
                "How a split screen divides the window, split or split when apart. Vertical puts player "
                + "one on the left and player two on the right; horizontal puts player one on top and "
                + "player two below. Takes effect at once.",
                "vertical|Vertical (side by side),horizontal|Horizontal (top and bottom)"),
            new("discord_presence", PresenceCategory, RuntimeCVarType.Bool, "true",
                "Show the game you are playing and the level you are in on your "
                + "Discord profile while Discord is running."),
            ..KeyBindings(),
            new("glyph_style", ControlsCategory, RuntimeCVarType.String, "auto",
                "The button prompts on the controller: Automatic draws the glyphs of the controller "
                + "you are holding (PlayStation, Switch or Xbox, detected per controller); or always "
                + "draw one style. The keyboard keeps its keycaps. The game's Options > Controls > "
                + "Controller and Keyboard page edits the same setting.",
                "auto|Automatic (follow the controller),xbox|Xbox,playstation|PlayStation,switch|Switch"),
            new("glyph_pack", ControlsCategory, RuntimeCVarType.String, "",
                "A glyph pack: your own button art, drawn in place of the built-in prompts. Put PNGs "
                + "named by button (a, b, x, y, lb, rb, lt, rt, start, back, ls, rs, dpad, dpad_up ...; "
                + "key_e, key_space ... for keyboard keys) in a folder under glyphs in the game's user "
                + "data folder and enter the folder's name here; a mod can share a pack as glyphs/<name>/. "
                + "Missing buttons use the selected style. Empty is the built-in glyphs."),
            ..ControllerBindings(),
        ];

    /// <summary>
    /// One setting per game button per player, from <see cref="Refii.Core.Engine_PadRemap"/>: which
    /// physical inputs press it. Player two's are Fable 2's (its local co-op).
    /// </summary>
    private static IEnumerable<RuntimeCVarDefinition> ControllerBindings()
    {
        for (int player = 1; player <= 2; player++)
        {
            for (int i = 0; i < Refii.Core.Engine_PadRemap.Count; i++)
            {
                var game = (Refii.Core.PadInput)i;
                string name = Refii.Core.Engine_PadRemap.Name(game);
                yield return new RuntimeCVarDefinition(
                    Refii.Core.Engine_PadRemap.SettingKey(player, game), ControlsCategory, RuntimeCVarType.String, "",
                    $"Player {player}: the physical controller button(s) that press the game's {name} button, by "
                    + "position (A is the bottom face button on every controller): a comma list of A B X Y LB RB "
                    + "LT RT L3 R3 Start Back DpadUp DpadDown DpadLeft DpadRight; empty keeps "
                    + $"{name}, none unbinds. Mods' controller bindings follow it. The game's Options > Controls "
                    + "page edits the same setting.",
                    OwnerTitle: player == 2 ? Fable2LocalCoop : null);
            }
        }
    }

    /// <summary>
    /// One setting per keyboard and mouse action, from the game's own table so the defaults live
    /// in one place: a comma list of key names, or MouseLeft / MouseRight / MouseMiddle /
    /// Mouse4 / Mouse5.
    /// </summary>
    private static IEnumerable<RuntimeCVarDefinition> KeyBindings() => KeyBindingsOf(Refii.Game.GameInput.KeyActions);

    private static IEnumerable<RuntimeCVarDefinition> KeyBindingsOf(IEnumerable<Refii.Game.GameInput.KeyAction> actions) =>
        actions.Select(action => new RuntimeCVarDefinition(
            "key_" + action.Name, ControlsCategory, RuntimeCVarType.String, action.Defaults,
            action.Description + (action.Defaults.Length == 0 ? " Unbound by default." : " Default: " + action.Defaults + ".")));

    /// <summary>
    /// <paramref name="title"/>'s own keyboard table as settings: its names, descriptions and
    /// defaults (Fable 3's <c>key_pause</c> is "Escape", Fable 2's "Escape,Tab"). <see cref="Definitions"/>
    /// holds the table of the title active when it was built — in the launcher, Fable 2's — so a
    /// title's file is written from this, never from that.
    /// </summary>
    public static IReadOnlyList<RuntimeCVarDefinition> KeyBindingsOf(Refii.Core.Engine_Title title) =>
        KeyBindingsOf(Refii.Core.Engine_TitleGame.For(title).Input.KeyActions).ToList();

    /// <summary>Whether <paramref name="name"/> is a key of a title's keyboard table (not a mod's dotted binding).</summary>
    public static bool IsKeyBinding(string name) => KeyBindingNames.Contains(name);

    private static HashSet<string>? _keyBindingNames;

    /// <summary>Every title's keyboard table as setting names; the tables are fixed, so built once.</summary>
    private static HashSet<string> KeyBindingNames
    {
        get
        {
            if (_keyBindingNames is { } built)
            {
                return built;
            }

            var names = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (Refii.Game.GameInput.KeyAction action in Refii.Game.GameInput.DefaultKeyActions)
            {
                names.Add("key_" + action.Name);
            }

            foreach (Refii.Core.Engine_Title title in Refii.Core.Engine_Title.All)
            {
                foreach (Refii.Game.GameInput.KeyAction action in Refii.Core.Engine_TitleGame.For(title).Input.KeyActions)
                {
                    names.Add("key_" + action.Name);
                }
            }

            return _keyBindingNames = names;
        }
    }

    /// <summary>The group a mod's rebindable actions sit under: the Controls group, titled by the mod.</summary>
    public static string ModControlsCategory(string title) => ControlsCategory + ": " + title;

    /// <summary>
    /// THE MODS' ACTIONS, read from every enabled mod's input.json when the panel loads
    /// (<see cref="RuntimeCVarSet.Refresh"/>): the same <c>key_&lt;mod&gt;.&lt;action&gt;</c> /
    /// <c>pad_&lt;mod&gt;.&lt;action&gt;</c> keys the game's Options › Controls page writes, one group
    /// per mod under its title. THE DEFAULT IS EMPTY, never the file's binding: the launcher writes
    /// every setting it offers, and an empty value is what the game reads as "the mod's own", so a
    /// save of the panel pins nothing and a later change to the mod's file still reaches the
    /// player — the game's page shows the same row as Default. <c>none</c> unbinds.
    /// </summary>
    /// <summary>
    /// Reads rebindable mod actions across every registered title.
    /// </summary>
    public static IEnumerable<RuntimeCVarDefinition> ModBindings(
        IReadOnlyDictionary<string, string>? modsRootsByTitleKey = null)
    {
        foreach (Refii.Core.Engine_Title title in Refii.Core.Engine_Title.All)
        {
            RuntimeCVarDefinition[] defs;
            try
            {
                string? overrideRoot = null;
                modsRootsByTitleKey?.TryGetValue(title.Key, out overrideRoot);
                defs = ModBindingsForTitle(title, overrideRoot).ToArray();
            }
            catch (Exception exception)
            {
                if (!Refii.Core.Engine_AppRoot.IsTestHost)
                {
                    Godot.GD.PushWarning("[settings] the mods' Controls rows could not be read: " + exception.Message);
                }
                continue;
            }

            foreach (RuntimeCVarDefinition def in defs)
            {
                yield return def;
            }
        }
    }

    /// <summary>
    /// Reads rebindable mod actions for <paramref name="title"/> from its enabled mod packages
    /// (<c>.f2mod</c> for Fable 2, <c>.f3mod</c> for Fable 3), tagging each definition with
    /// <see cref="RuntimeCVarDefinition.OwnerTitle"/> set to <c>title.Folder</c>.
    /// </summary>
    public static IEnumerable<RuntimeCVarDefinition> ModBindingsForTitle(
        Refii.Core.Engine_Title title,
        string? modsRootOverride = null)
    {
        string modsRoot = !string.IsNullOrEmpty(modsRootOverride)
            ? modsRootOverride!
            : (title == Refii.Core.Engine_Title.Active
                ? Refii.Assets.Engine_GameAssets.ModsRoot
                : Refii.Mods.ModWorkspace.GetDefaultModsRoot(title.AssetsDirectory));

        var titles = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var installs = new System.Collections.Generic.Dictionary<string, Refii.Mods.ModInstall>(StringComparer.OrdinalIgnoreCase);
        foreach (Refii.Mods.ModInstall install in Refii.Mods.ModWorkspace.DiscoverModInstalls(modsRoot, title.ModExtension))
        {
            titles[install.Name] = Refii.Mods.ModText.TitleOf(install);
            installs[install.Name] = install;
        }

        IEnumerable<Refii.Mods.ModInput.Action> actions = Refii.Mods.ModInput
            .ReadDeclaredFromJson(modsRoot, title.ModExtension)
            .Select(action =>
                installs.TryGetValue(action.Mod, out Refii.Mods.ModInstall? install)
                    ? action with { Label = Refii.Mods.ModText.ForMod(install, action.Label) }
                    : action);
        return ModBindings(
            actions,
            mod => titles.TryGetValue(mod, out string? modTitle) ? modTitle : mod,
            ownerTitle: title.Folder);
    }

    /// <summary>The definitions for <paramref name="actions"/>: a key row where keys are declared, a pad row where buttons or triggers are.</summary>
    public static IEnumerable<RuntimeCVarDefinition> ModBindings(
        IEnumerable<Refii.Mods.ModInput.Action> actions,
        Func<string, string> title,
        string? ownerTitle = null)
    {
        foreach (Refii.Mods.ModInput.Action action in actions)
        {
            string category = ModControlsCategory(title(action.Mod));
            if (action.Keys.Count != 0)
            {
                string keys = string.Join(",", action.Keys.Select(Refii.Mods.ModInputUi.KeyName));
                yield return new RuntimeCVarDefinition(
                    Refii.Mods.ModInput.KeySettingKey(action), category, RuntimeCVarType.String, string.Empty,
                    action.Label + " on the keyboard: a comma list of key names (F, Ctrl, Space, F5, BracketLeft ...); " +
                    "empty keeps the mod's own (" + keys + "), none unbinds. The game's Options > Controls page edits the same setting.",
                    OwnerTitle: ownerTitle);
            }

            if (action.Buttons.Count != 0 || action.Triggers.Count != 0)
            {
                yield return new RuntimeCVarDefinition(
                    Refii.Mods.ModInput.PadSettingKey(action), category, RuntimeCVarType.String, string.Empty,
                    action.Label + " on the pad: a comma list of the game's buttons A B X Y LB RB LT RT L3 R3 Start Back DpadUp DpadDown " +
                    "DpadLeft DpadRight or JoyButton names (your controller remap applies first); empty keeps the mod's own (" +
                    Refii.Mods.ModInput.DeclaredPadText(action) + "), none unbinds. " +
                    "The game's Options > Controls page edits the same setting.",
                    OwnerTitle: ownerTitle);
            }
        }
    }
}

/// <summary>
/// Every runtime setting: the generated native ones and the hand-maintained Godot ones.
/// </summary>
/// <remarks>
/// Everything that reads, writes or displays settings goes through this rather than through
/// <see cref="RuntimeCVars.Definitions"/> directly, so a Godot-side setting is a real setting —
/// it gets a type, a default, a description and a place in the settings panel, and the writer
/// emits it rather than treating it as debris.
///
/// <see cref="All"/> is every title's; <see cref="Active"/> is what the active title's screen
/// lists and its config file holds.
/// </remarks>
public static class RuntimeCVarSet
{
    private static IReadOnlyList<RuntimeCVarDefinition>? _all;
    private static Dictionary<string, RuntimeCVarDefinition>? _byName;

    /// <summary>Every title's settings: shared CVars, title-owned CVars, and per-title mod bindings.</summary>
    public static IReadOnlyList<RuntimeCVarDefinition> All => _all ??= Build();

    /// <summary>O(1) lookup by setting key across <see cref="All"/>.</summary>
    public static bool TryGet(
        string name,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out RuntimeCVarDefinition? definition)
    {
        Dictionary<string, RuntimeCVarDefinition>? map = _byName;
        if (map is null)
        {
            IReadOnlyList<RuntimeCVarDefinition> all = All;
            map = new Dictionary<string, RuntimeCVarDefinition>(all.Count, StringComparer.Ordinal);
            foreach (RuntimeCVarDefinition item in all)
            {
                map.TryAdd(item.Name, item);
            }

            _byName = map;
        }

        return map.TryGetValue(name, out definition);
    }

    /// <summary>Registered default value for <paramref name="name"/>, or empty when unknown.</summary>
    public static string DefaultOf(string name) =>
        TryGet(name, out RuntimeCVarDefinition? definition) ? definition!.DefaultValue : string.Empty;

    /// <summary>
    /// The settings <paramref name="title"/> reads, in <see cref="All"/>'s order, its keyboard rows
    /// from its own table (<see cref="RuntimeCVarsGodot.KeyBindingsOf(Refii.Core.Engine_Title)"/>) in
    /// the place the built table's rows stood.
    /// </summary>
    public static IReadOnlyList<RuntimeCVarDefinition> For(Refii.Core.Engine_Title title)
    {
        IReadOnlyList<RuntimeCVarDefinition> keys = RuntimeCVarsGodot.KeyBindingsOf(title);
        var result = new List<RuntimeCVarDefinition>();
        bool placed = false;
        foreach (RuntimeCVarDefinition definition in All)
        {
            if (!definition.AppliesTo(title))
            {
                continue;
            }

            if (RuntimeCVarsGodot.IsKeyBinding(definition.Name))
            {
                if (!placed)
                {
                    result.AddRange(keys);
                    placed = true;
                }

                continue;
            }

            result.Add(definition);
        }

        if (!placed)
        {
            result.AddRange(keys);
        }

        return result;
    }

    /// <summary>The active title's settings (<see cref="Refii.Core.Engine_Title.Active"/>).</summary>
    public static IReadOnlyList<RuntimeCVarDefinition> Active => For(Refii.Core.Engine_Title.Active);

    /// <summary>
    /// Rebuilds the unified setting catalog across all titles, reading enabled mod input bindings
    /// from each title's mods folder (or optional <paramref name="modsRootsByTitleKey"/> overrides).
    /// </summary>
    public static void Refresh(IReadOnlyDictionary<string, string>? modsRootsByTitleKey = null)
    {
        _byName = null;
        _all = Build(modsRootsByTitleKey);
    }

    private static IReadOnlyList<RuntimeCVarDefinition> Build(
        IReadOnlyDictionary<string, string>? modsRootsByTitleKey = null)
    {
        var all = RuntimeCVars.Definitions
            .Select(def => RuntimeConfig.IsDisplayCVar(def.Name)
                ? def with { Capabilities = SettingCapabilities.DesktopWindow }
                : def)
            .Concat(
                // The generated list WINS on a name collision. If the native runtime ever grows a
                // cvar of the same name, its type and description are the authoritative ones and
                // a stale hand-written duplicate must not shadow them.
                RuntimeCVarsGodot.Definitions.Where(
                    godot => !RuntimeCVars.Definitions.Any(
                        native => native.Name == godot.Name)))
            .ToList();

        if (modsRootsByTitleKey is null)
        {
            all.AddRange(RuntimeCVarsGodot.ModBindings().Where(mod => all.All(known => known.Name != mod.Name)));
        }
        else
        {
            all.AddRange(RuntimeCVarsGodot.ModBindings(modsRootsByTitleKey).Where(mod => all.All(known => known.Name != mod.Name)));
        }

        return all;
    }
}
