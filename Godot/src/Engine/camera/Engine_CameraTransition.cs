using System;
using Godot;
using Refii.Core;

namespace Refii.Camera;

/// <summary>
/// A HOST-DRAWN BLEND WHEN THE GAME CUTS THE CAMERA INTO OR OUT OF FIRST PERSON. A canned camera (a ladder, a
/// guild door, a finisher) starts with a cut by the game's design, so the drawn picture jumps. When a player's
/// camera leaves or enters first person and the drawn pose jumped within a short window of that change, the
/// picture glides from the last pose that was shown to the live one over <see cref="Seconds"/>, eased.
/// </summary>
/// <remarks>
/// <para>WHY A TWO-SIDED WINDOW. The camera mode and the drawn pose reach the host on separate paths (the mode
/// comes from the camera_changed bus, which can be a guest tick behind or ahead of the pose), so a jump can land
/// before or after the flip. A jump counts when it is within <see cref="FlipWindowSeconds"/> before or after the flip;
/// a flip arriving just after a jump starts the blend from the pose shown before that jump. A jump with no flip, a
/// jump over <see cref="Refii.Core.Engine_TickTimeline.TeleportMetres"/> (a teleport) and a flip into or out of an aim mode
/// are never blended.</para>
/// <para>THE HEAD. While a blend that left first person is under half done, <see cref="HidesHead"/> keeps the hero's
/// head hidden (the glide starts at the eye); entering, the head stays shown while the drawn camera is still far from it.</para>
/// <para>WHERE. After the first-person eye's follow, on the drawn pose and the guest's field of view, before the
/// mod's offset and the comfort offsets. The display's interpolation between guest ticks treats a cut as a snap,
/// so this blend sits after it and covers the cut. It moves the picture only; the guest, its readers and the mod
/// API keep the game's values.</para>
/// <para>COST. A few vector operations a frame and no allocation; the blend runs only for its own length.</para>
/// </remarks>
public static class Engine_CameraTransition
{
	/// <summary>The setting: blend these transitions.</summary>
	public const string SmoothKey = "first_person_smooth_transitions";

	/// <summary>How long a blend runs.</summary>
	public const float Seconds = 0.4f;

	/// <summary>The drawn origin moving further than this in one frame is a jump.</summary>
	public const float JumpMetres = 0.75f;

	/// <summary>The drawn forward turning further than this (degrees) in one frame is a jump.</summary>
	public const float JumpDegrees = 25f;

	/// <summary>How long before or after a mode flip a jump still belongs to it.</summary>
	public const float FlipWindowSeconds = 0.25f;

	/// <summary>The longest step the clocks take, so one long frame cannot finish a blend.</summary>
	public const float MaxStepSeconds = 0.05f;

	/// <summary>A gap since the last drawn call longer than this (photo mode, the benchmark, free cam) reseeds and blends nothing.</summary>
	public const float MaxGapSeconds = 0.25f;

	/// <summary>While entering first person the head stays shown until the camera is within this of it.</summary>
	public const float HeadNearMetres = 0.6f;

	/// <summary>The game's gun aim and magic aim camera modes: flips into or out of them are not blended.</summary>
	public const int GunAimMode = 3;
	public const int MagicAimMode = 4;

	private static readonly float JumpCosine = MathF.Cos(Mathf.DegToRad(JumpDegrees));
	private static readonly State[] States = { new(), new(), new() };

	static Engine_CameraTransition()
	{
		Engine_RefiiConfig.OnConfigChanged += (name, _) =>
		{
			if (name.Equals(SmoothKey, StringComparison.OrdinalIgnoreCase))
			{
				Enabled = Read();
			}
		};
	}

	/// <summary>The setting as last read.</summary>
	public static bool Enabled { get; private set; } = Read();

	private static bool Read()
	{
		try
		{
			return Engine_RefiiConfig.Bool(Engine_RefiiConfig.Read(out _), SmoothKey, true);
		}
		catch (Exception)
		{
			return true;
		}
	}

	private sealed class State
	{
		public bool Seeded;
		public ulong LastUsec;
		public bool WasFirstPerson;
		public int LastMode = -1;
		public Transform3D Live;
		public Transform3D Output;
		public float OutputFov;
		public float SinceFlip = float.PositiveInfinity;
		public float SinceJump = float.PositiveInfinity;
		public Transform3D JumpFrom;
		public float JumpFromFov;
		public bool Blending;
		public bool Leaving;
		public float Progress;
		public Transform3D From;
		public float FromFov;
		public bool NearHead = true;

		public void Clear()
		{
			Seeded = false;
			LastUsec = 0;
			WasFirstPerson = false;
			LastMode = -1;
			SinceFlip = float.PositiveInfinity;
			SinceJump = float.PositiveInfinity;
			Blending = false;
			Leaving = false;
			Progress = 0f;
			NearHead = true;
		}
	}

	/// <summary>Whether <paramref name="mode"/> is the gun aim or the magic aim.</summary>
	public static bool IsAimMode(int mode) => mode is GunAimMode or MagicAimMode;

	/// <summary>
	/// The drawn pose and field of view for <paramref name="player"/> (1 or 2) with a blend over a cut into or out of
	/// first person. Called once a frame, after the eye's follow. The first call, or a frame with
	/// <paramref name="allowed"/> false (the setting off, a full cutscene, photo mode, a level load, a long gap) shows the
	/// live pose as it is and ends any running blend. Pure apart from the player's own state.
	/// </summary>
	/// <param name="player">1 or 2; any other player is passed through.</param>
	/// <param name="drawn">The live drawn pose.</param>
	/// <param name="fov">The live field of view.</param>
	/// <param name="inFirstPersonNow">Whether the player's camera is in first person this frame.</param>
	/// <param name="mode">The camera mode the player has (3 and 4 are the aim modes: no blend for a flip into or out of them).</param>
	/// <param name="allowed">Whether a blend may run.</param>
	/// <param name="dtSeconds">The frame's length, held to <see cref="MaxStepSeconds"/>.</param>
	public static (Transform3D Pose, float Fov) Apply(int player, Transform3D drawn, float fov, bool inFirstPersonNow, int mode, bool allowed, double dtSeconds)
	{
		if (player is not (1 or 2))
		{
			return (drawn, fov);
		}

		State state = States[player];
		float dt = double.IsFinite(dtSeconds) && dtSeconds > 0.0 ? (float)Math.Min(dtSeconds, MaxStepSeconds) : 0f;
		if (!state.Seeded || !allowed)
		{
			Snap(state, drawn, fov);
			state.Seeded = true;
			state.WasFirstPerson = inFirstPersonNow;
			state.LastMode = mode;
			return (drawn, fov);
		}

		bool flip = inFirstPersonNow != state.WasFirstPerson;
		bool aimFlip = flip && (IsAimMode(mode) || IsAimMode(state.LastMode));
		state.WasFirstPerson = inFirstPersonNow;
		state.LastMode = mode;
		if (aimFlip)
		{
			Snap(state, drawn, fov);
			return (drawn, fov);
		}

		if (flip)
		{
			state.SinceFlip = 0f;
		}
		else
		{
			state.SinceFlip += dt;
		}

		state.SinceJump += dt;
		bool jump = Jumped(state.Live, drawn);
		bool teleport = jump && state.Live.Origin.DistanceSquaredTo(drawn.Origin) > Engine_TickTimeline.TeleportMetres * Engine_TickTimeline.TeleportMetres;
		state.Live = drawn;
		if (teleport)
		{
			Snap(state, drawn, fov);
			return (drawn, fov);
		}

		if (jump)
		{
			// What was shown before this jump: a flip arriving just after it starts from here.
			state.JumpFrom = state.Output;
			state.JumpFromFov = state.OutputFov;
			state.SinceJump = 0f;
		}

		bool started = false;
		if ((jump && (state.Blending || state.SinceFlip <= FlipWindowSeconds)) ||
			(flip && state.SinceJump <= FlipWindowSeconds))
		{
			started = true;
			state.From = state.JumpFrom;
			state.FromFov = state.JumpFromFov;
			state.Progress = 0f;
			state.Blending = true;
			state.Leaving = !inFirstPersonNow;
			state.SinceFlip = float.PositiveInfinity;
			state.SinceJump = float.PositiveInfinity;
		}

		if (!state.Blending)
		{
			state.Output = drawn;
			state.OutputFov = fov;
			return (drawn, fov);
		}

		// The frame a blend starts shows its start (the old pose); it advances from the next frame on.
		if (!started)
		{
			state.Progress += dt / Seconds;
		}

		if (state.Progress >= 1f)
		{
			state.Blending = false;
			state.Output = drawn;
			state.OutputFov = fov;
			return (drawn, fov);
		}

		float eased = Ease(state.Progress);
		state.Output = Blend(state.From, drawn, eased);
		state.OutputFov = float.IsFinite(state.FromFov) && float.IsFinite(fov) ? Mathf.Lerp(state.FromFov, fov, eased) : fov;
		return (state.Output, state.OutputFov);
	}

	private static void Snap(State state, Transform3D drawn, float fov)
	{
		state.Blending = false;
		state.Leaving = false;
		state.SinceFlip = float.PositiveInfinity;
		state.SinceJump = float.PositiveInfinity;
		state.Live = drawn;
		state.Output = drawn;
		state.OutputFov = fov;
	}

	/// <summary>
	/// The drawn picture's call: reads the player's first-person mode from <see cref="Engine_FirstPersonEye"/> (call
	/// this after its <c>Apply</c>), takes the frame's length from the drawn clock, and applies the setting. A gap of
	/// more than <see cref="MaxGapSeconds"/> since the last call reseeds (photo mode, the benchmark, free cam, a co-op
	/// ending).
	/// </summary>
	/// <param name="player">1 or 2.</param>
	/// <param name="drawn">The live drawn pose.</param>
	/// <param name="fov">The live field of view.</param>
	/// <param name="situationAllows">Whether the frame is one a blend may run in (no full cutscene, photo mode, level load or host aim).</param>
	public static (Transform3D Pose, float Fov) ApplyDrawn(int player, Transform3D drawn, float fov, bool situationAllows)
	{
		if (player is not (1 or 2))
		{
			return (drawn, fov);
		}

		ulong now = Refii.Entities.Engine_DrawnFrame.NowUsec;
		State state = States[player];
		double dt = state.LastUsec == 0 || now < state.LastUsec ? 0.0 : (now - state.LastUsec) / 1_000_000.0;
		state.LastUsec = now;
		bool allowed = Enabled && situationAllows && dt <= MaxGapSeconds;
		(Transform3D pose, float shownFov) = Apply(player, drawn, fov, Engine_FirstPersonEye.InFirstPerson(player),
			Engine_FirstPersonEye.LastMode(player), allowed, dt);
		state.NearHead = Engine_FirstPersonEye.NearHead(player, pose.Origin, HeadNearMetres);
		return (pose, shownFov);
	}

	/// <summary>
	/// The head rule, pure: hidden while a blend that left first person is under half done, and while the mode hides it
	/// unless the drawn camera is still far from the head (entering first person).
	/// </summary>
	public static bool HeadHidden(bool hiddenByMode, bool leavingBlendUnderHalf, bool cameraNearHead) =>
		leavingBlendUnderHalf || (hiddenByMode && cameraNearHead);

	/// <summary>Whether <paramref name="player"/>'s hero is drawn without its head now (<see cref="HeadHidden"/>), given what the mode says.</summary>
	public static bool HidesHead(int player, bool hiddenByMode)
	{
		if (player is not (1 or 2))
		{
			return hiddenByMode;
		}

		State state = States[player];
		bool enteringBlend = state.Blending && !state.Leaving;
		return HeadHidden(hiddenByMode, state.Blending && state.Leaving && state.Progress < 0.5f, !enteringBlend || state.NearHead);
	}

	/// <summary>Whether the pose moved or turned further in one frame than a drawn camera does by itself. Pure.</summary>
	public static bool Jumped(Transform3D before, Transform3D after)
	{
		if (before.Origin.DistanceSquaredTo(after.Origin) > JumpMetres * JumpMetres)
		{
			return true;
		}

		float cos = (-before.Basis.Z).Dot(-after.Basis.Z);
		return float.IsFinite(cos) && cos < JumpCosine;
	}

	/// <summary>Smoothstep, held to 0..1. Pure.</summary>
	public static float Ease(float t)
	{
		t = Math.Clamp(t, 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	/// <summary>The pose <paramref name="t"/> of the way from <paramref name="from"/> to <paramref name="to"/>: origin lerped, rotation slerped. Pure.</summary>
	public static Transform3D Blend(Transform3D from, Transform3D to, float t)
	{
		Quaternion a = from.Basis.Orthonormalized().GetRotationQuaternion();
		Quaternion b = to.Basis.Orthonormalized().GetRotationQuaternion();
		Quaternion q = a.Slerp(b, t).Normalized();
		return new Transform3D(new Basis(q), from.Origin.Lerp(to.Origin, t));
	}

	/// <summary>Forgets every player's state (a session's end): the next frame shows the live pose.</summary>
	public static void Reset()
	{
		foreach (State state in States)
		{
			state.Clear();
		}
	}
}
