using System;
using Godot;
using Refii.Core;

namespace Refii.Game;

/// <summary>
/// The frame rate, a bare number, small, in the top left corner above the health bar, while <c>fps_counter</c> is on
/// (Options' FPS counter button or runtime config). White with a dark outline, so it reads over sky and snow alike,
/// and a little see-through so it stays out of the way. Updated twice a second from Godot's own count.
/// </summary>
/// <remarks>
/// Stands <see cref="Inset"/> in from the top left, and honours <see cref="DisplayServer.GetDisplaySafeArea"/>
/// when present so rounded corners and display cutouts do not clip it.
/// </remarks>
public partial class GameFpsCounter : CanvasLayer
{
    /// <summary>The setting's key in refii.toml.</summary>
    public const string Key = "fps_counter";

    private const double Every = 0.5;

    /// <summary>How far in from the top left corner: a share of the screen's width across, canvas units down.</summary>
    private static readonly Vector2 Inset = new(0.0235f, 6f);

    private const int FontSize = 18, OutlineSize = 5;

    private Label? _label;
    private float _scale = 1f;
    private double _clock;
    private Action<string, string>? _onConfigChanged;

    /// <summary>Builds the label, hidden until enabled by config or <see cref="SetShown"/>.</summary>
    public override void _Ready()
    {
        Layer = 150;
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        _label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        GameOverlayScale.Size(_label, FontSize, OutlineSize, _scale);
        _label.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.85f));
        _label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.7f));
        AddChild(_label);

        RefreshFromConfig();
        _onConfigChanged = (name, _) =>
        {
            if (string.Equals(name, Key, StringComparison.OrdinalIgnoreCase))
            {
                CallDeferred(MethodName.RefreshFromConfig);
            }
        };
        Engine_RefiiConfig.OnConfigChanged += _onConfigChanged;
    }

    public override void _ExitTree()
    {
        if (_onConfigChanged is not null)
        {
            Engine_RefiiConfig.OnConfigChanged -= _onConfigChanged;
            _onConfigChanged = null;
        }
    }

    /// <summary>Shows or hides the counter.</summary>
    public void SetShown(bool shown)
    {
        Visible = shown;
        _clock = 0.0;
    }

    /// <summary>Rewrites the count every half second while shown.</summary>
    public override void _Process(double delta)
    {
        if (!Visible || _label is null) return;
        _clock -= delta;
        if (_clock > 0.0) return;
        _clock = Every;
        float scale = GameOverlayScale.For(GetViewport().GetVisibleRect().Size.Y);
        if (scale != _scale)
        {
            _scale = scale;
            GameOverlayScale.Size(_label, FontSize, OutlineSize, scale);
            _label.ResetSize();
        }

        _label.Position = Corner();
        _label.Text = Count(Engine.GetFramesPerSecond(), Shown());
    }

    /// <summary>The count's text: the drawn frames, and with frame generation every frame shown as well.</summary>
    internal static string Count(double drawn, double shown) =>
        shown > 0.0 ? $"{drawn:0} ({shown:0})" : $"{drawn:0}";

    private ulong _shownFrames, _shownAt;

    /// <summary>The frames shown each second since the last count, or 0 while none are generated.</summary>
    private double Shown()
    {
        if (Engine_Rtx.GeneratedFrames == 0)
        {
            _shownAt = 0;
            return 0.0;
        }

        ulong frames = Engine_Rtx.DisplayedFrames;
        ulong now = Time.GetTicksUsec();
        double rate = _shownAt == 0 || now <= _shownAt || frames < _shownFrames ? 0.0 : (frames - _shownFrames) * 1_000_000.0 / (now - _shownAt);
        _shownFrames = frames;
        _shownAt = now;
        return rate;
    }

    private void RefreshFromConfig()
    {
        if (!IsInsideTree() || Engine_AppRoot.IsTestHost)
        {
            return;
        }

        try
        {
            SetShown(Engine_RefiiConfig.Bool(Engine_RefiiConfig.Read(out _), Key, false));
        }
        catch (Exception)
        {
        }
    }

    /// <summary>Computes the top-left label corner in canvas units, respecting display safe area insets.</summary>
    internal static Vector2 ResolveCorner(Vector2 visibleSize, Vector2I windowPosition, Vector2I windowSize, Rect2I safeArea)
    {
        float insetX = visibleSize.X * Inset.X;
        float insetY = Inset.Y;
        if (windowSize.X > 0 && windowSize.Y > 0 && safeArea.Size.X > 0 && safeArea.Size.Y > 0)
        {
            float safeLeftPx = MathF.Max(0f, safeArea.Position.X - windowPosition.X);
            float safeTopPx = MathF.Max(0f, safeArea.Position.Y - windowPosition.Y);
            float scaleX = visibleSize.X / windowSize.X;
            float scaleY = visibleSize.Y / windowSize.Y;
            insetX = MathF.Max(insetX, safeLeftPx * scaleX + 6f);
            insetY = MathF.Max(insetY, safeTopPx * scaleY + Inset.Y);
        }

        return new Vector2(insetX, insetY);
    }

    /// <summary>The label's place, <see cref="Inset"/> or safe-area adjusted from the top left, in canvas units.</summary>
    private Vector2 Corner()
    {
        Vector2 visible = GetViewport().GetVisibleRect().Size;
        Window? window = GetWindow();
        Vector2I winPos = window?.Position ?? Vector2I.Zero;
        Vector2I winSize = window?.Size ?? Vector2I.Zero;
        Rect2I safeArea = default;
        try
        {
            safeArea = DisplayServer.GetDisplaySafeArea();
        }
        catch (Exception)
        {
        }

        return ResolveCorner(visible, winPos, winSize, safeArea);
    }
}
