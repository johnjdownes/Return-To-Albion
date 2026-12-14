using System;
using System.Threading.Tasks;
using GdUnit4;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>The off-thread model load of a 3D preview: pending, finished, failed and stale results.</summary>
[TestSuite]
public sealed class PreviewLoadTests
{
    [TestCase]
    public void NothingStartedIsIdle()
    {
        var load = new Engine_UiPreviewLoad<string>();
        AssertThat((int)load.Check(1, 0, out string? result, out Exception? error)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Idle);
        AssertThat(result).IsNull();
        AssertThat(error).IsNull();
        AssertThat(load.Matches(1, 0)).IsFalse();
    }

    [TestCase]
    public void ARunningLoadIsPendingThenReadyOnce()
    {
        var load = new Engine_UiPreviewLoad<string>();
        var source = new TaskCompletionSource<string>();
        load.Start(7, 3, source.Task);

        AssertThat(load.Matches(7, 3)).IsTrue();
        AssertThat((int)load.Check(7, 3, out _, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Pending);
        AssertThat((int)load.Check(7, 3, out _, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Pending);

        source.SetResult("mesh");
        AssertThat((int)load.Check(7, 3, out string? result, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Ready);
        AssertThat(result).IsEqual("mesh");
        // Handed out once.
        AssertThat((int)load.Check(7, 3, out _, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Idle);
        AssertThat(load.Holds).IsFalse();
    }

    [TestCase]
    public void AThrowingLoadFailsOnceWithItsException()
    {
        var load = new Engine_UiPreviewLoad<string>();
        var source = new TaskCompletionSource<string>();
        load.Start(7, 0, source.Task);
        source.SetException(new InvalidOperationException("no decode"));

        AssertThat((int)load.Check(7, 0, out string? result, out Exception? error)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Failed);
        AssertThat(result).IsNull();
        AssertThat(error!.Message).IsEqual("no decode");
        AssertThat((int)load.Check(7, 0, out _, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Idle);
    }

    [TestCase]
    public void AFinishedLoadForAnotherModelIsDropped()
    {
        var load = new Engine_UiPreviewLoad<string>();
        var source = new TaskCompletionSource<string>();
        load.Start(7, 0, source.Task);
        source.SetResult("old");

        // The panel now wants model 8: model 7's result is not handed out, and is dropped.
        AssertThat((int)load.Check(8, 0, out string? result, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Idle);
        AssertThat(result).IsNull();
        AssertThat(load.Holds).IsFalse();
        AssertThat((int)load.Check(7, 0, out _, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Idle);
    }

    [TestCase]
    public void ADifferentDyeIsADifferentLoadAndAReplacedLoadIsForgotten()
    {
        var load = new Engine_UiPreviewLoad<string>();
        var first = new TaskCompletionSource<string>();
        var second = new TaskCompletionSource<string>();
        load.Start(7, 1, first.Task);
        AssertThat(load.Matches(7, 2)).IsFalse();
        // A still-running load for another model stays held, but answers Idle for this one.
        AssertThat((int)load.Check(7, 2, out _, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Idle);
        AssertThat(load.Holds).IsTrue();

        load.Start(7, 2, second.Task);
        first.SetResult("stale");
        second.SetResult("fresh");
        AssertThat((int)load.Check(7, 2, out string? result, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Ready);
        AssertThat(result).IsEqual("fresh");
    }

    [TestCase]
    public void ClearLetsTheLoadGo()
    {
        var load = new Engine_UiPreviewLoad<string>();
        load.Start(7, 0, new TaskCompletionSource<string>().Task);
        load.Clear();
        AssertThat(load.Matches(7, 0)).IsFalse();
        AssertThat((int)load.Check(7, 0, out _, out _)).IsEqual((int)Engine_UiPreviewLoad<string>.State.Idle);
    }

    [TestCase]
    public void ACachedModelIsShownAtOnceAndOnlyAMissStartsATask()
    {
        AssertThat((int)Engine_UiPreviewLoad<string>.Decide(false, true)).IsEqual((int)Engine_UiPreviewLoad<string>.Step.UseCached);
        AssertThat((int)Engine_UiPreviewLoad<string>.Decide(false, false)).IsEqual((int)Engine_UiPreviewLoad<string>.Step.StartTask);
        // A load already held is waited on whether or not the cache has the model by now.
        AssertThat((int)Engine_UiPreviewLoad<string>.Decide(true, true)).IsEqual((int)Engine_UiPreviewLoad<string>.Step.Wait);
        AssertThat((int)Engine_UiPreviewLoad<string>.Decide(true, false)).IsEqual((int)Engine_UiPreviewLoad<string>.Step.Wait);
    }

    [TestCase]
    public void AFinishedUncollectedLoadIsSeenSoItCanBeForgotten()
    {
        var load = new Engine_UiPreviewLoad<string>();
        var source = new TaskCompletionSource<string>();
        load.Start(7, 0, source.Task);
        AssertThat(load.HoldsFinished).IsFalse();
        source.SetResult("mesh");
        AssertThat(load.HoldsFinished).IsTrue();
        load.Clear();
        AssertThat(load.HoldsFinished).IsFalse();
    }
}
