using System;
using System.Threading;
using GdUnit4;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using Refii.Titles.Fable2.PubGames;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>The state machine that lets a pub game's stage load on a worker while the guest waits.</summary>
[TestSuite]
public sealed class PubGameAsyncLoadTests
{
    private static void WaitUntilDone<T>(PubGameAsyncLoad<T> load) where T : class
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (load.Poll(out _, out _) == PubGameAsyncLoad<T>.State.Pending && clock.ElapsedMilliseconds < 10000)
        {
            Thread.Sleep(1);
        }
    }

    [TestCase]
    public void WorkThatHasNotFinishedIsPendingThenReady()
    {
        using var release = new ManualResetEventSlim(false);
        var load = PubGameAsyncLoad<string>.Run(() =>
        {
            release.Wait(10000);
            return "stage";
        });

        AssertThat(load.Poll(out string? early, out string earlyError)).IsEqual(PubGameAsyncLoad<string>.State.Pending);
        AssertThat(early).IsNull();
        AssertThat(earlyError).IsEqual(string.Empty);
        AssertThat(load.WorkerMilliseconds).IsEqual(0.0);

        release.Set();
        WaitUntilDone(load);
        AssertThat(load.Poll(out string? result, out string error)).IsEqual(PubGameAsyncLoad<string>.State.Ready);
        AssertThat(result).IsEqual("stage");
        AssertThat(error).IsEqual(string.Empty);
        // Asking again answers the same.
        AssertThat(load.Poll(out string? again, out _)).IsEqual(PubGameAsyncLoad<string>.State.Ready);
        AssertThat(again).IsEqual("stage");
    }

    [TestCase]
    public void WorkThatProducesNothingFails()
    {
        var load = PubGameAsyncLoad<string>.Run(() => null);
        WaitUntilDone(load);
        AssertThat(load.Poll(out string? result, out string error)).IsEqual(PubGameAsyncLoad<string>.State.Failed);
        AssertThat(result).IsNull();
        AssertThat(error.Length != 0).IsTrue();
    }

    [TestCase]
    public void WorkThatThrowsFailsWithTheMessage()
    {
        var load = PubGameAsyncLoad<string>.Run(() => throw new InvalidOperationException("the bank is gone"));
        WaitUntilDone(load);
        AssertThat(load.Poll(out string? result, out string error)).IsEqual(PubGameAsyncLoad<string>.State.Failed);
        AssertThat(result).IsNull();
        AssertThat(error).IsEqual("the bank is gone");
    }

    [TestCase]
    public void AFreedHostHandsTheLateResultToTheDisposer()
    {
        using var release = new ManualResetEventSlim(false);
        using var disposed = new ManualResetEventSlim(false);
        string? seen = null;
        var load = PubGameAsyncLoad<string>.Run(() =>
        {
            release.Wait(10000);
            return "late stage";
        });

        load.Discard(result =>
        {
            seen = result;
            disposed.Set();
        });
        AssertThat(seen).IsNull();

        release.Set();
        AssertThat(disposed.Wait(10000)).IsTrue();
        AssertThat(seen).IsEqual("late stage");
    }

    [TestCase]
    public void TheInFlightCountRisesWhileRunningAndFallsBackOnAnyEnding()
    {
        var counter = new PubGameLoadCounter();
        using var release = new ManualResetEventSlim(false);
        var ok = PubGameAsyncLoad<string>.Run(() =>
        {
            release.Wait(10000);
            return "stage";
        }, counter);
        var nothing = PubGameAsyncLoad<string>.Run(() =>
        {
            release.Wait(10000);
            return null;
        }, counter);
        var throws = PubGameAsyncLoad<string>.Run(() =>
        {
            release.Wait(10000);
            throw new InvalidOperationException("gone");
        }, counter);
        AssertThat(counter.InFlight).IsEqual(3);

        release.Set();
        WaitUntilDone(ok);
        WaitUntilDone(nothing);
        WaitUntilDone(throws);
        AssertThat(counter.InFlight).IsEqual(0);
    }

    [TestCase]
    public void TheBoardReleaseWaitsWhileAnyLoadIsInFlight()
    {
        AssertThat(PubGameLoadCounter.ShouldDeferRelease(0)).IsFalse();
        AssertThat(PubGameLoadCounter.ShouldDeferRelease(1)).IsTrue();
        AssertThat(PubGameLoadCounter.ShouldDeferRelease(3)).IsTrue();
    }

    [TestCase]
    public void AnEndFromTheGuestDuringTheLoadIsDeliveredOnceWhenTheGameIsThere()
    {
        var request = new PubGameEndRequest();
        AssertThat(request.TakeWhenReady(true)).IsFalse();

        request.Remember();
        AssertThat(request.TakeWhenReady(false)).IsFalse();
        AssertThat(request.TakeWhenReady(false)).IsFalse();
        AssertThat(request.TakeWhenReady(true)).IsTrue();
        AssertThat(request.TakeWhenReady(true)).IsFalse();

        request.Remember();
        request.Clear();
        AssertThat(request.TakeWhenReady(true)).IsFalse();
    }

    private sealed class FakeSession : Refii.Titles.Fable2.PubGames.Framework.IPubGameSession
    {
        public bool IsFinished => false;
        public bool ReloadRequested => false;
        public bool TutorialRequested => false;
        public Refii.Titles.Fable2.PubGames.Framework.PubGame? Game => null;
        public bool Failed { get; set; }
        public bool IsReady { get; set; }
    }

    [TestCase]
    public void AnEndWaitsForAReadySessionAndAFailedStartForgetsIt()
    {
        var session = new FakeSession();
        var request = new PubGameEndRequest();
        request.Remember();
        AssertThat(request.TakeFor(session)).IsFalse();
        AssertThat(request.TakeFor(null)).IsFalse();

        session.IsReady = true;
        AssertThat(request.TakeFor(session)).IsTrue();
        AssertThat(request.TakeFor(session)).IsFalse();

        var failing = new FakeSession { IsReady = true, Failed = true };
        request.Remember();
        AssertThat(request.TakeFor(failing)).IsFalse();
        failing.Failed = false;
        AssertThat(request.TakeFor(failing)).IsFalse();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DiscardAndFinish(Func<string?> work, Action<string> dispose)
    {
        using var release = new ManualResetEventSlim(false);
        var load = PubGameAsyncLoad<string>.Run(() =>
        {
            release.Wait(10000);
            return work();
        });
        load.Discard(dispose);
        release.Set();
        // Not Poll: it reads the task's exception, which would mark it observed whatever Discard does.
        AssertThat(SpinWait.SpinUntil(() => load.WorkerMilliseconds > 0.0, 10000)).IsTrue();
    }

    [TestCase]
    public void ADiscardedLoadLeavesNoExceptionUnobserved()
    {
        int unobserved = 0;
        void Seen(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            if (e.Exception.GetBaseException().Message.StartsWith("discarded load test", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref unobserved);
            }
        }

        TaskScheduler.UnobservedTaskException += Seen;
        try
        {
            using var threw = new ManualResetEventSlim(false);
            DiscardAndFinish(() => throw new InvalidOperationException("discarded load test: work"), _ => { });
            DiscardAndFinish(() => "stage", _ =>
            {
                threw.Set();
                throw new InvalidOperationException("discarded load test: dispose");
            });
            AssertThat(threw.Wait(10000)).IsTrue();
            for (int i = 0; i < 5; ++i)
            {
                Thread.Sleep(20);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            AssertThat(unobserved).IsEqual(0);
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= Seen;
        }
    }
}
