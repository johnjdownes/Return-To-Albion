using System;

namespace Refii.Core;

/// <summary>
/// FRAME TIMES OVER A WINDOW, for the performance overlay's graph and lows and the benchmark
/// (9B-1a S-4; AAA-30, AAA-15, AAA-29 read it). A ring of the last <see cref="Capacity"/> frames'
/// times in milliseconds, CPU (the frame's wall time) and GPU (the render thread's answer,
/// <see cref="Engine_RenderStats"/>), and the summaries tools report: the average frame rate and
/// the 1% and 0.1% lows.
/// </summary>
/// <remarks>
/// <para>THE LOWS ARE PERCENTILES, as PresentMon and CapFrameX's P1 / P0.1 are: the frame rate of
/// the frame time that 99% (99.9%) of the window's frames beat. A window shorter than the
/// percentile asks for (fewer than 1,000 frames for 0.1%) answers its slowest frame.</para>
/// <para>NO ALLOCATION PER FRAME: <see cref="Add"/> writes into the ring, and the summaries sort a
/// copy in a scratch array made once. The summaries are for a reader a few times a second (the
/// overlay's refresh), not every frame. Main thread.</para>
/// </remarks>
public sealed class Engine_FrameTimeStats
{
	/// <summary>The frames a window holds by default: about 17 s at 60 FPS, 4 s at 240.</summary>
	public const int DefaultCapacity = 1024;

	private readonly double[] _cpu;
	private readonly double[] _gpu;
	private readonly double[] _scratch;
	private int _next;
	private int _count;

	public Engine_FrameTimeStats(int capacity = DefaultCapacity)
	{
		if (capacity < 1)
		{
			throw new ArgumentOutOfRangeException(nameof(capacity));
		}

		_cpu = new double[capacity];
		_gpu = new double[capacity];
		_scratch = new double[capacity];
	}

	/// <summary>The window's size in frames.</summary>
	public int Capacity => _cpu.Length;

	/// <summary>The frames held now, up to <see cref="Capacity"/>.</summary>
	public int Count => _count;

	/// <summary>
	/// One frame: its time in milliseconds and the GPU's for it (NaN or below 0 when the renderer
	/// has not answered; a GPU summary skips those). A time that is not finite or not above 0 is
	/// not a frame and is dropped.
	/// </summary>
	public void Add(double frameMs, double gpuMs = double.NaN)
	{
		if (!double.IsFinite(frameMs) || frameMs <= 0.0)
		{
			return;
		}

		_cpu[_next] = frameMs;
		_gpu[_next] = double.IsFinite(gpuMs) && gpuMs >= 0.0 ? gpuMs : double.NaN;
		_next = (_next + 1) % _cpu.Length;
		if (_count < _cpu.Length)
		{
			++_count;
		}
	}

	/// <summary>Forgets every frame (a new region, a benchmark's start).</summary>
	public void Clear()
	{
		_next = 0;
		_count = 0;
	}

	/// <summary>The <paramref name="ago"/>-th most recent frame time (0 the last), for a graph drawn newest last.</summary>
	public double FrameAgo(int ago) =>
		ago < 0 || ago >= _count ? double.NaN : _cpu[(_next - 1 - ago + _cpu.Length * 2) % _cpu.Length];

	/// <summary>The <paramref name="ago"/>-th most recent GPU time, NaN where the renderer did not answer.</summary>
	public double GpuAgo(int ago) =>
		ago < 0 || ago >= _count ? double.NaN : _gpu[(_next - 1 - ago + _gpu.Length * 2) % _gpu.Length];

	/// <summary>The mean frame time in milliseconds, NaN for an empty window.</summary>
	public double AverageMs()
	{
		if (_count == 0)
		{
			return double.NaN;
		}

		double sum = 0.0;
		for (int i = 0; i < _count; ++i)
		{
			sum += _cpu[i];
		}

		return sum / _count;
	}

	/// <summary>The average frame rate: frames over the time they took (not the mean of per-frame rates).</summary>
	public double AverageFps() => _count == 0 ? double.NaN : 1000.0 / AverageMs();

	/// <summary>The mean GPU time of the frames the renderer answered for, NaN for none.</summary>
	public double AverageGpuMs()
	{
		double sum = 0.0;
		int n = 0;
		for (int i = 0; i < _count; ++i)
		{
			if (!double.IsNaN(_gpu[i]))
			{
				sum += _gpu[i];
				++n;
			}
		}

		return n == 0 ? double.NaN : sum / n;
	}

	/// <summary>
	/// The frame time that <paramref name="percent"/> of the window's frames are no slower than
	/// (nearest rank), NaN for an empty window. 99 gives the 1% low's frame time.
	/// </summary>
	public double PercentileMs(double percent)
	{
		if (_count == 0)
		{
			return double.NaN;
		}

		Array.Copy(_cpu, _scratch, _count);
		Array.Sort(_scratch, 0, _count);
		double p = Math.Clamp(percent, 0.0, 100.0);
		int rank = (int)Math.Ceiling(p / 100.0 * _count);
		return _scratch[Math.Clamp(rank - 1, 0, _count - 1)];
	}

	/// <summary>The 1% low: the frame rate of the 99th-percentile frame time.</summary>
	public double OnePercentLowFps() => FpsOf(PercentileMs(99.0));

	/// <summary>The 0.1% low: the frame rate of the 99.9th-percentile frame time.</summary>
	public double PointOnePercentLowFps() => FpsOf(PercentileMs(99.9));

	private static double FpsOf(double ms) => double.IsNaN(ms) ? double.NaN : 1000.0 / ms;
}
