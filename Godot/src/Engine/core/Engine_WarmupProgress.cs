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
/// ("2 of 3"). The rate is items per second over the last <see cref="RateWindowSeconds"/> (the whole
/// step until it has run that long), measured up to the moment it is read, so a run of cheap items
/// does not swing it for long and time spent on a slow item lowers it. No estimate until the step has
/// run <see cref="MinSecondsForEstimate"/> and done a little work, because the first seconds are
/// enumeration and cache hits and would promise a time that is far too short.</para>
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

	/// <summary>How far back the rate is measured.</summary>
	public const double RateWindowSeconds = 30.0;

	/// <summary>The least time between two samples, and the least span a rate is taken over.</summary>
	private const double SampleSeconds = 0.5;

	/// <summary>Samples kept: enough, at <see cref="SampleSeconds"/> apart, to reach past the window.</summary>
	private const int SampleCapacity = (int)(RateWindowSeconds / SampleSeconds) + 4;

	private readonly Func<double> _clockSeconds;
	private readonly object _gate = new();
	private int _sweep;

	private Step _step;
	private int _stepIndex = 1;
	private int _stepCount = 1;
	private int _done;
	private int _total;
	private double _stepStarted;

	// A ring of (time, done), oldest at _sampleHead; preallocated so a report allocates nothing.
	private readonly double[] _sampleAt = new double[SampleCapacity];
	private readonly int[] _sampleDone = new int[SampleCapacity];
	private int _sampleHead;
	private int _sampleCount;

	/// <summary>A tracker reading time from <paramref name="clockSeconds"/> (a monotonic clock in seconds).</summary>
	public Engine_WarmupProgress(Func<double> clockSeconds)
	{
		_clockSeconds = clockSeconds ?? throw new ArgumentNullException(nameof(clockSeconds));
		_stepStarted = clockSeconds();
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
			_sampleHead = 0;
			_sampleCount = 0;
		}
	}

	/// <summary>
	/// The step's work so far. Any thread. A count that goes backwards is ignored while the total is the
	/// same; with a new total it is a recount, and the samples reset.
	/// </summary>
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

			if (done < _done)
			{
				_sampleCount = 0;   // a recounted step: the old samples measure nothing
			}

			_total = total;
			_done = done;
			if (total > 0)
			{
				Sample(_clockSeconds(), done);
			}
		}
	}

	/// <summary>
	/// Keeps a sample, unless the newest one is too recent or holds the same count: reports without
	/// progress must not push the samples with progress out of the ring during a stall.
	/// </summary>
	private void Sample(double now, int done)
	{
		if (_sampleCount > 0)
		{
			int newest = (_sampleHead + _sampleCount - 1) % SampleCapacity;
			if (done == _sampleDone[newest] || now - _sampleAt[newest] < SampleSeconds)
			{
				return;
			}
		}

		int slot = (_sampleHead + _sampleCount) % SampleCapacity;
		_sampleAt[slot] = now;
		_sampleDone[slot] = done;
		if (_sampleCount < SampleCapacity)
		{
			_sampleCount++;
		}
		else
		{
			_sampleHead = (_sampleHead + 1) % SampleCapacity;
		}
	}

	/// <summary>
	/// Items per second from the start of the window (or the step's first report) to <paramref name="now"/>;
	/// 0 while there is nothing to measure. A stall longer than the window reaches back to the last
	/// sample with work since it, so the estimate keeps rising instead of vanishing.
	/// </summary>
	private double Rate(double now)
	{
		if (_sampleCount == 0)
		{
			return 0.0;
		}

		int from = _sampleHead;
		for (int i = 1; i < _sampleCount; ++i)
		{
			int next = (_sampleHead + i) % SampleCapacity;
			if (_sampleAt[next] > now - RateWindowSeconds || _sampleDone[next] >= _done)
			{
				break;
			}

			from = next;
		}

		double span = now - _sampleAt[from];
		return span < SampleSeconds ? 0.0 : (_done - _sampleDone[from]) / span;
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
	/// Seconds the step has left at its recent rate, or null while there is too little to go on (the
	/// first <see cref="MinSecondsForEstimate"/> seconds, fewer than <see cref="MinItemsForEstimate"/>
	/// items, or no measured rate yet).
	/// </summary>
	public double? SecondsLeft
	{
		get
		{
			lock (_gate)
			{
				double now = _clockSeconds();
				if (_total > 0 && _done >= _total)
				{
					return 0.0;
				}

				if (_total <= 0 || now - _stepStarted < MinSecondsForEstimate || _done < MinItemsForEstimate)
				{
					return null;
				}

				double rate = Rate(now);
				return rate > 0.0 ? (_total - _done) / rate : null;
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
