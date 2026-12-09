using System;
using System.Diagnostics;

namespace Refii.Core;

/// <summary>
/// LIVE VRAM-PRESSURE EVICTION (9B-1b AAA-27): between region changes, when the GPU's video memory
/// nears its budget, the texture cache gives back what it holds beyond what is needed, least
/// recently used first, so a long session on a 6–8 GB card does not fall off a paging cliff.
/// </summary>
/// <remarks>
/// <para>SLOW, NEVER PER FRAME. <see cref="Pump"/> is called each frame but only compares a timestamp;
/// every <see cref="IntervalSeconds"/> it reads the GPU's memory (<see cref="Engine_GpuMemory.Refresh"/>)
/// and the cache's size, and trims only when usage is over <see cref="PressureShare"/> of the
/// budget. Region changes trim on their own (<see cref="Engine_LevelCaches.ReleaseRegion()"/>).</para>
/// <para>WHAT A TRIM FREES. The cache's own references: a texture a material still draws with stays
/// in memory until the material lets it go, so a trim frees the textures nothing is drawing. It aims
/// usage at <see cref="TargetShare"/> of the budget, taking no more than the cache holds.</para>
/// <para>Not while a world build holds, after a device loss, in Classic mode (whose cache is cleared
/// at each region instead), or where the GPU's memory is not known (Android: its RAM tier governs).</para>
/// </remarks>
public static class Engine_VramPressure
{
	/// <summary>The least time between two looks at the GPU's memory.</summary>
	public const double IntervalSeconds = 10;

	/// <summary>Usage over this share of the budget is pressure.</summary>
	public const double PressureShare = 0.90;

	/// <summary>A trim aims usage at this share of the budget.</summary>
	public const double TargetShare = 0.85;

	private static long _lastLook;

	/// <summary>Trims made this session, for the dev overlay and tests.</summary>
	public static int Trims { get; private set; }

	/// <summary>
	/// What the cache should be trimmed to, or null when there is no pressure: under pressure, the
	/// cache's bytes less the usage over <see cref="TargetShare"/>, and never below 0.
	/// </summary>
	public static long? TrimTarget(long cacheBytes, GpuMemoryInfo gpu)
	{
		long plan = gpu.PlanBytes;
		if (plan <= 0 || gpu.UsageBytes <= 0 || cacheBytes <= 0 || gpu.UsageBytes <= plan * PressureShare)
		{
			return null;
		}

		long over = gpu.UsageBytes - (long)(plan * TargetShare);
		return Math.Max(0L, cacheBytes - over);
	}

	/// <summary>Once a frame from the game world: every <see cref="IntervalSeconds"/>, trims the texture cache if video memory is under pressure.</summary>
	public static void Pump(bool worldBuildHeld, bool deviceLost)
	{
		if (worldBuildHeld || deviceLost || Refii.Models.Engine_ClassicMaterial.Active)
		{
			return;
		}

		long now = Stopwatch.GetTimestamp();
		if (_lastLook == 0)
		{
			// The first look starts the query off the main thread (NVML's first call takes tens of
			// milliseconds); the next one, an interval later, finds it answered.
			_lastLook = now;
			Engine_GpuMemory.Prefetch();
			return;
		}

		if (Stopwatch.GetElapsedTime(_lastLook, now).TotalSeconds < IntervalSeconds)
		{
			return;
		}

		_lastLook = now;
		GpuMemoryInfo gpu = Engine_GpuMemory.Refresh();
		if (!gpu.Known)
		{
			return;
		}

		long cache = Refii.Textures.Engine_TexLibrary.LiveBytes();
		if (TrimTarget(cache, gpu) is not { } target)
		{
			return;
		}

		++Trims;
		Godot.GD.Print($"[vram] pressure: {gpu.UsageBytes >> 20} of {gpu.PlanBytes >> 20} MB in use; " +
			$"texture cache {cache >> 20} MB trimmed to {target >> 20} MB");
		Refii.Textures.Engine_TexLibrary.TrimToBudget(Math.Max(1L, target));
	}
}
