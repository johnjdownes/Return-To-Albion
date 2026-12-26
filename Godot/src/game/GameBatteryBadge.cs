using System;
using Godot;
using Refii.Core;

namespace Refii.Game;

/// <summary>
/// THE BATTERY BADGE (9B-2b AAA-37): the battery's charge, small, in the top right corner, while
/// <c>handheld_battery_badge</c> is on and the machine has a battery (<see cref="Engine_Handheld.ReadBattery"/>).
/// It warms to red at 20% or below off the charger. Read every half minute; the setting applies at once. Every title.
/// </summary>
public partial class GameBatteryBadge : CanvasLayer
{
	private const double Every = 30.0;

	/// <summary>How far in from the top right corner, in canvas units.</summary>
	private static readonly Vector2 Inset = new(18f, 6f);

	private static readonly Color Normal = new(1f, 1f, 1f, 0.85f);
	private static readonly Color Warning = new(1f, 0.45f, 0.4f, 0.95f);

	private const int FontSize = 16, OutlineSize = 5;

	private Label? _label;
	private double _clock;
	private bool _wanted;
	private Action<string, string>? _onConfigChanged;

	public override void _Ready()
	{
		Layer = 150;
		ProcessMode = ProcessModeEnum.Always;
		Visible = false;
		_label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
		GameOverlayScale.Size(_label, FontSize, OutlineSize, 1f);
		_label.AddThemeColorOverride("font_color", Normal);
		_label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.7f));
		AddChild(_label);

		RefreshFromConfig();
		_onConfigChanged = (name, _) =>
		{
			if (string.Equals(name, Engine_Handheld.BatteryBadgeKey, StringComparison.OrdinalIgnoreCase))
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

	/// <summary>The badge's words for <paramref name="reading"/>; empty when there is no battery.</summary>
	public static string Line(BatteryReading reading) => !reading.Known
		? string.Empty
		: Refii.Text.Engine_OwnWords.Say(reading.Charging ? "REFII_BATTERY_CHARGING" : "REFII_BATTERY_PERCENT", reading.Percent);

	public override void _Process(double delta)
	{
		if (!_wanted || _label is null)
		{
			return;
		}

		_clock -= delta;
		if (_clock > 0.0)
		{
			return;
		}

		_clock = Every;
		BatteryReading reading = Engine_Handheld.ReadBattery();
		Visible = reading.Known;
		_label.Text = Line(reading);
		_label.AddThemeColorOverride("font_color", reading.Low ? Warning : Normal);
		Vector2 canvas = GetViewport().GetVisibleRect().Size;
		GameOverlayScale.Size(_label, FontSize, OutlineSize, GameOverlayScale.For(canvas.Y));
		_label.ResetSize();
		_label.Position = new Vector2(canvas.X - _label.Size.X - Inset.X, Inset.Y);
	}

	private void RefreshFromConfig()
	{
		if (!IsInsideTree() || Engine_AppRoot.IsTestHost)
		{
			return;
		}

		try
		{
			_wanted = Engine_RefiiConfig.Bool(Engine_RefiiConfig.Read(out _), Engine_Handheld.BatteryBadgeKey, false);
		}
		catch (Exception)
		{
			_wanted = false;
		}

		_clock = 0.0;
		if (!_wanted)
		{
			Visible = false;
		}
	}
}
