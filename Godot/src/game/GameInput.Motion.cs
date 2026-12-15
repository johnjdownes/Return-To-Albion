using Godot;
using Refii.Core;
using Refii.Host;

namespace Refii.Game;

/// <summary>
/// THE CONTROLLER'S OTHER CHANNELS (9B-2b AAA-34): the gyro turning the camera, the light bar showing
/// the hero's health or morality, and the pause when player one's controller goes away. Settings in
/// <see cref="Engine_ControllerOptions"/>; the maths is there, the Godot calls are here.
/// </summary>
public partial class GameInput
{
	/// <summary>Player one's controller went away in play and nothing took its place (pause_on_pad_disconnect).</summary>
	public static event System.Action? PlayerPadLost;

	private static int _gyroJoypad = -1;
	private static int _lightJoypad = -1;
	private static Color? _lightShown;
	private static double _lightClock;
	private static bool _playerOneLost;

	/// <summary>A guest pad's joypad went away (from <see cref="AssignPads"/>).</summary>
	private static void NoteLostPad(int pad, int joypad)
	{
		if (pad == 0 && !Engine_DummyJoypad.Is(joypad))
		{
			_playerOneLost = true;
		}

		if (joypad == _gyroJoypad)
		{
			_gyroJoypad = -1;
		}

		if (joypad == _lightJoypad)
		{
			_lightJoypad = -1;
			_lightShown = null;
		}
	}

	/// <summary>The gyro, the light and the lost-controller pause, once a frame after the pads are assigned.</summary>
	private static void DriveMotion(bool devices, double delta)
	{
		Engine_ControllerOptions.Settings options = Engine_ControllerOptions.Current;
		int joypad = _padDevice[0];
		if (Engine_DummyJoypad.Is(joypad))
		{
			joypad = -1;
		}

		DriveGyro(options, joypad, devices, (float)delta);
		DriveLight(options, joypad, delta);

		if (_playerOneLost)
		{
			_playerOneLost = false;
			if (Engine_ControllerOptions.PausesOnLoss(options.PauseOnDisconnect, true, Playing, _padDevice[0] >= 0))
			{
				GD.Print("[input] player one's controller went away: pausing");
				PlayerPadLost?.Invoke();
			}
		}
	}

	private static void DriveGyro(Engine_ControllerOptions.Settings options, int joypad, bool devices, float seconds)
	{
		bool wanted = options.Gyro != Engine_ControllerOptions.GyroMode.Off && joypad >= 0 && Input.HasJoyMotionSensors(joypad);
		if (_gyroJoypad >= 0 && (!wanted || _gyroJoypad != joypad))
		{
			Input.SetJoyMotionSensorsEnabled(_gyroJoypad, false);
			_gyroJoypad = -1;
		}

		if (!wanted)
		{
			return;
		}

		if (_gyroJoypad != joypad)
		{
			Input.SetJoyMotionSensorsEnabled(joypad, true);
			_gyroJoypad = joypad;
		}

		bool aiming = GameWorld.HostAimActive || GameWorld.ActiveAimFov > 0f;
		if (!devices || !Playing || InOverlay || !Engine_ControllerOptions.GyroActive(options.Gyro, aiming) ||
			ShouldBlockGuestInput(GameDevMenu.BlocksInput, GamePhotoMode.Active, Engine_CullingAudit.FreezeFreeCamActive))
		{
			return;
		}

		Vector2 degrees = Engine_ControllerOptions.GyroDegrees(Input.GetJoyGyroscope(joypad), seconds, options.GyroSensitivity, InvertCameraX);
		if (GameWorld.ActiveAimFov > 0f)
		{
			degrees *= ZoomSensitivityScale(GameWorld.ActiveAimFov, MouseZoomSensitivity);
		}

		if (degrees == Vector2.Zero)
		{
			return;
		}

		if (GameWorld.HostAimActive)
		{
			_hostAimDelta += degrees;
		}
		else
		{
			HostBridge.PostMouseLook(degrees.X, degrees.Y);
		}
	}

	private static void DriveLight(Engine_ControllerOptions.Settings options, int joypad, double delta)
	{
		_lightClock -= delta;
		if (_lightClock > 0.0)
		{
			return;
		}

		_lightClock = Engine_ControllerOptions.LightInterval;
		if (_lightJoypad >= 0 && _lightJoypad != joypad)
		{
			_lightJoypad = -1;
			_lightShown = null;
		}

		if (joypad < 0 || !Input.HasJoyLight(joypad))
		{
			return;
		}

		Color? wanted = null;
		if (options.Light != Engine_ControllerOptions.Lightbar.Off)
		{
			HostBridge.HeroVitals vitals = HostBridge.GetHeroVitals();
			if (vitals.Known && options.Light == Engine_ControllerOptions.Lightbar.Health && vitals.MaxHealth > 0f)
			{
				wanted = Engine_ControllerOptions.HealthLight(vitals.Health / vitals.MaxHealth);
			}
			else if (vitals.Known && options.Light == Engine_ControllerOptions.Lightbar.Morality)
			{
				wanted = Engine_ControllerOptions.MoralityLight(vitals.MoralityBase, vitals.MoralityMin, vitals.MoralityMax);
			}
		}

		// Off, or no hero yet: the system's colour, set once if this code coloured the light before.
		if (wanted is null)
		{
			if (_lightShown is not null && _lightJoypad == joypad)
			{
				Input.SetJoyLight(joypad, Engine_ControllerOptions.SystemLight);
			}

			_lightShown = null;
			return;
		}

		if (_lightShown is { } shown && _lightJoypad == joypad && shown.IsEqualApprox(wanted.Value))
		{
			return;
		}

		Input.SetJoyLight(joypad, wanted.Value);
		_lightJoypad = joypad;
		_lightShown = wanted;
	}

	/// <summary>Disables active gyro motion sensors and restores the default controller lightbar on exit.</summary>
	private static void RetireMotion()
	{
		if (_gyroJoypad >= 0)
		{
			Input.SetJoyMotionSensorsEnabled(_gyroJoypad, false);
			_gyroJoypad = -1;
		}

		if (_lightJoypad >= 0 && _lightShown is not null && Input.HasJoyLight(_lightJoypad))
		{
			Input.SetJoyLight(_lightJoypad, Engine_ControllerOptions.SystemLight);
		}

		_lightJoypad = -1;
		_lightShown = null;
		_playerOneLost = false;
	}
}
