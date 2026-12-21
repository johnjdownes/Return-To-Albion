using System;
using Refii.Core;

namespace Refii.Camera;

/// <summary>
/// The right stick as a display-rate turn of the first-person view during a gun aim: the stick's two
/// axes, as the guest would read them, become yaw and pitch degrees to post the way the mouse's turn is
/// posted (<c>HostBridge.PostMouseLook</c>), so the view turns the frame the stick is pushed.
/// </summary>
/// <remarks>
/// <para>SIGNS. The mouse posts yaw positive to the right and pitch positive upward (mouse up). The
/// packet's stick is right-positive and up-positive, so both axes pass through unchanged. The player's
/// horizontal invert is already in the packet; the vertical invert is the guest's own
/// (<c>CameraLookInverted</c>, applied in the camera's receiver for every posted turn).</para>
/// <para>SHAPING. The packet's stick is already shaped by the player's deadzone and camera curve
/// (<see cref="Engine_StickShaping"/>); what is left is the guest's own fixed deadzone, removed here as
/// <see cref="Engine_StickShaping.PastGuestDeadzone"/> does, so a push inside it turns nothing.</para>
/// </remarks>
public static class Engine_PadAimTurn
{
	/// <summary>Degrees a second of yaw at full deflection.</summary>
	public const double YawDegreesPerSecond = 180.0;

	/// <summary>Degrees a second of pitch at full deflection.</summary>
	public const double PitchDegreesPerSecond = 120.0;

	/// <summary>The longest frame turned for in one go; a hitch does not fling the view.</summary>
	public const double MaxFrameSeconds = 0.05;

	/// <summary>
	/// One frame of the stick (±32767 each, right and up positive) as degrees to post: yaw rightward
	/// positive, pitch upward positive. Zero inside the guest's deadzone or for a frame of no length.
	/// </summary>
	public static (double Yaw, double Pitch) Degrees(int rightX, int rightY, double deltaSeconds)
	{
		double seconds = double.IsFinite(deltaSeconds) && deltaSeconds > 0.0
			? Math.Min(deltaSeconds, MaxFrameSeconds)
			: 0.0;
		double x = Engine_StickShaping.PastGuestDeadzone(rightX, Engine_StickShaping.GuestRightDeadzone);
		double y = Engine_StickShaping.PastGuestDeadzone(rightY, Engine_StickShaping.GuestRightDeadzone);
		return (x * YawDegreesPerSecond * seconds, y * PitchDegreesPerSecond * seconds);
	}
}
