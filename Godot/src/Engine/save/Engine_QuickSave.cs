namespace Refii.Save;

/// <summary>
/// What a title's quicksave needs from the running game (AAA-35): the shell's mod host surface
/// (<c>RefiiHost</c>) in the game, a fake in the tests.
/// </summary>
public interface IQuickSaveHost
{
	/// <summary>Player one is in play: a level stands, no full cutscene, no loading screen.</summary>
	bool InPlay { get; }

	/// <summary>Co-op is on (any mode but 0): a quicksave is player one's alone.</summary>
	bool InCoop { get; }

	/// <summary>A cutscene of any kind is playing for player one.</summary>
	bool InCutscene { get; }

	/// <summary>When the current save's quicksave was taken, unix seconds; 0 when there is none.</summary>
	long SnapshotTime(string key);

	/// <summary>Asks the game whether player one may save now; false when the question was not posted.</summary>
	bool AskCanSave();

	/// <summary>Saves the game as the game's own saves do, for player one.</summary>
	void SaveGame();

	/// <summary>Copies the save the game just wrote to the quicksave; false when the copy failed.</summary>
	bool TakeSnapshot(string key);

	/// <summary>Loads the quicksave into the running game; false when the load was not started.</summary>
	bool LoadSnapshot(string key);

	/// <summary>Shows the player the line under <paramref name="wordKey"/> (Engine_OwnWords), <c>{0}</c> filled.</summary>
	void Notice(string wordKey, string? argument = null);
}

/// <summary>
/// THE QUICKSAVE AND THE QUICKLOAD (AAA-35), as one small state machine every title's node drives:
/// the quicksave key asks the game whether it may save, saves through the game's own save, then
/// copies the written save to the quicksave beside it (never in the Load list); the quickload key
/// loads that copy back through the game's own reload, and says so once the level stands.
/// </summary>
/// <remarks>
/// One thing at a time: a press while a question, a save or a load is under way does nothing, so a
/// held or doubled key never saves twice. In play only, alone only (a quicksave is player one's
/// save, and a load in co-op would leave the partner behind), and never a load in a cutscene. A
/// question the game never answers stops waiting after <see cref="AnswerTimeoutSeconds"/>, and a
/// new level ends a question or a save in flight, so the keys can never stay dead.
/// </remarks>
public sealed class Engine_QuickSave
{
	/// <summary>
	/// The quicksave's snapshot name: the bundled quicksave mod's own, so a quicksave the mod took
	/// still loads after the mod is retired.
	/// </summary>
	public const string SnapshotKey = "quicksave.quick";

	/// <summary>How long a can-save question may go unanswered before the keys work again.</summary>
	public const double AnswerTimeoutSeconds = 10;

	/// <summary>How long a save may go unwritten before the keys work again.</summary>
	public const double SaveTimeoutSeconds = 60;

	/// <summary>How long a quickload may wait for a level before the keys work again.</summary>
	public const double LoadTimeoutSeconds = 60;

	public enum Phase
	{
		Idle,

		/// <summary>The game was asked whether it may save; its answer is not in.</summary>
		Asking,

		/// <summary>The game is saving; its save_written is not in.</summary>
		Saving,

		/// <summary>A quickload's level is not up yet.</summary>
		Loading,
	}

	private readonly IQuickSaveHost _host;
	private double _since;

	/// <summary>A quickload was started and neither its level nor its failure has arrived; a newer save or load clears it.</summary>
	private bool _loadAwaited;

	public Engine_QuickSave(IQuickSaveHost host) => _host = host;

	public Phase State { get; private set; } = Phase.Idle;

	/// <summary>The quicksave key went down at <paramref name="now"/> seconds.</summary>
	public void PressSave(double now)
	{
		if (State != Phase.Idle || !_host.InPlay)
		{
			return;
		}

		if (_host.InCoop)
		{
			_host.Notice("REFII_QUICKSAVE_SAVE_ALONE_ONLY");
			return;
		}

		if (_host.AskCanSave())
		{
			State = Phase.Asking;
			_since = now;
			_loadAwaited = false;
		}
		else
		{
			_host.Notice("REFII_QUICKSAVE_CANT_SAVE_NOW");
		}
	}

	/// <summary>The game answered the can-save question.</summary>
	public void Answered(bool able, double now)
	{
		if (State != Phase.Asking)
		{
			return;
		}

		if (!able)
		{
			State = Phase.Idle;
			_host.Notice("REFII_QUICKSAVE_CANT_SAVE_NOW");
			return;
		}

		State = Phase.Saving;
		_since = now;
		_host.SaveGame();
	}

	/// <summary>The game wrote a save package for <paramref name="player"/>, or failed to (<paramref name="ok"/>).</summary>
	public void Written(int player, bool ok)
	{
		if (State != Phase.Saving || player != 1)
		{
			return;
		}

		State = Phase.Idle;
		if (!ok)
		{
			_host.Notice("REFII_QUICKSAVE_GAME_NOT_SAVED");
		}
		else
		{
			_host.Notice(_host.TakeSnapshot(SnapshotKey) ? "REFII_QUICKSAVE_SAVED" : "REFII_QUICKSAVE_NOT_KEPT");
		}
	}

	/// <summary>A copy that was queued under <paramref name="key"/> failed after all.</summary>
	public void CopyFailed(string key)
	{
		if (key == SnapshotKey)
		{
			_host.Notice("REFII_QUICKSAVE_NOT_KEPT");
		}
	}

	/// <summary>
	/// A quickload that was waiting for its copy could not start: said even after the wait for its level timed
	/// out, unless a newer save or load has started since.
	/// </summary>
	public void LoadFailed(string key)
	{
		if (key != SnapshotKey || !_loadAwaited)
		{
			return;
		}

		_loadAwaited = false;
		if (State == Phase.Loading)
		{
			State = Phase.Idle;
		}

		_host.Notice("REFII_QUICKSAVE_LOAD_FAILED");
	}

	/// <summary>The quickload key went down.</summary>
	public void PressLoad() => PressLoad(double.NaN);

	/// <summary>The quickload key went down at <paramref name="now"/> seconds.</summary>
	public void PressLoad(double now)
	{
		if (State != Phase.Idle || !_host.InPlay)
		{
			return;
		}

		if (_host.InCoop)
		{
			_host.Notice("REFII_QUICKSAVE_LOAD_ALONE_ONLY");
			return;
		}

		if (_host.SnapshotTime(SnapshotKey) == 0)
		{
			_host.Notice("REFII_QUICKSAVE_NONE_YET");
			return;
		}

		if (_host.InCutscene)
		{
			_host.Notice("REFII_QUICKSAVE_CANT_LOAD_NOW");
			return;
		}

		if (_host.LoadSnapshot(SnapshotKey))
		{
			State = Phase.Loading;
			_since = now;
			_loadAwaited = true;
		}
		else
		{
			_host.Notice("REFII_QUICKSAVE_LOAD_FAILED");
		}
	}

	/// <summary>
	/// A level stood: nothing asked before it is still coming; a quickload says when its save was
	/// taken (<paramref name="clock"/> turns unix seconds into the player's local time).
	/// </summary>
	public void LevelLoaded(System.Func<long, string> clock)
	{
		Phase was = State;
		State = Phase.Idle;
		_loadAwaited = false;
		if (was == Phase.Loading)
		{
			_host.Notice("REFII_QUICKSAVE_LOADED", clock(_host.SnapshotTime(SnapshotKey)));
		}
	}

	/// <summary>Once a frame: a question, save, or load that never finished lets the keys go.</summary>
	public void Tick(double now)
	{
		if (State == Phase.Loading && double.IsNaN(_since))
		{
			_since = now;
			return;
		}

		if ((State == Phase.Asking && now - _since > AnswerTimeoutSeconds) ||
			(State == Phase.Saving && now - _since > SaveTimeoutSeconds) ||
			(State == Phase.Loading && now - _since > LoadTimeoutSeconds))
		{
			State = Phase.Idle;
		}
	}

	/// <summary>Unix seconds as the local hour and minute (<c>HH:mm</c>).</summary>
	public static string Clock(long unixSeconds) =>
		System.DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToLocalTime()
			.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}
