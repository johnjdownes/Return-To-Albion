using System;

namespace Refii.Core;

/// <summary>
/// DYNAMIC RESOLUTION (9B-4 AAA-29): moves the 3D render scale between <c>drs_min_scale</c> and
/// <c>drs_max_scale</c> percent of the screen to hold <c>drs_target_fps</c>. Pure: fed a clock and each
/// frame's times, it answers the scale; the window applies it (<c>GameWindow</c>, through
/// <c>GameWindowSettings.DynamicScalePercent</c>). Every title, the ForwardPlus renderer only.
/// </summary>
/// <remarks>
/// <para>STEADY RATHER THAN FAST. Godot rebuilds the 3D buffers when the scale changes (and TAA / FSR 2
/// lose their history), so every change costs a little: the scale moves in <see cref="StepPercent"/> steps,
/// at most once every <see cref="MinSecondsBetweenChanges"/> s, and only on the average of the frames since
/// the last decision.</para>
/// <para>SETTLING BY FRAMES AS WELL AS TIME. A rebuild at a large size stalls a few frames for longer than any
/// fixed time, and those frames would ask for another step, which stalls again. So every frame after a change
/// is left out until <see cref="SettleSeconds"/> have passed AND <see cref="SettleFrames"/> frames have been fed.</para>
/// <para>HITCHES ARE NOT LOAD. A frame costing more than <see cref="HitchFactor"/> budgets (a shader compile, a
/// collection, a save) is left out of the average, up to <see cref="MaxHitchRun"/> in a row; a longer run is a
/// GPU that really is that slow and counts, so the scale can still drop (settling frames make no part of a run).
/// So do hitches that keep coming between good frames: more of them in one window than two, or than one in twenty
/// good ones, are all put back, before the window is judged to have frames enough for a decision.</para>
/// <para>RISE HOLD. After a drop from a scale, no rise back to it (or above) for <see cref="RiseHoldSeconds"/>:
/// <see cref="RiseHoldStart"/> s, doubled each time a rise is followed by a drop within
/// <see cref="RiseProbationSeconds"/> s (at most <see cref="RiseHoldMax"/>), and back to the start after
/// <see cref="QuietSeconds"/> s with no change and no hold running.</para>
/// <para>HYSTERESIS: it drops a step when the frames use more than <see cref="DropAbove"/> of the budget,
/// and rises a step only when the frame cost predicted at the higher scale (cost grows with the pixel
/// count, the scale squared) stays under <see cref="RiseBelow"/> of it. The gap between the two keeps a
/// scene that sits near the budget from stepping up and down every two seconds.</para>
/// <para>THE GPU'S TIME WHEN IT IS KNOWN. A frame under vsync or a frame cap lasts the budget whatever the
/// GPU did, so the frame time alone could never show room to rise; the viewport's measured GPU time
/// (<see cref="Engine_RenderStats"/>) is used when the renderer gives it, the frame time otherwise. A CPU-bound
/// frame is not helped by fewer pixels, and the GPU time does not ask for them.</para>
/// </remarks>
public sealed class Engine_DynamicResolution
{
	/// <summary>The scale moves by this many percentage points.</summary>
	public const int StepPercent = 5;

	/// <summary>At most one change in this many seconds.</summary>
	public const double MinSecondsBetweenChanges = 2.0;

	/// <summary>Frames this long after a change are left out of the average (the buffer rebuild).</summary>
	public const double SettleSeconds = 0.5;

	/// <summary>And at least this many frames after a change are left out, however long they took.</summary>
	public const int SettleFrames = 10;

	/// <summary>A frame costing more than this many budgets is a hitch, not load.</summary>
	public const double HitchFactor = 3.0;

	/// <summary>Hitches in a row beyond this many are load: the GPU really is that slow.</summary>
	public const int MaxHitchRun = 5;

	/// <summary>The rise hold after a drop: its start and its cap, in seconds.</summary>
	public const double RiseHoldStart = 10.0, RiseHoldMax = 120.0;

	/// <summary>A drop this soon after a rise doubles the rise hold.</summary>
	public const double RiseProbationSeconds = 10.0;

	/// <summary>This long with no change (and no hold running) puts the rise hold back to its start.</summary>
	public const double QuietSeconds = 60.0;

	/// <summary>Drop a step when the average frame cost is above this share of the budget.</summary>
	public const double DropAbove = 0.95;

	/// <summary>Rise a step only when the cost predicted at the next step is below this share of the budget.</summary>
	public const double RiseBelow = 0.80;

	/// <summary>Frames a decision needs at least.</summary>
	public const int MinFrames = 20;

	/// <summary>The setting keys.</summary>
	public const string EnabledKey = "drs_enabled", TargetKey = "drs_target_fps", MinKey = "drs_min_scale", MaxKey = "drs_max_scale";

	/// <summary>The settings' ranges (percent and frames per second).</summary>
	public const int MinScaleFloor = 50, MinScaleCeiling = 100, MaxScaleFloor = 70, MaxScaleCeiling = 100, TargetFloor = 30, TargetCeiling = 240;

	/// <summary>The settings' defaults.</summary>
	public const int DefaultMinScale = 70, DefaultMaxScale = 100, DefaultTarget = 0;

	private double _lastChange = double.NegativeInfinity;
	private double _windowStart = double.NaN;
	private double _sum;
	private int _count;
	private int _framesSinceChange = SettleFrames;
	private int _hitches;
	private int _hitchRun;
	private int _windowHitches;
	private double _hitchSum;
	private double _lastScaleChange = double.NegativeInfinity;
	private double _lastRise = double.NegativeInfinity;
	private double _riseBlockedUntil = double.NegativeInfinity;
	private int _riseBlockedPercent = int.MaxValue;

	/// <summary>A controller between <paramref name="minPercent"/> and <paramref name="maxPercent"/> holding <paramref name="targetFps"/>; it starts at the top.</summary>
	public Engine_DynamicResolution(int targetFps, int minPercent, int maxPercent)
	{
		(MinPercent, MaxPercent) = ClampRange(minPercent, maxPercent);
		TargetFps = Math.Clamp(targetFps, 1, 1000);
		Percent = MaxPercent;
	}

	/// <summary>The frame rate held.</summary>
	public int TargetFps { get; }

	/// <summary>The lowest scale, in percent.</summary>
	public int MinPercent { get; }

	/// <summary>The highest scale, in percent.</summary>
	public int MaxPercent { get; }

	/// <summary>The scale now, in percent of the screen.</summary>
	public int Percent { get; private set; }

	/// <summary>Frames left out of the average as hitches, since this controller was made.</summary>
	public int Hitches => _hitches;

	/// <summary>The average frame cost the last decision was made on, in ms.</summary>
	public double LastAverageMs { get; private set; }

	/// <summary>How long the next drop will hold off a rise back, in seconds.</summary>
	public double RiseHoldSeconds { get; private set; } = RiseHoldStart;

	/// <summary>The frame budget in ms.</summary>
	public double BudgetMs => 1000.0 / TargetFps;

	/// <summary>
	/// The range the settings give: each clamped to its own bounds, and a minimum above the maximum lowered
	/// to it (the player asked for a ceiling; the floor gives way).
	/// </summary>
	public static (int Min, int Max) ClampRange(int minPercent, int maxPercent)
	{
		int max = Math.Clamp(maxPercent, MaxScaleFloor, MaxScaleCeiling);
		int min = Math.Clamp(minPercent, MinScaleFloor, MinScaleCeiling);
		return (Math.Min(min, max), max);
	}

	/// <summary>
	/// The frame rate to hold: <paramref name="configured"/> when set (30–240), else the frame cap
	/// <paramref name="maxFps"/> when there is one, else the display's <paramref name="refreshHz"/>, else 60.
	/// </summary>
	public static int ResolveTargetFps(int configured, int maxFps, double refreshHz)
	{
		if (configured > 0)
		{
			return Math.Clamp(configured, TargetFloor, TargetCeiling);
		}

		if (maxFps > 0)
		{
			return Math.Clamp(maxFps, TargetFloor, TargetCeiling);
		}

		return double.IsFinite(refreshHz) && refreshHz >= 1.0
			? Math.Clamp((int)Math.Round(refreshHz), TargetFloor, TargetCeiling)
			: 60;
	}

	/// <summary>
	/// One frame at <paramref name="nowSeconds"/> (a monotonic clock): its length <paramref name="frameMs"/> and
	/// the GPU's <paramref name="gpuMs"/> (NaN or 0 when unknown). True when <see cref="Percent"/> changed.
	/// No allocation.
	/// </summary>
	public bool Feed(double nowSeconds, double frameMs, double gpuMs)
	{
		double cost = double.IsFinite(gpuMs) && gpuMs > 0.0 ? gpuMs : frameMs;
		if (!double.IsFinite(cost) || cost <= 0.0 || !double.IsFinite(nowSeconds))
		{
			return false;
		}

		if (double.IsNaN(_windowStart))
		{
			_windowStart = nowSeconds;
		}

		if (_framesSinceChange <= SettleFrames)
		{
			++_framesSinceChange;
		}

		bool hitch = cost > BudgetMs * HitchFactor;
		if (nowSeconds - _lastChange >= SettleSeconds && _framesSinceChange > SettleFrames)
		{
			// Settling frames are no part of a run: a stall after a change says nothing about the load.
			_hitchRun = hitch ? Math.Min(_hitchRun + 1, MaxHitchRun + 1) : 0;
			if (hitch && _hitchRun <= MaxHitchRun)
			{
				++_hitches;
				++_windowHitches;
				_hitchSum += cost;
			}
			else
			{
				_sum += cost;
				++_count;
			}
		}

		if (nowSeconds - _windowStart < MinSecondsBetweenChanges)
		{
			return false;
		}

		// One-offs stay out; heavy frames that keep coming are what the GPU costs. Counted before the frames are:
		// on a GPU so slow that most frames are hitches they are most of what there is to count.
		if (_windowHitches > Math.Max(2, _count / 20))
		{
			_sum += _hitchSum;
			_count += _windowHitches;
			_hitches -= _windowHitches;
			_windowHitches = 0;
			_hitchSum = 0.0;
		}

		if (_count < MinFrames)
		{
			return false;
		}

		double average = _sum / _count;
		_sum = 0.0;
		_count = 0;
		_windowHitches = 0;
		_hitchSum = 0.0;
		_windowStart = nowSeconds;
		LastAverageMs = average;

		if (nowSeconds - Math.Max(_lastScaleChange, _riseBlockedUntil) >= QuietSeconds)
		{
			RiseHoldSeconds = RiseHoldStart;
		}

		int next = Decide(average);
		if (next == Percent || (next > Percent && next >= _riseBlockedPercent && nowSeconds < _riseBlockedUntil))
		{
			return false;
		}

		if (next < Percent)
		{
			if (nowSeconds - _lastRise <= RiseProbationSeconds)
			{
				RiseHoldSeconds = Math.Min(RiseHoldMax, RiseHoldSeconds * 2.0);
				_lastRise = double.NegativeInfinity;
			}

			_riseBlockedPercent = Percent;
			_riseBlockedUntil = nowSeconds + RiseHoldSeconds;
		}
		else
		{
			_lastRise = nowSeconds;
		}

		Percent = next;
		_lastChange = nowSeconds;
		_lastScaleChange = nowSeconds;
		_framesSinceChange = 0;
		_hitchRun = 0;
		return true;
	}

	/// <summary>
	/// Starts the measuring afresh at <paramref name="nowSeconds"/>, the next <see cref="SettleSeconds"/> and
	/// <see cref="SettleFrames"/> frames left out: after a stretch without a world (a load, a menu) whose frames say nothing about the world's cost.
	/// The scale stays where it was.
	/// </summary>
	public void Hold(double nowSeconds)
	{
		_sum = 0.0;
		_count = 0;
		_windowStart = nowSeconds;
		_lastChange = nowSeconds;
		_framesSinceChange = 0;
		_hitchRun = 0;
		_windowHitches = 0;
		_hitchSum = 0.0;
	}

	/// <summary>The scale an average frame cost of <paramref name="averageMs"/> at the current scale asks for.</summary>
	public int Decide(double averageMs)
	{
		double budget = BudgetMs;
		if (averageMs > budget * DropAbove && Percent > MinPercent)
		{
			return Math.Max(MinPercent, Percent - StepPercent);
		}

		if (Percent < MaxPercent)
		{
			int up = Math.Min(MaxPercent, Percent + StepPercent);
			double ratio = (double)up / Percent;
			if (averageMs * ratio * ratio < budget * RiseBelow)
			{
				return up;
			}
		}

		return Percent;
	}
}
