using System;
using Godot;
using Refii.Core;
using Refii.Text;

namespace Refii.Ui;

public partial class Engine_UiPhotoMode : Node3D
{
    public const float Width = 460;
    public const float Height = 688;
    public const float HelpHeight = 412;

    /// <summary>How many setting rows the panel shows: every one <see cref="Engine_PhotoMode.Settings"/> names.</summary>
    public static readonly int Rows = Engine_PhotoMode.Settings.Length;

    /// <summary>
    /// What a click lands on: a setting's &lt; is 2 x row, its &gt; 2 x row + 1, and these after them.
    /// </summary>
    public static readonly int TakeAction = Rows * 2, ResetAction = TakeAction + 1, HideAction = TakeAction + 2,
        BackAction = TakeAction + 3, ControlsAction = TakeAction + 4, HelpBackAction = TakeAction + 5,
        GalleryAction = TakeAction + 6, GalleryPrevious = TakeAction + 7, GalleryNext = TakeAction + 8,
        GalleryBack = TakeAction + 9;
    private static readonly Color Ink = new(0.16f, 0.12f, 0.08f);
    private static readonly Color SelectedInk = new(0.45f, 0.13f, 0.07f);
    private readonly MeshInstance3D[] _names = new MeshInstance3D[Rows];
    private readonly MeshInstance3D[] _values = new MeshInstance3D[Rows];
    private readonly MeshInstance3D[] _help = new MeshInstance3D[8];
    private readonly Rect2[] _hitBoxes = new Rect2[Rows * 2 + 10];
    private Engine_UiTheme _theme = null!;
    private Node3D _panel = null!, _helpDialog = null!, _gallery = null!;
    private MeshInstance3D _galleryPhoto = null!, _galleryCaption = null!, _galleryHint = null!;
    private float _canvasWidth = 1280;
    private MeshInstance3D _status = null!;
    private MeshInstance3D _band = null!;

    /// <summary>The first setting's height, and the step to the next, in the panel's units.</summary>
    private const float FirstRowY = 240, RowStep = 27;
    private int _inputGeneration = -1;
    public bool HelpOpen { get; private set; }

    /// <summary>Whether the gallery is up in place of the panel.</summary>
    public bool GalleryOpen { get; private set; }

    public void Build(Engine_UiTheme theme)
    {
        _theme = theme;
        _panel = new Node3D { Name = "PhotoSettings" };
        _helpDialog = new Node3D { Name = "PhotoControlsHelp" };
        _gallery = new Node3D { Name = "PhotoGallery" };
        AddChild(_panel);
        AddChild(_helpDialog);
        AddChild(_gallery);
        Frame(_panel, Height);
        // Behind the settings' text, so the selected one stands out (ShowSettings moves it).
        _band = Engine_UiTheme.SelectionBand(new Vector2(400, 26));
        _panel.AddChild(_band);
        Label(Engine_OwnWords.Say("REFII_PHOTO_MODE"), 28, new Vector2(0, 296), 380, 1, SelectedInk);
        Label(Engine_OwnWords.Say("REFII_PHOTO_PAUSED"), 16, new Vector2(0, 268), 380, 1);
        for (int i = 0; i < Rows; i++)
        {
            float y = FirstRowY - i * RowStep;
            _names[i] = Label(Engine_OwnWords.Say(Engine_PhotoMode.Settings[i]), 18, new Vector2(-178, y), 180);
            _values[i] = Label("", 17, new Vector2(102, y), 114, 1);
            Label("<", 20, new Vector2(28, y), 30, 1);
            Label(">", 20, new Vector2(176, y), 30, 1);
            _hitBoxes[i * 2] = new Rect2(10, y - 13, 36, 26);
            _hitBoxes[i * 2 + 1] = new Rect2(158, y - 13, 36, 26);
        }
        Action(TakeAction, "a_img", Engine_OwnWords.Say("REFII_PHOTO_TAKE"), new Vector2(-170, -138));
        Action(ResetAction, "x_img", Engine_OwnWords.Say("REFII_PHOTO_RESET"), new Vector2(24, -138));
        Action(HideAction, "y_img", Engine_OwnWords.Say("REFII_HIDE_UI"), new Vector2(-170, -180));
        Action(BackAction, "b_img", Engine_OwnWords.Say("REFII_BACK"), new Vector2(24, -180));
        Action(ControlsAction, "back.img", Engine_OwnWords.Say("REFII_SHOW_CONTROLS"), new Vector2(-170, -222));
        Action(GalleryAction, "start.img", Engine_OwnWords.Say("REFII_PHOTO_GALLERY"), new Vector2(24, -222));
        _status = Label(Engine_OwnWords.Say("REFII_PHOTO_SAVED_IN", "Pictures / Refii"), 13, new Vector2(0, -262), 380, 1);
        Frame(_helpDialog, HelpHeight);
        Label(Engine_OwnWords.Say("REFII_SHOW_CONTROLS"), 26, new Vector2(0, 156), 380, 1, SelectedInk, _helpDialog);
        for (int i = 0; i < _help.Length; i++)
            _help[i] = Label("", 16, new Vector2(-184, 110 - i * 28), 368, parent: _helpDialog);
        Action(HelpBackAction, "b_img", Engine_OwnWords.Say("REFII_PHOTO_BACK_TO"), new Vector2(-145, -146), _helpDialog, 260);
        BuildGallery();
        RefreshDevice();
        SetHelpOpen(false);
        ShowGallery(null, string.Empty);
        CloseGallery();
    }

    /// <summary>The gallery: the photo itself, filling the screen above a caption and the way back.</summary>
    private void BuildGallery()
    {
        _galleryPhoto = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One }, Position = new Vector3(0, 30, 4),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _gallery.AddChild(_galleryPhoto);
        // Centred text is anchored at its middle, so both stand at the band's own middle.
        _galleryCaption = Label(string.Empty, 18, new Vector2(0, -300), 600, 1, parent: _gallery);
        _galleryHint = Label(string.Empty, 15, new Vector2(0, -326), 600, 1, parent: _gallery);
        Node3D frame = _theme.Art("MsgFrame") ?? throw new InvalidOperationException("The native menu parchment is unavailable.");
        frame.Name = "GalleryCaptionBand";
        _gallery.AddChild(frame);
        Rect2 bounds = Engine_UiPointer.CanvasBounds(frame)
            ?? throw new InvalidOperationException("The native menu parchment has no visible artwork.");
        frame.Scale = new Vector3(640 / bounds.Size.X, 70 / bounds.Size.Y, 1);
        Vector2 center = bounds.GetCenter() - new Vector2(_gallery.GlobalPosition.X, _gallery.GlobalPosition.Y);
        frame.Position = new Vector3(-center.X * frame.Scale.X, -313 - center.Y * frame.Scale.Y, 0);
    }

    /// <summary>
    /// Puts <paramref name="photo"/> up (null: the gallery's empty state), fitted inside the
    /// screen above the caption with its own aspect kept.
    /// </summary>
    public void ShowGallery(Texture2D? photo, string caption)
    {
        GalleryOpen = true;
        _panel.Visible = false;
        _helpDialog.Visible = false;
        _gallery.Visible = true;
        _galleryPhoto.Visible = photo is not null;
        if (photo is not null)
        {
            Vector2 room = new(Math.Max(_canvasWidth - 40, 100), 600);
            Vector2 size = new(photo.GetWidth(), photo.GetHeight());
            float scale = Math.Min(room.X / Math.Max(size.X, 1), room.Y / Math.Max(size.Y, 1));
            _galleryPhoto.Scale = new Vector3(size.X * scale, size.Y * scale, 1);
            _galleryPhoto.MaterialOverride = Engine_UiTheme.IconMaterial(photo, 1);
        }
        _theme.Paint(_galleryCaption, caption, 18, Ink, horizontalAlign: 1, boxWidth: 600);
        _theme.Paint(_galleryHint, GalleryHint(), 15, SelectedInk, horizontalAlign: 1, boxWidth: 600);
        foreach (MeshInstance3D line in new[] { _galleryCaption, _galleryHint })
            line.Scale = Vector3.One * Math.Min(1, 600 / Math.Max(line.GetAabb().Size.X, 1));
        _hitBoxes[GalleryBack] = new Rect2(-320, -348, 640, 70);
    }

    private static string GalleryHint() => Engine_UiInputMode.Touch
        ? Engine_OwnWords.Say("REFII_PHOTO_GALLERY_TOUCH")
        : Engine_UiInputMode.KeyboardMouse
        ? $"←/→  {Engine_OwnWords.Say("REFII_PHOTO_GALLERY_BROWSE")}     Esc  {Engine_OwnWords.Say("REFII_BACK")}"
        : $"<dpad.img>  {Engine_OwnWords.Say("REFII_PHOTO_GALLERY_BROWSE")}     <b_img>  {Engine_OwnWords.Say("REFII_BACK")}";

    public void CloseGallery()
    {
        GalleryOpen = false;
        _gallery.Visible = false;
        _galleryPhoto.MaterialOverride = null;
        SetHelpOpen(HelpOpen);
    }

    private void Frame(Node3D parent, float height)
    {
        Node3D frame = _theme.Art("MsgFrame") ?? throw new InvalidOperationException("The native menu parchment is unavailable.");
        frame.Name = "NativePhotoDialog";
        parent.AddChild(frame);
        Rect2 bounds = Engine_UiPointer.CanvasBounds(frame)
            ?? throw new InvalidOperationException("The native menu parchment has no visible artwork.");
        Vector2 center = bounds.GetCenter() - new Vector2(parent.GlobalPosition.X, parent.GlobalPosition.Y);
        frame.Scale = new Vector3(Width / bounds.Size.X, height / bounds.Size.Y, 1);
        frame.Position = new Vector3(-center.X * frame.Scale.X, -center.Y * frame.Scale.Y, 0);
    }

    private MeshInstance3D Label(string text, int size, Vector2 at, float width, int align = 0, Color? color = null, Node3D? parent = null)
    {
        var label = _theme.Label(text, size, color ?? Ink, horizontalAlign: align, boxWidth: width);
        label.Position = new Vector3(at.X, at.Y, 10);
        (parent ?? _panel).AddChild(label);
        return label;
    }

    private void Action(int action, string tag, string text, Vector2 at, Node3D? parent = null, float width = 145)
    {
        if (Engine_UiTextMarkup.Find(tag) is not { } markup || _theme.Textures?.Invoke(markup.Texture + ".tex") is not { } texture)
            throw new InvalidOperationException("The native Photo Mode button artwork is unavailable.");
        (parent ?? _panel).AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(36, 36) },
            MaterialOverride = Engine_UiTheme.IconMaterial(texture, 1), Position = new Vector3(at.X + 18, at.Y, 10),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Label(text, 18, at + new Vector2(43, 0), width, parent: parent);
        _hitBoxes[action] = new Rect2(at.X - 3, at.Y - 19, width + 43, 38);
    }

    public void ShowSettings(Engine_PhotoMode settings)
    {
        for (int i = 0; i < Rows; i++)
        {
            Color color = i == settings.Selected ? SelectedInk : Ink;
            _theme.Paint(_names[i], Engine_OwnWords.Say(Engine_PhotoMode.Settings[i]), 18, color, boxWidth: 180);
            _theme.Paint(_values[i], settings.Display(i), 17, color, horizontalAlign: 1, boxWidth: 114);
            _values[i].Scale = Vector3.One * Math.Min(1, 114 / Math.Max(_values[i].GetAabb().Size.X, 1));
        }

        _band.Position = new Vector3(2, FirstRowY - settings.Selected * RowStep, 5);
    }

    public void RefreshDevice()
    {
        if (_inputGeneration == Engine_UiInputMode.Generation) return;
        _inputGeneration = Engine_UiInputMode.Generation;
        string[] help = Engine_UiInputMode.Touch
            ? TouchHelp() // android/Engine_UiPhotoMode.Touch.cs
            : Engine_UiInputMode.KeyboardMouse
            ? new[] { $"WASD  {W("MOVE")}     {Engine_OwnWords.Say("REFII_PHOTO_HOLD", "RMB")}  {W("LOOK")}",
                $"Q / E  {W("LOWER_RAISE")}     Wheel  {W("ZOOM")}", $"Shift  {W("FASTER")}     Ctrl  {W("SLOWER")}",
                $"Arrows  {W("SELECT_ADJUST")}", $"PgUp / PgDn  {W("CHANGE_FILTER")}", $"Enter  {W("TAKE")}     R  {W("RESET")}",
                $"H  {Engine_OwnWords.Say("REFII_HIDE_UI")}     F11  {W("EXIT")}", $"G  {W("GALLERY")}" }
            : new[] { $"<left.img> {W("MOVE")}      <right.img> {W("LOOK")}",
                $"<lefttrigger.img> {W("LOWER")}      <righttrigger.img> {W("RAISE")}", $"L3  {W("HOLD_FASTER")}",
                $"<dpad.img> {W("SELECT_ADJUST")}", $"<leftbutton.img> / <rightbutton.img> {W("CHANGE_FILTER")}",
                $"<a_img> {W("TAKE")}      <x_img> {W("RESET")}", Refii.Game.GamePhotoMode.PadComboOpens
                    ? $"<y_img> {Engine_OwnWords.Say("REFII_HIDE_UI")}     L3 + R3  {W("EXIT")}"
                    : $"<y_img> {Engine_OwnWords.Say("REFII_HIDE_UI")}     <b_img> {W("EXIT")}",
                $"<start.img> {W("GALLERY")}" };
        for (int i = 0; i < _help.Length; i++)
            _theme.Paint(_help[i], help[i], 16, Ink, boxWidth: 368);
    }

    /// <summary>Photo mode's own word <c>REFII_PHOTO_&lt;name&gt;</c> in the culture in force.</summary>
    private static string W(string name) => Engine_OwnWords.Say("REFII_PHOTO_" + name);

    public void SetHelpOpen(bool open)
    {
        HelpOpen = open;
        _panel.Visible = !open && !GalleryOpen;
        _helpDialog.Visible = open && !GalleryOpen;
    }

    public void Layout(float canvasWidth)
    {
        _canvasWidth = canvasWidth;
        Position = new Vector3(-canvasWidth / 2 + 20 + Width / 2, 0, 0);
        _helpDialog.Position = new Vector3(-Position.X, 0, 0);
        _gallery.Position = new Vector3(-Position.X, 0, 0);
    }

    public void SetStatus(string text) => _theme.Paint(_status, text, 13, SelectedInk, horizontalAlign: 1, boxWidth: 380);

    public int ActionAt(Vector2 point)
    {
        if (GalleryOpen)
        {
            Vector2 at = point - new Vector2(_gallery.Position.X, _gallery.Position.Y);
            if (_hitBoxes[GalleryBack].HasPoint(at)) return GalleryBack;
            return at.X < 0 ? GalleryPrevious : GalleryNext;
        }
        if (HelpOpen)
            return _hitBoxes[HelpBackAction].HasPoint(point - new Vector2(_helpDialog.Position.X, _helpDialog.Position.Y)) ? HelpBackAction : -1;
        for (int i = 0; i <= GalleryAction; i++)
            if (i != HelpBackAction && _hitBoxes[i].HasPoint(point)) return i;
        return -1;
    }
}
