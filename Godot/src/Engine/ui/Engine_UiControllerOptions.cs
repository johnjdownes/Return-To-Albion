using System.Collections.Generic;
using Refii.Core;

namespace Refii.Ui;

/// <summary>
/// THE CONTROLLER ROWS IN GAME (9B-2b AAA-16, AAA-34): vibration strength, gyro aiming and its
/// sensitivity, the controller light, southpaw sticks, the Nintendo confirm swap and the pause when the
/// controller goes away, on <see cref="Engine_UiSettingsPage"/>. Every row applies at once
/// (<see cref="Engine_ControllerOptions"/>; vibration strength through the control settings' read).
/// One page for every title.
/// </summary>
public sealed class Engine_UiControllerOptions : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:controller";

	public static Engine_UiControllerOptions Page { get; } = new();

	private Engine_UiControllerOptions()
		: base("Controller", "REFII_CONTROLLER", PageRows())
	{
	}

	private static RowSpec Spec(string key) => new(key, "REFII_SET_" + Token(key), "REFII_SET_" + Token(key) + "_DESC");

	/// <summary>The page's rows, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => new[]
	{
		Spec(Refii.Game.GameInput.VibrationStrengthKey) with { Step = 10 },
		Spec(Engine_ControllerOptions.GyroModeKey),
		Spec(Engine_ControllerOptions.GyroSensitivityKey) with { Step = 0.1 },
		Spec(Engine_ControllerOptions.LightbarKey),
		Spec(Engine_ControllerOptions.SouthpawKey),
		Spec(Engine_ControllerOptions.ConfirmSwapKey),
		Spec(Engine_ControllerOptions.PauseOnDisconnectKey),
	};
}
