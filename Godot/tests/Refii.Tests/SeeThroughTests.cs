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
    public void PackPutsEachViewsFocusAndEyeInItsOwnColumns()
    {
        Vector4 f1 = new(1f, 2f, 3f, 1.6f);
        Vector4 f2 = new(4f, 5f, 6f, 1.6f);
        Projection m = Engine_SeeThrough.Pack(f1, new Vector3(7f, 8f, 9f), f2, new Vector3(10f, 11f, 12f));
        AssertThat(m.X).IsEqual(f1);
        AssertThat(m.Y).IsEqual(new Vector4(7f, 8f, 9f, 0f));
        AssertThat(m.Z).IsEqual(f2);
        AssertThat(m.W).IsEqual(new Vector4(10f, 11f, 12f, 0f));
    }

    [TestCase]
    public void AnOffSlotPacksAsZeroWhateverItsEye()
    {
        Vector4 on = new(1f, 2f, 3f, 1.6f);
        Projection m = Engine_SeeThrough.Pack(on, new Vector3(7f, 8f, 9f), Vector4.Zero, new Vector3(10f, 11f, 12f));
        AssertThat(m.Z).IsEqual(Vector4.Zero);
        AssertThat(m.W).IsEqual(Vector4.Zero);
        Projection other = Engine_SeeThrough.Pack(Vector4.Zero, new Vector3(1f, 1f, 1f), on, new Vector3(7f, 8f, 9f));
        AssertThat(other.X).IsEqual(Vector4.Zero);
        AssertThat(other.Y).IsEqual(Vector4.Zero);
    }

    [TestCase]
    public void ASingleViewLeavesSlotTwoOff()
    {
        Vector4 f1 = Engine_SeeThrough.Compute(new Vector3(1f, 0f, 1f), true, false, Engine_SeeThrough.Radius);
        AssertThat(Engine_SeeThrough.SlotSuppressed(false, true, false)).IsFalse();
        bool slotTwoOff = Engine_SeeThrough.SlotSuppressed(false, false, false);
        AssertThat(slotTwoOff).IsTrue();
        AssertThat(Engine_SeeThrough.SlotSuppressed(true, true, false)).IsTrue();
        AssertThat(Engine_SeeThrough.SlotSuppressed(false, true, true)).IsTrue();
        Vector4 f2 = Engine_SeeThrough.Compute(null, true, slotTwoOff, Engine_SeeThrough.Radius);
        Projection m = Engine_SeeThrough.Pack(f1, new Vector3(0f, 5f, 0f), f2, default);
        AssertThat(m.X.W).IsEqual(1.6f);
        AssertThat(m.Z).IsEqual(Vector4.Zero);
        AssertThat(m.W).IsEqual(Vector4.Zero);
    }

    [TestCase]
    public void NeedsSetOnASlotSwitchingOnOrOffMovingOverOneCentimetreOrChangingRadius()
    {
        Vector4 f = new(1f, 1f, 1f, 1.6f);
        Vector3 eye = new(0f, 5f, 0f);
        Projection off = Engine_SeeThrough.Pack(Vector4.Zero, default, Vector4.Zero, default);
        Projection one = Engine_SeeThrough.Pack(f, eye, Vector4.Zero, default);
        Projection both = Engine_SeeThrough.Pack(f, eye, f, eye);
        AssertThat(Engine_SeeThrough.NeedsSet(off, off)).IsFalse();
        AssertThat(Engine_SeeThrough.NeedsSet(off, one)).IsTrue();
        AssertThat(Engine_SeeThrough.NeedsSet(one, off)).IsTrue();
        // Slot two alone switching on or off.
        AssertThat(Engine_SeeThrough.NeedsSet(one, both)).IsTrue();
        AssertThat(Engine_SeeThrough.NeedsSet(both, one)).IsTrue();
        AssertThat(Engine_SeeThrough.NeedsSet(one, Engine_SeeThrough.Pack(f with { X = 1.005f }, eye, Vector4.Zero, default))).IsFalse();
        AssertThat(Engine_SeeThrough.NeedsSet(one, Engine_SeeThrough.Pack(f with { X = 1.02f }, eye, Vector4.Zero, default))).IsTrue();
        // A radius-only change writes.
        AssertThat(Engine_SeeThrough.NeedsSet(one, Engine_SeeThrough.Pack(f with { W = 2.4f }, eye, Vector4.Zero, default))).IsTrue();
        // The camera moving writes, a hair does not.
        AssertThat(Engine_SeeThrough.NeedsSet(one, Engine_SeeThrough.Pack(f, eye + new Vector3(0.005f, 0f, 0f), Vector4.Zero, default))).IsFalse();
        AssertThat(Engine_SeeThrough.NeedsSet(one, Engine_SeeThrough.Pack(f, eye + new Vector3(0f, 0f, 0.5f), Vector4.Zero, default))).IsTrue();
        // Slot two moving writes too.
        AssertThat(Engine_SeeThrough.NeedsSet(both, Engine_SeeThrough.Pack(f, eye, f with { Z = 2f }, eye))).IsTrue();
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
