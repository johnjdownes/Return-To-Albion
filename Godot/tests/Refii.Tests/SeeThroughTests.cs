using System.Linq;
using Godot;
using GdUnit4;
using Refii.Camera;
using Refii.Entities;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>Covers the tree see-through disc (<c>camera_see_through_trees</c>) and the rig alarm's threshold.</summary>
[TestSuite]
public sealed class SeeThroughTests
{
    [TestCase]
    public void ComputeIsZeroWhenOffWithoutAHeroInFirstPersonOrWithNoRadius()
    {
        Vector3 hero = new(1f, 2f, 3f);
        AssertThat(Engine_SeeThrough.Compute(hero, false, false, 1.6f)).IsEqual(Vector4.Zero);
        AssertThat(Engine_SeeThrough.Compute(null, true, false, 1.6f)).IsEqual(Vector4.Zero);
        AssertThat(Engine_SeeThrough.Compute(hero, true, true, 1.6f)).IsEqual(Vector4.Zero);
        AssertThat(Engine_SeeThrough.Compute(hero, true, false, 0f)).IsEqual(Vector4.Zero);
        AssertThat(Engine_SeeThrough.Compute(new Vector3(float.NaN, 0f, 0f), true, false, 1.6f)).IsEqual(Vector4.Zero);
    }

    [TestCase]
    public void ComputeFocusesOneMetreAboveTheHeroWithTheRadius()
    {
        Vector4 v = Engine_SeeThrough.Compute(new Vector3(1f, 2f, 3f), true, false, Engine_SeeThrough.Radius);
        AssertThat(v.X).IsEqual(1f);
        AssertThat(v.Y).IsEqual(3f);
        AssertThat(v.Z).IsEqual(3f);
        AssertThat(v.W).IsEqual(1.6f);
    }

    [TestCase]
    public void NeedsSetOnlyOnAnOnOffChangeOrAMoveOverOneCentimetre()
    {
        Vector4 on = new(1f, 1f, 1f, 1.6f);
        AssertThat(Engine_SeeThrough.NeedsSet(Vector4.Zero, Vector4.Zero)).IsFalse();
        AssertThat(Engine_SeeThrough.NeedsSet(Vector4.Zero, on)).IsTrue();
        AssertThat(Engine_SeeThrough.NeedsSet(on, Vector4.Zero)).IsTrue();
        AssertThat(Engine_SeeThrough.NeedsSet(on, on with { X = 1.005f })).IsFalse();
        AssertThat(Engine_SeeThrough.NeedsSet(on, on with { X = 1.02f })).IsTrue();
    }

    [TestCase]
    public void NeedsEyeOnlyWhenTheCameraMovedOverOneCentimetre()
    {
        AssertThat(Engine_SeeThrough.NeedsEye(Vector3.Zero, new Vector3(0.005f, 0f, 0f))).IsFalse();
        AssertThat(Engine_SeeThrough.NeedsEye(Vector3.Zero, new Vector3(0f, 0f, 0.5f))).IsTrue();
    }

    [TestCase]
    public void TheSettingExistsOnByDefault()
    {
        RuntimeCVarDefinition? def = RuntimeCVarSet.All.FirstOrDefault(d => d.Name == Engine_SeeThrough.Key);
        AssertThat(def).IsNotNull();
        AssertThat(def!.DefaultValue).IsEqual("true");
        AssertThat(def.Type).IsEqual(RuntimeCVarType.Bool);
    }

    [TestCase]
    public void BonesOutThresholdIsFourMetresOrOneAndAHalfTimesTheRestReach()
    {
        AssertThat(Engine_EntitySkeleton.BonesOutThreshold(0.25f)).IsEqual(4f);
        AssertThat(Engine_EntitySkeleton.BonesOutThreshold(2f)).IsEqual(4f);
        AssertThat(Engine_EntitySkeleton.BonesOutThreshold(8f)).IsEqual(12f);
        AssertThat(Engine_EntitySkeleton.BonesOutThreshold(float.NaN)).IsEqual(4f);
    }
}
