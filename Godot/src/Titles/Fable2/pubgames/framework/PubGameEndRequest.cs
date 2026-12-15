using Refii.Titles.Fable2.PubGames.Framework;

namespace Refii.Titles.Fable2.PubGames;

/// <summary>
/// An EndGame the guest sent while the board's game did not exist yet (the stage still loads):
/// remembered, then delivered once when the board is ready.
/// </summary>
public sealed class PubGameEndRequest
{
    private bool _pending;

    /// <summary>The guest asked to end the game.</summary>
    public void Remember() => _pending = true;

    /// <summary>Forgets a request left over from another session.</summary>
    public void Clear() => _pending = false;

    /// <summary>True exactly once after <see cref="Remember"/>, on the first call with a game ready.</summary>
    public bool TakeWhenReady(bool gameReady)
    {
        if (!_pending || !gameReady)
        {
            return false;
        }

        _pending = false;
        return true;
    }

    /// <summary>
    /// True exactly once when the session is fully loaded and has not failed. A failed session
    /// forgets the request: it takes the failure path instead.
    /// </summary>
    public bool TakeFor(IPubGameSession? session)
    {
        if (session is { Failed: true })
        {
            Clear();
            return false;
        }

        return TakeWhenReady(session is { IsReady: true, Failed: false });
    }
}
