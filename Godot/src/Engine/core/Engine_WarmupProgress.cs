using System;
using System.Threading;

namespace Refii.Core;

/// <summary>
/// THE START-UP SCREEN'S PROGRESS, TIME LEFT AND SKIP (9B-4, AAA-07). The work behind the screen runs
/// in steps (shaders, then the material sweep, then, when <c>texture_upscaling_when</c> is
/// <c>boot</c>, textures and terrain); each step reports "done of total" from its own thread and the
/// screen reads one line, a bar and an estimate from here a few times a second.
/// </summary>
/// <remarks>
/// <para>PURE AND CLOCK-INJECTED, so the estimate and the skip rules are held by tests on a fake
/// prebuild: nothing here touches Godot, the banks or the cache. <see cref="Report"/> is called from
/// the sweep's worker, the readers from the main thread; one lock covers both.</para>
/// <para>THE ESTIMATE IS PER STEP. A later step's size is not known until it starts (its work list
/// opens every model), so "time left" is the current step's, and the line also names the step
/// ("2 of 3"). The rate is a smoothed items-per-second over the step so far: no estimate until the
/// step has run <see cref="MinSecondsForEstimate"/> and done a little work, because the first
/// seconds are enumeration and cache hits and would promise a time that is far too short.</para>
/// <para>SKIP IS ONE-WAY AND RACES THE FINISH SAFELY. The player may skip only a background step (the
/// sweeps: their results are cache files the live path builds the same way on demand), never the
/// shader compile (skipping that moves the compile stalls into the first minutes of play, which is
/// what the screen exists to stop). <see cref="TryRequestSkip"/> and <see cref="TryFinishBehindScreen"/>
/// share one state word: whichever wins, the other learns it lost, so the worker never runs its
/// blocking full collection after the player has gone into the game, and a skip pressed in the same
/// instant the sweep finished is simply ignored.</para>
/// </remarks>
public sealed class Engine_WarmupProgress
{
	/// <summary>What the screen is waiting on.</summary>
	public enum Step
	{
		/// <summary>Compiling every pipeline. Never skippable.</summary>
		Shaders,

		/// <summary>The ORM material sweep.</summary>
		Materials,

		/// <summary>The texture enhancement sweep (boot mode only).</summary>
		Textures,

		/// <summary>The terrain enhancement sweep (boot mode only).</summary>
		Terrain,
	}

	/// <summary>The background sweep's life: running behind the screen, finished there, or skipped into play.</summary>
	public enum SweepState
	{
		/// <summary>Running, the screen still up.</summary>
		Running = 0,

		/// <summary>Finished while the screen was up (the worker may run its blocking collection).</summary>
		FinishedBehindScreen = 1,

		/// <summary>The player skipped: the sweep finishes during play, without a blocking collection.</summary>
		Skipped = 2,
	}

	/// <summary>Seconds a step must have run before an estimate is shown.</summary>
	public const double MinSecondsForEstimate = 2.0;

	/// <summary>Items a step must have done before an estimate is shown.</summary>
	public const int MinItemsForEstimate = 8;

	/// <summary>Weight of the newest rate sample in the smoothed rate (0..1).</summary>
	public const double RateSmoothing = 0.25;

	private readonly Func<double> _clockSeconds;
	private readonly object _gate = new();
	private int _sweep;

	private Step _step;
	private int _stepIndex = 1;
	private int _stepCount = 1;
	private int _done;
	private int _total;
	private double _stepStarted;
	private double _lastSampleAt;
	private int _lastSampleDone;
	private double _rate;

	/// <summary>A tracker reading time from <paramref name="clockSeconds"/> (a monotonic clock in seconds).</summary>
	public Engine_WarmupProgress(Func<double> clockSeconds)
	{
		_clockSeconds = clockSeconds ?? throw new ArgumentNullException(nameof(clockSeconds));
		_stepStarted = clockSeconds();
		_lastSampleAt = _stepStarted;
	}

	/// <summary>A tracker on the process's monotonic clock.</summary>
	public static Engine_WarmupProgress OnWallClock()
	{
		var watch = System.Diagnostics.Stopwatch.StartNew();
		return new Engine_WarmupProgress(() => watch.Elapsed.TotalSeconds);
	}

	/// <summary>The step in progress.</summary>
	public Step Current
	{
		get
		{
			lock (_gate)
			{
				return _step;
			}
		}
	}

	/// <summary>
	/// A new step starts: its counts and its estimate reset. <paramref name="index"/> is 1-based out of
	/// <paramref name="count"/> steps; both are clamped so the line never reads "4 of 3".
	/// </summary>
	public void Begin(Step step, int index, int count)
	{
		lock (_gate)
		{
			_step = step;
			_stepCount = Math.Max(1, count);
			_stepIndex = Math.Clamp(index, 1, _stepCount);
			_done = 0;
			_total = 0;
			_stepStarted = _clockSeconds();
			_lastSampleAt = _stepStarted;
			_lastSampleDone = 0;
			_rate = 0.0;
		}
	}

	/// <summary>The step's work so far. Any thread. A count that goes backwards is ignored.</summary>
	public void Report(int done, int total)
	{
		lock (_gate)
		{
			total = Math.Max(0, total);
			done = Math.Clamp(done, 0, total == 0 ? Math.Max(0, done) : total);
			if (done < _done && total == _total)
			{
				return;
			}

			_total = total;
			double now = _clockSeconds();
			double span = now - _lastSampleAt;
			if (span >= 0.5 && done > _lastSampleDone)
			{
				double sample = (done - _lastSampleDone) / span;
				_rate = _rate <= 0.0 ? sample : _rate + RateSmoothing * (sample - _rate);
				_lastSampleAt = now;
				_lastSampleDone = done;
			}

			_done = done;
		}
	}

	/// <summary>The step's share done, 0..1 (0 while its size is unknown).</summary>
	public double Fraction
	{
		get
		{
			lock (_gate)
			{
				return _total <= 0 ? 0.0 : Math.Clamp((double)_done / _total, 0.0, 1.0);
			}
		}
	}

	/// <summary>
	/// Seconds the step has left at its smoothed rate, or null while there is too little to go on (the
	/// first <see cref="MinSecondsForEstimate"/> seconds, fewer than <see cref="MinItemsForEstimate"/>
	/// items, or no measured rate yet).
	/// </summary>
	public double? SecondsLeft
	{
		get
		{
			lock (_gate)
			{
				double ran = _clockSeconds() - _stepStarted;
				if (_total <= 0 || _done >= _total || ran < MinSecondsForEstimate ||
					_done < MinItemsForEstimate || _rate <= 0.0)
				{
					return _total > 0 && _done >= _total ? 0.0 : null;
				}

				return (_total - _done) / _rate;
			}
		}
	}

	/// <summary>The step's counts, as one snapshot.</summary>
	public (Step Step, int Index, int Count, int Done, int Total) Snapshot()
	{
		lock (_gate)
		{
			return (_step, _stepIndex, _stepCount, _done, _total);
		}
	}

	/// <summary>Whether the screen may offer Skip now: only a background sweep, only while it runs.</summary>
	public bool CanSkip => Current != Step.Shaders && Sweep == SweepState.Running;

	/// <summary>The background sweep's state.</summary>
	public SweepState Sweep => (SweepState)Volatile.Read(ref _sweep);

	/// <summary>True once the player skipped into play.</summary>
	public bool Skipped => Sweep == SweepState.Skipped;

	/// <summary>
	/// The player asked to skip. True when the skip took (the sweep was still running and the step is
	/// skippable); false when the sweep had already finished or the shaders are still compiling.
	/// </summary>
	public bool TryRequestSkip()
	{
		if (Current == Step.Shaders)
		{
			return false;
		}

		return Interlocked.CompareExchange(ref _sweep, (int)SweepState.Skipped, (int)SweepState.Running) ==
			(int)SweepState.Running;
	}

	/// <summary>
	/// The sweep's worker finished. True when it finished while the screen was still up (the worker may
	/// then pay its blocking collection there); false when the player had already skipped into play.
	/// </summary>
	public bool TryFinishBehindScreen() =>
		Interlocked.CompareExchange(ref _sweep, (int)SweepState.FinishedBehindScreen, (int)SweepState.Running) ==
		(int)SweepState.Running;

	/// <summary>The text key that names <paramref name="step"/>.</summary>
	public static string StepKey(Step step) => step switch
	{
		Step.Shaders => "REFII_WARMUP_SHADERS",
		Step.Materials => "REFII_WARMUP_MATERIALS",
		Step.Textures => "REFII_WARMUP_TEXTURES",
		_ => "REFII_WARMUP_TERRAIN",
	};

	/// <summary>Seconds as <c>m:ss</c> (or <c>h:mm:ss</c>), the same in every language; rounded up, never below 0:01.</summary>
	public static string FormatDuration(double seconds)
	{
		long whole = (long)Math.Ceiling(Math.Max(1.0, seconds));
		long hours = whole / 3600;
		long minutes = whole / 60 % 60;
		long secs = whole % 60;
		return hours > 0
			? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{secs:00}")
			: string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{minutes}:{secs:00}");
	}

	/// <summary>
	/// The screen's line in the culture in force: the step's name, "2 of 3" when there is more than one
	/// step, the counts once they are known, and the time left once it can be estimated.
	/// </summary>
	public string StatusLine()
	{
		(Step step, int index, int count, int done, int total) = Snapshot();
		double? left = SecondsLeft;
		var line = new System.Text.StringBuilder(Refii.Text.Engine_OwnWords.Say(StepKey(step)));
		if (count > 1)
		{
			line.Append(" (").Append(Refii.Text.Engine_OwnWords.Say("REFII_WARMUP_STEP", index, count)).Append(')');
		}

		if (total > 0)
		{
			line.Append("   ").Append(Refii.Text.Engine_OwnWords.Say("REFII_WARMUP_COUNT",
				done.ToString("N0", System.Globalization.CultureInfo.InvariantCulture),
				total.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)));
		}

		if (left is { } seconds && seconds > 0.0)
		{
			line.Append("   ").Append(Refii.Text.Engine_OwnWords.Say("REFII_WARMUP_TIME_LEFT", FormatDuration(seconds)));
		}

		return line.ToString();
	}
}
