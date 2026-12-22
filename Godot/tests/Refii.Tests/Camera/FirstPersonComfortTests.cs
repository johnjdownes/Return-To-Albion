namespace Refii.Tests.Camera;

using System;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Refii.Camera;
using Refii.Core;
using Refii.Launcher.Core;
using Refii.Mods;
using Refii.Titles.Fable2;
using static GdUnit4.Assertions;

/// <summary>
/// FIRST PERSON, STEP 4 (transitions and comfort): the blend over a cut into or out of first person, the first-person
/// camera shake share, the stick turn speed, the new tune keys and settings, and the core Lua chunk's pieces.
/// </summary>
[TestSuite]
public class FirstPersonComfortTests
{
	private static Transform3D At(float x, float yawDegrees = 0f) =>
		new(new Basis(Vector3.Up, Mathf.DegToRad(yawDegrees)), new Vector3(x, 0f, 0f));

	private static void Near(Vector3 actual, Vector3 expected, float tolerance = 1e-4f) =>
		AssertThat(actual.DistanceTo(expected) <= tolerance).OverrideFailureMessage($"{actual} is not {expected}").IsTrue();

	private static string Chunk(string field) =>
		(string)typeof(CoopHeroLua).GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetRawConstantValue()!;

	// A player slot nothing else in the suite uses is not available (only 1 and 2 exist), so each test starts clean.
	private static void Fresh() => Engine_CameraTransition.Reset();

	[TestCase]
	public void NoJumpIsPassedThrough()
	{
		Fresh();
		(Transform3D pose, float fov) = Engine_CameraTransition.Apply(1, At(0f), 70f, false, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(0f));
		(pose, fov) = Engine_CameraTransition.Apply(1, At(0.1f), 71f, false, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(0.1f));
		AssertThat(fov).IsEqual(71f);
		// A flip with a smooth move is not a jump either.
		(pose, _) = Engine_CameraTransition.Apply(1, At(0.2f), 71f, true, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(0.2f));
	}

	[TestCase]
	public void AJumpWhileLeavingFirstPersonStartsAtTheOldPoseAndReachesTheLiveOneEased()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 2, true, 0.016);
		// The frame the game cuts: first person ends and the pose is 5 m away, turned 90 degrees.
		Transform3D live = At(3f, 90f);
		(Transform3D pose, float fov) = Engine_CameraTransition.Apply(1, live, 90f, false, 2, true, 0.0);
		Near(pose.Origin, new Vector3(0f, 0f, 0f));
		AssertThat(fov).IsEqualApprox(70f, 1e-4f);

		// Halfway through, the ease is 0.5 (smoothstep): half way between.
		float seconds = 0f;
		while (seconds < Engine_CameraTransition.Seconds * 0.5f - 1e-4f)
		{
			(pose, fov) = Engine_CameraTransition.Apply(1, live, 90f, false, 2, true, 0.01);
			seconds += 0.01f;
		}

		Near(pose.Origin, new Vector3(1.5f, 0f, 0f), 0.05f);
		AssertThat(fov).IsEqualApprox(80f, 0.5f);

		// At 0.4 s it has reached the live pose and then is the live pose.
		for (int i = 0; i < 50; i++)
		{
			(pose, fov) = Engine_CameraTransition.Apply(1, live, 90f, false, 2, true, 0.01);
		}

		AssertThat(pose).IsEqual(live);
		AssertThat(fov).IsEqual(90f);
	}

	[TestCase]
	public void TheBlendIsEasedNotLinear()
	{
		AssertThat(Engine_CameraTransition.Ease(0f)).IsEqual(0f);
		AssertThat(Engine_CameraTransition.Ease(1f)).IsEqual(1f);
		AssertThat(Engine_CameraTransition.Ease(0.5f)).IsEqualApprox(0.5f, 1e-6f);
		AssertThat(Engine_CameraTransition.Ease(0.25f) < 0.25f).IsTrue();
		AssertThat(Engine_CameraTransition.Ease(-3f)).IsEqual(0f);
		AssertThat(Engine_CameraTransition.Ease(9f)).IsEqual(1f);
		// A turn is slerped: halfway between facing -Z and facing -X is 45 degrees.
		Transform3D half = Engine_CameraTransition.Blend(At(0f), At(4f, 90f), 0.5f);
		Near(half.Origin, new Vector3(2f, 0f, 0f));
		Near(-half.Basis.Z, new Vector3(-Mathf.Sin(Mathf.Pi / 4f), 0f, -Mathf.Cos(Mathf.Pi / 4f)));
	}

	[TestCase]
	public void AJumpWithoutAModeChangeIsNotBlended()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, false, 2, true, 0.016);
		(Transform3D pose, _) = Engine_CameraTransition.Apply(1, At(40f, 120f), 70f, false, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(40f, 120f));
		// Nor first person to first person (a teleport).
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 2, true, 0.016);
		(pose, _) = Engine_CameraTransition.Apply(1, At(40f), 70f, true, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(40f));
	}

	[TestCase]
	public void AJumpAFewFramesAfterTheFlipStillBlendsButALateOneDoesNot()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 2, true, 0.016);
		Engine_CameraTransition.Apply(1, At(0f), 70f, false, 2, true, 0.016);
		Engine_CameraTransition.Apply(1, At(0f), 70f, false, 2, true, 0.016);
		(Transform3D pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.016);
		Near(pose.Origin, Vector3.Zero);

		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 2, true, 0.016);
		for (int i = 0; i < 12; i++)
		{
			Engine_CameraTransition.Apply(1, At(0f), 70f, false, 2, true, 0.05);
		}

		(pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.05);
		AssertThat(pose).IsEqual(At(3f));
	}

	[TestCase]
	public void NotAllowedPassesThroughAndEndsARunningBlend()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 2, true, 0.016);
		(Transform3D pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.016);
		Near(pose.Origin, Vector3.Zero);
		(pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, false, 0.016);
		AssertThat(pose).IsEqual(At(3f));
		// The blend stays ended when allowed again.
		(pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(3f));

		// A jump on a not-allowed frame (a level load) is never blended.
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 2, true, 0.016);
		(pose, _) = Engine_CameraTransition.Apply(1, At(50f), 70f, false, 2, false, 0.016);
		AssertThat(pose).IsEqual(At(50f));
	}

	[TestCase]
	public void AFrameIsClampedAndABadOneAdvancesNothing()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 2, true, 0.016);
		Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.0);
		// One frame of 10 seconds moves by 0.05 s of the 0.4 s only.
		(Transform3D pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 10.0);
		float expected = 3f * Engine_CameraTransition.Ease(Engine_CameraTransition.MaxStepSeconds / Engine_CameraTransition.Seconds);
		AssertThat(pose.Origin.X).IsEqualApprox(expected, 1e-3f);
		(pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, double.NaN);
		AssertThat(pose.Origin.X).IsEqualApprox(expected, 1e-3f);
		(pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, -1.0);
		AssertThat(pose.Origin.X).IsEqualApprox(expected, 1e-3f);
	}

	[TestCase]
	public void ANewJumpMidBlendRestartsFromTheCurrentOutput()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 2, true, 0.016);
		Engine_CameraTransition.Apply(1, At(3.5f), 70f, false, 2, true, 0.0);
		Transform3D shown = default;
		for (int i = 0; i < 20; i++)
		{
			(shown, _) = Engine_CameraTransition.Apply(1, At(3.5f), 70f, false, 2, true, 0.01);
		}

		AssertThat(shown.Origin.X > 0.3f && shown.Origin.X < 3.2f).IsTrue();
		// The live pose jumps again: the output starts where it was, not at the old start or the new live.
		(Transform3D restarted, _) = Engine_CameraTransition.Apply(1, At(0.5f, 40f), 70f, false, 2, true, 0.0);
		Near(restarted.Origin, shown.Origin);
	}

	[TestCase]
	public void TheFieldOfViewBlendsWithThePose()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 60f, true, 2, true, 0.016);
		(_, float start) = Engine_CameraTransition.Apply(1, At(3f), 100f, false, 2, true, 0.0);
		AssertThat(start).IsEqualApprox(60f, 1e-4f);
		(_, float later) = Engine_CameraTransition.Apply(1, At(3f), 100f, false, 2, true, 0.05);
		AssertThat(later > 60f && later < 100f).IsTrue();
	}

	[TestCase]
	public void APlayerOtherThanOneOrTwoIsPassedThrough()
	{
		(Transform3D pose, float fov) = Engine_CameraTransition.Apply(0, At(3f), 50f, true, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(3f));
		AssertThat(fov).IsEqual(50f);
	}

	[TestCase]
	public void AJumpIsAMoveOverThreeQuartersOfAMetreOrATurnOverTwentyFiveDegrees()
	{
		AssertThat(Engine_CameraTransition.Jumped(At(0f), At(0.7f))).IsFalse();
		AssertThat(Engine_CameraTransition.Jumped(At(0f), At(0.8f))).IsTrue();
		AssertThat(Engine_CameraTransition.Jumped(At(0f), At(0f, 20f))).IsFalse();
		AssertThat(Engine_CameraTransition.Jumped(At(0f), At(0f, 30f))).IsTrue();
	}

	[TestCase]
	public void TheShakeShareIsTheProductOnlyInFirstPerson()
	{
		AssertThat(Engine_CameraComfort.EffectiveShake(0.5f, 0.4f, false)).IsEqual(0.5f);
		AssertThat(Engine_CameraComfort.EffectiveShake(0.5f, 0.4f, true)).IsEqualApprox(0.2f, 1e-6f);
		AssertThat(Engine_CameraComfort.EffectiveShake(1f, 0f, true)).IsEqual(0f);
		AssertThat(Engine_CameraComfort.EffectiveShake(2f, 3f, true)).IsEqual(1f);
		AssertThat(Engine_CameraComfort.EffectiveShake(-1f, 0.5f, true)).IsEqual(0f);
		AssertThat(Engine_CameraComfort.EffectiveShake(float.NaN, float.NaN, true)).IsEqual(1f);
		AssertThat(Engine_CameraComfort.EffectiveShake(float.NaN, 0.4f, false)).IsEqual(1f);
	}

	[TestCase]
	public void TheFirstPersonShakeSettingIsReadHeldToItsRangeAndDefaultsToForty()
	{
		AssertThat(Engine_CameraComfort.From(new Dictionary<string, string>()).FirstPersonShake).IsEqualApprox(0.4f, 1e-6f);
		AssertThat(Engine_CameraComfort.Settings.Default.FirstPersonShake).IsEqualApprox(0.4f, 1e-6f);
		AssertThat(Engine_CameraComfort.From(new Dictionary<string, string> { [Engine_CameraComfort.FirstPersonShakeKey] = "150" }).FirstPersonShake).IsEqual(1f);
		AssertThat(Engine_CameraComfort.From(new Dictionary<string, string> { [Engine_CameraComfort.FirstPersonShakeKey] = "-5" }).FirstPersonShake).IsEqual(0f);
	}

	[TestCase]
	public void TheStickTurnSpeedScalesBothRatesAndIsHeldToItsRange()
	{
		const double dt = 0.016;
		(double yaw, double pitch) = Engine_PadAimTurn.Degrees(32767, 32767, dt, 2.0);
		AssertThat(yaw).IsEqualApprox(Engine_PadAimTurn.YawDegreesPerSecond * 2.0 * dt, 1e-9);
		AssertThat(pitch).IsEqualApprox(Engine_PadAimTurn.PitchDegreesPerSecond * 2.0 * dt, 1e-9);
		AssertThat(Engine_PadAimTurn.Degrees(32767, 0, dt, 0.5).Yaw).IsEqualApprox(Engine_PadAimTurn.YawDegreesPerSecond * 0.5 * dt, 1e-9);
		AssertThat(Engine_PadAimTurn.Degrees(32767, 0, dt, 9.0).Yaw).IsEqualApprox(Engine_PadAimTurn.YawDegreesPerSecond * 2.0 * dt, 1e-9);
		AssertThat(Engine_PadAimTurn.Degrees(32767, 0, dt, 0.0).Yaw).IsEqualApprox(Engine_PadAimTurn.YawDegreesPerSecond * 0.5 * dt, 1e-9);
		AssertThat(Engine_PadAimTurn.Degrees(32767, 0, dt, double.NaN).Yaw).IsEqualApprox(Engine_PadAimTurn.YawDegreesPerSecond * dt, 1e-9);
		AssertThat(Engine_PadAimTurn.From(new Dictionary<string, string>())).IsEqual(1.0);
		AssertThat(Engine_PadAimTurn.From(new Dictionary<string, string> { [Engine_PadAimTurn.TurnSpeedKey] = "30" })).IsEqual(0.5);
		AssertThat(Engine_PadAimTurn.From(new Dictionary<string, string> { [Engine_PadAimTurn.TurnSpeedKey] = "150" })).IsEqual(1.5);
		AssertThat(Engine_PadAimTurn.From(new Dictionary<string, string> { [Engine_PadAimTurn.TurnSpeedKey] = "900" })).IsEqual(2.0);
	}

	[TestCase]
	public void TheHoldStatementCoversTheBlendTheKeepAndTheTurnSpeed()
	{
		AssertThat(FirstPersonRule.HoldBlendSeconds).IsEqual(0.35);
		string held = FirstPersonRule.Statement(true, 80, true, true);
		AssertThat(FirstPersonRule.Statement(true, 80, true, true, keepActions: false)).IsNotEqual(held);
		AssertThat(FirstPersonRule.Statement(true, 80, true, true, turnSpeed: 1.5)).IsNotEqual(held);
		AssertThat(held.Contains("0.35", StringComparison.Ordinal)).IsTrue();
		AssertThat(FirstPersonRule.TurnFactor(100)).IsEqual(1.0);
		AssertThat(FirstPersonRule.TurnFactor(10)).IsEqual(0.5);
		AssertThat(FirstPersonRule.TurnFactor(500)).IsEqual(2.0);
		AssertThat(FirstPersonRule.TurnSpeedKey).IsEqual("first_person_turn_speed");
	}

	[TestCase]
	public void TheNewSettingsAreDefinedOwnedAndDescribed()
	{
		(string Key, RuntimeCVarType Type, string Default)[] expected =
		{
			(FirstPersonRule.KeepActionsKey, RuntimeCVarType.Bool, "true"),
			(Engine_CameraTransition.SmoothKey, RuntimeCVarType.Bool, "true"),
			(Engine_CameraComfort.FirstPersonShakeKey, RuntimeCVarType.Int, "40"),
			(Engine_PadAimTurn.TurnSpeedKey, RuntimeCVarType.Int, "100"),
		};
		foreach ((string key, RuntimeCVarType type, string value) in expected)
		{
			AssertThat(RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? definition)).OverrideFailureMessage(key).IsTrue();
			AssertThat(definition!.Type).IsEqual(type);
			AssertThat(definition.DefaultValue).IsEqual(value);
			bool shared = key == Engine_CameraTransition.SmoothKey || key == Engine_CameraComfort.FirstPersonShakeKey;
			if (shared)
			{
				AssertThat(string.IsNullOrEmpty(definition.OwnerTitle)).IsTrue();
			}
			else
			{
				AssertThat(definition.OwnerTitle).IsEqual(Engine_Title.Fable2.Folder);
			}
			AssertThat(SettingMetadata.HasExplicit(key)).IsTrue();
			AssertThat(SettingMetadata.ApplyTimingOf(key)).IsEqual(SettingApplyTiming.Live);
		}

		AssertThat(FirstPersonRule.KeepActionsKey).IsEqual("first_person_keep_actions");
		AssertThat(Engine_CameraTransition.SmoothKey).IsEqual("first_person_smooth_transitions");
		AssertThat(Engine_CameraComfort.FirstPersonShakeKey).IsEqual("first_person_shake_scale");
	}

	[TestCase]
	public void TheNewTuneKeysAreCatalogedAndLetGoWhenTheHoldEnds()
	{
		foreach (string key in new[] { "fp_keep_actions", "fp_turn_speed" })
		{
			AssertThat(ModApi.CameraTuneMeaning.Contains(key, StringComparison.Ordinal)).OverrideFailureMessage(key + " is not in the catalog").IsTrue();
		}

		string source = RepoSourceHelper.ReadGodotFile("src/Titles/Fable2/game/Fable2FirstPerson.cs");
		foreach (string key in new[] { "[\"fp_keep_actions\"] = false", "[\"fp_turn_speed\"] = false", "[\"fp_keep_actions\"] = _keepActions", "[\"fp_turn_speed\"] = FirstPersonRule.TurnFactor" })
		{
			AssertThat(source.Contains(key, StringComparison.Ordinal)).OverrideFailureMessage(key).IsTrue();
		}

		AssertThat(source.Contains("[\"blend\"] = FirstPersonRule.HoldBlendSeconds", StringComparison.Ordinal)).IsTrue();
	}

	[TestCase]
	public void TheCoreChunkKeepsSimpleActionsAndScalesTheTurnSpeed()
	{
		string init = Chunk("Source");
		foreach (string piece in new[]
		{
			"C.SimpleUse = {}", "\"OnActionUseTakeItems\", \"OnActionUsePickUp\", \"OnActionUseKnockDoor\"", "\"OnActionUseSwitch\", \"OnActionUseRead\"",
			"C.LastUse[used_key] = (used and C.SimpleUse[used] == true) or false",
		})
		{
			AssertThat(init.Contains(piece, StringComparison.Ordinal)).OverrideFailureMessage("the init chunk lacks " + piece).IsTrue();
		}

		// Every simple-use class is one of the shipped use classes, and the ladder, the doors and digging are not among them.
		foreach (string name in new[] { "OnActionUseTakeItems", "OnActionUsePickUp", "OnActionUseKnockDoor", "OnActionUseSwitch", "OnActionUseRead" })
		{
			AssertThat(init.Contains("\"" + name + "\"", StringComparison.Ordinal)).OverrideFailureMessage(name).IsTrue();
		}

		string core = Chunk("CameraSource");
		foreach (string piece in new[]
		{
			"function C.KeepsThroughAction(hero, key, hold)", "C.LastUse[key] ~= true", "tune.fp_keep_actions == nil or tune.fp_keep_actions == 0",
			"Action.IsPerformingAnyAction(hero)", "CannedActionCamera.Active and not C.KeepsThroughAction(hero, key, hold)",
			"CombatCannedActionCamera ~= nil and CombatCannedActionCamera.Active",
			"C.FpBaseRotateSpeed", "tune.fp_turn_speed", "self.RotateSpeed = want_speed", "self.RotateSpeed = C.FpBaseRotateSpeed",
		})
		{
			AssertThat(core.Contains(piece, StringComparison.Ordinal)).OverrideFailureMessage("the core camera chunk lacks " + piece).IsTrue();
		}

		// The combat canned camera releases the hold as it always did, with no exception.
		AssertThat(core.Contains("CombatCannedActionCamera.Active and not", StringComparison.Ordinal)).IsFalse();
	}

	[TestCase]
	public void AFlipJustAfterAJumpStartsTheBlendFromThePreJumpPose()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 8, true, 0.016);
		// The pose jumps first (the mode has not arrived yet): shown live.
		(Transform3D pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, true, 8, true, 0.016);
		AssertThat(pose).IsEqual(At(3f));
		(pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, true, 8, true, 0.016);
		// The flip arrives: the blend starts at the pose shown before the jump.
		(pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.016);
		Near(pose.Origin, Vector3.Zero);
		// A flip long after the jump does not.
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 8, true, 0.016);
		Engine_CameraTransition.Apply(1, At(3f), 70f, true, 8, true, 0.016);
		for (int i = 0; i < 10; i++)
		{
			Engine_CameraTransition.Apply(1, At(3f), 70f, true, 8, true, 0.05);
		}

		(pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.05);
		AssertThat(pose).IsEqual(At(3f));
	}

	[TestCase]
	public void ATeleportSizedJumpSnapsAndEndsARunningBlend()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 8, true, 0.016);
		(Transform3D pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.016);
		Near(pose.Origin, Vector3.Zero);
		float far = Engine_TickTimeline.TeleportMetres + 10f;
		(pose, _) = Engine_CameraTransition.Apply(1, At(far), 70f, false, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(far));
		(pose, _) = Engine_CameraTransition.Apply(1, At(far), 70f, false, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(far));

		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 8, true, 0.016);
		(pose, _) = Engine_CameraTransition.Apply(1, At(far), 70f, false, 2, true, 0.016);
		AssertThat(pose).IsEqual(At(far));
	}

	[TestCase]
	public void AFlipIntoOrOutOfAnAimModeIsNotBlended()
	{
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 8, true, 0.016);
		(Transform3D pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, Engine_CameraTransition.GunAimMode, true, 0.016);
		AssertThat(pose).IsEqual(At(3f));
		(pose, _) = Engine_CameraTransition.Apply(1, At(0f), 70f, true, 8, true, 0.016);
		AssertThat(pose).IsEqual(At(0f));
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, false, Engine_CameraTransition.MagicAimMode, true, 0.016);
		(pose, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, true, 8, true, 0.016);
		AssertThat(pose).IsEqual(At(3f));
		AssertThat(Engine_CameraTransition.IsAimMode(3)).IsTrue();
		AssertThat(Engine_CameraTransition.IsAimMode(4)).IsTrue();
		AssertThat(Engine_CameraTransition.IsAimMode(2)).IsFalse();
	}

	[TestCase]
	public void TheHeadStaysHiddenWhileTheViewGlidesOutAndShownWhileTheCameraFliesIn()
	{
		AssertThat(Engine_CameraTransition.HeadHidden(true, false, true)).IsTrue();
		AssertThat(Engine_CameraTransition.HeadHidden(false, false, true)).IsFalse();
		AssertThat(Engine_CameraTransition.HeadHidden(true, false, false)).IsFalse();
		AssertThat(Engine_CameraTransition.HeadHidden(false, true, false)).IsTrue();
		Fresh();
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 8, true, 0.016);
		Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.016);
		AssertThat(Engine_CameraTransition.HidesHead(1, false)).IsTrue();
		for (int i = 0; i < 6; i++)
		{
			Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.05);
		}

		AssertThat(Engine_CameraTransition.HidesHead(1, false)).IsFalse();
		AssertThat(Engine_CameraTransition.HidesHead(0, true)).IsTrue();
	}

	[TestCase]
	public void TheKeepRuleHasItsSignalAndItsSafetyInTheChunk()
	{
		string core = Chunk("CameraSource");
		foreach (string piece in new[]
		{
			"function C.KeepsThroughAction(hero, key, hold)", "hold.KeptCanned = true", "hold.KeptSince = tick", "C.TicksSince(hold.KeptSince) > C.KeepLimitTicks",
			"C.KeepLimitTicks = 120", "C.KeepTicks = 30", "hold.KeptCanned = nil", "C.LastUseTick[key] = nil", "function C.UseRunning(hero)",
			"if not C.UseRunning(self.Player) then", "C.KeepsThroughAction(hero, key, hold)",
		})
		{
			AssertThat(core.Contains(piece, StringComparison.Ordinal)).OverrideFailureMessage("the core camera chunk lacks " + piece).IsTrue();
		}

		string init = Chunk("Source");
		AssertThat(init.Contains("C.LastUseTick[used_key] = C.Tick()", StringComparison.Ordinal)).IsTrue();

		// After a load the world frame can be lower than a noted one: every age is read through C.TicksSince.
		AssertThat(init.Contains("function C.TicksSince(noted)", StringComparison.Ordinal)).IsTrue();
		AssertThat(core.Contains("tick - ", StringComparison.Ordinal) || core.Contains("C.Tick() - ", StringComparison.Ordinal)).IsFalse();
		AssertThat(init.Contains("Timing.GetWorldFrame()", StringComparison.Ordinal)).IsTrue();
	}

	[TestCase]
	public void AimFlipSnapsImmediatelyEvenDuringAnActiveBlend()
	{
		Fresh();
		// Seed in FP, jump out to third person to start a blend, then flip to GunAimMode (3) mid-blend.
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 8, true, 0.016);
		(Transform3D blending, _) = Engine_CameraTransition.Apply(1, At(3f), 70f, false, 2, true, 0.016);
		AssertThat(blending.Origin.DistanceTo(Vector3.Zero)).IsLess(1e-4f);
		(Transform3D snapped, float fov) = Engine_CameraTransition.Apply(1, At(0.2f), 55f, true, 3, true, 0.016);
		AssertThat(snapped.Origin.DistanceTo(new Vector3(0.2f, 0f, 0f))).IsLess(1e-4f);
		AssertThat(fov).IsEqual(55f);
	}

	[TestCase]
	public void SteadyStateFirstPersonKeepsHeadHiddenEvenWhenNearHeadIsFalse()
	{
		Fresh();
		// Steady-state FP (not blending): HidesHead must remain true when hiddenByMode is true.
		Engine_CameraTransition.Apply(1, At(0f), 70f, true, 8, true, 0.016);
		AssertThat(Engine_CameraTransition.HidesHead(1, true)).IsTrue();
	}

	[TestCase]
	public void PresenceWeightRampsToOneEvenWhenBodyFollowStrengthIsZero()
	{
		var follow = new Engine_FirstPersonEye.EyeFollow();
		follow.Step(100_000, inFirstPerson: true, strength: 0f, sampleValid: false);
		for (ulong t = 150_000; t <= 500_000; t += 50_000)
		{
			follow.Step(t, inFirstPerson: true, strength: 0f, sampleValid: false);
		}

		AssertThat(follow.Weight).IsEqual(0f);
		AssertThat(follow.PresenceWeight).IsEqual(1f);
		AssertThat(Engine_FirstPersonEffectFade.Value(0.65f, follow.PresenceWeight, false, false)).IsEqual(0.65f);
	}

	[TestCase]
	public void OwnMaskIncludesHeroLuaAndPlayKindsWithoutScripts()
	{
		Refii.Mods.ModEventMask mask = Refii.Mods.RefiiHost.OwnMask(false, false, false);
		AssertThat(mask.Has(1)).IsTrue();  // hero_ready
		AssertThat(mask.Has(2)).IsTrue();  // hero_gone
		AssertThat(mask.Has(3)).IsTrue();  // lua_ready
		AssertThat(mask.Has(24)).IsTrue(); // level_loaded
		AssertThat(mask.Has(25)).IsTrue(); // level_unloading
		AssertThat(mask.Has(98)).IsTrue(); // paused
	}
}
