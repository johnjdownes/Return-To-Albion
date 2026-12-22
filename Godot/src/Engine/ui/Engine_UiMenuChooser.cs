using System;
using Godot;

namespace Refii.Ui;

/// <summary>
/// The menu box drawn as the world map's stop drop-down (<see cref="Engine_UiDetailPages.WorldMapScreenId"/>): the stops
/// are indented rows under their region in the list, and Back is the region's own row (B, or a press on it). The
/// guest's box holds at most <see cref="Engine_UiMenuBox.MaxOptions"/> options, so the pop-up is not the box's art: the surface (<see cref="Engine_UiMenuBoxSurface"/>) keeps its authored view hidden, publishes what
/// the guest stated here, and answers through the guest's own messages — a stop is `MenuBoxAnswer:{i+1}`, Back
/// is `MenuBoxAnswer:0`, the guest's cancel. The screen that draws the pop-up reads <see cref="Current"/> and
/// tells the surface where its rows are through <see cref="RowAt"/>. The logic here is pure.
///
/// The Back position is not an option of the guest's: it stands after the last, is never counted in the guest's
/// `MenuBoxSelect`, and so the guest's own cursor never sees it.
/// </summary>
public static class Engine_UiMenuChooser
{
	/// <summary>What the guest stated for the box that is up, plus the host's cursor.</summary>
	public sealed class Snapshot
	{
		/// <summary>The box's title, as the guest stated it; may be empty.</summary>
		public string? Title { get; internal set; }

		/// <summary>The guest's option labels, first <see cref="Count"/> of them (the Back position is not among them).</summary>
		public string?[] Labels { get; } = new string?[Engine_UiMenuBox.MaxOptions];

		/// <summary>How many options the guest stated.</summary>
		public int Count { get; internal set; }

		/// <summary>The cursor, 0..<see cref="Count"/>; <see cref="Count"/> is Back (the region's own row).</summary>
		public int Selected { get; internal set; }

		/// <summary>The guest's enable bits, one per option.</summary>
		public uint EnabledMask { get; internal set; }

		/// <summary>Rises whenever the words or the enables change, so a drawing re-measures only then.</summary>
		public int Version { get; internal set; }

		/// <summary>The positions the cursor can stand on: the options and Back (the region's own row, not a drawn row).</summary>
		public int Rows => Count + 1;

		/// <summary>Whether the guest allows its B: when not, Back answers nothing and the prompt offers no Back.</summary>
		public bool Cancelable { get; internal set; }

		/// <summary>
		/// Whether a row can be answered: an option by the guest's enable bit, the Back row (the row after the last
		/// option) only when the box is cancelable. A row outside the list is not.
		/// </summary>
		public bool IsEnabled(int row) =>
			row >= 0 && row <= Count && (row == Count ? Cancelable : (EnabledMask & (1u << row)) != 0);
	}

	private static readonly Snapshot Shared = new();

	private static bool _up;

	/// <summary>The pop-up's statement while a chooser is up; null when none is.</summary>
	public static Snapshot? Current => _up ? Shared : null;

	/// <summary>
	/// The row under a canvas point (0..count, count being Back), or -1; set by the screen that draws the rows, since
	/// only it knows where they are. Null while nothing is drawn.
	/// </summary>
	public static Func<Vector2, int>? RowAt { get; set; }

	/// <summary>
	/// The row a CLICK at a canvas point answers, when it differs from <see cref="RowAt"/> (which hover uses): the world
	/// map answers Back for a click on the region or on another place, where hovering them moves nothing. Null: clicks use
	/// <see cref="RowAt"/>.
	/// </summary>
	public static Func<Vector2, int>? ClickRowAt { get; set; }

	/// <summary>
	/// States the box that is up. Allocates nothing: the one snapshot is rewritten in place and its
	/// <see cref="Snapshot.Version"/> rises only when a word or an enable changed.
	/// </summary>
	/// <returns>True when the words, the enables or the cancel changed (a drawing re-measures then).</returns>
	public static bool Publish(
		string? title, string?[] labels, int count, int selected, uint enabledMask, bool cancelable = true)
	{
		count = Math.Clamp(count, 0, Engine_UiMenuBox.MaxOptions);
		bool changed = !_up || Shared.Count != count || Shared.EnabledMask != enabledMask || Shared.Title != title ||
			Shared.Cancelable != cancelable;
		for (int i = 0; i < count && !changed; ++i)
		{
			changed = Shared.Labels[i] != (i < labels.Length ? labels[i] : null);
		}

		if (changed)
		{
			Shared.Title = title;
			Shared.Count = count;
			Shared.EnabledMask = enabledMask;
			Shared.Cancelable = cancelable;
			for (int i = 0; i < Shared.Labels.Length; ++i)
			{
				Shared.Labels[i] = i < count && i < labels.Length ? labels[i] : null;
			}

			unchecked
			{
				++Shared.Version;
			}
		}

		Shared.Selected = Math.Clamp(selected, 0, count);
		_up = true;
		return changed;
	}

	/// <summary>The box has closed: nothing is up, and nothing draws it.</summary>
	public static void Withdraw()
	{
		_up = false;
		RowAt = null;
		ClickRowAt = null;
	}

	/// <summary>Where a step of the cursor lands: on the Back row (<see cref="Step.OnBack"/>) or on a guest option, to be selected.</summary>
	public readonly record struct Step(bool OnBack, int Row);

	/// <summary>
	/// One step up (-1) or down (+1) from <paramref name="position"/> among the options, held inside them: it does not
	/// wrap and never lands on Back (the stops drop down under their region, and Back is B or a press on the region's own
	/// row), so the cursor cannot wander off the stops. From the Back row (the pointer is on the region) a step down
	/// enters the options at the first and a step up at the last. With no options the cursor stays on Back.
	/// </summary>
	public static Step Move(int position, int direction, int count)
	{
		if (count <= 0)
		{
			return new Step(true, 0);
		}

		int next = position >= count
			? direction < 0 ? count - 1 : 0
			: Math.Clamp(position + Math.Sign(direction), 0, count - 1);
		return new Step(false, next);
	}

	/// <summary>The guest message that answers <paramref name="position"/>: Back is the guest's cancel (0), an option is its 1-based number.</summary>
	public static string AnswerFor(int position, int count) =>
		position >= count ? "MenuBoxAnswer:0" : $"MenuBoxAnswer:{position + 1}";

	/// <summary>
	/// The pop-up's cursor and presses, kept apart from the surface so they can be tested with a recording source.
	/// The clock is the guest's: one 0.3 s stamp that every step, A and B waits on. The cursor is the guest's own
	/// selection, except for two things only the host knows: the Back row (the pointer on the region), and a row the mouse or pad has just
	/// moved to that the guest has not yet reported — it is drawn and answered by until the guest's selection
	/// matches, so an A right after a hover answers the stop that is lit.
	/// </summary>
	public sealed class Cursor
	{
		/// <summary>The guest's throttle (`sub_823DBC70`): 0.3 s between actions.</summary>
		public const double StepInterval = 0.3;

		private double _repeat;

		private bool _onBack;

		private int _wanted = -1;

		private Vector2 _pointerWas;

		/// <summary>Whether the clock has run out, so a click would be taken.</summary>
		public bool Ready => _repeat <= 0.0;

		/// <summary>A box opened or closed: nothing is held over.</summary>
		public void Reset()
		{
			_repeat = 0.0;
			_onBack = false;
			_wanted = -1;
		}

		/// <summary>The row lit and answered: Back, a row wanted and not yet reported, or the guest's own.</summary>
		public int Position(in Engine_UiModel.MenuBoxState box)
		{
			if (_onBack)
			{
				return box.Count;
			}

			if (_wanted >= 0)
			{
				if (box.Selected == _wanted)
				{
					_wanted = -1;
				}
				else
				{
					return Math.Min(_wanted, Math.Max(box.Count - 1, 0));
				}
			}

			return Math.Clamp(box.Selected, 0, Math.Max(box.Count - 1, 0));
		}

		/// <summary>Moves the cursor to a row, telling the guest only when the row is a new one.</summary>
		private void Go(int row, in Engine_UiModel.MenuBoxState box)
		{
			if (row == Position(box) && (row == box.Count) == _onBack)
			{
				return;
			}

			if (row >= box.Count)
			{
				_onBack = true;
				_wanted = -1;
				return;
			}

			_onBack = false;
			_wanted = row;
			Engine_UiSource.Current.PostFrontEndAction($"MenuBoxSelect:{row}");
		}

		/// <summary>The mouse over a row lights it, on the frames the pointer moved only, so it never fights the pad.</summary>
		public void Hover(Vector2? pointer, Func<Vector2, int>? rowAt, in Engine_UiModel.MenuBoxState box)
		{
			if (pointer is not { } at || at.DistanceSquaredTo(_pointerWas) <= 0.25f)
			{
				return;
			}

			_pointerWas = at;
			int row = rowAt?.Invoke(at) ?? -1;
			if (row >= 0 && row <= box.Count)
			{
				Go(row, box);
			}
		}

		/// <summary>
		/// A click on a row answers it as a select then A would, and takes the clock, so the A that may follow in
		/// the same press is refused. A click while the clock runs, or on Back when the box cannot be cancelled, does nothing.
		/// </summary>
		public void Click(int row, in Engine_UiModel.MenuBoxState box)
		{
			if (row < 0 || row > box.Count || !Ready || (row == box.Count && !box.Cancelable))
			{
				return;
			}

			Go(row, box);
			_repeat = StepInterval;
			Engine_UiSource.Current.PostFrontEndAction(AnswerFor(row, box.Count));
		}

		/// <summary>One frame's pad: steps are held inside the options, A answers the lit row, B answers Back.</summary>
		public void Route(Engine_UiSurfaceInput input, in Engine_UiModel.MenuBoxState box)
		{
			_repeat -= input.Delta;
			if (_repeat > 0.0)
			{
				return;
			}

			int position = Position(box);
			if (input.Direction != 0)
			{
				_repeat = StepInterval;
				Go(Move(position, input.Direction, box.Count).Row, box);
			}
			else if (input.Accept)
			{
				if (position < box.Count || box.Cancelable)
				{
					_repeat = StepInterval;
					Engine_UiSource.Current.PostFrontEndAction(AnswerFor(position, box.Count));
				}
			}
			else if (input.Back && box.Cancelable)
			{
				_repeat = StepInterval;
				Engine_UiSource.Current.PostFrontEndAction("MenuBoxAnswer:0");
			}
		}
	}
}
