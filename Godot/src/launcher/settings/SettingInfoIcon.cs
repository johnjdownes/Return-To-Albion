using System;
using Godot;
using Refii.Launcher.Core;

namespace Refii.Launcher;

/// <summary>
/// Small circular "i" badge placed beside every launcher setting so hovering with the mouse shows
/// a styled, wrapped explanation of what the setting and each of its options do.
/// Extends <see cref="PanelContainer"/> (not <see cref="BaseButton"/>) so gamepad D-pad focus
/// navigation skips hover-only help badges across large settings lists.
/// </summary>
[Tool]
public partial class SettingInfoIcon : PanelContainer
{
	public const string MetaKey = "setting_info_icon";

	private readonly Font? _font;
	private readonly int _fontSize;
	private readonly SmartStyle _style;
	private Label? _glyph;
	private StyleBoxFlat? _restBox;
	private StyleBoxFlat? _hoverBox;

	public string SettingKey { get; }

	public SettingInfoIcon(string settingKey, string tooltip, SmartStyle style, Font? font, int fontSize)
	{
		SettingKey = settingKey;
		_style = style;
		_font = font;
		_fontSize = fontSize;

		TooltipText = tooltip;
		MouseFilter = MouseFilterEnum.Stop;
		MouseDefaultCursorShape = CursorShape.Help;
		FocusMode = FocusModeEnum.None;
		SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		SizeFlagsVertical = SizeFlags.ShrinkCenter;

		int size = LauncherScale.Px(18);
		CustomMinimumSize = new Vector2(size, size);
		SetMeta(MetaKey, settingKey);
	}

	public override void _Ready()
	{
		int size = LauncherScale.Px(18);
		CustomMinimumSize = new Vector2(size, size);

		_restBox = MakeCircleBox(
			new Color(LauncherTokens.ParchmentRaised, 0.92f),
			new Color(LauncherTokens.SepiaInk, 0.62f),
			size);
		_hoverBox = MakeCircleBox(
			new Color(LauncherTokens.GoldBright, 0.34f),
			LauncherTokens.Gold,
			size);

		AddThemeStyleboxOverride("panel", _restBox);

		_glyph = new Label
		{
			Text = "i",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		if (_font is not null)
		{
			_glyph.AddThemeFontOverride("font", _font);
		}

		_glyph.AddThemeFontSizeOverride("font_size", Math.Max(10, _fontSize - 2));
		_glyph.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
		AddChild(_glyph);

		MouseEntered += OnHoverStart;
		MouseExited += OnHoverEnd;
	}

	public override GodotObject _MakeCustomTooltip(string forText)
	{
		var card = new PanelContainer
		{
			MouseFilter = MouseFilterEnum.Ignore,
		};

		var box = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentGlassStrong,
			BorderColor = LauncherTokens.Gold,
			ContentMarginLeft = LauncherScale.Px(LauncherTokens.Sp3),
			ContentMarginRight = LauncherScale.Px(LauncherTokens.Sp3),
			ContentMarginTop = LauncherScale.Px(LauncherTokens.Sp2),
			ContentMarginBottom = LauncherScale.Px(LauncherTokens.Sp2),
			ShadowColor = new Color(0, 0, 0, 0.38f),
			ShadowSize = 8,
		};
		box.SetBorderWidthAll(1);
		box.SetCornerRadiusAll(LauncherTokens.RadiusSm);
		card.AddThemeStyleboxOverride("panel", box);

		bool wrap = forText.Contains('\n') || forText.Length > 58;
		var text = new Label
		{
			Text = forText,
			AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
			MouseFilter = MouseFilterEnum.Ignore,
		};
		if (wrap)
		{
			text.CustomMinimumSize = new Vector2(Math.Clamp(LauncherScale.Px(460), 300, 620), 0);
		}

		if (_font is not null)
		{
			text.AddThemeFontOverride("font", _font);
		}

		text.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 1));
		text.AddThemeColorOverride("font_color", _style.Text);
		card.AddChild(text);
		return card;
	}

	private void OnHoverStart()
	{
		if (_hoverBox is not null)
		{
			AddThemeStyleboxOverride("panel", _hoverBox);
		}

		_glyph?.AddThemeColorOverride("font_color", LauncherTokens.Walnut);
	}

	private void OnHoverEnd()
	{
		if (_restBox is not null)
		{
			AddThemeStyleboxOverride("panel", _restBox);
		}

		_glyph?.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
	}

	private static StyleBoxFlat MakeCircleBox(Color bg, Color border, int radius)
	{
		var box = new StyleBoxFlat
		{
			BgColor = bg,
			BorderColor = border,
			ContentMarginLeft = 0,
			ContentMarginRight = 0,
			ContentMarginTop = 0,
			ContentMarginBottom = 0,
		};
		box.SetBorderWidthAll(1);
		box.SetCornerRadiusAll(radius);
		return box;
	}
}
