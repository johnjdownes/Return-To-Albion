namespace Refii.Tests.Input;

using System.Collections.Generic;
using GdUnit4;
using Godot;
using Refii.Core;
using Refii.Game;
using static GdUnit4.Assertions;

/// <summary>
/// CONTROLLER OPTIONS (9B-2b AAA-16, AAA-34): the settings' reading, the gyro's turn, the controller light's
/// colours, the Nintendo confirm swap and its prompts, the pause on a lost controller, and the vibration range. Pure.
/// </summary>
[TestSuite]
public class ControllerOptionsTests
{
	[TestCase]
	public void TheSettingsReadTheirWordsAndHoldTheirRanges()
	{
		Engine_ControllerOptions.Settings read = Engine_ControllerOptions.From(new Dictionary<string, string>
		{
			[Engine_ControllerOptions.GyroModeKey] = " Aim ",
			[Engine_ControllerOptions.GyroSensitivityKey] = "9",
			[Engine_ControllerOptions.LightbarKey] = "morality",
			[Engine_ControllerOptions.SouthpawKey] = "true",
			[Engine_ControllerOptions.ConfirmSwapKey] = "true",
			[Engine_ControllerOptions.PauseOnDisconnectKey] = "false",
		});
		AssertThat(read.Gyro).IsEqual(Engine_ControllerOptions.GyroMode.Aim);
		AssertThat(read.GyroSensitivity).IsEqual(Engine_ControllerOptions.MaxGyroSensitivity);
		AssertThat(read.Light).IsEqual(Engine_ControllerOptions.Lightbar.Morality);
		AssertThat(read.Southpaw).IsTrue();
		AssertThat(read.ConfirmSwap).IsTrue();
		AssertThat(read.PauseOnDisconnect).IsFalse();

		Engine_ControllerOptions.Settings empty = Engine_ControllerOptions.From(new Dictionary<string, string>
		{
			[Engine_ControllerOptions.GyroModeKey] = "sideways",
			[Engine_ControllerOptions.GyroSensitivityKey] = "0",
		});
		AssertThat(empty.Gyro).IsEqual(Engine_ControllerOptions.GyroMode.Off);
		AssertThat(empty.GyroSensitivity).IsEqual(Engine_ControllerOptions.MinGyroSensitivity);
		AssertThat(empty.Light).IsEqual(Engine_ControllerOptions.Lightbar.Health);
		AssertThat(empty.PauseOnDisconnect).IsTrue();
		AssertThat(Engine_ControllerOptions.From(new Dictionary<string, string>())).IsEqual(Engine_ControllerOptions.Settings.Default);
	}

	[TestCase]
	public void TheGyroTurnsOnlyWhenItsModeSays()
	{
		AssertThat(Engine_ControllerOptions.GyroActive(Engine_ControllerOptions.GyroMode.Off, true)).IsFalse();
		AssertThat(Engine_ControllerOptions.GyroActive(Engine_ControllerOptions.GyroMode.Aim, false)).IsFalse();
		AssertThat(Engine_ControllerOptions.GyroActive(Engine_ControllerOptions.GyroMode.Aim, true)).IsTrue();
		AssertThat(Engine_ControllerOptions.GyroActive(Engine_ControllerOptions.GyroMode.Always, false)).IsTrue();
	}

	[TestCase]
	public void TheGyroTurnFollowsThePadAndDropsDrift()
	{
		// Yaw left (positive Y) at 90 degrees a second for a tenth of a second turns the camera 9 degrees left.
		Vector2 left = Engine_ControllerOptions.GyroDegrees(new Vector3(0f, Mathf.DegToRad(90f), 0f), 0.1f, 1f, false);
		AssertThat(left.X).IsEqualApprox(-9f, 1e-3f);
		AssertThat(left.Y).IsEqualApprox(0f, 1e-6f);

		Vector2 up = Engine_ControllerOptions.GyroDegrees(new Vector3(Mathf.DegToRad(50f), 0f, 0f), 0.02f, 2f, false);
		AssertThat(up.Y).IsEqualApprox(2f, 1e-3f);

		Vector2 inverted = Engine_ControllerOptions.GyroDegrees(new Vector3(0f, Mathf.DegToRad(90f), 0f), 0.1f, 1f, true);
		AssertThat(inverted.X).IsEqualApprox(9f, 1e-3f);

		// A hitch's long frame is held to a tenth of a second.
		Vector2 hitch = Engine_ControllerOptions.GyroDegrees(new Vector3(0f, Mathf.DegToRad(90f), 0f), 2f, 1f, false);
		AssertThat(hitch.X).IsEqualApprox(-9f, 1e-3f);

		AssertThat(Engine_ControllerOptions.GyroDegrees(new Vector3(Mathf.DegToRad(1f), Mathf.DegToRad(1f), 0f), 0.1f, 1f, false))
			.IsEqual(Vector2.Zero);
		AssertThat(Engine_ControllerOptions.GyroDegrees(new Vector3(float.NaN, 1f, 0f), 0.1f, 1f, false)).IsEqual(Vector2.Zero);
		AssertThat(Engine_ControllerOptions.GyroDegrees(new Vector3(0f, 1f, 0f), 0f, 1f, false)).IsEqual(Vector2.Zero);
	}

	[TestCase]
	public void TheLightRunsRedToGreenForHealthAndRedToBlueForMorality()
	{
		Color empty = Engine_ControllerOptions.HealthLight(0f);
		Color full = Engine_ControllerOptions.HealthLight(1f);
		AssertThat(empty.R).IsEqualApprox(1f, 1e-6f);
		AssertThat(empty.G).IsEqualApprox(0f, 1e-6f);
		AssertThat(full.R).IsEqualApprox(0f, 1e-6f);
		AssertThat(full.G > 0.9f).IsTrue();
		AssertThat(Engine_ControllerOptions.HealthLight(float.NaN)).IsEqual(full);

		Color evil = Engine_ControllerOptions.MoralityLight(-100f, -100f, 100f);
		Color good = Engine_ControllerOptions.MoralityLight(100f, -100f, 100f);
		AssertThat(evil.R > 0.9f && evil.B < 0.1f).IsTrue();
		AssertThat(good.B > 0.9f && good.R < 0.6f).IsTrue();
		AssertThat(Engine_ControllerOptions.MoralityLight(5f, 0f, 0f))
			.IsEqual(Engine_ControllerOptions.MoralityLight(0f, -1f, 1f));
	}

	[TestCase]
	public void TheConfirmSwapTradesAAndBAndTheirPromptsOnNintendoOnly()
	{
		const uint a = 0x1000u, b = 0x2000u, x = 0x4000u;
		AssertThat(Engine_ControllerOptions.SwapConfirm(a | x)).IsEqual(b | x);
		AssertThat(Engine_ControllerOptions.SwapConfirm(b)).IsEqual(a);
		AssertThat(Engine_ControllerOptions.SwapConfirm(a | b)).IsEqual(a | b);
		AssertThat(Engine_ControllerOptions.SwapConfirm(x)).IsEqual(x);

		AssertThat(Engine_ControllerOptions.SwappedPrompt(PadInput.A, true, ControllerFamily.Nintendo)).IsEqual(PadInput.B);
		AssertThat(Engine_ControllerOptions.SwappedPrompt(PadInput.B, true, ControllerFamily.Nintendo)).IsEqual(PadInput.A);
		AssertThat(Engine_ControllerOptions.SwappedPrompt(PadInput.A, true, ControllerFamily.Xbox)).IsEqual(PadInput.A);
		AssertThat(Engine_ControllerOptions.SwappedPrompt(PadInput.A, false, ControllerFamily.Nintendo)).IsEqual(PadInput.A);
		AssertThat(Engine_ControllerOptions.SwappedPrompt(null, true, ControllerFamily.Nintendo)).IsNull();
	}

	[TestCase]
	public void LosingPlayerOnesControllerInPlayPausesUnlessAnotherTookItsPlace()
	{
		AssertThat(Engine_ControllerOptions.PausesOnLoss(true, true, true, false)).IsTrue();
		AssertThat(Engine_ControllerOptions.PausesOnLoss(false, true, true, false)).IsFalse();
		AssertThat(Engine_ControllerOptions.PausesOnLoss(true, false, true, false)).IsFalse();
		AssertThat(Engine_ControllerOptions.PausesOnLoss(true, true, false, false)).IsFalse();
		AssertThat(Engine_ControllerOptions.PausesOnLoss(true, true, true, true)).IsFalse();
	}

	[TestCase]
	public void VibrationStrengthRunsFromNoneToTwiceTheOriginal()
	{
		static float At(string value) => GameInput.ResolveVibrationStrength(
			new Dictionary<string, string> { [GameInput.VibrationStrengthKey] = value }, false);
		AssertThat(At("150")).IsEqualApprox(1.5f, 1e-6f);
		AssertThat(At("400")).IsEqualApprox(2f, 1e-6f);
		AssertThat(At("0")).IsEqualApprox(0f, 1e-6f);
		AssertThat(At("-20")).IsEqualApprox(0f, 1e-6f);
		AssertThat(GameInput.MaxVibrationStrength).IsEqual(200);
	}
}
