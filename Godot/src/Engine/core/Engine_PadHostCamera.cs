namespace Refii.Core;

/// <summary>
/// The right stick as a display-rate camera turn: while it may, the stick's sideways push is posted
/// as the same turn the mouse posts, every frame, instead of reaching the guest as a stick.
/// </summary>
/// <remarks>
/// <para>WHY. The guest reads the stick once per 15 Hz game tick, and the free third-person camera
/// (SACCamera) eases each tick's turn in over the following updates (RotateDamp 1.5: 40%, 24%,
/// 14% ...), so a stick turn started 50-80 ms after the push and then ramped. The mouse's turn is
/// taken whole by the next camera update and drawn ahead the frame it is made
/// (<see cref="Engine_MouseLook"/>; Fable2/src/vfs/src/hooks/mouse_look.cpp). Posted through the same
/// path, the stick turns the drawn camera the frame it is pushed.</para>
/// <para>THE SAME TURN RATE. SACCamera's ROTATE assigns <c>-x * (RotateSpeed / TickRate)</c> degrees
/// a tick, RotateSpeed 120 as shipped (the guest states the live camera's, HostBridge.MouseLookState.RotateSpeed)
/// at 15 ticks a second, times the profile sensitivity; a posted degree is
/// handed to that receiver as <c>x = degrees * TickRate / RotateSpeed</c>. So a push of <c>x</c>
/// posted at <see cref="DegreesPerSecond"/> × x per second turns as far as the stick did once its
/// easing settled, and the guest still applies the profile's sensitivity.</para>
/// <para>ONLY WHERE IT MAY (<c>eligible</c>): player one's pad is the device in use, the stick is
/// the camera's (no menu, card or front-end mask), and the guest reports its free third-person
/// camera with no target lock (<c>kFlagFreeCamera</c>, <see cref="Refii.Host.HostBridge"/>'s mouse-look
/// state). Under a target lock the stick reaches the guest unchanged and its flick switches
/// targets as shipped; a gun aim in first person routes the stick (both axes) to the view instead, through Fable2Input.TurnAimedViewWithPad. The vertical stays on the stick: on this camera it is the
/// height offset, not a pitch.</para>
/// <para>ENGAGED ONLY AT REST, released at once. Taking over mid-push would cut a turn in half;
/// letting go when the conditions fail hands the stick straight back to the guest.</para>
/// </remarks>
public sealed class Engine_PadHostCamera
{
	/// <summary>SACCamera's RotateSpeed (120) at the guest's 15 ticks a second: degrees a second at full push.</summary>
	public const double DegreesPerSecond = 120.0;

	/// <summary>The longest frame turned for in one go; a hitch does not fling the camera.</summary>
	public const double MaxFrameSeconds = 0.1;

	/// <summary>True while the stick's sideways push is posted rather than sent.</summary>
	public bool Engaged { get; private set; }

	/// <summary>
	/// One frame of player one's right stick. Returns the sideways value the guest receives (0 while
	/// engaged); <paramref name="rightDegrees"/> is the turn to post this frame, rightward positive.
	/// <paramref name="rightX"/> is the stick as the guest would read it (deadzone shaping and
	/// horizontal invert applied).
	/// </summary>
	public int Route(int rightX, bool eligible, double deltaSeconds, out double rightDegrees) =>
		Route(rightX, eligible, deltaSeconds, 0.0, out rightDegrees);

	/// <summary>
	/// As <see cref="Route(int, bool, double, out double)"/>, at the camera's own
	/// <paramref name="rotateSpeed"/> (SACCamera's RotateSpeed, degrees a second at full push, as the
	/// guest states it); 0 or less for the shipped <see cref="DegreesPerSecond"/>.
	/// </summary>
	public int Route(int rightX, bool eligible, double deltaSeconds, double rotateSpeed, out double rightDegrees)
	{
		rightDegrees = 0.0;
		if (!eligible)
		{
			Engaged = false;
			return rightX;
		}

		double push = Engine_StickShaping.PastGuestDeadzone(rightX, Engine_StickShaping.GuestRightDeadzone);
		if (!Engaged)
		{
			if (push != 0.0)
			{
				return rightX;
			}

			Engaged = true;
		}

		double seconds = double.IsFinite(deltaSeconds) && deltaSeconds > 0.0
			? System.Math.Min(deltaSeconds, MaxFrameSeconds)
			: 0.0;
		rightDegrees = push * RateFor(rotateSpeed) * seconds;
		return 0;
	}

	/// <summary>The turn rate a full push posts: the camera's stated RotateSpeed, or the shipped 120.</summary>
	public static double RateFor(double rotateSpeed) =>
		rotateSpeed > 0.0 && double.IsFinite(rotateSpeed) ? rotateSpeed : DegreesPerSecond;

	/// <summary>Lets go: the next eligible frame engages only once the stick is at rest.</summary>
	public void Release() => Engaged = false;
}
