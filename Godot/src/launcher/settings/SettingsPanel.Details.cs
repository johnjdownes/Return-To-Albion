using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Refii.Launcher.Core;

namespace Refii.Launcher;

/// <summary>
/// The settings panel's explanation area: under the list, it says what the highlighted setting does, what its
/// present choice means, what it costs and when a change applies. A row is highlighted by pointing at it or by
/// moving to it with the keyboard or a pad. Touch layouts have no pointer, so they keep the badges and "i" signs
/// on the rows and do not show the area.
/// </summary>
public partial class SettingsPanel
{
	/// <summary>One row the area can explain.</summary>
	private sealed record ExplainedRow(Control Row, SettingInfoIcon? Icon, Func<SettingBrief> Brief);

	private readonly Dictionary<string, ExplainedRow> _explained = new(StringComparer.Ordinal);
	private PanelContainer? _details;
	private Label _detailsTitle = null!;
	private Label _detailsCost = null!;
	private Label _detailsAbout = null!;
	private Label _detailsChoice = null!;
	private string? _highlighted;
	private StyleBoxFlat? _highlightBox;

	/// <summary>The highlighted setting's key, or null when none is.</summary>
	internal string? HighlightedKey => _highlighted;

	/// <summary>What the area reads now: name, cost, explanation and present choice.</summary>
	internal (string Title, string Cost, string About, string Choice) DetailsText =>
		(_detailsTitle.Text, _detailsCost.Text, _detailsAbout.Text, _detailsChoice.Text);

	private void BuildDetails()
	{
		_details = null;
		if (SettingMetadata.IsTouchLayout)
		{
			return;
		}

		var box = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentRaised,
			BorderColor = new Color(LauncherTokens.Gold, 0.45f),
			ContentMarginLeft = 10,
			ContentMarginRight = 10,
			ContentMarginTop = 6,
			ContentMarginBottom = 6,
		};
		box.SetCornerRadiusAll(LauncherTokens.RadiusSm);
		box.SetBorderWidthAll(1);

		// A fixed height, so the list does not jump as the pointer moves over it.
		int small = Math.Max(11, _fontSize - 2);
		_details = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipContents = true };
		_details.AddThemeStyleboxOverride("panel", box);
		AddChild(_details);

		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 2);
		_details.AddChild(column);

		var heading = new HBoxContainer();
		heading.AddThemeConstantOverride("separation", LauncherTokens.Sp3);
		column.AddChild(heading);
		_detailsTitle = DetailsLabel(_fontSize, LauncherTokens.Walnut, lines: 1);
		_detailsCost = MakeLabel(string.Empty);
		_detailsCost.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 3));
		_detailsCost.AddThemeColorOverride("font_color", LauncherTokens.GoldInk);
		_detailsCost.VerticalAlignment = VerticalAlignment.Center;
		heading.AddChild(_detailsTitle);
		heading.AddChild(_detailsCost);

		_detailsAbout = DetailsLabel(small, LauncherTokens.Walnut, lines: 2);
		_detailsChoice = DetailsLabel(small, LauncherTokens.SepiaInk, lines: 2);
		column.AddChild(_detailsAbout);
		column.AddChild(_detailsChoice);
		ShowDetails();
	}

	private Label DetailsLabel(int size, Color colour, int lines)
	{
		Label label = MakeLabel(string.Empty);
		label.AutowrapMode = lines == 1 ? TextServer.AutowrapMode.Off : TextServer.AutowrapMode.WordSmart;
		label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis;
		label.MaxLinesVisible = lines;
		label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", colour);
		Font font = _font ?? label.GetThemeFont("font");
		label.CustomMinimumSize = new Vector2(0, Mathf.Ceil(font.GetHeight(size)) * lines);
		label.ClipContents = true;
		return label;
	}

	/// <summary>
	/// Lets <paramref name="row"/> be highlighted as <paramref name="key"/>: <paramref name="brief"/> is asked for its
	/// words each time it is shown, so they follow the present choice.
	/// </summary>
	private void Explain(string key, HBoxContainer row, Func<SettingBrief> brief)
	{
		if (_details is null)
		{
			return;
		}

		SettingInfoIcon? icon = row.GetChildren().OfType<SettingInfoIcon>().FirstOrDefault();
		if (icon is not null)
		{
			// The sign holds every choice's explanation; it shows on the row the player is on.
			icon.Modulate = Colors.Transparent;
		}

		_explained[key] = new ExplainedRow(row, icon, brief);
		row.MouseFilter = MouseFilterEnum.Pass;
		row.Draw += () =>
		{
			if (_highlighted == key && _explained.TryGetValue(key, out ExplainedRow? shown) && shown.Row == row)
			{
				row.DrawStyleBox(HighlightBox(), new Rect2(new Vector2(-6, -2), row.Size + new Vector2(12, 4)));
			}
		};
		Watch(row, key);
	}

	/// <summary>Highlights <paramref name="key"/> when the pointer or the focus reaches <paramref name="control"/> or anything in it.</summary>
	private void Watch(Control control, string key)
	{
		control.MouseEntered += () => Highlight(key);
		if (control.FocusMode != FocusModeEnum.None)
		{
			control.FocusEntered += () => Highlight(key);
		}

		foreach (Control child in control.GetChildren().OfType<Control>())
		{
			Watch(child, key);
		}
	}

	private StyleBoxFlat HighlightBox()
	{
		if (_highlightBox is null)
		{
			_highlightBox = new StyleBoxFlat { BgColor = new Color(LauncherTokens.Gold, 0.16f) };
			_highlightBox.SetCornerRadiusAll(LauncherTokens.RadiusSm);
		}

		return _highlightBox;
	}

	/// <summary>Explains the setting <paramref name="key"/>, whose row is in the list.</summary>
	internal void Highlight(string key)
	{
		if (_highlighted == key || !_explained.TryGetValue(key, out ExplainedRow? row) || !IsInstanceValid(row.Row))
		{
			return;
		}

		string? before = _highlighted;
		_highlighted = key;
		if (before is not null)
		{
			Mark(before, shown: false);
		}

		Mark(key, shown: true);
		ShowDetails();
	}

	private void Mark(string key, bool shown)
	{
		if (_explained.TryGetValue(key, out ExplainedRow? row) && IsInstanceValid(row.Row))
		{
			row.Row.QueueRedraw();
			if (row.Icon is not null && IsInstanceValid(row.Icon))
			{
				row.Icon.Modulate = shown ? Colors.White : Colors.Transparent;
			}
		}
	}

	/// <summary>Writes the highlighted setting into the area, or how to use it when none is.</summary>
	private void ShowDetails()
	{
		if (_details is null || !IsInstanceValid(_details))
		{
			return;
		}

		SettingBrief brief = _highlighted is not null && _explained.TryGetValue(_highlighted, out ExplainedRow? row)
			? row.Brief()
			: new SettingBrief(string.Empty, LauncherText.Get("settings.details.hint"), string.Empty, string.Empty);
		_detailsTitle.Text = brief.Title;
		_detailsCost.Text = brief.Cost;
		_detailsAbout.Text = brief.About;
		_detailsChoice.Text = brief.Choice;
	}

	/// <summary>Before the list is emptied: the row that holds the keyboard's or pad's focus, to give it back after.</summary>
	private string? ForgetRows()
	{
		string? focused = null;
		if (IsInsideTree() && GetViewport()?.GuiGetFocusOwner() is { } owner)
		{
			foreach ((string key, ExplainedRow row) in _explained)
			{
				if (IsInstanceValid(row.Row) && row.Row.IsAncestorOf(owner))
				{
					focused = key;
				}
			}
		}

		_explained.Clear();
		return focused;
	}

	/// <summary>After the list is built: the same setting stays highlighted and focused where it is still listed.</summary>
	private void RememberRows(string? focused)
	{
		if (_highlighted is not null && !_explained.ContainsKey(_highlighted))
		{
			_highlighted = null;
		}

		if (_highlighted is not null)
		{
			Mark(_highlighted, shown: true);
		}

		ShowDetails();
		if (focused is not null && _explained.TryGetValue(focused, out ExplainedRow? row) && Editor(row.Row) is { } editor)
		{
			editor.GrabFocus();
		}
	}

	/// <summary>The last control in <paramref name="within"/> that takes focus: the setting's own, after its reset button.</summary>
	private static Control? Editor(Control within)
	{
		foreach (Control child in within.GetChildren().OfType<Control>().Reverse())
		{
			if (Editor(child) is { } inner)
			{
				return inner;
			}
		}

		return within.FocusMode == FocusModeEnum.All && within is not BaseButton { Disabled: true } ? within : null;
	}

	/// <summary>The monitors connected now, the primary one named; a stored one that is gone keeps its place.</summary>
	private static List<RuntimeCVarOption> Monitors(string current)
	{
		var monitors = new List<RuntimeCVarOption>();
		int primary = DisplayServer.GetPrimaryScreen();
		for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
		{
			Vector2I size = DisplayServer.ScreenGetSize(i);
			monitors.Add(new RuntimeCVarOption(
				i.ToString(System.Globalization.CultureInfo.InvariantCulture),
				LauncherText.Format(i == primary ? "settings.monitor.primary" : "settings.monitor.other", i + 1, size.X, size.Y)));
		}

		if (!monitors.Exists(one => one.Value == current))
		{
			monitors.Add(new RuntimeCVarOption(current, LauncherText.Format("settings.monitor.missing", current)));
		}

		return monitors;
	}
}
