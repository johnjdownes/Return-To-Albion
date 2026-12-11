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
/// the last decision, the first <see cref="SettleSeconds"/> after a change left out (they carry the rebuild).</para>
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
	public const double SettleSeconds = 0.25;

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

		if (nowSeconds - _lastChange >= SettleSeconds)
		{
			_sum += cost;
			++_count;
		}

		if (nowSeconds - _windowStart < MinSecondsBetweenChanges || _count < MinFrames)
		{
			return false;
		}

		double average = _sum / _count;
		_sum = 0.0;
		_count = 0;
		_windowStart = nowSeconds;

		int next = Decide(average);
		if (next == Percent)
		{
			return false;
		}

		Percent = next;
		_lastChange = nowSeconds;
		return true;
	}

	/// <summary>
	/// Starts the measuring afresh at <paramref name="nowSeconds"/>, the next <see cref="SettleSeconds"/> left
	/// out: after a stretch without a world (a load, a menu) whose frames say nothing about the world's cost.
	/// The scale stays where it was.
	/// </summary>
	public void Hold(double nowSeconds)
	{
		_sum = 0.0;
		_count = 0;
		_windowStart = nowSeconds;
		_lastChange = nowSeconds;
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
