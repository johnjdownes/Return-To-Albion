namespace Refii.Tests;

using GdUnit4;
using Refii.Game;
using Refii.Host;
using static GdUnit4.Assertions;

/// <summary>
/// The pure decisions behind distant characters gliding: which views want a rig posed and what a
/// changed stated range asks of the live node. The native entity-distance-scale bridge is covered
/// by the C++ runtime test; the guest-side distance compares do not read it yet.
/// </summary>
[TestSuite]
public sealed class EntityPoseReachTests
{
    [TestCase]
    public void ViewReachesPose_IsDistanceOnly_AndInfiniteReachAlwaysReaches()
    {
        AssertThat(EntityPoseDecisions.ViewReachesPose(20f * 20f, 25f)).IsTrue();
        AssertThat(EntityPoseDecisions.ViewReachesPose(30f * 30f, 25f)).IsFalse();
        AssertThat(EntityPoseDecisions.ViewReachesPose(1e12f, float.PositiveInfinity)).IsTrue();
    }

    [TestCase]
    public void DrawRangeAction_FollowsRangeBitNodeRigAndRange()
    {
        byte range = (byte)HostBridge.EntityChangeMask.Range;
        AssertThat(EntityPoseDecisions.DrawRangeActionFor(false, range, true, true, false) == DrawRangeAction.Apply).IsTrue();
        AssertThat(EntityPoseDecisions.DrawRangeActionFor(false, range, true, true, true) == DrawRangeAction.Restamp).IsTrue();
        AssertThat(EntityPoseDecisions.DrawRangeActionFor(false, range, false, true, false) == DrawRangeAction.Clear).IsTrue();
        AssertThat(EntityPoseDecisions.DrawRangeActionFor(true, range, true, true, false) == DrawRangeAction.None).IsTrue();
        AssertThat(EntityPoseDecisions.DrawRangeActionFor(false, 0, true, true, false) == DrawRangeAction.None).IsTrue();
        AssertThat(EntityPoseDecisions.DrawRangeActionFor(false, range, true, false, false) == DrawRangeAction.None).IsTrue();
    }

    [TestCase]
    public void PoseDecisions_HaveNoZoneChecks_AndRangeBranchPushesToNode()
    {
        string src = RepoSourceHelper.ReadGodotFile("src/game/GameEntities.cs");
        string views = Between(src, "private int ViewsReaching(", "/// <summary>The squared distance from");
        AssertThat(views).Contains("EntityPoseDecisions.ViewReachesPose");
        AssertThat(views.Contains("Zone")).IsFalse();
        AssertThat(views.Contains("Occluded")).IsFalse();
        string posed = Between(src, "private bool PosedThisTick(", "public static float PoseFullRateRadius");
        AssertThat(posed.Contains("IsBuildingOccluded")).IsFalse();
        AssertThat(src.Contains("IsBuildingOccluded(")).IsFalse();

        string branch = Between(src, "EntityPoseDecisions.DrawRangeActionFor(", "if (modelChanged ||");
        AssertThat(branch).Contains("StateDrawRange(rec, rangedNode)");
        AssertThat(branch).Contains("Engine_PropDrawRange.Apply(rangedNode)");
        AssertThat(branch).Contains("Engine_ShadowProxy.Sync(rangedNode)");
    }

    private static string Between(string text, string start, string end)
    {
        int a = text.IndexOf(start, System.StringComparison.Ordinal);
        AssertThat(a >= 0).IsTrue();
        int b = text.IndexOf(end, a, System.StringComparison.Ordinal);
        AssertThat(b > a).IsTrue();
        return text.Substring(a, b - a);
    }
}
