using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Refii.Launcher.Core;

namespace Refii.Launcher;

/// <summary>
/// Modal dialog that explains every detected conflict individually when changing a setting or
/// preset, letting the player resolve selected conflicts automatically, override and apply anyway,
/// or cancel and revert the pending change.
/// </summary>
[Tool]
public partial class SettingConflictDialog : Control
{
	private readonly string _changeSummary;
	private readonly IReadOnlyList<SettingConflict> _conflicts;
	private readonly bool _isBatchChange;
	private readonly SmartStyle _style;
	private readonly Font? _font;
	private readonly int _fontSize;
	private readonly Action<IReadOnlyDictionary<string, string>> _onResolve;
	private readonly Action _onOverride;
	private readonly Action _onCancel;

	private readonly List<CheckBox> _conflictChecks = new();
	private Button? _resolveBtn;
	private bool _closed;

	public int ConflictCount => _conflicts.Count;

	public SettingConflictDialog(
		string changeSummary,
		IReadOnlyList<SettingConflict> conflicts,
		SmartStyle style,
		Font? font,
		int fontSize,
		Action<IReadOnlyDictionary<string, string>> onResolve,
		Action onOverride,
		Action onCancel,
		bool isBatchChange = false)
	{
		_changeSummary = changeSummary;
		_conflicts = conflicts;
		_isBatchChange = isBatchChange;
		_style = style;
		_font = font;
		_fontSize = fontSize;
		_onResolve = onResolve;
		_onOverride = onOverride;
		_onCancel = onCancel;
	}

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Stop;

		var dim = new ColorRect { Color = LauncherTokens.InkGlass };
		dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		dim.GuiInput += @event =>
		{
			if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
			{
				Cancel();
			}
		};
		AddChild(dim);

		var centre = new CenterContainer();
		centre.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		centre.MouseFilter = MouseFilterEnum.Ignore;
		AddChild(centre);

		int width = LauncherScale.Px(620);
		var frame = new PanelContainer
		{
			CustomMinimumSize = new Vector2(width, 0),
			MouseFilter = MouseFilterEnum.Stop,
		};

		var frameBox = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentGlassStrong,
			BorderColor = LauncherTokens.Gold,
			ContentMarginLeft = LauncherScale.Px(LauncherTokens.Sp4),
			ContentMarginRight = LauncherScale.Px(LauncherTokens.Sp4),
			ContentMarginTop = LauncherScale.Px(LauncherTokens.Sp3),
			ContentMarginBottom = LauncherScale.Px(LauncherTokens.Sp4),
			ShadowColor = new Color(0, 0, 0, 0.48f),
			ShadowSize = 14,
		};
		frameBox.SetBorderWidthAll(2);
		frameBox.SetCornerRadiusAll(LauncherTokens.RadiusMd);
		frame.AddThemeStyleboxOverride("panel", frameBox);
		centre.AddChild(frame);

		var rootCol = new VBoxContainer();
		rootCol.AddThemeConstantOverride("separation", LauncherScale.Px(LauncherTokens.Sp3));
		frame.AddChild(rootCol);

		// Header row
		var header = new HBoxContainer();
		header.AddThemeConstantOverride("separation", LauncherScale.Px(LauncherTokens.Sp2));

		var warnBadge = MakeWarningBadge();
		header.AddChild(warnBadge);

		string titleText = _conflicts.Count == 1
			? LauncherText.Get("settings.conflict.title_one")
			: LauncherText.Format("settings.conflict.title_many", _conflicts.Count);
		Label title = MakeLabel(titleText);
		title.AddThemeFontSizeOverride("font_size", _fontSize + 2);
		title.AddThemeColorOverride("font_color", LauncherTokens.Walnut);
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		title.VerticalAlignment = VerticalAlignment.Center;
		header.AddChild(title);

		var closeX = new Button
		{
			Text = "\u2715",
			CustomMinimumSize = new Vector2(LauncherScale.Px(28), LauncherScale.Px(28)),
			Flat = true,
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		ApplyFont(closeX);
		closeX.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
		closeX.AddThemeColorOverride("font_hover_color", LauncherTokens.Crimson);
		closeX.Pressed += Cancel;
		header.AddChild(closeX);
		rootCol.AddChild(header);

		// Subtitle naming the pending setting change
		string subtitleText = _isBatchChange
			? LauncherText.Format("settings.conflict.subtitle_batch", _changeSummary, _conflicts.Count)
			: _conflicts.Count == 1
				? LauncherText.Format("settings.conflict.subtitle_one", _changeSummary)
				: LauncherText.Format("settings.conflict.subtitle_many", _changeSummary, _conflicts.Count);
		Label subtitle = MakeLabel(subtitleText);
		subtitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		subtitle.AddThemeColorOverride("font_color", LauncherTokens.Walnut);
		rootCol.AddChild(subtitle);

		// Scrollable container listing every individual conflict card
		int listHeight = Math.Clamp(LauncherScale.Px(_conflicts.Count * 145), LauncherScale.Px(140), LauncherScale.Px(360));
		var listFrame = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(LauncherScale.Px(576), listHeight),
		};
		var listBox = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentRaised,
			BorderColor = new Color(LauncherTokens.SepiaInk, 0.35f),
			ContentMarginLeft = LauncherScale.Px(LauncherTokens.Sp2),
			ContentMarginRight = LauncherScale.Px(LauncherTokens.Sp2),
			ContentMarginTop = LauncherScale.Px(LauncherTokens.Sp2),
			ContentMarginBottom = LauncherScale.Px(LauncherTokens.Sp2),
		};
		listBox.SetBorderWidthAll(1);
		listBox.SetCornerRadiusAll(LauncherTokens.RadiusSm);
		listFrame.AddThemeStyleboxOverride("panel", listBox);
		rootCol.AddChild(listFrame);

		var scroll = new ScrollContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
		};
		listFrame.AddChild(scroll);

		var list = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		list.AddThemeConstantOverride("separation", LauncherScale.Px(LauncherTokens.Sp2));
		scroll.AddChild(list);

		_conflictChecks.Clear();
		for (int i = 0; i < _conflicts.Count; i++)
		{
			list.AddChild(BuildConflictCard(i, _conflicts[i]));
		}

		// Footer actions
		var footer = new HBoxContainer();
		footer.AddThemeConstantOverride("separation", LauncherScale.Px(LauncherTokens.Sp2));
		rootCol.AddChild(footer);

		Button cancelBtn = MakeSecondaryButton(
			LauncherText.Get("settings.conflict.cancel_button"),
			LauncherTokens.SepiaInk,
			LauncherTokens.Walnut);
		cancelBtn.Pressed += Cancel;
		footer.AddChild(cancelBtn);

		var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		footer.AddChild(spacer);

		Button overrideBtn = MakeSecondaryButton(
			LauncherText.Get("settings.conflict.override_button"),
			LauncherTokens.Sunset,
			LauncherTokens.Walnut);
		overrideBtn.Pressed += OverrideAnyway;
		footer.AddChild(overrideBtn);

		_resolveBtn = MakePrimaryButton(LauncherText.Get("settings.conflict.resolve_button"));
		_resolveBtn.Pressed += ResolveAndApply;
		footer.AddChild(_resolveBtn);

		RefreshResolveButtonState();
	}

	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
		{
			Cancel();
			GetViewport()?.SetInputAsHandled();
		}
	}

	internal void SetConflictCheckedForTest(int index, bool isChecked)
	{
		if (index < 0 || index >= _conflictChecks.Count)
		{
			throw new ArgumentOutOfRangeException(nameof(index));
		}

		_conflictChecks[index].ButtonPressed = isChecked;
		RefreshResolveButtonState();
	}

	internal void TriggerResolveForTest() => ResolveAndApply();

	internal void TriggerOverrideForTest() => OverrideAnyway();

	internal void TriggerCancelForTest() => Cancel();

	private Control BuildConflictCard(int index, SettingConflict conflict)
	{
		var card = new PanelContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		var cardStyle = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentLit,
			BorderColor = new Color(LauncherTokens.Sunset, 0.55f),
			ContentMarginLeft = LauncherScale.Px(LauncherTokens.Sp3),
			ContentMarginRight = LauncherScale.Px(LauncherTokens.Sp3),
			ContentMarginTop = LauncherScale.Px(LauncherTokens.Sp2),
			ContentMarginBottom = LauncherScale.Px(LauncherTokens.Sp2),
		};
		cardStyle.SetBorderWidthAll(1);
		cardStyle.SetCornerRadiusAll(LauncherTokens.RadiusSm);
		card.AddThemeStyleboxOverride("panel", cardStyle);

		var col = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		col.AddThemeConstantOverride("separation", LauncherScale.Px(LauncherTokens.Sp1));
		card.AddChild(col);

		string headingText = _conflicts.Count > 1
			? $"{index + 1}. {conflict.Title}"
			: conflict.Title;
		Label heading = MakeLabel(headingText);
		heading.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		heading.AddThemeColorOverride("font_color", LauncherTokens.Crimson);
		col.AddChild(heading);

		Label explanation = MakeLabel(conflict.Explanation);
		explanation.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		explanation.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		explanation.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 1));
		explanation.AddThemeColorOverride("font_color", LauncherTokens.Walnut);
		col.AddChild(explanation);

		string summary = string.Join(
			"; ",
			conflict.ConflictingSettings.Select(a => $"{a.SettingLabel}: {a.CurrentDisplay} -> {a.SuggestedDisplay}"));
		var fixCheck = new CheckBox
		{
			Text = LauncherText.Format("settings.conflict.resolve_check", summary),
			ButtonPressed = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		ApplyFont(fixCheck, Math.Max(11, _fontSize - 1));
		fixCheck.AddThemeColorOverride("font_color", LauncherTokens.Emerald);
		fixCheck.AddThemeColorOverride("font_hover_color", LauncherTokens.EmeraldLit);
		fixCheck.AddThemeColorOverride("font_pressed_color", LauncherTokens.Emerald);
		fixCheck.AddThemeColorOverride("font_hover_pressed_color", LauncherTokens.EmeraldLit);
		fixCheck.Toggled += _ => RefreshResolveButtonState();
		col.AddChild(fixCheck);
		_conflictChecks.Add(fixCheck);

		return card;
	}

	private PanelContainer MakeWarningBadge()
	{
		int size = LauncherScale.Px(22);
		var badge = new PanelContainer
		{
			CustomMinimumSize = new Vector2(size, size),
			SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		var box = new StyleBoxFlat
		{
			BgColor = new Color(LauncherTokens.Sunset, 0.20f),
			BorderColor = LauncherTokens.Sunset,
		};
		box.SetBorderWidthAll(1);
		box.SetCornerRadiusAll(size);
		badge.AddThemeStyleboxOverride("panel", box);

		var glyph = new Label
		{
			Text = "!",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		ApplyFont(glyph, Math.Max(11, _fontSize - 1));
		glyph.AddThemeColorOverride("font_color", LauncherTokens.Sunset);
		badge.AddChild(glyph);
		return badge;
	}

	private void RefreshResolveButtonState()
	{
		if (_resolveBtn is null)
		{
			return;
		}

		bool anySelected = _conflictChecks.Any(c => c.ButtonPressed);
		_resolveBtn.Disabled = !anySelected;
	}

	private void ResolveAndApply()
	{
		if (_closed)
		{
			return;
		}

		var resolutions = new Dictionary<string, string>(StringComparer.Ordinal);
		for (int i = 0; i < _conflicts.Count && i < _conflictChecks.Count; i++)
		{
			if (!_conflictChecks[i].ButtonPressed)
			{
				continue;
			}

			foreach (SettingAdjustment adj in _conflicts[i].ConflictingSettings)
			{
				resolutions[adj.Key] = adj.SuggestedValue;
			}
		}

		_closed = true;
		_onResolve(resolutions);
		QueueFree();
	}

	private void OverrideAnyway()
	{
		if (_closed)
		{
			return;
		}

		_closed = true;
		_onOverride();
		QueueFree();
	}

	private void Cancel()
	{
		if (_closed)
		{
			return;
		}

		_closed = true;
		_onCancel();
		QueueFree();
	}

	private Button MakePrimaryButton(string text)
	{
		var btn = new Button
		{
			Text = text,
			CustomMinimumSize = new Vector2(LauncherScale.Px(140), LauncherScale.Px(32)),
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		ApplyFont(btn);
		btn.AddThemeStyleboxOverride("normal", MakeButtonBox(LauncherTokens.Emerald, LauncherTokens.Gold));
		btn.AddThemeStyleboxOverride("hover", MakeButtonBox(LauncherTokens.EmeraldLit, LauncherTokens.GoldBright));
		btn.AddThemeStyleboxOverride("pressed", MakeButtonBox(LauncherTokens.EmeraldLit, LauncherTokens.GoldBright));
		btn.AddThemeStyleboxOverride("disabled", MakeButtonBox(new Color(LauncherTokens.Sepia, 0.35f), new Color(LauncherTokens.Sepia, 0.5f)));
		btn.AddThemeColorOverride("font_color", LauncherTokens.Cream);
		btn.AddThemeColorOverride("font_hover_color", Colors.White);
		btn.AddThemeColorOverride("font_disabled_color", LauncherTokens.SepiaInk);
		return btn;
	}

	private Button MakeSecondaryButton(string text, Color borderColor, Color textColor)
	{
		var btn = new Button
		{
			Text = text,
			CustomMinimumSize = new Vector2(LauncherScale.Px(110), LauncherScale.Px(32)),
			MouseDefaultCursorShape = CursorShape.PointingHand,
		};
		ApplyFont(btn);
		btn.AddThemeStyleboxOverride("normal", MakeButtonBox(LauncherTokens.ParchmentRaised, borderColor));
		btn.AddThemeStyleboxOverride("hover", MakeButtonBox(LauncherTokens.ParchmentLit, borderColor));
		btn.AddThemeStyleboxOverride("pressed", MakeButtonBox(LauncherTokens.Parchment, borderColor));
		btn.AddThemeColorOverride("font_color", textColor);
		btn.AddThemeColorOverride("font_hover_color", LauncherTokens.Walnut);
		return btn;
	}

	private static StyleBoxFlat MakeButtonBox(Color bg, Color border)
	{
		var box = new StyleBoxFlat
		{
			BgColor = bg,
			BorderColor = border,
			ContentMarginLeft = LauncherScale.Px(LauncherTokens.Sp3),
			ContentMarginRight = LauncherScale.Px(LauncherTokens.Sp3),
			ContentMarginTop = LauncherScale.Px(LauncherTokens.Sp1),
			ContentMarginBottom = LauncherScale.Px(LauncherTokens.Sp1),
		};
		box.SetBorderWidthAll(1);
		box.SetCornerRadiusAll(LauncherTokens.RadiusSm);
		return box;
	}

	private void ApplyFont(Control control, int? fontSizeOverride = null)
	{
		if (_font is not null)
		{
			control.AddThemeFontOverride("font", _font);
		}

		control.AddThemeFontSizeOverride("font_size", fontSizeOverride ?? _fontSize);
	}

	private Label MakeLabel(string text)
	{
		var label = new Label { Text = text };
		ApplyFont(label);
		label.AddThemeColorOverride("font_color", _style.Text);
		return label;
	}
}
