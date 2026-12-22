using System;
using Godot;
using Refii.Core;

namespace Refii.Camera;

/// <summary>
/// THE FIRST-PERSON EYE FOLLOWS THE BODY. While a player's camera is in first person (the camera mode the
/// game states for the player is <see cref="Refii.Entities.Engine_FirstPersonView.FirstPersonMode"/>), the
/// DRAWN camera moves with the hero's animated head: a duck, a roll, a kneel, a knock-down or a lean takes the
/// eye along instead of leaving it where the game's collision capsule puts it. Like
/// <see cref="Engine_CameraComfort"/> it moves the picture only: the guest's camera, its readers and the mod
/// API keep the game's values, and the rotation is never changed.
/// </summary>
/// <remarks>
/// <para>THE HEAD comes from <see cref="Refii.Entities.Engine_FirstPersonHead"/>, which records the head
/// bone's skeleton-space position each pose (<see cref="Record"/>) before the hidden-part modifier shrinks the
/// neck. <see cref="EyeFollow"/> turns it into an offset: the head's height under its recent highest (the
/// standing height, which sinks only slowly so a duck is not absorbed) and its sideways drift from a slow mean,
/// held to <see cref="EyeFollow.MaxSideways"/> so the eye stays inside the space the game's own capsule keeps
/// clear of walls (the shell has no collision of its own). Upward is never followed: the game's eye is already
/// at the standing head.</para>
/// <para>EASING. The offset is smoothed (0.06 s) and weighted: the weight eases to the setting's strength in a
/// quarter second on entering first person and back out on leaving, so a mode switch never jumps. A head
/// sample whose skeleton is gone (the rig rebuilt or freed) eases out the same way. A sample is NOT aged by
/// time: a hero rig only runs its modifiers when a pose is written, so none arrive while standing still, paused
/// or in photo mode. The exception is a drop deeper than <see cref="EyeFollow.DeepDrop"/> that is older than
/// <see cref="EyeFollow.StaleSeconds"/> of unpaused time: that is a knock-down the rig stopped posing, and the eye
/// eases back up, then blends in the next sample over <see cref="EyeFollow.RecoverSeconds"/>. A rebuilt rig keeps
/// the higher standing height, so one rebuilt while lying does not take the lying head for standing.</para>
/// <para>NO BOB, NO FALLEN EYE. Soft dead zones (<see cref="EyeFollow.VerticalDeadZone"/>,
/// <see cref="EyeFollow.SidewaysDeadZone"/>) ignore a walk's bob, and the eye never drops below
/// <see cref="EyeFollow.MinEyeHeight"/> above the skeleton's origin, so it is never inside a fallen body.</para>
/// <para>NEAR PLANE. While the player is in first person, or the eye is still easing out, the player's camera
/// draws with <see cref="FirstPersonNear"/> (<see cref="UsesNearPlane"/>).</para>
/// </remarks>
public static class Engine_FirstPersonEye
{
	/// <summary>The setting: how much the first-person view follows the body, 0 to 100 percent.</summary>
	public const string FollowKey = "first_person_body_follow";

	public const float DefaultNear = 0.05f;
	public const float FirstPersonNear = 0.02f;

	private static readonly EyeFollow[] States = { new(), new(), new() };
	private static readonly bool[] InFirstPersonNow = new bool[3];
	private static readonly int[] ModeNow = new int[] { -1, -1, -1 };
	private static readonly Vector3[] HeadWorld = new Vector3[3];
	private static readonly bool[] HasHeadWorld = new bool[3];

	static Engine_FirstPersonEye()
	{
		Engine_RefiiConfig.OnConfigChanged += (name, _) =>
		{
			if (name.Equals(FollowKey, StringComparison.OrdinalIgnoreCase))
			{
				Strength = Read();
			}
		};
	}

	/// <summary>The setting as last read, 0..1.</summary>
	public static float Strength { get; private set; } = Read();

	/// <summary>The strength from a config's values, held to 0..1.</summary>
	public static float From(System.Collections.Generic.IReadOnlyDictionary<string, string> values) =>
		Math.Clamp(Engine_RefiiConfig.Int(values, FollowKey, 100), 0, 100) / 100f;

	private static float Read()
	{
		try
		{
			return From(Engine_RefiiConfig.Read(out _));
		}
		catch (Exception)
		{
			return 1f;
		}
	}

	private static int Slot(int player) => player is 1 or 2 ? player : 0;

	/// <summary>Records player <paramref name="player"/>'s head (skeleton space) as posed this frame.</summary>
	public static void Record(int player, Vector3 head, Basis skeletonBasis, ulong skeletonId, Vector3 skeletonOrigin = default)
	{
		if (player is not (1 or 2))
		{
			return;
		}

		// The head in world space, for the transition's head rule (no native call: the skeleton's transform is already read).
		HeadWorld[player] = skeletonOrigin + skeletonBasis * head;
		HasHeadWorld[player] = float.IsFinite(HeadWorld[player].X) && float.IsFinite(HeadWorld[player].Y) && float.IsFinite(HeadWorld[player].Z);

		States[player].Record(head, skeletonBasis, skeletonId, Refii.Entities.Engine_DrawnFrame.NowUsec);
	}

	/// <summary>Whether the player's eye is following the body at all now (its weight is above zero).</summary>
	public static bool Active(int player) => player is 1 or 2 && States[player].Weight > 0f;

	/// <summary>Whether the player's camera was in first person when <see cref="Apply"/> last ran.</summary>
	public static bool InFirstPerson(int player) => player is 1 or 2 && InFirstPersonNow[player];

	/// <summary>The camera mode the player had when <see cref="Apply"/> last ran, -1 before any.</summary>
	public static int LastMode(int player) => player is 1 or 2 ? ModeNow[player] : -1;

	/// <summary>
	/// Whether <paramref name="origin"/> is within <paramref name="metres"/> of the player's last recorded head (world
	/// space); true when no head is known, so the head is hidden as the mode alone says. Pure apart from the record.
	/// </summary>
	public static bool NearHead(int player, Vector3 origin, float metres) =>
		player is not (1 or 2) || !HasHeadWorld[player] || origin.DistanceSquaredTo(HeadWorld[player]) <= metres * metres;

	/// <summary>Whether the near plane is pulled in: first person, or the eye still easing out. Pure.</summary>
	public static bool NearPlane(bool inFirstPerson, float weight) => inFirstPerson || weight > 0f;

	/// <summary>Whether the player's camera draws with <see cref="FirstPersonNear"/> this frame.</summary>
	public static bool UsesNearPlane(int player) => NearPlane(InFirstPerson(player), player is 1 or 2 ? States[player].Weight : 0f);

	/// <summary>The recorded state, for a diagnostics report.</summary>
	public static (float Weight, Vector3 Offset, float StandY) Last(int player) =>
		player is 1 or 2 ? (States[player].Weight, States[player].LastOffset, States[player].StandY) : (0f, Vector3.Zero, 0f);

	/// <summary>First-person presence weight (0..1), independent of <see cref="Strength"/> (body follow).</summary>
	public static float PresenceWeight(int player) => player is 1 or 2 ? States[player].PresenceWeight : 0f;

	/// <summary>
	/// The drawn camera with the eye moved to the hero's head by the current offset; rotation untouched.
	/// Called once per drawn frame per player.
	/// </summary>
	public static Transform3D Apply(int player, Transform3D drawn)
	{
		if (player is not (1 or 2))
		{
			return drawn;
		}

		EyeFollow state = States[player];
		int mode = Refii.Mods.ModGodot.Host?.camera_mode(player) ?? -1;
		bool inFirstPerson = mode == Refii.Entities.Engine_FirstPersonView.FirstPersonMode;
		InFirstPersonNow[player] = inFirstPerson;
		ModeNow[player] = mode;
		if (!inFirstPerson && state.Weight <= 0f && state.PresenceWeight <= 0f)
		{
			HasHeadWorld[player] = false;
			state.Idle();
			Engine_FirstPersonEffectFade.Follow();
			return drawn;
		}

		Vector3 offset = state.Step(Refii.Entities.Engine_DrawnFrame.NowUsec, inFirstPerson, Strength,
			state.SkeletonId != 0 && GodotObject.IsInstanceIdValid(state.SkeletonId),
			worldHeld: Refii.Core.Engine_StatedPause.Latched || Refii.Core.Engine_ServerSyncs.LoadCoverActive);
		if (!inFirstPerson && state.Weight <= 0f)
		{
			HasHeadWorld[player] = false;
		}

		Engine_FirstPersonEffectFade.Follow();
		return offset == Vector3.Zero ? drawn : new Transform3D(drawn.Basis, drawn.Origin + offset);
	}

	/// <summary>Forgets every player's state (a session's end).</summary>
	public static void Reset()
	{
		foreach (EyeFollow state in States)
		{
			state.Clear();
		}

		Array.Clear(InFirstPersonNow);
		Array.Clear(HasHeadWorld);
		Array.Fill(ModeNow, -1);
		Engine_FirstPersonEffectFade.Release();
	}

	/// <summary>One player's follow state; pure (plain values in, an offset out), so tests can drive it.</summary>
	public sealed class EyeFollow
	{
		/// <summary>How fast the standing height sinks, metres per second of time between records.</summary>
		public const float SinkRate = 0.02f;

		public const float MaxSideways = 0.05f;
		public const float MaxDrop = 1.4f;

		/// <summary>Drops under this are a walk's bob and are ignored; larger ones lose this much.</summary>
		public const float VerticalDeadZone = 0.06f;

		/// <summary>Sideways drift under this is ignored; larger loses this much, then is held to <see cref="MaxSideways"/>.</summary>
		public const float SidewaysDeadZone = 0.03f;

		/// <summary>The eye never goes below this height above the skeleton's origin (the feet).</summary>
		public const float MinEyeHeight = 0.6f;

		public const float SmoothSeconds = 0.06f;
		public const float MeanSeconds = 2f;
		public const float WeightRate = 4f;

		/// <summary>The longest step the weight and smoothing take, so one long frame cannot snap them.</summary>
		public const float MaxStepSeconds = 0.05f;

		/// <summary>
		/// A sample older than this, in unpaused time counted by capped steps, with a drop deeper than
		/// <see cref="DeepDrop"/> is let go.
		/// </summary>
		public const float StaleSeconds = 0.3f;

		/// <summary>The drop, metres, past which a sample is aged: deeper than a held duck.</summary>
		public const float DeepDrop = 0.25f;

		/// <summary>The smoothing time the first sample after a stale ease blends in with.</summary>
		public const float RecoverSmoothSeconds = 0.15f;

		/// <summary>How long that smoothing time takes to come back to <see cref="SmoothSeconds"/>.</summary>
		public const float RecoverSeconds = 0.3f;

		private bool _seeded;
		private ulong _recordUsec;
		private ulong _stepUsec;
		private float _meanX;
		private float _meanZ;
		private Vector3 _head;
		private Basis _basis = Basis.Identity;
		private Vector3 _smoothed;
		private float _staleSeconds;
		private bool _staleEased;
		private float _recoverLeft;

		public ulong SkeletonId { get; private set; }
		public float StandY { get; private set; }
		public float Weight { get; private set; }
		public float PresenceWeight { get; private set; }
		public Vector3 LastOffset { get; private set; }

		/// <summary>The smoothed delta before the weight, in skeleton space.</summary>
		public Vector3 Smoothed => _smoothed;

		private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

		/// <summary>A head sample: skeleton-space position, the skeleton's basis, which skeleton, and the time.</summary>
		public void Record(Vector3 head, Basis skeletonBasis, ulong skeletonId, ulong usec)
		{
			if (!IsFinite(head) || !IsFinite(skeletonBasis.X) || !IsFinite(skeletonBasis.Y) || !IsFinite(skeletonBasis.Z))
			{
				return;
			}

			if (!_seeded || skeletonId != SkeletonId)
			{
				// A new reference; the smoothed offset stays, so the eye eases to it and never jumps.
				// The higher standing height is kept: a rig rebuilt while lying must not make the lying head
				// "standing".
				StandY = _seeded ? Math.Max(head.Y, StandY) : head.Y;
				_seeded = true;
				SkeletonId = skeletonId;
				_meanX = head.X;
				_meanZ = head.Z;
			}
			else
			{
				float gap = usec >= _recordUsec ? (usec - _recordUsec) / 1_000_000f : 0f;
				float dt = Math.Min(gap, 0.25f);
				StandY = Math.Max(head.Y, StandY - SinkRate * dt);
				float alpha = 1f - MathF.Exp(-dt / MeanSeconds);
				_meanX += (head.X - _meanX) * alpha;
				_meanZ += (head.Z - _meanZ) * alpha;
			}

			_head = head;
			_basis = skeletonBasis;
			_recordUsec = usec;
			_staleSeconds = 0f;
			if (_staleEased)
			{
				// The eye was let back up; blend down to the new sample instead of snapping to it.
				_staleEased = false;
				_recoverLeft = RecoverSeconds;
			}
		}

		/// <summary>The raw delta of the last head sample, in skeleton space, after the dead zones and limits.</summary>
		public Vector3 RawDelta()
		{
			float x = _head.X - _meanX;
			float z = _head.Z - _meanZ;
			float length = MathF.Sqrt(x * x + z * z);
			if (length > 0f)
			{
				float kept = Math.Min(Math.Max(0f, length - SidewaysDeadZone), MaxSideways);
				x *= kept / length;
				z *= kept / length;
			}

			float y = Math.Min(0f, _head.Y - StandY + VerticalDeadZone);
			y = Math.Max(y, -MaxDrop);
			y = StandY < MinEyeHeight ? 0f : Math.Max(y, MinEyeHeight - StandY);
			return new Vector3(x, y, z);
		}

		/// <summary>
		/// Steps the smoothing and the weight to time <paramref name="usec"/> and returns the world offset
		/// (the skeleton's basis times the smoothed delta times the weight). <paramref name="sampleValid"/>:
		/// the recorded skeleton still exists; only a deep drop is aged by time (<see cref="StaleSeconds"/>), and not
		/// while <paramref name="worldHeld"/> (paused or covered: no poses are due).
		/// </summary>
		public Vector3 Step(ulong usec, bool inFirstPerson, float strength, bool sampleValid, bool worldHeld = false)
		{
			float dt = _stepUsec == 0 || usec < _stepUsec ? 0f : Math.Min((usec - _stepUsec) / 1_000_000f, MaxStepSeconds);
			_stepUsec = usec;
			float reach = WeightRate * dt;
			float target = inFirstPerson && sampleValid && _seeded ? Math.Clamp(strength, 0f, 1f) : 0f;
			Weight = Math.Abs(target - Weight) <= reach ? target : Weight + Math.Sign(target - Weight) * reach;
			float presenceTarget = inFirstPerson ? 1f : 0f;
			PresenceWeight = Math.Abs(presenceTarget - PresenceWeight) <= reach
				? presenceTarget
				: PresenceWeight + Math.Sign(presenceTarget - PresenceWeight) * reach;

			if (_seeded)
			{
				if (!worldHeld)
				{
					_staleSeconds += dt;
				}

				float smooth = SmoothSeconds + (RecoverSmoothSeconds - SmoothSeconds) * (_recoverLeft / RecoverSeconds);
				_recoverLeft = Math.Max(0f, _recoverLeft - dt);
				float alpha = dt <= 0f ? 0f : 1f - MathF.Exp(-dt / smooth);
				Vector3 goal = RawDelta();
				if (_staleSeconds > StaleSeconds && goal.Y < -DeepDrop)
				{
					goal = Vector3.Zero;
					_staleEased = true;
				}

				_smoothed += (goal - _smoothed) * alpha;
			}

			LastOffset = Weight > 0f && _seeded ? _basis * (_smoothed * Weight) : Vector3.Zero;
			return LastOffset;
		}

		/// <summary>Out of first person with no weight: nothing to do, the next step starts a fresh clock.</summary>
		public void Idle()
		{
			_stepUsec = 0;
			LastOffset = Vector3.Zero;
		}

		public void Clear()
		{
			_seeded = false;
			SkeletonId = 0;
			_recordUsec = 0;
			_stepUsec = 0;
			_smoothed = Vector3.Zero;
			_staleSeconds = 0f;
			_staleEased = false;
			_recoverLeft = 0f;
			Weight = 0f;
			PresenceWeight = 0f;
			LastOffset = Vector3.Zero;
			StandY = 0f;
		}
	}
}
