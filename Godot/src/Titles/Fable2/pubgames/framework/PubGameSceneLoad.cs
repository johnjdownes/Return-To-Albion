using Godot;

namespace Refii.Titles.Fable2.PubGames;

/// <summary>
/// A pub game's stage loading off the main thread, shared by the three hosts. The guest waits in
/// its own loading screen (state 3) until the host answers, so the host takes the time it needs:
/// <see cref="Begin"/> mounts and starts the worker, the host's <c>_Process</c> asks
/// <see cref="Poll"/> each frame, and the rest of its start runs when the stage is in.
/// </summary>
public sealed class PubGameSceneLoad
{
    private readonly PubGameAsyncLoad<Node2D> _load;
    private readonly string _game;
    private readonly double _mountedMilliseconds;

    private PubGameSceneLoad(string game, double mounted, PubGameAsyncLoad<Node2D> load)
    {
        _game = game;
        _mountedMilliseconds = mounted;
        _load = load;
    }

    /// <summary>
    /// Mounts the pub games' files and the SWF loaders, which stay on the main thread, then reads or
    /// builds the stage on a worker (<see cref="SwfSceneUi.LoadStage"/>).
    /// </summary>
    public static PubGameSceneLoad Begin(string game, string root)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        if (Refii.Assets.Engine_GameAssets.Instance is not { IsMounted: true })
        {
            string pubGames = PubGamesCatalog.ResolveRoot(root);
            Refii.Bnk.BnkFileSystem.Mount(pubGames.Length != 0 ? pubGames : root);
            Engine_SwfAssets.EnsureLoaders();
        }

        double mounted = clock.Elapsed.TotalMilliseconds;
        return new PubGameSceneLoad(game, mounted, PubGameAsyncLoad<Node2D>.Run(() => SwfSceneUi.LoadStage(game)));
    }

    /// <summary>
    /// Pending while the worker runs. When it is done: the stage wrapped and put under
    /// <paramref name="view"/> (the main thread's part), and Ready with it; or Failed.
    /// </summary>
    public PubGameAsyncLoad<Node2D>.State Poll(Node view, out SwfSceneUi? scene)
    {
        scene = null;
        PubGameAsyncLoad<Node2D>.State state = _load.Poll(out Node2D? node, out string error);
        if (state == PubGameAsyncLoad<Node2D>.State.Pending)
        {
            return state;
        }

        if (state == PubGameAsyncLoad<Node2D>.State.Failed)
        {
            GD.PushWarning($"[pubgame] {_game}: the scene ui did not load ({error})");
            return state;
        }

        var clock = System.Diagnostics.Stopwatch.StartNew();
        scene = SwfSceneUi.FromNode(_game, node!);
        double wrapped = clock.Elapsed.TotalMilliseconds;
        view.AddChild(scene.Node);
        GD.Print(
            $"[pubgame] scene ui: mount {_mountedMilliseconds:0} ms, load+instantiate {_load.WorkerMilliseconds:0} ms on a worker, " +
            $"wrap {wrapped:0} ms, in tree {clock.Elapsed.TotalMilliseconds - wrapped:0} ms (main thread)");
        return state;
    }

    /// <summary>The host is being freed while the worker may still run: its stage is freed when it arrives.</summary>
    public void Discard(int what)
    {
        if (what == GodotObject.NotificationPredelete)
        {
            _load.Discard(node => Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(node))
                {
                    node.Free();
                }
            }).CallDeferred());
        }
    }
}
