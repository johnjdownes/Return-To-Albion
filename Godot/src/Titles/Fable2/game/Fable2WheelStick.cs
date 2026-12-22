using Godot;

namespace Refii.Titles.Fable2;

/// <summary>
/// Which wheel wedge a stick points at, in the guest's sector numbering: sector i stands at −45° + i·45°,
/// counter-clockwise from the south-east (0), Y up. Shared by the expression wheel's cursor and the spell wheel.
/// </summary>
public static class Fable2WheelStick
{
	/// <summary>
	/// The sector <paramref name="stick"/> points at (0..7), or -1 while its squared length is below
	/// <paramref name="minLengthSquared"/> (the deadzone).
	/// </summary>
	public static int Sector(Vector2 stick, float minLengthSquared)
	{
		if (stick.LengthSquared() < minLengthSquared)
		{
			return -1;
		}

		int best = -1;
		float bestDistance = float.MaxValue;
		for (int i = 0; i < 8; ++i)
		{
			float angle = (i - 1) * 0.7853982f;
			float dx = stick.X - Mathf.Cos(angle);
			float dy = stick.Y - Mathf.Sin(angle);
			float distance = (dx * dx) + (dy * dy);
			if (distance < bestDistance)
			{
				bestDistance = distance;
				best = i;
			}
		}

		return best;
	}
}
