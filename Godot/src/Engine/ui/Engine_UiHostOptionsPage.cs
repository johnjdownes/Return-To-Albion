using System;
using System.Collections.Generic;

namespace Refii.Ui;

/// <summary>
/// A HOST OPTIONS PAGE: value rows the host owns, drawn by the options template
/// (<see cref="Engine_UiOptionsPageView"/>) like every other options page. One kind for every
/// such page — the dynamic sky's switches, a mod's settings — so the cursor, the left/right
/// stepping, the captions and the commit are written once and every page gets them.
/// </summary>
/// <remarks>
/// <para>The page opens through the title's options cursor like a guest category page, so the
/// same pending index per row and the same commit/cancel drive it; only the guest is not told,
/// because it has no page behind this one. <see cref="Model"/> is what the template draws.</para>
/// <para>A row is a PICKBOX: an index over <see cref="Choices"/> captions, stepped by left and
/// right by the title's options driver, which decides whether a row wraps. A numeric range is a pickbox
/// too: index <c>i</c> stands for <c>min + i·step</c>, which is what the shipped breadcrumb
/// size row is.</para>
/// <para>A page is reached by a menu row's <see cref="Engine_UiMenuEntry.Command"/>; the
/// registry maps the command's prefix to the page it opens (<see cref="Register"/>), and the
/// same lookup gives the list level its preview of a highlighted row's page.</para>
/// </remarks>
public abstract class Engine_UiHostOptionsPage
{
	/// <summary>The identity the options cursor's page carries while this page is open.</summary>
	public abstract string Name { get; }

	/// <summary>The heading, before the window position is appended.</summary>
	public abstract string Title { get; }

	/// <summary>How many rows the page has.</summary>
	public abstract int Count { get; }

	/// <summary>A row's label.</summary>
	public abstract string RowTitle(int row);

	/// <summary>A title-only row: no value, no arrows, the cursor passes over it.</summary>
	public virtual bool IsHeader(int row) => false;

	/// <summary>
	/// The nearest row that is not a header from <paramref name="row"/> in <paramref name="direction"/>
	/// (-1 up, +1 down), within the page; <paramref name="row"/> when there is none that way.
	/// </summary>
	public static int NextRow(int row, int direction, int count, Func<int, bool> isHeader)
	{
		if (direction == 0)
		{
			return row;
		}

		for (int next = row + direction; next >= 0 && next < count; next += direction)
		{
			if (!isHeader(next))
			{
				return next;
			}
		}

		return row;
	}

	/// <summary>The first row that is not a header; 0 when there is none.</summary>
	public static int FirstRow(int count, Func<int, bool> isHeader)
	{
		for (int row = 0; row < count; ++row)
		{
			if (!isHeader(row))
			{
				return row;
			}
		}

		return 0;
	}

	/// <summary>How many positions a row's index can take.</summary>
	public abstract int Choices(int row);

	/// <summary>The caption a row shows at an index.</summary>
	public abstract string Caption(int row, int index);

	/// <summary>
	/// The caption where the page's commit is the button named <paramref name="commitButton"/>: a
	/// caption that names the commit button (a reset row's) says that one.
	/// </summary>
	public virtual string Caption(int row, int index, string commitButton) => Caption(row, index);

	/// <summary>
	/// What <paramref name="row"/> does, in the language in force: one or two short sentences saying what
	/// changes in the game and what each choice costs. Empty for a row that needs none.
	/// </summary>
	public virtual string Description(int row) => string.Empty;

	/// <summary>Every row's index as the committed values put it — the page's seed on entry and its preview at the list level.</summary>
	public abstract int[] Read();

	/// <summary>A row's index moved by left or right. A page that applies as it goes does it here.</summary>
	public virtual void Changed(int row, int index)
	{
	}

	/// <summary>
	/// The page's reconciled index for <paramref name="row"/> after a sibling row's <see cref="Changed"/>
	/// rebuilt its choices; by default clamps <paramref name="current"/> into <c>0..Choices(row)-1</c>
	/// (preserving an unstated <c>-1</c>).
	/// </summary>
	public virtual int ReconcileIndex(int row, int current) =>
		current < 0 ? current : Math.Clamp(current, 0, Math.Max(0, Choices(row) - 1));

	/// <summary>A on the page; false keeps the page open. <paramref name="index"/> is each row's pending index.</summary>
	public virtual bool Commit(Func<int, int> index) => true;

	/// <summary>
	/// Whether A (Enter, a click) acts on the cursor ROW (<see cref="Accepted"/>) — a rebind row
	/// arms its capture, an opener opens its page — so the page's commit is another button of the
	/// driver's. False: A is the commit. A capability of the page; a driver opts in by reading it.
	/// </summary>
	public virtual bool RowsTakeAccept => false;

	/// <summary>Whether the page has values to commit; false for a page of openers.</summary>
	public virtual bool Commits => true;

	/// <summary>
	/// A on <paramref name="row"/> standing at <paramref name="index"/>: the index the row goes
	/// to. The driver stores it and calls <see cref="Changed"/>, which is where a capture arms. A
	/// row that opens another page does it here and answers <paramref name="index"/>.
	/// </summary>
	public virtual int Accepted(int row, int index) => index;

	/// <summary>The page open now, or null while the list level or a guest page is up.</summary>
	public static Engine_UiHostOptionsPage? Current { get; internal set; }

	public static bool Open => Current is not null;

	/// <summary>
	/// The page as the options template draws it: <paramref name="index"/> each row's index,
	/// <paramref name="open"/> whether the page has the input or is the list level's preview,
	/// <paramref name="cursor"/> the row the cursor is on. The game's options screen and the Mod
	/// Studio's preview both draw this.
	/// </summary>
	public Engine_UiOptionsPageModel Model(Func<int, int> index, bool open, int cursor) => new()
	{
		Page = Name,
		Heading = Title,
		Count = Count,
		Row = row => IsHeader(row)
			? Engine_UiOptionsRow.Header(RowTitle(row))
			: Engine_UiOptionsRow.Pick(RowTitle(row), Caption(row, index(row))),
		Cursor = open ? cursor : 0,
		Open = open,
		Description = open ? Description(cursor) : string.Empty,
	};

	/// <summary>The page at its committed indices — the list level's preview of a highlighted row's page.</summary>
	public Engine_UiOptionsPageModel Preview()
	{
		int[] committed = Read();
		return Model(row => row < committed.Length ? committed[row] : 0, open: false, cursor: 0);
	}

	// ---------------------------------------------------------------------------------------
	// THE REGISTRY: a row's command names the page it opens.
	// ---------------------------------------------------------------------------------------

	private static readonly Dictionary<string, Func<string, Engine_UiHostOptionsPage?>> Openers =
		new(StringComparer.Ordinal);

	/// <summary>
	/// Adds a page family: a command starting with <paramref name="commandPrefix"/> resolves
	/// through <paramref name="resolve"/>, handed the rest of the command.
	/// </summary>
	public static void Register(string commandPrefix, Func<string, Engine_UiHostOptionsPage?> resolve) =>
		Openers[commandPrefix] = resolve;

	/// <summary>The page a command opens, or null when no family claims it.</summary>
	public static Engine_UiHostOptionsPage? For(string? command)
	{
		if (string.IsNullOrEmpty(command))
		{
			return null;
		}

		return Longest(Openers, command) is { } match ? match.Resolve(command[match.Prefix.Length..]) : null;
	}

	/// <summary>
	/// The family whose prefix is the longest one <paramref name="command"/> starts with, or null. The longest,
	/// not the first registered: <c>options:controller</c> is registered before <c>options:controller-sticks</c>,
	/// and the first match would open the Controller page for the sticks page's command.
	/// </summary>
	internal static (string Prefix, Func<string, Engine_UiHostOptionsPage?> Resolve)? Longest(
		IEnumerable<KeyValuePair<string, Func<string, Engine_UiHostOptionsPage?>>> openers, string command)
	{
		(string Prefix, Func<string, Engine_UiHostOptionsPage?> Resolve)? best = null;
		foreach ((string prefix, Func<string, Engine_UiHostOptionsPage?> resolve) in openers)
		{
			if (command.StartsWith(prefix, StringComparison.Ordinal) && (best is null || prefix.Length > best.Value.Prefix.Length))
			{
				best = (prefix, resolve);
			}
		}

		return best;
	}

	/// <summary>Opens the page a command names. False when the command is not a page's.</summary>
	public static bool Run(string action)
	{
		if (For(action) is not { } page)
		{
			return false;
		}

		Refii.Core.Engine_TitleGame.Active.EnterHostOptions(page);
		return true;
	}

	static Engine_UiHostOptionsPage()
	{
		Register(Engine_UiWeatherOptions.OpenCommand, _ => Engine_UiWeatherOptions.Page);
		Register(Refii.Mods.ModSettingsUi.OpenCommandPrefix, Refii.Mods.ModSettingsUi.PageFor);
		Register(Engine_UiControlsPage.OpenCommand, _ => Engine_UiControlsPage.Page);
		Register(Engine_UiDisplayOptions.OpenCommand, _ => Engine_UiDisplayOptions.Page);
		Register(Engine_UiGraphicsOptions.OpenCommand, _ => Engine_UiGraphicsOptions.Page);
		Register(Engine_UiGraphicsOptions.UpscalingCommand, _ => Engine_UiGraphicsOptions.Upscaling);
		Register(Engine_UiGraphicsOptions.RayTracingCommand, _ => Engine_UiGraphicsOptions.RayTracing);
		Register(Engine_UiHdrCalibration.OpenCommand, _ => Engine_UiHdrCalibration.Page);
		Register(Engine_UiCameraOptions.OpenCommand, _ => Engine_UiCameraOptions.Page);
		Register(Engine_UiControllerOptions.OpenCommand, _ => Engine_UiControllerOptions.Page);
		Register(Engine_UiAudioOptions.OpenCommand, _ => Engine_UiAudioOptions.Page);
		Register(Engine_UiAccessibilityOptions.OpenCommand, _ => Engine_UiAccessibilityOptions.Page);
		Register(Engine_UiBenchmarkPage.OpenCommand, _ => Engine_UiBenchmarkPage.Page);
		Register(Engine_UiSaveOptions.OpenCommand, _ => Engine_UiSaveOptions.Page);
		Register(Engine_UiGameplayOptions.OpenCommand, _ => Engine_UiGameplayOptions.Page);
	}
}
