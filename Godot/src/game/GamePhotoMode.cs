using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Refii.Core;
using Refii.Host;
using Refii.Ui;

namespace Refii.Game;

/// <summary>
/// Photo mode: F11, or a controller's way in, holds the world and hands the camera to the player. A
/// controller reaches it from the shared list's top entry where the title has one
/// (<see cref="Refii.Mods.ModWheel.Top"/>: Fable 2's pause list, Extras) and nowhere else; a title without one keeps L3 + R3
/// (<see cref="PadComboOpens"/>). B leaves it. The hold is the
/// engine's own pause latch (<see cref="Engine_StatedPause.HostHold"/>) beside
/// <see cref="GameSession.Paused"/>, so the drawn world stands exactly as it does under the guest's
/// pause menu and everything else — the UI, the debug channel, the mods, the audio — keeps running.
/// The camera is placed here first each frame (ProcessPriority -100); <see cref="GameWorld"/> leaves
/// it alone while <see cref="Active"/> and reads the guest's statement again once it is handed back.
/// </summary>
public partial class GamePhotoMode : Node
{
    private const uint ControlsButton = 1u << 12;

    /// <summary>G on the keyboard, Start on a pad: the gallery.</summary>
    private const uint GalleryButton = 1u << 13;

    /// <summary>
    /// A canvas layer in this group stays up while photo mode hides the others: the host's touch
    /// controls, which hide themselves while a photo is taken (<see cref="Capturing"/>).
    /// </summary>
    public const string KeepLayerGroup = "photo_mode_keep";

    public static bool Active { get; private set; }

    /// <summary>
    /// Whether L3 + R3 opens and closes photo mode: only where no list carries it. With photo mode on
    /// the shared list (<see cref="Refii.Mods.ModWheel.Top"/>) its entry is the controller's only way in.
    /// </summary>
    public static bool PadComboOpens => !Refii.Mods.ModWheel.TopTaken;

    /// <summary>Whether a photo is being taken: every overlay must be off the screen.</summary>
    public static bool Capturing { get; private set; }

    private readonly Engine_PhotoMode _settings = new();
    private readonly List<CanvasLayer> _hiddenLayers = new();
    private GameSession? _session;

    /// <summary>
    /// For a host that steps its guest without a <see cref="GameSession"/> (Android's own session
    /// thread): holds the guest still while true, as <see cref="GameSession.Paused"/> does. Null on
    /// the desktop, where the session is held.
    /// </summary>
    public Action<bool>? HoldGuest { get; set; }

    /// <summary>Photo mode's hold on the guest, released as it closes.</summary>
    private GameGuestHold? _hold;

    /// <summary>Whether the title holds the world for this photo mode (<see cref="Engine_TitleGame.HoldWorld"/>).</summary>
    private bool _titleHolds;
    private Camera3D? _camera;
    private Transform3D _originalTransform;
    private float _originalFov;
    private float _yaw;
    private float _pitch;
    private Vector3 _position;
    private Input.MouseModeEnum _mouseMode;
    private CanvasLayer? _effects;
    private CanvasLayer? _controls;
    private ShaderMaterial? _filter;
    private Engine_UiPhotoMode? _nativeControls;
    private CanvasLayer? _guidesLayer;
    private GamePhotoGuides? _guides;
    private CameraAttributes? _originalAttributes;
    private CameraAttributes? _dofAttributes;
    private IReadOnlyList<string> _galleryPhotos = Array.Empty<string>();
    private int _galleryIndex;
    private ImageTexture? _galleryTexture;
    private Camera3D? _uiCamera;
    private SubViewportContainer? _uiContainer;
    private Vector2 _viewSize;
    private Vector2 _mouseLook;
    private ulong _lastUsec;
    private uint _held;
    private double _repeat;
    private bool _closeRequested;
    private bool _capturing;
    private int _generation;

    public static string? KeyLabel(string button) => button switch
    {
        "A" => "Enter", "B" => "Esc", "X" => "R", "Y" => "H", "LB" => "PgUp", "RB" => "PgDn",
        "LT" => "Q", "RT" => "E", "LS" => "WASD", "RS" => "RMB", "DPad" => "Arrows",
        "Start" => "G", "Back" => "C", _ => null
    };

    /// <summary>The refusal while a second player is in the game; the asking player is told so on screen.</summary>
    public const string CoopRefusal = "co-op";

    /// <summary>What the asking player is told when photo mode is refused for co-op.</summary>
    public const string NotInCoopKey = "REFII_PHOTO_NOT_IN_COOP";

    /// <summary>
    /// Why photo mode would not open now, or null when it would: it holds the world still, which a
    /// co-op session (a joined peer, a client, two local players) cannot, nor a cutscene, a menu or
    /// the dev menu. A button that opens it says so rather than doing nothing.
    /// </summary>
    public static string? OpenRefusal()
    {
        if (!GameInput.Playing || GameDevMenu.WindowOpen || GameDevMenu.KeyboardCaptured)
            return "not now";
        Engine_TitleGame title = Engine_TitleGame.Active;
        if (title.LocalCoop || title.OnlineClient || title.PeerJoined)
            return CoopRefusal;
        // The title says whether its world is open to the player's own interactions (its own
        // menus, its decorating and mirror modes); the shell adds its own gates.
        if (!title.WorldInteractionAllowed)
            return "not now";
        return null;
    }

    public override void _Ready()
    {
        ProcessPriority = -100;
        _lastUsec = Time.GetTicksUsec();
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float seconds = Math.Min((now - _lastUsec) / 1_000_000f, 0.05f);
        _lastUsec = now;
        int pad = GameInput.LiveJoypadForPad(0);
        bool live = GameInput.DevicesLive || GameInput.KeysLive || pad >= 0;
        bool key = GameInput.KeysLive && GameInput.PhotoModeKeyHeld;
        bool left = Pad(pad, JoyButton.LeftStick);
        bool right = Pad(pad, JoyButton.RightStick);
        bool toggle = _settings.TogglePressed(key, PadComboOpens && left, PadComboOpens && right);
        bool requested = _openRequested;
        _openRequested = false;
        if (!Active)
        {
            _showRequested = false;
            _touchLook = Vector2.Zero;
            if (toggle || requested)
            {
                if (OpenRefusal() is { } refusal)
                {
                    GD.Print($"[photo-mode] refused: {refusal}");
                    // Told to this machine's own player (an online joiner's is player two), who asked.
                    if (refusal == CoopRefusal)
                        Engine_UiNotices.Post(0u, Refii.Mods.ModInput.PadPlayer(1), string.Empty,
                            Refii.Text.Engine_OwnWords.Say(NotInCoopKey), 0f);
                }
                else
                {
                    Open();
                }
            }
            return;
        }
        if (HoldGuest is null && (_session is null || !IsInstanceValid(_session)) || !HostBridge.IsInGame ||
            _camera is null || !IsInstanceValid(_camera))
        {
            Close();
            return;
        }
        if (toggle) _closeRequested = true;
        uint buttons = live ? ReadActions(pad) : 0;
        uint pressed = buttons & ~_held;
        _held = buttons;
        if ((pressed & 2) != 0 && _nativeControls?.HelpOpen != true && _nativeControls?.GalleryOpen != true) _closeRequested = true;
        if (_closeRequested)
        {
            if (!key && !left && !right && buttons == 0 && !_capturing) Close();
            return;
        }
        if (!live)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
            _mouseLook = Vector2.Zero;
            return;
        }
        _nativeControls?.RefreshDevice();
        Engine_UiKeyGlyphs.Update();
        ResizeControls();
        // A tap on the camera from the touch controls (GamePhotoMode.Touch.cs).
        ShowRequestedPanel();
        StatePanel();
        if (HandleGalleryActions(pressed)) return;
        if (HandleHelpActions(pressed)) return;
        if ((pressed & GalleryButton) != 0 && !_capturing)
        {
            OpenGallery();
            return;
        }
        if ((pressed & 1) != 0) _ = Capture();
        if ((pressed & 4) != 0) ResetView();
        if ((pressed & 8) != 0) ToggleControls();
        uint navigation = buttons & 0xFF0;
        _repeat -= seconds;
        if ((pressed & 0xFF0) != 0 || (navigation != 0 && _repeat <= 0))
        {
            if ((navigation & 16) != 0) _settings.Select(-1);
            if ((navigation & 32) != 0) _settings.Select(1);
            if ((navigation & 64) != 0) _settings.Adjust(_settings.Selected, -1);
            if ((navigation & 128) != 0) _settings.Adjust(_settings.Selected, 1);
            if ((navigation & 256) != 0) _settings.Adjust(0, -1);
            if ((navigation & 512) != 0) _settings.Adjust(0, 1);
            if ((navigation & 1024) != 0) _settings.Adjust(2, -1);
            if ((navigation & 2048) != 0) _settings.Adjust(2, 1);
            _repeat = (pressed & 0xFF0) != 0 ? 0.32 : 0.1;
            RefreshSettings();
        }
        MoveCamera(pad, seconds, left);
    }

    /// <summary>While the gallery is up: left and right browse, B (or what opened it) closes it.</summary>
    private bool HandleGalleryActions(uint pressed)
    {
        if (_nativeControls?.GalleryOpen != true) return false;
        if ((pressed & (2 | GalleryButton)) != 0) CloseGallery();
        else if ((pressed & (64 | 256)) != 0) StepGallery(-1);
        else if ((pressed & (128 | 512)) != 0) StepGallery(1);
        GameInput.ApplyFreeMouseMode();
        _mouseLook = Vector2.Zero;
        return true;
    }

    /// <summary>Where photos are written and the gallery reads them: Pictures/Refii, or the app's own folder.</summary>
    public static string PhotoFolder()
    {
        string pictures = OS.GetSystemDir(OS.SystemDir.Pictures);
        if (string.IsNullOrWhiteSpace(pictures)) pictures = OS.GetUserDataDir();
        return Path.Combine(pictures, "Refii");
    }

    private void OpenGallery()
    {
        if (_nativeControls is null || _controls is null) return;
        _controls.Visible = true;
        _galleryPhotos = Engine_PhotoMode.Gallery(PhotoFolder(), Refii.Core.Engine_Title.Active.Folder);
        _galleryIndex = 0;
        ShowGalleryPhoto();
        StatePanel();
    }

    private void StepGallery(int direction)
    {
        if (_galleryPhotos.Count == 0) return;
        _galleryIndex = (_galleryIndex + direction + _galleryPhotos.Count) % _galleryPhotos.Count;
        ShowGalleryPhoto();
    }

    private void ShowGalleryPhoto()
    {
        if (_nativeControls is null) return;
        _galleryTexture = null;
        if (_galleryPhotos.Count == 0)
        {
            _nativeControls.ShowGallery(null, Refii.Text.Engine_OwnWords.Say("REFII_PHOTO_GALLERY_EMPTY"));
            return;
        }
        string path = _galleryPhotos[_galleryIndex];
        string caption = $"{_galleryIndex + 1} / {_galleryPhotos.Count}   {Path.GetFileNameWithoutExtension(path)}";
        try
        {
            using Image image = Image.LoadFromFile(path);
            // A supersampled photo is far bigger than the screen; the gallery shows it at the screen's size.
            Vector2 screen = GetViewport().GetVisibleRect().Size;
            float shrink = Math.Min(1f, Math.Max(screen.X, 1) / Math.Max(image.GetWidth(), 1));
            if (shrink < 1f)
                image.Resize(Math.Max(1, (int)(image.GetWidth() * shrink)), Math.Max(1, (int)(image.GetHeight() * shrink)),
                    Image.Interpolation.Bilinear);
            _galleryTexture = ImageTexture.CreateFromImage(image);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"[photo-mode] gallery: {exception.Message}");
        }
        _nativeControls.ShowGallery(_galleryTexture, caption);
    }

    private void CloseGallery()
    {
        _nativeControls?.CloseGallery();
        _galleryTexture = null;
        _galleryPhotos = Array.Empty<string>();
        _repeat = 0.32;
        StatePanel();
    }

    private bool HandleHelpActions(uint pressed)
    {
        if (_nativeControls?.HelpOpen == true)
        {
            if ((pressed & (ControlsButton | 3)) != 0) SetHelpOpen(false);
            GameInput.ApplyFreeMouseMode();
            _mouseLook = Vector2.Zero;
            return true;
        }
        if ((pressed & ControlsButton) == 0 || _capturing) return false;
        SetHelpOpen(true);
        return true;
    }

    private void SetHelpOpen(bool open)
    {
        if (_nativeControls is null || _controls is null || _capturing) return;
        _controls.Visible = true;
        _nativeControls.SetHelpOpen(open);
        StatePanel();
        _mouseLook = Vector2.Zero;
        _repeat = 0.32;
        GameInput.ApplyFreeMouseMode();
    }

    /// <summary>The orbit camera's distance from the hero, and whether it was orbiting last frame.</summary>
    private float _orbitDistance;
    private bool _orbiting;

    /// <summary>Where the orbit camera turns about: the hero's chest.</summary>
    private static Vector3? OrbitPivot => GameEntities.HeroPosition is { } hero ? hero + Vector3.Up * 1.2f : null;

    private void MoveCamera(int pad, float seconds, bool fast)
    {
        bool looking = GameInput.PointerLive && Input.IsMouseButtonPressed(MouseButton.Right);
        if (!GameInput.PointerLive) _mouseLook = Vector2.Zero;
        var mouse = looking ? Input.MouseModeEnum.Captured : GameInput.FreeMouseMode;
        if (Input.MouseMode != mouse) Input.MouseMode = mouse;
        Vector2 turn = new(Axis(pad, JoyAxis.RightX), Axis(pad, JoyAxis.RightY));
        // A touchscreen drag turns by its own angle; the pad and mouse turn inside Engine_FreeCamera.Step.
        ApplyTouchLook();
        // The touch controls' stick and Raise/Lower (GamePhotoMode.Touch.cs).
        (float touchX, float touchY, float touchZ) = TouchMove();
        var move = new Vector3(Axis(pad, JoyAxis.LeftX) + KeyAxis(Key.A, Key.D) + touchX,
            Trigger(pad, JoyAxis.TriggerRight) - Trigger(pad, JoyAxis.TriggerLeft) + KeyAxis(Key.Q, Key.E) + touchY,
            Axis(pad, JoyAxis.LeftY) + KeyAxis(Key.W, Key.S) + touchZ);
        float speed = _settings[3] * (Held(Key.Shift) || fast ? 3f : Held(Key.Ctrl) ? 0.2f : 1f);
        if (_settings.Orbit && OrbitPivot is { } pivot)
        {
            if (!_orbiting)
            {
                // From where the camera stands: the same view, now turning about the hero.
                _orbiting = true;
                _orbitDistance = Math.Clamp(_position.DistanceTo(pivot), Engine_FreeCamera.MinOrbit, Engine_FreeCamera.MaxOrbit);
                (_yaw, _pitch) = Engine_FreeCamera.AnglesFacing(_position, pivot);
            }
            // The left stick orbits as the right does; forward and back bring it in and out.
            Transform3D orbit = Engine_FreeCamera.Orbit(pivot, ref _yaw, ref _pitch, ref _orbitDistance,
                turn + new Vector2(move.X, 0), _mouseLook, move.Z, seconds, speed, Mathf.DegToRad(_settings[2]));
            _position = orbit.Origin;
            _camera!.GlobalTransform = orbit;
        }
        else
        {
            _orbiting = false;
            _camera!.GlobalTransform = Engine_FreeCamera.Step(ref _position, ref _yaw, ref _pitch,
                move, turn, _mouseLook, seconds, speed, Mathf.DegToRad(_settings[2]));
        }
        _mouseLook = Vector2.Zero;
    }

    public bool Open()
    {
        if (Active) return false;
        GameSession? session = HoldGuest is null ? GameSession.Current : null;
        string? why = HoldGuest is null && session is null ? "no game session"
            : session is { Paused: true } ? "the game is paused"
            : GetViewport().GetCamera3D() is null ? "no camera"
            : !HostBridge.IsInGame ? "not in a game" : null;
        if (why is not null)
        {
            GD.Print($"[photo-mode] cannot open: {why}");
            return false;
        }
        return Begin(session, GetViewport().GetCamera3D()!);
    }

    private bool Begin(GameSession? session, Camera3D camera)
    {
        _session = session;
        _camera = camera;
        _originalTransform = camera.GlobalTransform;
        _originalFov = camera.Fov;
        _mouseMode = Input.MouseMode;
        _closeRequested = false;
        _held = uint.MaxValue;
        _repeat = 0;
        _generation++;
        Active = true;
        try
        {
            if (HostBridge.TryGetAbiVersion() is not null) GameInput.ReleaseForPhotoMode();
            _originalAttributes = camera.Attributes;
            _settings.SetSupersample(Engine_PhotoMode.SupersampleOf(Engine_RefiiConfig.Read(out _)));
            // The game's own world hold where the title has one (Fable 2: its pause command, with the
            // steps still granted); otherwise the session's pause on the desktop, the host's elsewhere.
            _titleHolds = Engine_TitleGame.Active.HoldWorld(true);
            if (!_titleHolds)
            {
                _hold = GameGuestHold.Take(HoldGuest, session) ?? throw new InvalidOperationException("no game session");
            }
            Engine_StatedPause.HostHold = true;
            HideLayers(GetTree().Root);
            BuildControls();
            ResetView();
            Input.MouseMode = GameInput.FreeMouseMode;
            return true;
        }
        catch (Exception exception)
        {
            Close();
            GD.PushError($"[photo-mode] {exception.Message}");
            return false;
        }
    }

    private void HideLayers(Node node) => HideCanvasLayers(node, this, _hiddenLayers);

    /// <summary>
    /// Hides every visible canvas layer under <paramref name="node"/> — the HUD, the menus, the
    /// overlays — but <paramref name="except"/>'s, the effects' and those in <see cref="KeepLayerGroup"/>,
    /// listing each in <paramref name="hidden"/> to show again. Photo Mode and the screenshot key's
    /// screenshot_hide_hud both hide the screen's furniture this way.
    /// </summary>
    public static void HideCanvasLayers(Node node, Node? except, List<CanvasLayer> hidden)
    {
        if (node == except || node is Refii.Fx.Engine_FxDisplacement || node.IsInGroup(KeepLayerGroup)) return;
        if (node is CanvasLayer { Visible: true } layer)
        {
            hidden.Add(layer);
            layer.Visible = false;
        }
        foreach (Node child in node.GetChildren()) HideCanvasLayers(child, except, hidden);
    }

    public void Close()
    {
        if (!Active) return;
        _generation++;
        if (_camera is not null && IsInstanceValid(_camera))
        {
            _camera.GlobalTransform = _originalTransform;
            _camera.Fov = _originalFov;
            _camera.Attributes = _originalAttributes;
        }
        _originalAttributes = null;
        _dofAttributes = null;
        _galleryTexture = null;
        _galleryPhotos = Array.Empty<string>();
        if (_guidesLayer is not null) { _guidesLayer.Visible = false; _guidesLayer.QueueFree(); }
        _guidesLayer = null;
        _guides = null;
        if (_effects is not null) { _effects.Visible = false; _effects.QueueFree(); }
        if (_controls is not null) { _controls.Visible = false; _controls.QueueFree(); }
        _effects = null;
        _controls = null;
        _filter = null;
        _nativeControls = null;
        _uiCamera = null;
        _uiContainer = null;
        foreach (CanvasLayer layer in _hiddenLayers)
            if (IsInstanceValid(layer)) layer.Visible = true;
        _hiddenLayers.Clear();
        Engine_StatedPause.HostHold = false;
        _hold?.Release();
        _hold = null;
        if (_titleHolds)
        {
            _titleHolds = false;
            Engine_TitleGame.Active.HoldWorld(false);
        }
        Input.MouseMode = _mouseMode;
        if (HostBridge.TryGetAbiVersion() is not null) GameInput.ReleaseForPhotoMode();
        _session = null;
        _camera = null;
        _mouseLook = Vector2.Zero;
        _capturing = false;
        Capturing = false;
        Active = false;
        StatePanel();
        _touchLook = Vector2.Zero;
        Engine_UiKeyGlyphs.Update();
    }

    public override void _ExitTree() => Close();

    public override void _Input(InputEvent input)
    {
        if (!Active) return;
        // The touchscreen's pointer (the emulation device) is touch, not the mouse: it keeps the touch layout.
        bool touchPointer = input is InputEventMouse && input.Device == InputEvent.DeviceIdEmulation;
        if (!touchPointer && (input is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true } ||
            input is InputEventMouseMotion moved && moved.Relative.LengthSquared() > 4))
            Engine_UiInputMode.KeyboardMouse = true;
        else if (input is InputEventJoypadButton { Pressed: true } ||
                 input is InputEventJoypadMotion axis && Math.Abs(axis.AxisValue) > 0.5f)
            Engine_UiInputMode.KeyboardMouse = false;
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click &&
            _controls is { Visible: true } && _nativeControls is not null && _uiCamera is not null && !_capturing)
        {
            Vector3 at = _uiCamera.ProjectRayOrigin(click.Position) - _nativeControls.Position;
            int action = _nativeControls.ActionAt(new Vector2(at.X, at.Y));
            if (action >= 0 && action < Engine_UiPhotoMode.TakeAction) Adjust(action / 2, action % 2 == 0 ? -1 : 1);
            else if (action == Engine_UiPhotoMode.TakeAction) _ = Capture();
            else if (action == Engine_UiPhotoMode.ResetAction) ResetView();
            else if (action == Engine_UiPhotoMode.HideAction) ToggleControls();
            else if (action == Engine_UiPhotoMode.BackAction) _closeRequested = true;
            else if (action == Engine_UiPhotoMode.ControlsAction) SetHelpOpen(true);
            else if (action == Engine_UiPhotoMode.HelpBackAction) SetHelpOpen(false);
            else if (action == Engine_UiPhotoMode.GalleryAction) OpenGallery();
            else if (action == Engine_UiPhotoMode.GalleryPrevious) StepGallery(-1);
            else if (action == Engine_UiPhotoMode.GalleryNext) StepGallery(1);
            else if (action == Engine_UiPhotoMode.GalleryBack) CloseGallery();
            GetViewport().SetInputAsHandled();
        }
        if (_nativeControls?.HelpOpen == true || _nativeControls?.GalleryOpen == true)
        {
            // Everything stops here while the help is up, but the touchscreen's own fingers: the
            // touch controls turn them into the pointer that taps the help's Back.
            if (input is not (InputEventScreenTouch or InputEventScreenDrag)) GetViewport().SetInputAsHandled();
            return;
        }
        if (input is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            _mouseLook += motion.Relative;
            GetViewport().SetInputAsHandled();
        }
        else if (input is InputEventMouseButton { Pressed: true } wheel &&
                 wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            _settings.Adjust(1, wheel.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            RefreshSettings();
            GetViewport().SetInputAsHandled();
        }
        else if (input is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)
            GetViewport().SetInputAsHandled();
    }

    private void ResetView()
    {
        _orbiting = false;
        _settings.Reset(_originalFov);
        _position = _originalTransform.Origin;
        Vector3 angles = _originalTransform.Basis.GetEuler();
        _yaw = angles.Y;
        _pitch = angles.X;
        _mouseLook = Vector2.Zero;
        if (_camera is not null) _camera.GlobalTransform = _originalTransform;
        RefreshSettings();
    }

    /// <summary>The window's title UI, wherever the title added it.</summary>
    private static IGameTitleUi? FindTitleUi(Node? window)
    {
        if (window is null)
            return null;
        foreach (Node child in window.GetChildren())
            if (child is IGameTitleUi ui)
                return ui;
        return null;
    }

    private void BuildControls()
    {
        // The game's UI stands beside the session on the desktop, beside this node on Android.
        var theme = FindTitleUi(_session?.GetParent() ?? GetParent())?.PhotoModeTheme
            ?? throw new InvalidOperationException("The title's Photo Mode UI is not ready.");
        _effects = new CanvasLayer { Name = "PhotoFilter", Layer = 120 };
        AddChild(_effects);
        _filter = new ShaderMaterial { Shader = GD.Load<Shader>("res://src/Engine/material/photo_mode.gdshader") };
        var effect = new ColorRect { Material = _filter, MouseFilter = Control.MouseFilterEnum.Ignore };
        effect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _effects.AddChild(effect);
        // The composition guides: over the picture, under the panel, never in the photo.
        _guidesLayer = new CanvasLayer { Name = "PhotoGuides", Layer = 121 };
        AddChild(_guidesLayer);
        _guides = new GamePhotoGuides();
        _guides.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _guidesLayer.AddChild(_guides);
        _controls = new CanvasLayer { Name = "PhotoControls", Layer = 122 };
        AddChild(_controls);
        _uiContainer = new SubViewportContainer { Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        _controls.AddChild(_uiContainer);
        var viewport = new SubViewport { OwnWorld3D = true, TransparentBg = true,
            GuiDisableInput = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        _uiContainer.AddChild(viewport);
        _uiCamera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal,
            Position = new Vector3(0, 0, 20000), Far = 40000, Current = true };
        viewport.AddChild(_uiCamera);
        _nativeControls = new Engine_UiPhotoMode { Name = "NativePhotoControls" };
        viewport.AddChild(_nativeControls);
        _nativeControls.Build(theme);
        Engine_UiKeyGlyphs.Update();
        _viewSize = Vector2.Zero;
        ResizeControls();
    }

    private void ResizeControls()
    {
        Vector2 size = GetViewport().GetVisibleRect().Size;
        if (size == _viewSize || _uiContainer is null || _uiCamera is null || _nativeControls is null) return;
        _viewSize = size;
        _uiContainer.Size = size;
        float aspect = size.X / Math.Max(size.Y, 1);
        bool narrow = aspect < (Engine_UiPhotoMode.Width + 40) / 720;
        _uiCamera.KeepAspect = narrow ? Camera3D.KeepAspectEnum.Width : Camera3D.KeepAspectEnum.Height;
        _uiCamera.Size = narrow ? Engine_UiPhotoMode.Width + 40 : 720;
        float width = narrow ? Engine_UiPhotoMode.Width + 40 : 720 * aspect;
        _nativeControls.Layout(width);
    }
    private void Adjust(int setting, int direction)
    {
        _settings.Adjust(setting, direction);
        RefreshSettings();
    }

    /// <summary>The supersample factor is a setting of its own (<see cref="Engine_PhotoMode.SupersampleKey"/>): kept for next time.</summary>
    private int _savedSupersample;

    private void SaveSupersample()
    {
        if (_settings.Supersample == _savedSupersample) return;
        _savedSupersample = _settings.Supersample;
        Engine_RefiiConfig.TrySetGodotCvar(Engine_PhotoMode.SupersampleKey,
            _savedSupersample.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Depth of field on the photo camera: sharp at the focus distance, blurring past it and
    /// before half of it, by the Depth of field row. Off, the camera's own attributes stand.
    /// </summary>
    private void ApplyDepthOfField()
    {
        if (_camera is null) return;
        if (!_settings.DepthOfField)
        {
            if (_camera.Attributes != _originalAttributes) _camera.Attributes = _originalAttributes;
            return;
        }
        float focus = _settings.Focus;
        if (_originalAttributes is CameraAttributesPhysical physical)
        {
            // A physical camera blurs by its own lens: the focus distance, and an aperture opened up by the row.
            var lens = _dofAttributes as CameraAttributesPhysical ?? (CameraAttributesPhysical)physical.Duplicate();
            lens.FrustumFocusDistance = focus;
            lens.ExposureAperture = Mathf.Lerp(16f, 1.2f, _settings.Blur);
            _dofAttributes = lens;
        }
        else
        {
            var practical = _dofAttributes as CameraAttributesPractical
                ?? (_originalAttributes as CameraAttributesPractical)?.Duplicate() as CameraAttributesPractical
                ?? new CameraAttributesPractical();
            practical.DofBlurFarEnabled = true;
            practical.DofBlurFarDistance = focus;
            practical.DofBlurFarTransition = Math.Max(0.5f, focus * 0.5f);
            practical.DofBlurNearEnabled = focus > 1f;
            practical.DofBlurNearDistance = focus * 0.5f;
            practical.DofBlurNearTransition = Math.Max(0.1f, focus * 0.25f);
            practical.DofBlurAmount = 0.02f + (0.28f * _settings.Blur);
            _dofAttributes = practical;
        }
        if (_camera.Attributes != _dofAttributes) _camera.Attributes = _dofAttributes;
    }

    private void RefreshSettings()
    {
        if (_filter is null || _camera is null) return;
        _camera.Fov = _settings[1];
        _filter.SetShaderParameter("preset", _settings.Filter);
        _filter.SetShaderParameter("exposure", _settings[4]);
        _filter.SetShaderParameter("contrast", _settings[5]);
        _filter.SetShaderParameter("saturation", _settings[6]);
        _filter.SetShaderParameter("vignette", _settings[7]);
        ApplyDepthOfField();
        _guides?.SetGuides(_settings.ThirdsShown, _settings.LetterboxShown);
        SaveSupersample();
        _nativeControls?.ShowSettings(_settings);
    }

    private void ToggleControls()
    {
        if (_controls is not null && !_capturing && _nativeControls?.HelpOpen != true) _controls.Visible = !_controls.Visible;
        StatePanel();
    }

    private async Task Capture()
    {
        if (!Active || _capturing || _controls is null || _nativeControls?.HelpOpen == true) return;
        _capturing = true;
        Capturing = true;
        StatePanel();
        int generation = _generation;
        bool visible = _controls.Visible;
        _controls.Visible = false;
        if (_guidesLayer is not null) _guidesLayer.Visible = false;
        // Painted while the panel is hidden; seen once it is back.
        _nativeControls?.SetStatus(Refii.Text.Engine_OwnWords.Say("REFII_PHOTO_SAVING"));
        SubViewport? large = null;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (!Active || generation != _generation || !IsInstanceValid(this) || !IsInsideTree()) return;
            string folder = PhotoFolder();
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, Engine_PhotoMode.PhotoName(Refii.Core.Engine_Title.Active.Folder, DateTime.Now, Guid.NewGuid().ToString("N")[..6]));
            Viewport source = GetViewport();
            bool supersampled = _settings.Supersample > 1;
            if (supersampled)
            {
                large = BuildLargeView();
                for (int frame = 0; frame < 3; frame++)
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (!Active || generation != _generation || !IsInstanceValid(this) || !IsInsideTree() || !IsInstanceValid(large)) return;
                source = large;
            }
            Image photo = GameScreenshot.ReadBack(source);
            bool linear = GameScreenshot.HoldsLinearLight(source, photo);
            if (large is not null)
            {
                // The picture is taken: stop the large view rendering before the encode, and give
                // the screen its panel back to say the photo is being saved.
                large.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
                large.QueueFree();
                large = null;
            }
            if (supersampled)
            {
                _controls.Visible = visible;
                if (_guidesLayer is not null) _guidesLayer.Visible = true;
            }
            // Off the main thread: an 8K PNG takes seconds to encode. Written by .NET, not Godot's file
            // layer: on Android that layer cannot write the shared Pictures folder an app creates its own
            // media in, and a file written there directly is indexed into the phone's gallery.
            await Task.Run(() =>
            {
                using (photo)
                {
                    GameScreenshot.ToSrgb8(photo, linear);
                    byte[] png = photo.SavePngToBuffer();
                    if (png.Length == 0) throw new IOException("PNG could not be encoded.");
                    File.WriteAllBytes(path, png);
                }
            });
            if (Active && generation == _generation) _nativeControls?.SetStatus(Refii.Text.Engine_OwnWords.Say("REFII_PHOTO_SAVED"));
            GD.Print($"[photo-mode] {path}");
        }
        catch (Exception exception)
        {
            if (Active && generation == _generation) _nativeControls?.SetStatus(Refii.Text.Engine_OwnWords.Say("REFII_PHOTO_NOT_SAVED"));
            GD.PushWarning($"[photo-mode] {exception.Message}");
        }
        finally
        {
            if (large is not null && IsInstanceValid(large)) large.QueueFree();
            if (Active && generation == _generation)
            {
                if (IsInstanceValid(_controls)) _controls!.Visible = visible;
                if (IsInstanceValid(_guidesLayer)) _guidesLayer!.Visible = true;
                _capturing = false;
            }
            Capturing = _capturing;
            if (IsInstanceValid(this) && IsInsideTree()) StatePanel();
        }
    }

    /// <summary>
    /// A second view of the same world at the supersampled size, through a copy of the photo
    /// camera — lens, environment, effects and all — with the photo filter laid over it as it is
    /// over the screen. Freed once the photo is read back.
    /// </summary>
    private SubViewport BuildLargeView()
    {
        Viewport main = GetViewport();
        Vector2 screen = main.GetVisibleRect().Size;
        bool mobile = OS.HasFeature("mobile") ||
            RenderingServer.GetCurrentRenderingMethod() is "mobile" or "gl_compatibility";
        (int width, int height) = Engine_PhotoMode.CaptureSize((int)screen.X, (int)screen.Y, _settings.Supersample,
            mobile ? Engine_PhotoMode.MobileMaxSide : Engine_PhotoMode.DesktopMaxSide);
        var view = new SubViewport
        {
            Name = "PhotoSupersample",
            Size = new Vector2I(width, height),
            World3D = main.FindWorld3D(),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            UseHdr2D = main.UseHdr2D,
            // No MSAA: the supersampling is this view's anti-aliasing, and an 8K target with 8x MSAA
            // takes several GB of video memory.
            Msaa3D = Viewport.Msaa.Disabled,
            ScreenSpaceAA = main.ScreenSpaceAA,
            UseTaa = main.UseTaa,
            UseDebanding = main.UseDebanding,
            PositionalShadowAtlasSize = main.PositionalShadowAtlasSize,
        };
        AddChild(view);
        var lens = new Camera3D
        {
            Fov = _camera!.Fov,
            Near = _camera.Near,
            Far = _camera.Far,
            KeepAspect = _camera.KeepAspect,
            CullMask = _camera.CullMask,
            Environment = _camera.Environment,
            Attributes = _camera.Attributes,
            Compositor = _camera.Compositor,
            HOffset = _camera.HOffset,
            VOffset = _camera.VOffset,
        };
        view.AddChild(lens);
        lens.GlobalTransform = _camera.GlobalTransform;
        lens.Current = true;
        if (_filter is not null)
        {
            var layer = new CanvasLayer { Layer = 120 };
            view.AddChild(layer);
            var effect = new ColorRect { Material = _filter, MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2(width, height) };
            layer.AddChild(effect);
        }
        return view;
    }

    private static bool Held(Key key) => GameInput.KeysLive && Input.IsPhysicalKeyPressed(key);
    private static float KeyAxis(Key negative, Key positive) => (Held(positive) ? 1f : 0f) - (Held(negative) ? 1f : 0f);
    private static bool Pad(int pad, JoyButton button) => pad >= 0 && Input.IsJoyButtonPressed(pad, button);
    private static float Trigger(int pad, JoyAxis axis) => pad >= 0 ? Math.Max(0, Input.GetJoyAxis(pad, axis)) : 0;
    private static float Axis(int pad, JoyAxis axis)
    {
        float value = pad >= 0 ? Input.GetJoyAxis(pad, axis) : 0;
        return Math.Abs(value) <= 0.18f ? 0 : Math.Sign(value) * (Math.Abs(value) - 0.18f) / 0.82f;
    }

    private static uint ReadActions(int pad)
    {
        uint buttons = 0;
        if (Held(Key.Enter) || Pad(pad, JoyButton.A)) buttons |= 1;
        if (Held(Key.Escape) || Pad(pad, JoyButton.B) || _backRequested) buttons |= 2;
        _backRequested = false;
        if (Held(Key.R) || Pad(pad, JoyButton.X)) buttons |= 4;
        if (Held(Key.H) || Pad(pad, JoyButton.Y)) buttons |= 8;
        if (Held(Key.Up) || Pad(pad, JoyButton.DpadUp)) buttons |= 16;
        if (Held(Key.Down) || Pad(pad, JoyButton.DpadDown)) buttons |= 32;
        if (Held(Key.Left) || Pad(pad, JoyButton.DpadLeft)) buttons |= 64;
        if (Held(Key.Right) || Pad(pad, JoyButton.DpadRight)) buttons |= 128;
        if (Held(Key.Pageup) || Pad(pad, JoyButton.LeftShoulder)) buttons |= 256;
        if (Held(Key.Pagedown) || Pad(pad, JoyButton.RightShoulder)) buttons |= 512;
        if (Held(Key.Bracketleft)) buttons |= 1024;
        if (Held(Key.Bracketright)) buttons |= 2048;
        if (Held(Key.C) || Pad(pad, JoyButton.Back)) buttons |= ControlsButton;
        if (Held(Key.G) || Pad(pad, JoyButton.Start)) buttons |= GalleryButton;
        return buttons | (GameInput.DevicesLive ? TouchDPad() : 0);
    }
}
