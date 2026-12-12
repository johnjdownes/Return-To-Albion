using System.Collections.Generic;
using Refii.Core;

namespace Refii.Ui;

/// <summary>
/// THE ACCESSIBILITY ROWS IN GAME (9B-2a AAA-33, AAA-17, AAA-11): the HUD's size and safe zone, the menu text size, the
/// colour-blind correction and its strength, fewer screen flashes, subtitle size and background, and
/// hold-to-toggle for sprint, target lock, the aim view and the wheels, on
/// <see cref="Engine_UiSettingsPage"/>. Every row applies at once (<see cref="Engine_Accessibility"/>).
/// One page for every title.
/// </summary>
public sealed class Engine_UiAccessibilityOptions : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:accessibility";

	public static Engine_UiAccessibilityOptions Page { get; } = new();

	private Engine_UiAccessibilityOptions()
		: base("Accessibility", "REFII_ACCESSIBILITY", PageRows())
	{
	}

	private static RowSpec Spec(string key) => new(key, "REFII_SET_" + Token(key), "REFII_SET_" + Token(key) + "_DESC");

	/// <summary>The page's rows, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => new[]
	{
		Spec(Engine_Accessibility.HudScaleKey) with { Step = 5 },
		Spec(Engine_Accessibility.HudSafeZoneKey) with { Step = 2 },
		Spec(Engine_Accessibility.MenuTextScaleKey) with { Step = 5 },
		Spec(Engine_Accessibility.ColorblindModeKey),
		Spec(Engine_Accessibility.ColorblindStrengthKey) with { Step = 10 },
		Spec(Engine_Accessibility.ReduceFlashesKey),
		Spec(Engine_Accessibility.SubtitleSizeKey),
		Spec(Engine_Accessibility.SubtitleBackdropKey),
		Spec(Engine_Accessibility.HoldToggleSprintKey),
		Spec(Engine_Accessibility.HoldToggleLockOnKey),
		Spec(Engine_Accessibility.HoldToggleAimKey),
		Spec(Engine_Accessibility.HoldToggleWheelsKey),
	};
}
