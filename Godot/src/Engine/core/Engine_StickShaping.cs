namespace Refii.Core;

/// <summary>
/// The player's stick deadzone and camera response curve, applied on the host before the guest
/// dead-zones the stick against the Xbox constants.
/// </summary>
/// <remarks>
/// <para>THE GUEST'S DEADZONE IS FIXED: XInput's 7849 (left) and 8689 (right) of 32767, about 24%
/// and 27% of the stick's travel, below which nothing happens. A modern pad rests far closer to
/// the centre, so that quarter of travel reads as lag on small corrections.</para>
/// <para>DEADZONE COMPENSATION, NOT REPLACEMENT. The guest still applies its own deadzone, so the
/// host maps the player's inner deadzone onto its edge: a push just past the player's deadzone
/// arrives just past the guest's, and full travel still arrives at full. The rest of the travel is
/// rescaled radially (the direction is kept), through the response curve's exponent when one is
/// set (above 1: finer control near the centre).</para>
/// <para>A deadzone of 0 means the game's own, and with a linear curve the stick passes through
/// untouched.</para>
/// </remarks>
public static class Engine_StickShaping
{
	/// <summary>XInput's left-thumb deadzone, which the guest applies.</summary>
	public const int GuestLeftDeadzone = 7849;

	/// <summary>XInput's right-thumb deadzone, which the guest applies.</summary>
	public const int GuestRightDeadzone = 8689;

	private const double Full = 32767.0;

	/// <summary>The largest inner deadzone a player may set, as a fraction of travel.</summary>
	public const double MaxInnerDeadzone = 0.40;

	/// <summary>The steepest response curve a player may set.</summary>
	public const double MaxCurve = 3.0;

	/// <summary>
	/// One stick (<paramref name="x"/>, <paramref name="y"/>, ±32767) shaped for the guest.
	/// <paramref name="innerDeadzone"/> is the player's, a fraction of travel (0 for the game's own);
	/// <paramref name="guestDeadzone"/> the guest's for this stick; <paramref name="curve"/> the
	/// response exponent (1 linear).
	/// </summary>
	public static (int X, int Y) Shape(int x, int y, double innerDeadzone, int guestDeadzone, double curve) =>
		Shape(x, y, innerDeadzone, guestDeadzone, curve, perAxis: false);

	/// <summary>
	/// As <see cref="Shape(int, int, double, int, double)"/>; with <paramref name="perAxis"/>, for a
	/// stick the guest dead-zones one axis at a time (the right stick, as
	/// <see cref="PastGuestDeadzone"/> reads it). The radial travel is shaped as before, then each
	/// axis's share of it is placed past the guest's deadzone on its own, so
	/// <see cref="PastGuestDeadzone"/> of each axis gives back exactly the shaped travel. Without it a
	/// diagonal push past the player's deadzone could land inside the guest's on both axes (each
	/// about 0.7 of the push), and the camera would not move on diagonals.
	/// </summary>
	public static (int X, int Y) Shape(int x, int y, double innerDeadzone, int guestDeadzone, double curve, bool perAxis)
	{
		double guest = guestDeadzone / Full;
		double inner = innerDeadzone > 0.0 && double.IsFinite(innerDeadzone)
			? System.Math.Min(innerDeadzone, MaxInnerDeadzone)
			: guest;
		double exponent = curve > 1.0 && double.IsFinite(curve) ? System.Math.Min(curve, MaxCurve) : 1.0;
		if (System.Math.Abs(inner - guest) < 1e-9 && exponent == 1.0)
		{
			return (x, y);
		}

		double magnitude = System.Math.Min(System.Math.Sqrt(((double)x * x) + ((double)y * y)) / Full, 1.0);
		if (magnitude <= inner)
		{
			return (0, 0);
		}

		double travel = (magnitude - inner) / (1.0 - inner);
		double curved = System.Math.Pow(travel, exponent);
		if (perAxis)
		{
			double length = magnitude * Full;
			return (PastDeadzone(curved * x / length, guest), PastDeadzone(curved * y / length, guest));
		}
		double shaped = guest + ((1.0 - guest) * curved);
		double scale = shaped / magnitude;
		return (Axis(x * scale), Axis(y * scale));
	}

	/// <summary>One axis's signed travel (−1..1) as the value the guest dead-zones back to it.</summary>
	private static int PastDeadzone(double travel, double guest)
	{
		if (travel == 0.0 || !double.IsFinite(travel))
		{
			return 0;
		}
		double encoded = guest + ((1.0 - guest) * System.Math.Min(System.Math.Abs(travel), 1.0));
		// One past the deadzone at the least, so a sliver of travel is not rounded onto its edge.
		double value = System.Math.Max(encoded * Full, (guest * Full) + 1.0);
		return Axis(System.Math.Sign(travel) * value);
	}

	/// <summary>
	/// How far a stick axis is pushed past the guest's deadzone, 0..1 signed: the fraction of
	/// travel the guest's camera turns by.
	/// </summary>
	public static double PastGuestDeadzone(int value, int guestDeadzone)
	{
		double magnitude = System.Math.Abs((double)value);
		if (magnitude <= guestDeadzone)
		{
			return 0.0;
		}

		return System.Math.Sign(value) * System.Math.Min((magnitude - guestDeadzone) / (Full - guestDeadzone), 1.0);
	}

	private static int Axis(double value) =>
		(int)System.Math.Clamp(System.Math.Round(value), -Full, Full);
}
