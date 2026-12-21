using System;
using Godot;
using Refii.Core;

namespace Refii.Camera;

/// <summary>
/// THE PLAYER'S CAMERA COMFORT (camera_fov_offset, camera_distance_offset, camera_shake_scale): a wider or
/// narrower view, the camera pulled back or in, and less of the game's camera shake. All three move the
/// PICTURE only, as a mod's camera_offset does: the guest's camera, what its readers see and what the mod
/// API states are left as the game made them.
/// </summary>
/// <remarks>
/// <para>WHEN THEY HOLD BACK. A scripted shot (a cutscene, a placed camera: <see cref="Engine_CutsceneShot"/>)
/// is framed by its author, so the view and distance offsets fall to nothing while one holds. Indoors there is
/// no room behind the camera (the shell has no collision to stop it at a wall), so pulling back is not applied
/// there; pulling in still is. While the hero aims, the aim camera's framing stands (no distance offset).
/// Each change is eased (<see cref="Step"/>) so a cut into a cutscene or through a door does not jump.</para>
/// <para>SHAKE. The title's easing step states what its random shake added to the position and how it turned
/// the camera's rows (Engine_CameraRig: ShakeOffset, CalmUp, CalmForward); <see cref="Calmed"/> takes
/// (1 − scale) of that back out of the drawn block. A title whose hooks do not state its shake keeps it.</para>
/// </remarks>
public static class Engine_CameraComfort
{
	public const string FovKey = "camera_fov_offset";
	public const string DistanceKey = "camera_distance_offset";
	public const string ShakeKey = "camera_shake_scale";

	/// <summary>The setting: the share of <see cref="ShakeKey"/>'s shake kept while a player is in first person, 0 to 100 percent.</summary>
	public const string FirstPersonShakeKey = "first_person_shake_scale";

	/// <summary>The first-person share when nothing is configured.</summary>
	public const float DefaultFirstPersonShake = 0.4f;

	public const float MinFov = -10f;
	public const float MaxFov = 20f;
	public const float MinDistance = -1f;
	public const float MaxDistance = 3f;

	/// <summary>How fast an eased offset moves toward its target: degrees and metres per second.</summary>
	public const float FovRate = 40f;
	public const float DistanceRate = 6f;

	/// <summary>The three settings as read.</summary>
	public readonly record struct Settings(float FovOffset, float DistanceOffset, float ShakeScale, float FirstPersonShake = DefaultFirstPersonShake)
	{
		public static readonly Settings Default = new(0f, 0f, 1f);

		/// <summary>Whether any of them changes the picture.</summary>
		public bool Any => FovOffset != 0f || DistanceOffset != 0f || ShakeScale < 1f;
	}

	/// <summary>Where the camera is: in a scripted shot, indoors, aiming.</summary>
	public readonly record struct Situation(bool Shot, bool Interior, bool Aiming);

	private static readonly float[] EasedFov = new float[3];
	private static readonly float[] EasedDistance = new float[3];
	private static readonly ulong[] LastUsec = new ulong[3];

	static Engine_CameraComfort()
	{
		Engine_RefiiConfig.OnConfigChanged += (name, _) =>
		{
			if (name.Equals(FovKey, StringComparison.OrdinalIgnoreCase) ||
				name.Equals(DistanceKey, StringComparison.OrdinalIgnoreCase) ||
				name.Equals(ShakeKey, StringComparison.OrdinalIgnoreCase) ||
				name.Equals(FirstPersonShakeKey, StringComparison.OrdinalIgnoreCase))
			{
				Current = Read();
			}
		};
	}

	/// <summary>The settings as last read: at start-up, then on each live change.</summary>
	public static Settings Current { get; private set; } = Read();

	/// <summary>The settings from a config's values, each held to its range.</summary>
	public static Settings From(System.Collections.Generic.IReadOnlyDictionary<string, string> values) => new(
		Clamp(Engine_RefiiConfig.Float(values, FovKey, 0f), MinFov, MaxFov),
		Clamp(Engine_RefiiConfig.Float(values, DistanceKey, 0f), MinDistance, MaxDistance),
		Clamp(Engine_RefiiConfig.Int(values, ShakeKey, 100), 0, 100) / 100f,
		Clamp(Engine_RefiiConfig.Int(values, FirstPersonShakeKey, 40), 0, 100) / 100f);

	private static float Clamp(float value, float min, float max) =>
		float.IsFinite(value) ? Math.Clamp(value, min, max) : 0f;

	private static Settings Read()
	{
		try
		{
			return From(Engine_RefiiConfig.Read(out _));
		}
		catch (Exception)
		{
			return Settings.Default;
		}
	}

	/// <summary>
	/// The shake share to draw with: <paramref name="scale"/> (camera_shake_scale), times
	/// <paramref name="firstPersonShake"/> while the player is in first person. Each is held to 0..1 (a bad one is 1). Pure.
	/// </summary>
	public static float EffectiveShake(float scale, float firstPersonShake, bool inFirstPerson)
	{
		float baseScale = float.IsFinite(scale) ? Math.Clamp(scale, 0f, 1f) : 1f;
		return inFirstPerson ? baseScale * (float.IsFinite(firstPersonShake) ? Math.Clamp(firstPersonShake, 0f, 1f) : 1f) : baseScale;
	}

	/// <summary>The shake share for player <paramref name="player"/>'s drawn picture now (first person is last frame's mode).</summary>
	public static float ShakeFor(int player) =>
		EffectiveShake(Current.ShakeScale, Current.FirstPersonShake, Engine_FirstPersonEye.InFirstPerson(player));

	/// <summary>The view and distance offsets the situation allows. Pure.</summary>
	public static (float Fov, float Distance) Target(Settings settings, Situation situation)
	{
		if (situation.Shot)
		{
			return (0f, 0f);
		}

		float distance = settings.DistanceOffset;
		if (situation.Aiming || (situation.Interior && distance > 0f))
		{
			distance = 0f;
		}

		return (settings.FovOffset, distance);
	}

	/// <summary><paramref name="current"/> moved toward <paramref name="target"/> by at most
	/// <paramref name="rate"/> · <paramref name="seconds"/>. Pure.</summary>
	public static float Step(float current, float target, float seconds, float rate)
	{
		if (!(seconds > 0f) || !float.IsFinite(seconds))
		{
			return current;
		}

		float reach = rate * Math.Min(seconds, 0.25f);
		return Math.Abs(target - current) <= reach ? target : current + Math.Sign(target - current) * reach;
	}

	/// <summary>
	/// The drawn transform (Godot axes) and fov (degrees) with the view and distance offsets: the camera
	/// moved along its own back axis by <paramref name="distance"/> metres, the fov widened by
	/// <paramref name="fovOffset"/> degrees and kept inside 1..179. Pure.
	/// </summary>
	public static (Transform3D Transform, float Fov) Apply(Transform3D drawn, float fov, float fovOffset, float distance)
	{
		if (distance != 0f)
		{
			drawn = new Transform3D(drawn.Basis, drawn.Origin + drawn.Basis.Z.Normalized() * distance);
		}

		if (fovOffset != 0f && float.IsFinite(fov))
		{
			fov = Mathf.Clamp(fov + fovOffset, 1f, 179f);
		}

		return (drawn, fov);
	}

	/// <summary>
	/// Player <paramref name="player"/>'s drawn camera with the current settings, eased toward what the
	/// situation allows (the clock is the real one; each player eases on its own).
	/// </summary>
	public static (Transform3D Transform, float Fov) ForPlayer(int player, Transform3D drawn, float fov, Situation situation)
	{
		int at = player is 1 or 2 ? player : 0;
		(float fovTarget, float distanceTarget) = Target(Current, situation);
		ulong now = Time.GetTicksUsec();
		float seconds = LastUsec[at] == 0 ? float.PositiveInfinity : (now - LastUsec[at]) / 1_000_000f;
		LastUsec[at] = now;
		if (float.IsPositiveInfinity(seconds))
		{
			EasedFov[at] = fovTarget;
			EasedDistance[at] = distanceTarget;
		}
		else
		{
			EasedFov[at] = Step(EasedFov[at], fovTarget, seconds, FovRate);
			EasedDistance[at] = Step(EasedDistance[at], distanceTarget, seconds, DistanceRate);
		}

		return EasedFov[at] == 0f && EasedDistance[at] == 0f
			? (drawn, fov)
			: Apply(drawn, fov, EasedFov[at], EasedDistance[at]);
	}

	/// <summary>
	/// The block with (1 − <paramref name="scale"/>) of its step's random shake taken back out: the position
	/// less that share of the shake's offset, the up and forward turned that share of the way back to the
	/// unshaken rows. Scale 1, or a block with no shake stated, is returned as it is. Pure.
	/// </summary>
	public static Engine_CameraRig.Block Calmed(Engine_CameraRig.Block block, float scale)
	{
		float remove = 1f - Math.Clamp(float.IsFinite(scale) ? scale : 1f, 0f, 1f);
		if (remove <= 0f)
		{
			return block;
		}

		Vector3 position = block.Position - block.ShakeOffset * remove;
		Vector3 up = block.Up;
		Vector3 forward = block.Forward;
		if (block.CalmForward.LengthSquared() > 1e-8f && block.CalmUp.LengthSquared() > 1e-8f)
		{
			forward = forward.Lerp(block.CalmForward, remove).Normalized();
			up = up.Lerp(block.CalmUp, remove);
			up = (up - forward * up.Dot(forward)).Normalized();
		}

		return block with { Position = position, Up = up, Forward = forward };
	}

	/// <summary>Forgets the eased offsets (a session's end): the next frame starts at the target.</summary>
	public static void Reset()
	{
		Array.Clear(EasedFov);
		Array.Clear(EasedDistance);
		Array.Clear(LastUsec);
	}
}
