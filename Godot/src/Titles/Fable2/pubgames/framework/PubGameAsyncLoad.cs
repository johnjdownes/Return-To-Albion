using System;
using System.Threading.Tasks;

namespace Refii.Titles.Fable2.PubGames;

/// <summary>
/// One piece of a pub game's start that runs on a worker thread while the guest waits in its own
/// loading screen: started once, asked after every frame, finished on the main thread when it is
/// done. Plain .NET (no Godot objects), so its state machine is testable on its own.
/// </summary>
/// <typeparam name="T">What the work produces; null counts as a failure.</typeparam>
public sealed class PubGameAsyncLoad<T> where T : class
{
    /// <summary>Where the work stands.</summary>
    public enum State
    {
        /// <summary>Still running.</summary>
        Pending,

        /// <summary>Finished with a result.</summary>
        Ready,

        /// <summary>Finished with nothing, or threw.</summary>
        Failed,
    }

    private readonly Task<T?> _task;
    private long _workerTicks;

    private PubGameAsyncLoad(Func<T?> work, PubGameLoadCounter counter)
    {
        counter.Started();
        try
        {
            _task = Task.Run(() =>
            {
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    return work();
                }
                finally
                {
                    _workerTicks = System.Diagnostics.Stopwatch.GetTimestamp() - started;
                    counter.Finished();
                }
            });
        }
        catch
        {
            counter.Finished();
            throw;
        }
    }

    /// <summary>Starts <paramref name="work"/> on a worker thread, counted in <see cref="PubGameLoadCounter.Shared"/>.</summary>
    public static PubGameAsyncLoad<T> Run(Func<T?> work) => new(work, PubGameLoadCounter.Shared);

    /// <summary>Starts <paramref name="work"/> on a worker thread, counted in <paramref name="counter"/>.</summary>
    public static PubGameAsyncLoad<T> Run(Func<T?> work, PubGameLoadCounter counter) => new(work, counter);

    /// <summary>How long the work took on its worker, in milliseconds; 0 until it is done.</summary>
    public double WorkerMilliseconds =>
        _task.IsCompleted ? _workerTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency : 0.0;

    /// <summary>
    /// Where the work stands. <see cref="State.Ready"/> hands out the result; <see cref="State.Failed"/>
    /// says why (an exception's message, or that the work produced nothing). Asking again after
    /// either answers the same.
    /// </summary>
    public State Poll(out T? result, out string error)
    {
        result = null;
        error = string.Empty;
        if (!_task.IsCompleted)
        {
            return State.Pending;
        }

        if (_task.IsFaulted)
        {
            error = _task.Exception?.GetBaseException().Message ?? "the load threw";
            return State.Failed;
        }

        if (_task.IsCanceled)
        {
            error = "the load was cancelled";
            return State.Failed;
        }

        result = _task.Result;
        if (result is null)
        {
            error = "the load produced nothing";
            return State.Failed;
        }

        return State.Ready;
    }

    /// <summary>
    /// For a host that is freed while the work runs: hands the result, when it arrives, to
    /// <paramref name="dispose"/> instead of leaving it to leak. Runs at once when it is done already.
    /// </summary>
    public void Discard(Action<T> dispose) =>
        _task.ContinueWith(
            done =>
            {
                // Read, so a discarded load that threw is not left unobserved.
                _ = done.Exception;
                if (done.Status == TaskStatus.RanToCompletion && done.Result is { } result)
                {
                    try
                    {
                        dispose(result);
                    }
                    catch (Exception)
                    {
                        // The host is gone and nothing awaits this: it must not be left unobserved either.
                    }
                }
            },
            TaskScheduler.Default);
}
