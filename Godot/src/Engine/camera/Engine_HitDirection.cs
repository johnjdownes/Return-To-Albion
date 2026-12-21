using System;
using Godot;

namespace Refii.Camera;

/// <summary>
/// WHERE A HIT CAME FROM, as the player's view sees it: the attacker's bearing in the camera's level plane,
/// for the first-person hit-direction arcs (<see cref="Refii.Ui.Engine_FirstPersonHitMarker"/>).
/// </summary>
public static class Engine_HitDirection
{
	/// <summary>An attacker closer than this (level distance, metres) has no bearing worth drawing.</summary>
	public const float MinLevelMetres = 0.3f;

	/// <summary>
	/// The attacker's bearing from the camera's level forward, radians: 0 straight ahead, positive to the
	/// right, in (-pi, pi]. Godot world axes (Y up, forward -Z). Null when the attacker is within
	/// <see cref="MinLevelMetres"/> of the camera horizontally, the camera looks straight up or down, or an
	/// input is not finite.
	/// </summary>
	public static float? Angle(Vector3 cameraForward, Vector3 cameraPosition, Vector3 attacker)
	{
		if (!Finite(cameraForward) || !Finite(cameraPosition) || !Finite(attacker))
		{
			return null;
		}

		float level = MathF.Sqrt((cameraForward.X * cameraForward.X) + (cameraForward.Z * cameraForward.Z));
		if (level < 1e-4f)
		{
			return null;
		}

		float fx = cameraForward.X / level;
		float fz = cameraForward.Z / level;
		float dx = attacker.X - cameraPosition.X;
		float dz = attacker.Z - cameraPosition.Z;
		if ((dx * dx) + (dz * dz) < MinLevelMetres * MinLevelMetres)
		{
			return null;
		}

		// The level right of a heading (fx, fz) is (-fz, fx): forward (0, -1) has right (1, 0).
		float ahead = (dx * fx) + (dz * fz);
		float right = (dx * -fz) + (dz * fx);
		return MathF.Atan2(right, ahead);
	}

	private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
