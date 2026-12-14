using System.Threading;

namespace Refii.Titles.Fable2.PubGames;

/// <summary>
/// How many pub-game stage loads are running on workers. A worker building a board's shapes holds
/// the game's lock while it waits for the main thread to pump texture uploads, so the main thread
/// must not take that lock (the low-memory board release does) while one is in flight.
/// </summary>
public sealed class PubGameLoadCounter
{
    private int _inFlight;

    /// <summary>The counter every real load uses.</summary>
    public static PubGameLoadCounter Shared { get; } = new();

    /// <summary>Loads started and not yet finished (finished means done, null or threw).</summary>
    public int InFlight => Volatile.Read(ref _inFlight);

    /// <summary>A load is about to start.</summary>
    public void Started() => Interlocked.Increment(ref _inFlight);

    /// <summary>A load finished, however it ended.</summary>
    public void Finished() => Interlocked.Decrement(ref _inFlight);

    /// <summary>
    /// Whether the board release must wait a frame: it takes locks a running load may hold while it
    /// waits on the main thread, so it never runs while one is in flight.
    /// </summary>
    public static bool ShouldDeferRelease(int inFlight) => inFlight > 0;
}
