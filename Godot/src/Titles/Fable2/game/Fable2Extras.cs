using System.Collections.Generic;
using Refii.Mods;
using Refii.Text;
using Refii.Ui;
using Row = Refii.Ui.Engine_UiMenuSources.Row;

namespace Refii.Titles.Fable2;

/// <summary>
/// THE PAUSE LIST'S EXTRAS: the core's entries of the shared list (<see cref="ModWheel"/>: Photo Mode, First
/// Person, Go to Partner) and then the mods' <c>"wheel"</c> actions in load order, as rows, for the player whose
/// pause book it is. A row closes the book, and what it chose runs on the first frame that player is back in play.
/// </summary>
public static class Fable2Extras
{
	/// <summary>The rows' source name (<see cref="Engine_UiMenuSources"/>).</summary>
	public const string SourceName = "extras";

	/// <summary>The rows' verb: <c>Extras:core:&lt;sector&gt;</c> or <c>Extras:mod:&lt;action&gt;</c>.</summary>
	public const string Verb = "Extras:";

	/// <summary>A choice not run this long after the press is dropped: the book never gave way to play.</summary>
	public const long PendingMs = 5000;

	private static List<Row>? _rows;
	private static int _rowsSeat;
	private static uint _rowsCore;
	private static IReadOnlyList<ModInput.Action>? _rowsActions;
	private static string _rowsCulture = string.Empty;
	private static readonly string[] _rowsLabels = new string[ModWheel.CloseSector];

	private static string _pending = string.Empty;
	private static int _pendingSeat;
	private static long _pendingUntil;

	/// <summary>The seat (1, or 2 for local player two) the menu belonging to <paramref name="player"/> is.</summary>
	public static int SeatOf(int player, bool localCoop) => localCoop && player == 2 ? 2 : 1;

	/// <summary>The source's rows, for the player whose menu it is.</summary>
	public static IReadOnlyList<Row> Rows(string argument) =>
		RowsFor(SeatOf(Engine_UiModMenus.MenuPlayer, CoopSession.LocalCoop));

	/// <summary>
	/// The rows for <paramref name="seat"/>. The same list while nothing moved: it is asked for on every sample of
	/// the standing pause book.
	/// </summary>
	public static IReadOnlyList<Row> RowsFor(int seat) => RowsFor(seat, ModInput.All);

	/// <summary>As <see cref="RowsFor(int)"/>, with the mods' declared actions given.</summary>
	public static IReadOnlyList<Row> RowsFor(int seat, IReadOnlyList<ModInput.Action> actions)
	{
		uint core = ModWheel.CoreMask(seat);
		string culture = Engine_GameCulture.Current;
		bool same = _rows is not null && _rowsSeat == seat && _rowsCore == core && ReferenceEquals(_rowsActions, actions) &&
			_rowsCulture == culture;
		for (int sector = ModWheel.FirstSector; same && sector < ModWheel.CloseSector; ++sector)
		{
			same = ModWheel.CoreAt(seat, sector) is not { } standing || _rowsLabels[sector] == standing.LabelOf(seat);
		}

		if (same)
		{
			return _rows!;
		}

		var rows = new List<Row>();
		for (int sector = ModWheel.FirstSector; sector < ModWheel.CloseSector; ++sector)
		{
			if (ModWheel.CoreAt(seat, sector) is { } entry)
			{
				_rowsLabels[sector] = entry.LabelOf(seat);
				rows.Add(Make("core:" + sector, ModText.Game(_rowsLabels[sector])));
			}
		}

		foreach (ModInput.Action action in ModWheel.Entries(seat, actions))
		{
			rows.Add(Make("mod:" + action.Name, ModText.Game(action.Wheel)));
		}

		_rowsSeat = seat;
		_rowsCore = core;
		_rowsActions = actions;
		_rowsCulture = culture;
		return _rows = rows;
	}

	private static Row Make(string key, string label) => new(SourceName + ":" + key, label, string.Empty, 0, 0u,
		Engine_UiMenuConstants.EmptyRatingSlide, Committable: false, Command: Verb + key, HostOnly: true);

	/// <summary>Holds <paramref name="seat"/>'s choice (the verb's argument) until play is back.</summary>
	public static void Choose(string choice, int seat, long now)
	{
		_pending = choice;
		_pendingSeat = seat;
		_pendingUntil = now + PendingMs;
	}

	/// <summary>Whether a choice waits for play.</summary>
	public static bool Pending => _pending.Length != 0;

	/// <summary>
	/// Once a frame while a choice waits: runs it when <paramref name="inPlay"/>, drops it after
	/// <see cref="PendingMs"/>. True on the frame it ran.
	/// </summary>
	public static bool Follow(bool inPlay, long now)
	{
		if (_pending.Length == 0)
		{
			return false;
		}

		if (now >= _pendingUntil)
		{
			_pending = string.Empty;
			return false;
		}

		if (!inPlay)
		{
			return false;
		}

		string choice = _pending;
		_pending = string.Empty;
		return Run(choice, _pendingSeat);
	}

	/// <summary>
	/// Runs <paramref name="choice"/> for <paramref name="seat"/> as the entry itself does. False when the entry
	/// is no longer offered.
	/// </summary>
	private static bool Run(string choice, int seat)
	{
		if (choice.StartsWith("core:", System.StringComparison.Ordinal) &&
			int.TryParse(choice.Substring(5), out int sector) && ModWheel.CoreAt(seat, sector) is { } core)
		{
			Say(core.LabelOf(seat), seat);
			if (core.ChooseFor is { } chooseFor)
			{
				chooseFor(seat);
			}
			else
			{
				core.Choose();
			}

			return true;
		}

		if (choice.StartsWith("mod:", System.StringComparison.Ordinal))
		{
			foreach (ModInput.Action action in ModWheel.Entries(seat))
			{
				if (action.Name == choice[4..])
				{
					Say(action.Wheel, seat);
					ModInput.Fire(action, seat);
					return true;
				}
			}
		}

		return false;
	}

	private static void Say(string label, int seat) => Said?.Invoke($"[extras] {label} for player {ModInput.PadPlayer(seat)}");

	/// <summary>The log the host gives the choices (<c>GD.Print</c> in the game, nothing in tests).</summary>
	public static System.Action<string>? Said { get; set; }

	/// <summary>Forgets the cached rows and any waiting choice.</summary>
	public static void Reset()
	{
		_pending = string.Empty;
		_rows = null;
		_rowsActions = null;
	}
}
