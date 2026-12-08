using GdUnit4;
using Refii.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Input;

/// <summary>
/// The right stick as a display-rate camera turn (<see cref="Engine_PadHostCamera"/>): it takes
/// over only from rest, turns at the console's rate whatever the frame rate, and hands the stick
/// straight back when it may not turn the camera.
/// </summary>
[TestSuite]
public class PadHostCameraTests
{
	[TestCase]
	public void ItEngagesOnlyWithTheStickAtRest()
	{
		var camera = new Engine_PadHostCamera();
		AssertThat(camera.Route(20000, true, 1.0 / 60.0, out double degrees)).IsEqual(20000);
		AssertThat(degrees).IsEqual(0.0);
		AssertThat(camera.Engaged).IsFalse();

		AssertThat(camera.Route(0, true, 1.0 / 60.0, out degrees)).IsEqual(0);
		AssertThat(camera.Engaged).IsTrue();

		AssertThat(camera.Route(20000, true, 1.0 / 60.0, out degrees)).IsEqual(0);
		AssertThat(degrees).IsGreater(0.0);
	}

	[TestCase]
	public void FullPushTurnsAtTheConsolesRateAtAnyFrameRate()
	{
		foreach (double hz in new[] { 30.0, 60.0, 144.0, 240.0 })
		{
			var camera = new Engine_PadHostCamera();
			camera.Route(0, true, 1.0 / hz, out _);
			double total = 0.0;
			for (int frame = 0; frame < (int)hz; ++frame)
			{
				camera.Route(-32768, true, 1.0 / hz, out double degrees);
				total += degrees;
			}

			AssertThat(total).IsEqualApprox(-Engine_PadHostCamera.DegreesPerSecond, 0.01);
		}
	}

	[TestCase]
	public void APushInsideTheGuestsDeadzoneDoesNotTurn()
	{
		var camera = new Engine_PadHostCamera();
		camera.Route(0, true, 1.0 / 60.0, out _);
		AssertThat(camera.Route(Engine_StickShaping.GuestRightDeadzone - 1, true, 1.0 / 60.0, out double degrees)).IsEqual(0);
		AssertThat(degrees).IsEqual(0.0);
	}

	[TestCase]
	public void AHitchDoesNotFlingTheCamera()
	{
		var camera = new Engine_PadHostCamera();
		camera.Route(0, true, 1.0 / 60.0, out _);
		camera.Route(32767, true, 2.0, out double degrees);
		AssertThat(degrees).IsEqualApprox(Engine_PadHostCamera.DegreesPerSecond * Engine_PadHostCamera.MaxFrameSeconds, 1e-6);
		camera.Route(32767, true, double.NaN, out degrees);
		AssertThat(degrees).IsEqual(0.0);
	}

	[TestCase]
	public void LosingEligibilityHandsTheStickBackAtOnce()
	{
		var camera = new Engine_PadHostCamera();
		camera.Route(0, true, 1.0 / 60.0, out _);
		camera.Route(25000, true, 1.0 / 60.0, out _);

		// A target lock (or the keyboard taking over) mid-push: the guest gets the stick this frame.
		AssertThat(camera.Route(25000, false, 1.0 / 60.0, out double degrees)).IsEqual(25000);
		AssertThat(degrees).IsEqual(0.0);
		AssertThat(camera.Engaged).IsFalse();

		// Eligible again, but still pushed: no takeover until the stick returns to rest.
		AssertThat(camera.Route(25000, true, 1.0 / 60.0, out _)).IsEqual(25000);
		AssertThat(camera.Route(0, true, 1.0 / 60.0, out _)).IsEqual(0);
		AssertThat(camera.Engaged).IsTrue();
	}
}
