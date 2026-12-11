using GdUnit4;
using Refii.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Input;

/// <summary>
/// The player's stick deadzone and response curve (<see cref="Engine_StickShaping"/>): game
/// defaults pass the stick through untouched, a smaller deadzone is mapped onto the guest's edge,
/// full travel stays full, and the direction is kept.
/// </summary>
[TestSuite]
public class StickShapingTests
{
	private const int Right = Engine_StickShaping.GuestRightDeadzone;

	[TestCase]
	public void GameDefaultsPassTheStickThroughUntouched()
	{
		foreach ((int x, int y) in new[] { (0, 0), (5000, 0), (12000, -9000), (32767, 32767), (-32768, 100) })
		{
			AssertThat(Engine_StickShaping.Shape(x, y, 0.0, Right, 1.0)).IsEqual((x, y));
		}
	}

	[TestCase]
	public void APushJustPastThePlayersDeadzoneArrivesJustPastTheGuests()
	{
		// 10% inner deadzone: a 12% push is below the guest's 27% and would do nothing unshaped.
		int push = (int)(0.12 * 32767);
		(int x, int y) = Engine_StickShaping.Shape(push, 0, 0.10, Right, 1.0);
		AssertThat(y).IsEqual(0);
		AssertThat(x).IsGreater(Right);
		AssertThat(Engine_StickShaping.PastGuestDeadzone(x, Right)).IsEqualApprox(0.02 / 0.90, 0.002);
	}

	[TestCase]
	public void InsideThePlayersDeadzoneIsRest()
	{
		AssertThat(Engine_StickShaping.Shape((int)(0.09 * 32767), 0, 0.10, Right, 1.0)).IsEqual((0, 0));
		AssertThat(Engine_StickShaping.Shape(0, 0, 0.10, Right, 2.0)).IsEqual((0, 0));
	}

	[TestCase]
	public void FullTravelStaysFull()
	{
		AssertThat(Engine_StickShaping.Shape(32767, 0, 0.05, Right, 1.0).X).IsEqual(32767);
		AssertThat(Engine_StickShaping.Shape(-32767, 0, 0.30, Right, 2.5).X).IsEqual(-32767);
		AssertThat(Engine_StickShaping.Shape(0, 32767, 0.0, Right, 3.0).Y).IsEqual(32767);
	}

	[TestCase]
	public void TheDirectionIsKept()
	{
		(int x, int y) = Engine_StickShaping.Shape(9000, -12000, 0.08, Right, 1.6);
		AssertThat((double)y / x).IsEqualApprox(-12000.0 / 9000.0, 0.001);
	}

	[TestCase]
	public void ASteeperCurveTurnsSlowerForSmallPushesAndIsMonotonic()
	{
		int half = 16384;
		double linear = Engine_StickShaping.PastGuestDeadzone(Engine_StickShaping.Shape(half, 0, 0.0, Right, 1.0).X, Right);
		double curved = Engine_StickShaping.PastGuestDeadzone(Engine_StickShaping.Shape(half, 0, 0.0, Right, 2.0).X, Right);
		AssertThat(curved).IsLess(linear);

		int last = 0;
		for (int v = 0; v <= 32767; v += 512)
		{
			int shaped = Engine_StickShaping.Shape(v, 0, 0.10, Right, 2.0).X;
			AssertThat(shaped).IsGreaterEqual(last);
			last = shaped;
		}
	}

	[TestCase]
	public void OutOfRangeSettingsAreBounded()
	{
		// A deadzone past the cap is held at 40%; a NaN curve is linear.
		AssertThat(Engine_StickShaping.Shape((int)(0.39 * 32767), 0, 0.9, Right, 1.0)).IsEqual((0, 0));
		AssertThat(Engine_StickShaping.Shape(20000, 0, 0.0, Right, double.NaN)).IsEqual((20000, 0));
	}

	[TestCase]
	public void TheDeadzoneSettingIsAPercentOfTravel()
	{
		AssertThat(Refii.Game.GameInput.DeadzoneFraction(0f)).IsEqual(0.0);
		AssertThat(Refii.Game.GameInput.DeadzoneFraction(-5f)).IsEqual(0.0);
		AssertThat(Refii.Game.GameInput.DeadzoneFraction(float.NaN)).IsEqual(0.0);
		AssertThat(Refii.Game.GameInput.DeadzoneFraction(12f)).IsEqualApprox(0.12, 1e-6);
		AssertThat(Refii.Game.GameInput.DeadzoneFraction(90f)).IsEqual(Engine_StickShaping.MaxInnerDeadzone);
	}

	[TestCase]
	public void PastGuestDeadzoneIsSignedAndBounded()
	{
		AssertThat(Engine_StickShaping.PastGuestDeadzone(Right, Right)).IsEqual(0.0);
		AssertThat(Engine_StickShaping.PastGuestDeadzone(32767, Right)).IsEqualApprox(1.0, 1e-9);
		AssertThat(Engine_StickShaping.PastGuestDeadzone(-32768, Right)).IsEqualApprox(-1.0, 1e-9);
	}
}
