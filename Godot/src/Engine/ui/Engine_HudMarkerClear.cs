using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Ui;

/// <summary>
/// THE PARTNER BADGE STANDS CLEAR OF THE HUD — OUR LAYOUT RULE, NOT THE GUEST'S.
/// <para>The guest places an off-screen co-op marker (types 52/53) by its projected point alone: `sub_82824D60`
/// sends it through `sub_82824BD0` (TU1), which takes min/max against the viewport rect less its margins
/// (0x82824C3C..0x82824CF0) and transforms the result into GUI space (`sub_821DF240`, a 4x4 multiply); the element
/// is then moved there (`sub_824251E0`, 0x82825208). Neither reads another GUI element: on the 360's one shared
/// screen the margins kept the badge inside the title-safe frame, clear of that screen's HUD by construction. The
/// split halves, player two's mirrored readout and d-pad, the once-per-window objective box and a mod's pieces are
/// OURS (Engine_HudLayout, Engine_HudMarkerBounds), so keeping the badge off them is ours too.</para>
/// <para>The rule: the guest's stated point, held in by <see cref="Engine_HudMarkerBounds"/>, stands unless the
/// badge's drawn box (plus <see cref="Gap"/>) overlaps a HUD piece drawn in that view now
/// (<see cref="Engine_HudOccupancy"/>). Then it slides ALONG the edge it is pinned to (both edges at a corner; a
/// free point along either axis) to the nearest clear place, never past the margins and never more than half
/// that edge's run (so it still reads as "your partner is that way"); with no clear place on the edge it steps
/// inward by its own size, up to <see cref="InwardSteps"/> times; with none at all it keeps the stated point.
/// The choice is exact (blocked intervals, no sampling). Stable: a side chosen last frame is kept while it costs
/// at most <see cref="Hysteresis"/> of the badge's size more than the best, and equal costs fall to the lower key.
/// Smooth: the drawn displacement eases toward the chosen one (rate <see cref="EaseRate"/>), so a box fading in
/// pushes the badge aside over a fraction of a second; it snaps when the chosen side or line changes (an ease
/// would cross the piece), when the pinned edge changes, when the seat changes, or after the badge was unseen.</para>
/// <para>Pure (canvas math only): the caller states the bounds, the badge's box about its point and the pieces,
/// each in the seat's canvas (centre origin, +Y up).</para>
/// </summary>
public sealed class Engine_HudMarkerClear
{
	/// <summary>Canvas units kept between the badge's drawn box and a piece.</summary>
	public const float Gap = 10f;

	/// <summary>How many times the search steps inward (by the badge's size) when its edge has no clear place.</summary>
	public const int InwardSteps = 3;

	/// <summary>The extra cost, in badge sizes, that keeps last frame's side.</summary>
	public const float Hysteresis = 0.5f;

	/// <summary>Per second: the drawn displacement closes 1 - e^(-rate t) of its distance to the chosen one.</summary>
	public const float EaseRate = 12f;

	/// <summary>Seconds unseen after which the badge starts over at its chosen place (no ease from a stale one).</summary>
	public const float Unseen = 0.25f;

	/// <summary>A piece covering this share of the seat or more is a backdrop (a vignette, a letterbox), not a piece.</summary>
	public const float Backdrop = 0.25f;

	private const float Pinned = 0.5f;

	/// <summary>One place the search chose: the point and a key naming its line and side (0: the stated point).</summary>
	public readonly record struct Choice(Vector2 Point, int Key);

	/// <summary>The search's working lists, kept so a placement allocates nothing.</summary>
	private sealed class Scratch
	{
		public readonly List<(float A, float B)> Spans = new();
		public readonly List<(float A, float B)> Merged = new();
	}

	private static readonly Comparison<(float A, float B)> ByStart = static (a, b) => a.A.CompareTo(b.A);

	private readonly Scratch _scratch = new();
	private Vector2 _offset;
	private int _key;
	private int _edges = -1;
	private double _seen = double.NegativeInfinity;
	private Engine_UiSeats.Frame _frame;

	/// <summary>The chosen key of the last placement (0: the stated point).</summary>
	public int Key => _key;

	/// <summary>
	/// The badge's point this frame: <paramref name="pinned"/> (the guest's point, held in by
	/// <paramref name="bounds"/>) moved clear of <paramref name="pieces"/>, eased from last frame's.
	/// <paramref name="box"/> is the badge's drawn box about its point; <paramref name="now"/> in seconds.
	/// </summary>
	public Vector2 Place(Vector2 pinned, Rect2 bounds, Rect2 box, IReadOnlyList<Rect2> pieces, double now,
		Engine_UiSeats.Frame frame)
	{
		Choice choice = Search(pinned, bounds, box, pieces, Gap, _key, _scratch);
		Vector2 target = choice.Point - pinned;
		int edges = Edges(pinned, bounds);
		double since = now - _seen;
		bool snap = since < 0.0 || since > Unseen || edges != _edges || frame != _frame ||
			(choice.Key != 0 && _key != 0 && choice.Key != _key);
		_offset = snap ? target : _offset + ((target - _offset) * (1f - Mathf.Exp(-EaseRate * (float)since)));
		_key = choice.Key;
		_edges = edges;
		_frame = frame;
		_seen = now;
		Vector2 at = pinned + _offset;
		return new Vector2(
			Mathf.Clamp(at.X, bounds.Position.X, bounds.End.X),
			Mathf.Clamp(at.Y, bounds.Position.Y, bounds.End.Y));
	}

	/// <summary>
	/// A first-person world icon's point this frame: <paramref name="point"/> held in <paramref name="bounds"/> with
	/// its drawn <paramref name="box"/> inside them, then <see cref="Place"/>d clear of the pieces among only the
	/// places that keep the box inside, so neither rule undoes the other.
	/// </summary>
	public Vector2 PlaceInside(Vector2 point, Rect2 box, Rect2 bounds, IReadOnlyList<Rect2> pieces, double now,
		Engine_UiSeats.Frame frame)
	{
		var held = new Vector2(
			Mathf.Clamp(point.X, bounds.Position.X, bounds.End.X),
			Mathf.Clamp(point.Y, bounds.Position.Y, bounds.End.Y));
		return Place(KeepBoxInside(held, box, bounds), PointBounds(box, bounds), box, pieces, now, frame);
	}

	/// <summary>
	/// Copies into <paramref name="keys"/> the icon slots below <c>keys.Length</c> to hold inside the screen and
	/// returns how many: none out of first person, and never a point parked off the canvas
	/// (<see cref="Engine_HudSpriteView.Parked"/>).
	/// </summary>
	public static int Pinnable(Dictionary<int, Vector2> points, bool firstPerson, int[] keys)
	{
		int count = 0;
		if (!firstPerson)
		{
			return count;
		}

		foreach (KeyValuePair<int, Vector2> entry in points)
		{
			if (entry.Key >= 0 && entry.Key < keys.Length &&
				Mathf.Abs(entry.Value.X) < Engine_HudSpriteView.Parked && Mathf.Abs(entry.Value.Y) < Engine_HudSpriteView.Parked)
			{
				keys[count++] = entry.Key;
			}
		}

		return count;
	}

	/// <summary>The badge is not drawn: its next placement starts over at its chosen place.</summary>
	public void Forget()
	{
		_offset = Vector2.Zero;
		_key = 0;
		_edges = -1;
		_seen = double.NegativeInfinity;
	}

	/// <summary>
	/// Where a point may stand so that <paramref name="boxAboutPoint"/> moved to it lies inside
	/// <paramref name="bounds"/>. On an axis where the box is larger than the bounds it is the one centred place.
	/// </summary>
	public static Rect2 PointBounds(Rect2 boxAboutPoint, Rect2 bounds)
	{
		Vector2 position = bounds.Position - boxAboutPoint.Position;
		Vector2 size = bounds.Size - boxAboutPoint.Size;
		if (size.X < 0f)
		{
			position.X += size.X * 0.5f;
			size.X = 0f;
		}

		if (size.Y < 0f)
		{
			position.Y += size.Y * 0.5f;
			size.Y = 0f;
		}

		return new Rect2(position, size);
	}

	/// <summary>
	/// <paramref name="point"/> moved by the least amount that puts <paramref name="boxAboutPoint"/>, moved to it,
	/// inside <paramref name="bounds"/> (<see cref="PointBounds"/>).
	/// </summary>
	public static Vector2 KeepBoxInside(Vector2 point, Rect2 boxAboutPoint, Rect2 bounds)
	{
		Rect2 allowed = PointBounds(boxAboutPoint, bounds);
		return new Vector2(
			Mathf.Clamp(point.X, allowed.Position.X, allowed.End.X),
			Mathf.Clamp(point.Y, allowed.Position.Y, allowed.End.Y));
	}

	/// <summary>Which bounds edges a point stands on: 1 left, 2 right, 4 bottom, 8 top.</summary>
	public static int Edges(Vector2 point, Rect2 bounds) =>
		(point.X <= bounds.Position.X + Pinned ? 1 : 0) |
		(point.X >= bounds.End.X - Pinned ? 2 : 0) |
		(point.Y <= bounds.Position.Y + Pinned ? 4 : 0) |
		(point.Y >= bounds.End.Y - Pinned ? 8 : 0);

	/// <summary>
	/// The nearest clear place for a badge whose point is <paramref name="pinned"/> (see the class summary), or the
	/// point itself (key 0) when its box (grown by <paramref name="gap"/>) overlaps no piece or no clear place exists.
	/// <paramref name="previous"/> is last frame's key.
	/// </summary>
	public static Choice Clear(Vector2 pinned, Rect2 bounds, Rect2 box, IReadOnlyList<Rect2> pieces, float gap, int previous) =>
		Search(pinned, bounds, box, pieces, gap, previous, new Scratch());

	private static Choice Search(Vector2 pinned, Rect2 bounds, Rect2 box, IReadOnlyList<Rect2> pieces, float gap,
		int previous, Scratch scratch)
	{
		Rect2 grown = box.Grow(gap);
		if (!Overlaps(pinned, grown, pieces))
		{
			return new Choice(pinned, 0);
		}

		int edges = Edges(pinned, bounds);
		bool horizontal = (edges & 12) != 0 || (edges & 3) == 0;
		bool vertical = (edges & 3) != 0 || (edges & 12) == 0;
		bool free = edges == 0;
		// Inward: away from the pinned edge, toward the bounds' middle.
		float downOrUp = (edges & 8) != 0 ? -1f : 1f;
		float inOrOut = (edges & 2) != 0 ? -1f : 1f;

		Choice best = default;
		float bestCost = float.PositiveInfinity;
		Choice kept = default;
		float keptCost = float.PositiveInfinity;
		int steps = free ? 0 : InwardSteps;
		for (int step = 0; step <= steps; step++)
		{
			if (horizontal)
			{
				float y = pinned.Y + (downOrUp * step * grown.Size.Y);
				if (y >= bounds.Position.Y - Pinned && y <= bounds.End.Y + Pinned)
				{
					Consider(0, step, pinned.X, y, bounds.Position.X, bounds.End.X, Mathf.Abs(y - pinned.Y));
				}
			}

			if (vertical)
			{
				float x = pinned.X + (inOrOut * step * grown.Size.X);
				if (x >= bounds.Position.X - Pinned && x <= bounds.End.X + Pinned)
				{
					Consider(1, step, pinned.Y, x, bounds.Position.Y, bounds.End.Y, Mathf.Abs(x - pinned.X));
				}
			}

		}

		if (bestCost == float.PositiveInfinity)
		{
			return new Choice(pinned, 0);
		}

		float size = Mathf.Max(box.Size.X, box.Size.Y);
		return keptCost <= bestCost + (Hysteresis * size) ? kept : best;

		// One line: axis 0 runs along X at height `fixedAt`, axis 1 along Y at `fixedAt`; `origin` is the stated
		// point's coordinate along it; [lo, hi] the bounds along it; `inward` the distance already stepped.
		void Consider(int axis, int step, float origin, float fixedAt, float lo, float hi, float inward)
		{
			float reach = (hi - lo) * 0.5f;
			float from = Mathf.Max(lo, origin - reach);
			float to = Mathf.Min(hi, origin + reach);
			if (to < from)
			{
				return;
			}

			// The clear places nearest `origin`: itself (side 0), else the ends of the blocked interval
			// holding it (side -1 below, +1 above) that lie in range.
			foreach ((float a, float b) in Blocked(axis, fixedAt, grown, pieces, scratch))
			{
				if (origin > a && origin < b)
				{
					if (a >= from)
					{
						Take(a, -1);
					}

					if (b <= to)
					{
						Take(b, 1);
					}

					return;
				}
			}

			if (origin >= from && origin <= to)
			{
				Take(origin, 0);
			}

			void Take(float place, int side)
			{
				int key = 1 + (axis * 100) + (step * 10) + (side + 1);
				float cost = Mathf.Abs(place - origin) + inward;
				Vector2 point = axis == 0 ? new Vector2(place, fixedAt) : new Vector2(fixedAt, place);
				var choice = new Choice(point, key);
				if (cost < bestCost || (cost == bestCost && key < best.Key))
				{
					best = choice;
					bestCost = cost;
				}

				if (key == previous && cost < keptCost)
				{
					kept = choice;
					keptCost = cost;
				}
			}
		}
	}

	/// <summary>Whether the badge's grown box about <paramref name="point"/> overlaps any piece (touching is clear).</summary>
	public static bool Overlaps(Vector2 point, Rect2 grown, IReadOnlyList<Rect2> pieces)
	{
		var at = new Rect2(point + grown.Position, grown.Size);
		for (int i = 0; i < pieces.Count; i++)
		{
			Rect2 piece = pieces[i];
			if (at.Position.X < piece.End.X && at.End.X > piece.Position.X &&
				at.Position.Y < piece.End.Y && at.End.Y > piece.Position.Y)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// The open intervals of the badge point's coordinate along a line where its grown box overlaps a piece, merged
	/// and sorted (a point at an interval's end touches a piece and is clear).
	/// </summary>
	private static List<(float A, float B)> Blocked(int axis, float fixedAt, Rect2 grown, IReadOnlyList<Rect2> pieces,
		Scratch scratch)
	{
		List<(float A, float B)> spans = scratch.Spans;
		spans.Clear();
		for (int i = 0; i < pieces.Count; i++)
		{
			Rect2 piece = pieces[i];
			// Across the line: the box's extent at the fixed coordinate against the piece's.
			float boxLow = fixedAt + (axis == 0 ? grown.Position.Y : grown.Position.X);
			float boxHigh = boxLow + (axis == 0 ? grown.Size.Y : grown.Size.X);
			float pieceLow = axis == 0 ? piece.Position.Y : piece.Position.X;
			float pieceHigh = axis == 0 ? piece.End.Y : piece.End.X;
			if (!(boxLow < pieceHigh && boxHigh > pieceLow))
			{
				continue;
			}

			// Along the line: the centres for which the box's extent meets the piece's.
			float along = axis == 0 ? grown.Position.X : grown.Position.Y;
			float length = axis == 0 ? grown.Size.X : grown.Size.Y;
			float alongLow = axis == 0 ? piece.Position.X : piece.Position.Y;
			float alongHigh = axis == 0 ? piece.End.X : piece.End.Y;
			spans.Add((alongLow - (along + length), alongHigh - along));
		}

		spans.Sort(ByStart);
		List<(float A, float B)> merged = scratch.Merged;
		merged.Clear();
		foreach ((float a, float b) in spans)
		{
			if (merged.Count > 0 && a < merged[^1].B)
			{
				merged[^1] = (merged[^1].A, Mathf.Max(merged[^1].B, b));
			}
			else
			{
				merged.Add((a, b));
			}
		}

		return merged;
	}

	/// <summary>
	/// A piece's rectangle in window pixels (<see cref="Engine_HudOccupancy"/>) on <paramref name="frame"/>'s seat
	/// canvas, or null when it lies outside the seat or is a backdrop (<see cref="Backdrop"/> of the seat or more).
	/// </summary>
	public static Rect2? SeatRect(Rect2 window, Engine_UiSeats.Frame frame)
	{
		var seat = new Rect2(frame.Origin, frame.Window);
		if (!window.Intersects(seat) || window.Size.X * window.Size.Y >= Backdrop * frame.Window.X * frame.Window.Y)
		{
			return null;
		}

		Vector2 a = frame.FromPixel(window.Position - frame.Origin);
		Vector2 b = frame.FromPixel(window.End - frame.Origin);
		return new Rect2(new Vector2(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y)), (a - b).Abs());
	}
}
