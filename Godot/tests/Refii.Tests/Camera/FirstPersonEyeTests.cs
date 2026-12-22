namespace Refii.Tests.Camera;

using System.Collections.Generic;
using GdUnit4;
using Godot;
using Refii.Camera;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// THE FIRST-PERSON EYE (Engine_FirstPersonEye.EyeFollow): the standing reference, the duck, the sideways
/// limit, the easing weight, stale samples and the rotation by the skeleton's basis. Pure.
/// </summary>
[TestSuite]
public class FirstPersonEyeTests
{
	private const ulong Second = 1_000_000;

	private static readonly Vector3 Stand = new(0f, 1.7f, 0f);

	/// <summary>Runs the follow at 60 Hz for <paramref name="seconds"/> with the head at <paramref name="head"/>.</summary>
	private static Vector3 Run(Engine_FirstPersonEye.EyeFollow eye, ref ulong now, Vector3 head, float seconds,
		bool inFirstPerson = true, float strength = 1f, Basis? basis = null, ulong id = 1, bool valid = true)
	{
		Vector3 offset = Vector3.Zero;
		int frames = (int)(seconds * 60f);
		for (int i = 0; i < frames; i++)
		{
			now += Second / 60;
			eye.Record(head, basis ?? Basis.Identity, id, now);
			offset = eye.Step(now, inFirstPerson, strength, valid);
		}

		return offset;
	}

	[TestCase]
	public void StandingStillGivesNoOffset()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Vector3 offset = Run(eye, ref now, Stand, 2f);
		AssertThat(offset.Length() < 1e-4f).IsTrue();
	}

	[TestCase]
	public void ADuckTakesTheEyeDownAndItComesBackAtOnce()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 ducked = Run(eye, ref now, Stand + new Vector3(0f, -0.5f, 0f), 0.3f);
		AssertThat(ducked.Y < -0.41f && ducked.Y > -0.45f).OverrideFailureMessage($"{ducked}").IsTrue();
		Vector3 up = Run(eye, ref now, Stand, 0.3f);
		AssertThat(up.Y > -0.01f).OverrideFailureMessage($"{up}").IsTrue();
	}

	[TestCase]
	public void TheStandingReferenceSinksOnlyAtItsRate()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Run(eye, ref now, Stand + new Vector3(0f, -0.5f, 0f), 5f);
		float sunk = Stand.Y - eye.StandY;
		AssertThat(sunk > 0.09f && sunk < 0.11f).OverrideFailureMessage($"{sunk}").IsTrue();
	}

	[TestCase]
	public void AHigherHeadIsNeverFollowedUpward()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 offset = Run(eye, ref now, Stand + new Vector3(0f, 0.3f, 0f), 1f);
		AssertThat(offset.Y <= 0f).IsTrue();
		AssertThat(offset.Y > -1e-4f).IsTrue();
	}

	[TestCase]
	public void ALungeIsHeldToFiveCentimetresAndTheMeanFollowsItAway()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 lunge = Run(eye, ref now, Stand + new Vector3(0.3f, 0f, 0f), 0.5f);
		AssertThat(lunge.X > 0.045f && lunge.X <= 0.0501f).OverrideFailureMessage($"{lunge}").IsTrue();
		Vector3 settled = Run(eye, ref now, Stand + new Vector3(0.3f, 0f, 0f), 12f);
		AssertThat(settled.X < 0.005f).OverrideFailureMessage($"{settled}").IsTrue();
	}

	[TestCase]
	public void TheWeightEasesInOverAQuarterSecondAndOut()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f, inFirstPerson: false);
		AssertThat(eye.Weight).IsEqual(0f);
		Run(eye, ref now, Stand, 0.125f);
		AssertThat(eye.Weight > 0.4f && eye.Weight < 0.6f).OverrideFailureMessage($"{eye.Weight}").IsTrue();
		Run(eye, ref now, Stand, 0.2f);
		AssertThat(eye.Weight).IsEqual(1f);
		Run(eye, ref now, Stand, 0.3f, inFirstPerson: false);
		AssertThat(eye.Weight).IsEqual(0f);
	}

	[TestCase]
	public void TheStrengthScalesTheOffset()
	{
		var full = new Engine_FirstPersonEye.EyeFollow();
		var half = new Engine_FirstPersonEye.EyeFollow();
		var none = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		ulong a = now, b = now, c = now;
		Vector3 duck = Stand + new Vector3(0f, -0.4f, 0f);
		Run(full, ref a, Stand, 1f);
		Run(half, ref b, Stand, 1f, strength: 0.5f);
		Run(none, ref c, Stand, 1f, strength: 0f);
		float f = Run(full, ref a, duck, 1f).Y;
		float h = Run(half, ref b, duck, 1f, strength: 0.5f).Y;
		float n = Run(none, ref c, duck, 1f, strength: 0f).Y;
		AssertThat(System.MathF.Abs(h - f * 0.5f) < 1e-3f).OverrideFailureMessage($"{f} {h}").IsTrue();
		AssertThat(n).IsEqual(0f);
	}

	[TestCase]
	public void AHeldSampleKeepsItsWeightAndOffsetThroughAPause()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 ducked = Run(eye, ref now, Stand + new Vector3(0f, -0.5f, 0f), 1f);
		float standY = eye.StandY;
		Vector3 held = ducked;
		for (int i = 0; i < 600; i++)
		{
			now += Second / 60;
			held = eye.Step(now, true, 1f, true, worldHeld: true);
		}

		AssertThat(eye.Weight).IsEqual(1f);
		AssertThat(held.DistanceTo(ducked) < 5e-3f).OverrideFailureMessage($"{held} {ducked}").IsTrue();
		AssertThat(eye.StandY).IsEqual(standY);
	}

	[TestCase]
	public void AnInvalidSampleEasesTheWeightOut()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		AssertThat(eye.Weight).IsEqual(1f);
		Run(eye, ref now, Stand, 0.5f, valid: false);
		AssertThat(eye.Weight).IsEqual(0f);
	}

	[TestCase]
	public void LeavingFirstPersonEasesOutWhileTheSampleIsValid()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		for (int i = 0; i < 6; i++)
		{
			now += Second / 60;
			eye.Step(now, false, 1f, true);
		}

		AssertThat(eye.Weight > 0f && eye.Weight < 1f).OverrideFailureMessage($"{eye.Weight}").IsTrue();
		for (int i = 0; i < 30; i++)
		{
			now += Second / 60;
			eye.Step(now, false, 1f, true);
		}

		AssertThat(eye.Weight).IsEqual(0f);
	}

	[TestCase]
	public void OneLongFrameMovesTheWeightByAtMostTheCap()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		now += Second * 6 / 10;
		eye.Step(now, false, 1f, true);
		AssertThat(eye.Weight >= 0.8f - 1e-4f).OverrideFailureMessage($"{eye.Weight}").IsTrue();
		Run(eye, ref now, Stand, 1f, inFirstPerson: false);
		now += Second * 6 / 10;
		eye.Step(now, true, 1f, true);
		AssertThat(eye.Weight <= 0.2f + 1e-4f).OverrideFailureMessage($"{eye.Weight}").IsTrue();
	}

	[TestCase]
	public void ANewSkeletonResetsTheReferencesWithoutJumpingTheEye()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f, id: 1);
		Run(eye, ref now, Stand + new Vector3(0f, -0.5f, 0f), 1f, id: 1);
		Vector3 before = eye.Smoothed;
		float standY = eye.StandY;
		eye.Record(new Vector3(0.4f, 0.8f, 0f), Basis.Identity, 2, now + Second / 60);
		// The standing height is kept, the means reseed (no sideways drift from the new head).
		AssertThat(eye.StandY).IsEqual(standY);
		AssertThat(eye.RawDelta().X).IsEqual(0f);
		AssertThat(eye.Smoothed).IsEqual(before);
	}

	[TestCase]
	public void ARigRebuiltWhileLyingKeepsTheStandingHeight()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		eye.Record(new Vector3(0f, 1.6f, 0f), Basis.Identity, 1, Second);
		eye.Record(new Vector3(0f, 0.3f, 0f), Basis.Identity, 2, Second * 2);
		AssertThat(eye.StandY).IsEqual(1.6f);
	}

	/// <summary>Steps at 60 Hz with no new head sample.</summary>
	private static Vector3 Hold(Engine_FirstPersonEye.EyeFollow eye, ref ulong now, float seconds)
	{
		Vector3 offset = Vector3.Zero;
		int frames = (int)(seconds * 60f);
		for (int i = 0; i < frames; i++)
		{
			now += Second / 60;
			offset = eye.Step(now, true, 1f, true);
		}

		return offset;
	}

	[TestCase]
	public void AStaleLyingSampleLetsTheEyeBackUp()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 lying = Run(eye, ref now, Stand + new Vector3(0f, -1f, 0f), 1f);
		AssertThat(lying.Y < -0.9f).OverrideFailureMessage($"{lying}").IsTrue();
		Vector3 up = Hold(eye, ref now, 0.6f);
		AssertThat(System.MathF.Abs(up.Y) < 0.01f).OverrideFailureMessage($"{up}").IsTrue();
		AssertThat(eye.Weight).IsEqual(1f);
	}

	[TestCase]
	public void OneHitchFrameDoesNotAgeASample()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 dropped = Run(eye, ref now, Stand + new Vector3(0f, -0.5f, 0f), 1f);
		now += Second * 6 / 10;
		Vector3 after = eye.Step(now, true, 1f, true);
		AssertThat(after.DistanceTo(dropped) < 5e-3f).OverrideFailureMessage($"{after} {dropped}").IsTrue();
	}

	[TestCase]
	public void TheFirstSampleAfterAStaleEaseBlendsIn()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 lying = Stand + new Vector3(0f, -1f, 0f);
		Vector3 down = Run(eye, ref now, lying, 1f);
		Vector3 up = Hold(eye, ref now, 1f);
		AssertThat(up.Y > -0.01f).OverrideFailureMessage($"{up}").IsTrue();
		Vector3 early = Run(eye, ref now, lying, 0.07f);
		AssertThat(early.Y < 0f && early.Y > down.Y * 0.5f).OverrideFailureMessage($"{early} {down}").IsTrue();
		Vector3 settled = Run(eye, ref now, lying, 0.6f);
		AssertThat(settled.DistanceTo(down) < 0.02f).OverrideFailureMessage($"{settled} {down}").IsTrue();
	}

	[TestCase]
	public void AShallowDuckIsNotAged()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 ducked = Run(eye, ref now, Stand + new Vector3(0f, -0.2f, 0f), 1f);
		AssertThat(ducked.Y < -0.1f).OverrideFailureMessage($"{ducked}").IsTrue();
		Vector3 held = Hold(eye, ref now, 1f);
		AssertThat(held.DistanceTo(ducked) < 5e-3f).OverrideFailureMessage($"{held} {ducked}").IsTrue();
	}

	[TestCase]
	public void TheEyeNeverGoesBelowTheMinimumHeight()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 fallen = Run(eye, ref now, new Vector3(0f, 0.1f, 0f), 1f);
		AssertThat(Stand.Y + fallen.Y >= Engine_FirstPersonEye.EyeFollow.MinEyeHeight - 1e-3f)
			.OverrideFailureMessage($"{fallen}").IsTrue();
		// A rig whose standing height is already below the floor gets no drop at all.
		var low = new Engine_FirstPersonEye.EyeFollow();
		ulong t = Second;
		Run(low, ref t, new Vector3(0f, 0.5f, 0f), 1f);
		Vector3 none = Run(low, ref t, new Vector3(0f, 0.2f, 0f), 1f);
		AssertThat(none.Y).IsEqual(0f);
	}

	[TestCase]
	public void TheDropIsCappedAtMaxDrop()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Vector3 tall = new(0f, 3f, 0f);
		Run(eye, ref now, tall, 1f);
		Vector3 drop = Run(eye, ref now, new Vector3(0f, 0.9f, 0f), 1f);
		AssertThat(drop.Y >= -Engine_FirstPersonEye.EyeFollow.MaxDrop - 1e-3f && drop.Y < -1.3f)
			.OverrideFailureMessage($"{drop}").IsTrue();
	}

	[TestCase]
	public void AWalkingBobIsIgnoredAndALargerDuckLosesTheDeadZone()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Run(eye, ref now, Stand, 1f);
		Vector3 bob = Run(eye, ref now, Stand + new Vector3(0.02f, -0.04f, 0f), 1f);
		AssertThat(bob.Length() < 1e-3f).OverrideFailureMessage($"{bob}").IsTrue();
	}

	[TestCase]
	public void NearPlaneFollowsFirstPersonOrTheEasingOut()
	{
		AssertThat(Engine_FirstPersonEye.NearPlane(true, 0f)).IsTrue();
		AssertThat(Engine_FirstPersonEye.NearPlane(false, 0.3f)).IsTrue();
		AssertThat(Engine_FirstPersonEye.NearPlane(false, 0f)).IsFalse();
		AssertThat(Engine_FirstPersonEye.UsesNearPlane(0)).IsFalse();
	}

	[TestCase]
	public void TheOffsetIsRotatedByTheSkeletonsBasis()
	{
		var eye = new Engine_FirstPersonEye.EyeFollow();
		ulong now = Second;
		Basis turned = new(Vector3.Up, Mathf.Pi / 2f);
		Run(eye, ref now, Stand, 1f, basis: turned);
		Vector3 offset = Run(eye, ref now, Stand + new Vector3(0.3f, 0f, 0f), 0.4f, basis: turned);
		// +X of the skeleton, turned a quarter turn about up, is -Z in the world.
		AssertThat(System.MathF.Abs(offset.X) < 1e-3f && offset.Z < -0.04f).OverrideFailureMessage($"{offset}").IsTrue();
	}

	[TestCase]
	public void ApplyNeverChangesTheRotationAndASeatOutsideTheGameIsLeftAlone()
	{
		Transform3D drawn = new(new Basis(Vector3.Up, 0.7f), new Vector3(1f, 2f, 3f));
		Transform3D same = Engine_FirstPersonEye.Apply(0, drawn);
		AssertThat(same.Basis.IsEqualApprox(drawn.Basis)).IsTrue();
		AssertThat(same.Origin).IsEqual(drawn.Origin);
	}

	[TestCase]
	public void TheSettingExistsWithItsDefaultAndMetadata()
	{
		AssertThat(Engine_FirstPersonEye.From(new Dictionary<string, string>())).IsEqual(1f);
		AssertThat(Engine_FirstPersonEye.From(new Dictionary<string, string> { [Engine_FirstPersonEye.FollowKey] = "50" })).IsEqual(0.5f);
		AssertThat(Engine_FirstPersonEye.From(new Dictionary<string, string> { [Engine_FirstPersonEye.FollowKey] = "900" })).IsEqual(1f);
		AssertThat(RuntimeCVarSet.TryGet(Engine_FirstPersonEye.FollowKey, out RuntimeCVarDefinition? definition)).IsTrue();
		AssertThat(definition!.DefaultValue).IsEqual("100");
		AssertThat(SettingMetadata.HasExplicit(Engine_FirstPersonEye.FollowKey)).IsTrue();
	}
}
