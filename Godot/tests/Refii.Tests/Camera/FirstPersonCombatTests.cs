namespace Refii.Tests.Camera;

using System.Linq;
using GdUnit4;
using Godot;
using Refii.Camera;
using Refii.Core;
using Refii.Host;
using Refii.Launcher.Core;
using Refii.Titles.Fable2;
using Refii.Ui;
using static GdUnit4.Assertions;

/// <summary>
/// FIRST-PERSON COMBAT: the pad's turn of the view during a gun aim, the centre dot's rule, the hit direction and its
/// marks, the aim flag, the mouse-look flag and the new settings. Pure.
/// </summary>
[TestSuite]
public class FirstPersonCombatTests
{
	[TestCase]
	public void AStickInsideTheDeadzoneTurnsNothing()
	{
		(double yaw, double pitch) = Engine_PadAimTurn.Degrees(Engine_StickShaping.GuestRightDeadzone, -Engine_StickShaping.GuestRightDeadzone, 0.016);
		AssertThat(yaw).IsEqual(0.0);
		AssertThat(pitch).IsEqual(0.0);
	}

	[TestCase]
	public void FullRightTurnsRightAtTheYawRate()
	{
		const double dt = 0.016;
		(double yaw, double pitch) = Engine_PadAimTurn.Degrees(32767, 0, dt);
		AssertThat(yaw).IsEqual(Engine_PadAimTurn.YawDegreesPerSecond * dt);
		AssertThat(pitch).IsEqual(0.0);
		AssertThat(Engine_PadAimTurn.Degrees(-32767, 0, dt).Yaw).IsEqual(-Engine_PadAimTurn.YawDegreesPerSecond * dt);
	}

	[TestCase]
	public void StickUpLooksUpAsTheMouseMovedUpDoes()
	{
		// The mouse posts pitch positive for upward motion (Engine_MouseLook.Degrees negates the screen's Y); the stick's
		// up is positive in the packet, so both pass through with the same sign.
		Vector2 mouseUp = Engine_MouseLook.Degrees(new Vector2(0f, -10f), 1f, false);
		AssertThat(mouseUp.Y > 0f).IsTrue();
		(double _, double pitch) = Engine_PadAimTurn.Degrees(0, 32767, 0.016);
		AssertThat(pitch).IsEqual(Engine_PadAimTurn.PitchDegreesPerSecond * 0.016);
		AssertThat(pitch > 0.0).IsTrue();
		Vector2 mouseRight = Engine_MouseLook.Degrees(new Vector2(10f, 0f), 1f, false);
		AssertThat(mouseRight.X > 0f).IsTrue();
	}

	[TestCase]
	public void AFrameIsClampedAndABadOneTurnsNothing()
	{
		AssertThat(Engine_PadAimTurn.Degrees(32767, 0, 1.0).Yaw).IsEqual(Engine_PadAimTurn.YawDegreesPerSecond * Engine_PadAimTurn.MaxFrameSeconds);
		AssertThat(Engine_PadAimTurn.Degrees(32767, 0, double.NaN).Yaw).IsEqual(0.0);
		AssertThat(Engine_PadAimTurn.Degrees(32767, 0, -1.0).Yaw).IsEqual(0.0);
	}

	[TestCase]
	public void TheDotShowsOnlyInFirstPersonWithTheHudUpAndNoReticule()
	{
		AssertThat(Engine_FirstPersonCrosshair.IsShown(true, true, true, false)).IsTrue();
		AssertThat(Engine_FirstPersonCrosshair.IsShown(false, true, true, false)).IsFalse();
		AssertThat(Engine_FirstPersonCrosshair.IsShown(true, false, true, false)).IsFalse();
		AssertThat(Engine_FirstPersonCrosshair.IsShown(true, true, false, false)).IsFalse();
		AssertThat(Engine_FirstPersonCrosshair.IsShown(true, true, true, true)).IsFalse();
	}

	[TestCase]
	public void TheHitBearingIsZeroAheadPositiveRightAndSignedBehind()
	{
		Vector3 forward = new(0f, 0f, -1f);
		Vector3 eye = new(0f, 1.6f, 0f);
		AssertThat(Engine_HitDirection.Angle(forward, eye, new Vector3(0f, 1.6f, -5f))!.Value).IsEqualApprox(0f, 1e-5f);
		AssertThat(Engine_HitDirection.Angle(forward, eye, new Vector3(5f, 0f, 0f))!.Value).IsEqualApprox(Mathf.Pi / 2f, 1e-5f);
		AssertThat(Engine_HitDirection.Angle(forward, eye, new Vector3(-5f, 0f, 0f))!.Value).IsEqualApprox(-Mathf.Pi / 2f, 1e-5f);
		AssertThat(Mathf.Abs(Engine_HitDirection.Angle(forward, eye, new Vector3(0f, 0f, 5f))!.Value)).IsEqualApprox(Mathf.Pi, 1e-5f);
		// A pitched view takes the same bearing from its level forward.
		AssertThat(Engine_HitDirection.Angle(new Vector3(0f, 0.7f, -0.7f), eye, new Vector3(5f, 9f, 0f))!.Value > 0f).IsTrue();
	}

	[TestCase]
	public void NoBearingForAnAttackerAtTheCameraOrABadInput()
	{
		Vector3 forward = new(0f, 0f, -1f);
		AssertThat(Engine_HitDirection.Angle(forward, Vector3.Zero, new Vector3(0.1f, 5f, 0.1f))).IsNull();
		AssertThat(Engine_HitDirection.Angle(forward, Vector3.Zero, new Vector3(float.NaN, 0f, 3f))).IsNull();
		AssertThat(Engine_HitDirection.Angle(new Vector3(0f, float.PositiveInfinity, 0f), Vector3.Zero, new Vector3(3f, 0f, 3f))).IsNull();
		AssertThat(Engine_HitDirection.Angle(new Vector3(0f, 1f, 0f), Vector3.Zero, new Vector3(3f, 0f, 3f))).IsNull();
	}

	[TestCase]
	public void MarksFadeExpireRefreshAndReplaceTheOldest()
	{
		var marks = new Engine_HitMarks();
		marks.Add(7u, Vector3.One);
		AssertThat(marks.Count).IsEqual(1);
		AssertThat(marks.AlphaAt(0)).IsEqualApprox(Engine_HitMarks.PeakAlpha, 1e-5f);
		marks.Advance(Engine_HitMarks.LifeSeconds * 0.5f);
		AssertThat(marks.AlphaAt(0)).IsEqualApprox(Engine_HitMarks.PeakAlpha * 0.5f, 1e-4f);

		// The same attacker again refreshes, not adds.
		marks.Add(7u, new Vector3(2f, 0f, 0f));
		AssertThat(marks.Count).IsEqual(1);
		AssertThat(marks.AlphaAt(0)).IsEqualApprox(Engine_HitMarks.PeakAlpha, 1e-5f);
		AssertThat(marks.WhereAt(0)).IsEqual(new Vector3(2f, 0f, 0f));

		// Four at once; a fifth replaces the oldest.
		marks.Advance(0.1f);
		marks.Add(8u, Vector3.Zero);
		marks.Advance(0.1f);
		marks.Add(9u, Vector3.Zero);
		marks.Advance(0.1f);
		marks.Add(10u, Vector3.Zero);
		AssertThat(marks.Count).IsEqual(Engine_HitMarks.MaxMarks);
		marks.Add(11u, Vector3.Zero);
		AssertThat(marks.Count).IsEqual(Engine_HitMarks.MaxMarks);
		bool hasOldest = false;
		for (int i = 0; i < marks.Count; ++i)
		{
			hasOldest |= marks.AttackerAt(i) == 7u;
		}

		AssertThat(hasOldest).IsFalse();

		marks.Advance(Engine_HitMarks.LifeSeconds + 0.1f);
		AssertThat(marks.Count).IsEqual(0);
	}

	[TestCase]
	public void TheGunAimStaysInTheViewOnlyForTheOwnSeatWithTheSettingOn()
	{
		// aim = true releases the hold to the over-the-shoulder camera; false keeps first person.
		AssertThat(FirstPersonRule.AimFlag(settingOn: true, ownSeat: true)).IsFalse();
		AssertThat(FirstPersonRule.AimFlag(settingOn: true, ownSeat: false)).IsTrue();
		AssertThat(FirstPersonRule.AimFlag(settingOn: false, ownSeat: true)).IsTrue();
		AssertThat(FirstPersonRule.AimFlag(settingOn: false, ownSeat: false)).IsTrue();
		AssertThat(FirstPersonRule.Statement(true, 80, false, true)).IsNotEqual(FirstPersonRule.Statement(true, 80, true, true));
	}

	[TestCase]
	public void TheFirstPersonAimFlagIsBitFourOfTheMouseLookFlags()
	{
		var state = new HostBridge.MouseLookState(0u, 0u, 0, 0, 0, 0, 0, 0, 0f, Vector3.Zero, 0, 0u, 0f, 0u, Vector3.Zero, 16u);
		AssertThat(state.FirstPersonAim).IsTrue();
		AssertThat(state.FreeCamera).IsFalse();
		AssertThat((state with { Flags = 8u }).FirstPersonAim).IsFalse();
		AssertThat((state with { Flags = 8u }).FreeCamera).IsTrue();
	}

	[TestCase]
	public void TheCoreHearsHitLandedOnlyWhileTheMarkerListens()
	{
		int hitLanded = Refii.Mods.ModApi.Events.First(e => e.LuaName == "hit_landed").Kind;
		AssertThat(hitLanded).IsEqual(13);
		AssertThat(Refii.Mods.RefiiHost.OwnMask(false, false, false).Has(hitLanded)).IsFalse();
		AssertThat(Refii.Mods.RefiiHost.OwnMask(false, false, true).Has(hitLanded)).IsTrue();
		AssertThat(Refii.Mods.RefiiHost.OwnMask(true, true, false).Has(hitLanded)).IsFalse();
	}

	[TestCase]
	public void TheNewSettingsAreDefinedOwnedAndDescribed()
	{
		string[] keys = { FirstPersonRule.AimInViewKey, Engine_FirstPersonCrosshair.Key, Engine_FirstPersonHitMarker.Key };
		foreach (string key in keys)
		{
			AssertThat(RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? definition)).IsTrue();
			AssertThat(definition!.Type).IsEqual(RuntimeCVarType.Bool);
			AssertThat(definition.DefaultValue).IsEqual("true");
			AssertThat(definition.OwnerTitle).IsEqual(Engine_Title.Fable2.Folder);
			AssertThat(SettingMetadata.HasExplicit(key)).IsTrue();
		}
	}
}
