using System.Collections.Generic;
using System.Linq;
using Refii.Game;
using Refii.Ui;

namespace Refii.Titles.Fable2;

/// <summary>
/// THE SPELL WHEEL'S RULES, with no game or engine behind them: hold the controller's Back to open, the right stick
/// highlights a wedge, releasing Back readies its spell, B cancels, LB and RB change the highlighted wedge's
/// spell, Y closes it and switches between first and third person where that is offered. One seat per local
/// player (1 this machine's first pad, 2 local player two's). Times are the caller's monotonic clock in
/// milliseconds.
/// </summary>
/// <remarks>
/// <para>A layout is an <c>int[8]</c> indexed by wheel sector (sector i stands at -45 + i*45 degrees,
/// counter-clockwise from the south-east), each entry a spell type (0..7) or <see cref="Empty"/>. Sector 0 always
/// stays empty, which leaves seven wedges.</para>
/// <para>Known spells are a bit mask (bit 1 &lt;&lt; type), as the guest's <c>spells_known</c> answers, so no
/// call here allocates once the seat exists.</para>
/// </remarks>
public static class Fable2SpellWheel
{
	/// <summary>An empty wedge, and "no spell chosen".</summary>
	public const int Empty = -1;

	/// <summary>The sectors of a layout array.</summary>
	public const int Sectors = 8;

	/// <summary>The spell types the game has.</summary>
	public const int Types = 8;

	/// <summary>The squared length of the stick below which it is centred (a 0.5 deadzone).</summary>
	public const float DeadzoneSquared = 0.25f;

	/// <summary>The longest the pointing stick stays off the camera after the wheel closes with it pushed.</summary>
	public const long SwallowMs = 1000;

	/// <summary>The wheel's buttons, as <see cref="ModSees"/> names them.</summary>
	public enum Button
	{
		/// <summary>The controller's Back.</summary>
		Back,

		/// <summary>B.</summary>
		Cancel,

		/// <summary>LB.</summary>
		Previous,

		/// <summary>RB.</summary>
		Next,

		/// <summary>Y.</summary>
		View,
	}

	/// <summary>The seven wedges clockwise from the top (sector 3): the order spells fill them.</summary>
	public static readonly IReadOnlyList<int> Clockwise = new[] { 3, 2, 1, 7, 6, 5, 4 };

	/// <summary>The default layout for the spells in <paramref name="known"/>, in type order.</summary>
	public static int[] DefaultLayout(int known)
	{
		var layout = new int[Sectors];
		DefaultLayout(known, layout);
		return layout;
	}

	private static void DefaultLayout(int known, int[] into)
	{
		System.Array.Fill(into, Empty);
		Fill(into, known);
	}

	/// <summary>Puts the spells in <paramref name="mask"/>, in type order, on the empty wedges in fill order.</summary>
	private static void Fill(int[] layout, int mask)
	{
		int at = 0;
		for (int type = 0; type < Types; ++type)
		{
			if ((mask & (1 << type)) == 0)
			{
				continue;
			}

			while (at < Clockwise.Count && layout[Clockwise[at]] != Empty)
			{
				++at;
			}

			if (at >= Clockwise.Count)
			{
				return;
			}

			layout[Clockwise[at]] = type;
		}
	}

	/// <summary>
	/// The layout to show: <paramref name="saved"/> with the spells no longer known (and repeats) dropped, and the
	/// spells known now but not when it was saved (<paramref name="seen"/>) on empty wedges; the default with no
	/// saved layout. A spell the player cleared off the wheel is in <paramref name="seen"/>, so it stays off.
	/// </summary>
	public static void Reconcile(IReadOnlyList<int>? saved, int seen, int known, int[] into)
	{
		if (saved is null)
		{
			DefaultLayout(known, into);
			return;
		}

		System.Array.Fill(into, Empty);
		int placed = 0;
		for (int sector = 1; sector < Sectors && sector < saved.Count; ++sector)
		{
			int type = saved[sector];
			if (type >= 0 && type < Types && (known & (1 << type)) != 0 && (placed & (1 << type)) == 0)
			{
				into[sector] = type;
				placed |= 1 << type;
			}
		}

		Fill(into, known & ~seen & ~placed);
	}

	/// <summary>
	/// Changes the spell on <paramref name="sector"/> to the next (<paramref name="step"/> 1) or previous (-1) of
	/// empty and the known spells in type order. A spell that stood on another wedge swaps with this one. False
	/// when nothing changed (sector 0, or no spell known).
	/// </summary>
	public static bool Cycle(int[] layout, int sector, int step, int known)
	{
		if (sector < 1 || sector >= Sectors || (known & 0xFF) == 0)
		{
			return false;
		}

		int was = layout[sector];
		int now = was;
		// Empty is position 0, type t position t + 1.
		int position = was + 1;
		do
		{
			position = (position + (step > 0 ? 1 : Types)) % (Types + 1);
			now = position - 1;
		}
		while (now != Empty && (known & (1 << now)) == 0);

		if (now == was)
		{
			return false;
		}

		if (now != Empty)
		{
			for (int other = 1; other < Sectors; ++other)
			{
				if (other != sector && layout[other] == now)
				{
					layout[other] = was;
				}
			}
		}

		layout[sector] = now;
		return true;
	}

	/// <summary>
	/// Puts spell <paramref name="type"/> on <paramref name="sector"/>. A spell already on another wedge swaps with
	/// what stood there. False when nothing changed (sector 0, no such spell, or it stands there already).
	/// </summary>
	public static bool Place(int[] layout, int sector, int type)
	{
		if (sector < 1 || sector >= Sectors || type < 0 || type >= Types || layout[sector] == type)
		{
			return false;
		}

		for (int other = 1; other < Sectors; ++other)
		{
			if (layout[other] == type)
			{
				layout[other] = layout[sector];
			}
		}

		layout[sector] = type;
		return true;
	}

	/// <summary>Empties <paramref name="sector"/>. False when it held nothing.</summary>
	public static bool Clear(int[] layout, int sector)
	{
		if (sector < 1 || sector >= Sectors || layout[sector] == Empty)
		{
			return false;
		}

		layout[sector] = Empty;
		return true;
	}

	/// <summary>The spell a release chooses: the one on the last highlighted wedge, else <see cref="Empty"/>.</summary>
	public static int Choice(IReadOnlyList<int> layout, int highlighted) =>
		highlighted >= 0 && highlighted < layout.Count ? layout[highlighted] : Empty;

	/// <summary>One player's wheel.</summary>
	private sealed class Seat
	{
		public bool BackWasDown;
		public bool Open;
		/// <summary>The wheel stood when this seat was last followed.</summary>
		public bool Stood;
		public int Highlight = Empty;
		/// <summary>The wheel closed with the stick still pushed: the stick stays off the camera until centred.</summary>
		public bool SwallowStick;
		public long SwallowUntil;
		public bool HideBack;
		public bool HideCancel;
		public bool HidePrevious;
		public bool HideNext;
		public bool HideView;
		public bool CancelWasDown;
		public bool PrevWasDown;
		public bool NextWasDown;
		public bool ViewWasDown;
		/// <summary>Y closed the wheel: the view switch is owed, once.</summary>
		public bool ViewAsked;
		/// <summary>Back asked for the wheel and the guest is being asked which spells the hero knows.</summary>
		public bool Pending;
		/// <summary>The buttons already down as the wheel opened: still the game's until it closes.</summary>
		public bool KeepCancel;
		public bool KeepPrevious;
		public bool KeepNext;
		public bool KeepView;
		/// <summary>The hero knows no spell and the player asked for the wheel: to be said once.</summary>
		public bool NoSpells;
		public int Known;
		public int Seen;
		public bool HasSaved;
		public readonly int[] Saved = new int[Sectors];
		public readonly int[] Layout = { Empty, Empty, Empty, Empty, Empty, Empty, Empty, Empty };

		public void Rebuild() => Reconcile(HasSaved ? Saved : null, Seen, Known, Layout);

		public void Stand()
		{
			Open = true;
			Pending = false;
			Highlight = Empty;
			SwallowStick = false;
			KeepCancel = CancelWasDown;
			KeepPrevious = PrevWasDown;
			KeepNext = NextWasDown;
			KeepView = ViewWasDown;
		}
	}

	private static readonly Seat[] _seats = { new(), new() };

	/// <summary>Moves on each time a seat's spells are forgotten: an ask made before then is for another world.</summary>
	private static readonly int[] _generations = new int[2];

	private static Seat SeatOf(int player) => _seats[player == 2 ? 1 : 0];

	/// <summary>Whether <paramref name="player"/>'s spell wheel is open.</summary>
	public static bool IsOpen(int player) => SeatOf(player).Open;

	/// <summary>The player whose spell wheel is open, 1 before 2; 0 for none.</summary>
	public static int OpenPlayer => _seats[0].Open ? 1 : _seats[1].Open ? 2 : 0;

	/// <summary>Whether the pointing stick is still the wheel's after it closed with the stick pushed.</summary>
	public static bool SwallowsStick(int player) => SeatOf(player).SwallowStick;

	/// <summary>Whether Back was down when <paramref name="player"/>'s wheel was last followed.</summary>
	public static bool BackDown(int player) => SeatOf(player).BackWasDown;

	/// <summary>The last highlighted sector of the open wheel, or <see cref="Empty"/>.</summary>
	public static int HighlightOf(int player) => SeatOf(player).Highlight;

	/// <summary>The layout on <paramref name="player"/>'s wheel, by sector.</summary>
	public static IReadOnlyList<int> LayoutOf(int player) => SeatOf(player).Layout;

	/// <summary>The spells <paramref name="player"/> knows, as last answered.</summary>
	public static int KnownOf(int player) => SeatOf(player).Known;

	/// <summary>Takes the layout read from the hero's store: null when none was saved.</summary>
	public static void SetSaved(int player, IReadOnlyList<int>? saved, int seen)
	{
		Seat seat = SeatOf(player);
		seat.HasSaved = saved is not null;
		seat.Seen = seen;
		if (saved is not null)
		{
			for (int sector = 0; sector < Sectors; ++sector)
			{
				seat.Saved[sector] = sector < saved.Count ? saved[sector] : Empty;
			}
		}

		seat.Rebuild();
	}

	/// <summary>
	/// Takes the guest's answer: the spells the player knows. A wheel waiting on it opens while Back is still
	/// held; with none, no wheel stands and the player is told.
	/// </summary>
	public static void SetKnown(int player, int known)
	{
		Seat seat = SeatOf(player);
		if (seat.Known != known)
		{
			seat.Known = known;
			seat.Rebuild();
		}

		if (known == 0)
		{
			seat.NoSpells = seat.Pending || seat.Open;
			seat.Open = false;
		}
		else if (seat.Pending && seat.BackWasDown && OpenPlayer == 0)
		{
			seat.Stand();
		}

		seat.Pending = false;
	}

	/// <summary>
	/// The guest did not answer which spells the player knows: nothing is known and no wheel stands. No "no
	/// spells" word, since the guest did not say there are none; the next press asks again.
	/// </summary>
	public static void Unanswered(int player)
	{
		Seat seat = SeatOf(player);
		seat.Known = 0;
		seat.Pending = false;
		seat.Open = false;
		seat.Rebuild();
	}

	/// <summary>What an ask of the guest carries, to tell whether its answer is still wanted (<see cref="Forget"/>).</summary>
	public static int Ticket(int player) => _generations[player == 2 ? 1 : 0];

	/// <summary>
	/// The world or its save is going: closes the wheel and forgets the hero's spells and saved layout, and leaves
	/// an ask still out unwanted. Cheap when there is nothing to forget; no allocation.
	/// </summary>
	public static void Forget(int player)
	{
		++_generations[player == 2 ? 1 : 0];
		Close(player);
		Seat seat = SeatOf(player);
		if (seat.Known == 0 && seat.Seen == 0 && !seat.HasSaved)
		{
			return;
		}

		seat.Known = 0;
		seat.Seen = 0;
		seat.HasSaved = false;
		seat.Rebuild();
	}

	/// <summary>Takes the pending "no spells learned" word, once.</summary>
	public static bool TakeNoSpells(int player)
	{
		Seat seat = SeatOf(player);
		bool said = seat.NoSpells;
		seat.NoSpells = false;
		return said;
	}

	/// <summary>Takes the view switch Y asked for, once.</summary>
	public static bool TakeViewSwitch(int player)
	{
		Seat seat = SeatOf(player);
		bool asked = seat.ViewAsked;
		seat.ViewAsked = false;
		return asked;
	}

	/// <summary>Closes <paramref name="player"/>'s wheel with no choice (their seat is gone, a load began).</summary>
	public static void Close(int player)
	{
		Seat seat = SeatOf(player);
		seat.Open = false;
		seat.Pending = false;
	}

	/// <summary>
	/// Follows this frame's B, LB, RB and Y, edge-detected: B closes with no choice, LB and RB change the
	/// highlighted wedge's spell, Y closes with no choice and asks for the view switch where one is offered
	/// (<paramref name="viewOffered"/>; elsewhere it does nothing). True when the layout changed and is to be
	/// saved (<see cref="SavedOf"/>). Call before <see cref="Follow"/>, every frame, so a button already held is
	/// not a press.
	/// </summary>
	public static bool Press(int player, bool cancel, bool previous, bool next, bool view = false, bool viewOffered = false)
	{
		Seat seat = SeatOf(player);
		bool cancelled = cancel && !seat.CancelWasDown;
		bool stepBack = previous && !seat.PrevWasDown;
		bool stepOn = next && !seat.NextWasDown;
		bool switched = view && !seat.ViewWasDown;
		seat.CancelWasDown = cancel;
		seat.PrevWasDown = previous;
		seat.NextWasDown = next;
		seat.ViewWasDown = view;
		if (!seat.Open)
		{
			seat.KeepCancel &= cancel;
			seat.KeepPrevious &= previous;
			seat.KeepNext &= next;
			seat.KeepView &= view;
		}
		else
		{
			// Pressed again with the wheel open: the button was let go since it opened, so this press is the wheel's.
			seat.KeepCancel &= !cancelled;
			seat.KeepPrevious &= !stepBack;
			seat.KeepNext &= !stepOn;
			seat.KeepView &= !switched;
		}

		// A button the wheel had stays the wheel's until it comes up, so nothing fires as the wheel closes; one
		// held since before it opened was never the wheel's.
		seat.HideCancel = cancel && !seat.KeepCancel && (seat.Open || seat.HideCancel);
		seat.HidePrevious = previous && !seat.KeepPrevious && (seat.Open || seat.HidePrevious);
		seat.HideNext = next && !seat.KeepNext && (seat.Open || seat.HideNext);
		seat.HideView = view && !seat.KeepView && (seat.Open || seat.HideView);
		if (!seat.Open)
		{
			return false;
		}

		if (cancelled)
		{
			Close(player);
			return false;
		}

		if (switched && viewOffered)
		{
			Close(player);
			seat.ViewAsked = true;
			return false;
		}

		if (stepBack == stepOn || !Cycle(seat.Layout, seat.Highlight, stepOn ? 1 : -1, seat.Known))
		{
			return false;
		}

		System.Array.Copy(seat.Layout, seat.Saved, Sectors);
		seat.HasSaved = true;
		seat.Seen = seat.Known;
		return true;
	}

	/// <summary>The layout and seen mask to store after <see cref="Press"/> changed the layout.</summary>
	public static (IReadOnlyList<int> Layout, int Seen) SavedOf(int player)
	{
		Seat seat = SeatOf(player);
		return (seat.Saved, seat.Seen);
	}

	/// <summary>
	/// Follows <paramref name="player"/>'s Back for this frame, at <paramref name="now"/> milliseconds.
	/// <paramref name="sector"/> is where the right stick points (-1 centred, which keeps the last wedge).
	/// <paramref name="canOpen"/> is false while something else has the pad (read on the press).
	/// <paramref name="inWorld"/> false closes with no choice. Returns the spell type chosen by a release this
	/// frame, or <see cref="Empty"/>.
	/// </summary>
	public static int Follow(int player, bool back, bool inWorld, int sector, long now, bool canOpen = true)
	{
		Seat seat = SeatOf(player);
		bool pressed = back && !seat.BackWasDown;
		bool released = !back && seat.BackWasDown;
		seat.BackWasDown = back;
		if (!inWorld)
		{
			Close(player);
		}

		if (pressed && inWorld && canOpen && OpenPlayer == 0)
		{
			if (seat.Known != 0)
			{
				seat.Stand();
			}
			else
			{
				// Nothing to draw or hold the world for until the guest says there is a spell; asked on every
				// press while none is known, so a spell learned since shows.
				seat.Pending = true;
			}
		}

		int chosen = Empty;
		if (seat.Open)
		{
			if (sector >= 0)
			{
				seat.Highlight = sector;
			}

			if (released)
			{
				seat.Open = false;
				chosen = Choice(seat.Layout, seat.Highlight);
			}
		}

		if (seat.Stood && !seat.Open && sector >= 0)
		{
			seat.SwallowStick = true;
			seat.SwallowUntil = now + SwallowMs;
		}

		if (seat.Open || sector < 0 || now >= seat.SwallowUntil)
		{
			seat.SwallowStick = false;
		}

		seat.Stood = seat.Open;
		seat.HideBack = back && (seat.Open || seat.Pending || seat.HideBack);
		return chosen;
	}

	/// <summary>
	/// What the mods are to see of one of the wheel's buttons on <paramref name="player"/>'s pad: null the button
	/// as it is, false up, true down. The wheel's own are up while it is open, and until let go after it closes; one
	/// held since before it opened reads down until it closes.
	/// </summary>
	public static bool? ModSees(int player, Button button)
	{
		Seat seat = SeatOf(player);
		(bool keep, bool hide) = button switch
		{
			Button.Back => (false, seat.HideBack),
			Button.Cancel => (seat.KeepCancel, seat.HideCancel),
			Button.Previous => (seat.KeepPrevious, seat.HidePrevious),
			Button.Next => (seat.KeepNext, seat.HideNext),
			_ => (seat.KeepView, seat.HideView),
		};
		if (seat.Open)
		{
			return keep;
		}

		return hide ? false : null;
	}

	/// <summary>
	/// The buttons the game is still to read as held: those down as the wheel opened that it was last sent
	/// (<paramref name="sent"/>), until it closes. So a button already held (a spell charging on B, aim on Y) is
	/// not let go by the wheel opening.
	/// </summary>
	public static uint KeptBits(int player, uint sent)
	{
		uint kept = 0u;
		if (ModSees(player, Button.Cancel) == true) kept |= GameInput.ButtonB;
		if (ModSees(player, Button.Previous) == true) kept |= GameInput.LeftShoulder;
		if (ModSees(player, Button.Next) == true) kept |= GameInput.RightShoulder;
		if (ModSees(player, Button.View) == true) kept |= GameInput.ButtonY;
		return kept & sent;
	}

	/// <summary>
	/// The triggers as published on a pad. The left one is never the wheel's (a target held on it stays held). The
	/// right one is hidden while the wheel stands and then until let go. <paramref name="masked"/>: another surface
	/// has both.
	/// </summary>
	public static (uint Left, uint Right) Triggers(bool open, bool masked, uint left, uint right,
		ref bool leftAcross, ref bool rightAcross)
	{
		leftAcross = left > 30 && (masked || leftAcross);
		rightAcross = right > 30 && (masked || open || rightAcross);
		return (leftAcross ? 0u : left, rightAcross ? 0u : right);
	}

	/// <summary>
	/// Which published sticks are zeroed. The one that points (the physical right stick, published left under
	/// southpaw) is the wheel's while it is open and until centred after; the other only while the world is held.
	/// </summary>
	public static (bool Left, bool Right) StickZeroes(bool open, bool swallow, bool held, bool southpaw)
	{
		bool pointing = open || swallow;
		bool other = open && held;
		return southpaw ? (pointing, other) : (other, pointing);
	}

	/// <summary>
	/// The elements under <paramref name="wheel"/> that are the game's own button prompts and captions: every text
	/// element that is no wedge title, with the group it stands in (its glyph) where that group holds no title.
	/// </summary>
	public static void Prompts(UiNode wheel, IReadOnlyCollection<UiNode> titles, ICollection<int> into)
	{
		Walk(wheel);

		void Walk(UiNode node)
		{
			foreach (UiNode child in node.Children)
			{
				if (child.Text is null || titles.Contains(child))
				{
					Walk(child);
				}
				else
				{
					Take(node != wheel && !HoldsTitle(node) ? node : child);
				}
			}
		}

		bool HoldsTitle(UiNode node) => titles.Contains(node) || node.Children.Any(HoldsTitle);

		void Take(UiNode node)
		{
			into.Add(node.Ordinal);
			foreach (UiNode child in node.Children)
			{
				Take(child);
			}
		}
	}

	/// <summary>Forgets both seats (the HUD going away, and tests).</summary>
	public static void Reset()
	{
		++_generations[0];
		++_generations[1];
		_seats[0] = new Seat();
		_seats[1] = new Seat();
	}
}
