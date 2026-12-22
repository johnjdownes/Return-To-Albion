using System;
using System.Diagnostics;
using System.Globalization;
using Refii.Textures;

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

	/// <summary>The setting: <c>auto</c> (follow the card's headroom), or <c>full</c>, <c>tight</c> or <c>source</c> to pin the world texture tier.</summary>
	public const string TierKey = "texture_memory_tier";

	/// <summary>
	/// Usage from this share of the budget steps the world texture tier up to Tight.
	/// </summary>
	/// <remarks>
	/// THE THRESHOLDS ARE BIASED TOWARD THE LOWER TIER. Too tight a tier costs some sharpness on
	/// textures that are mostly small on screen; an overflow costs the frame rate, because the card
	/// pages into system memory. So it escalates early (80 %, 95 %) and relaxes only well below
	/// (<see cref="RelaxShare"/>), one step at a time, so it does not flap around a boundary.
	/// </remarks>
	public const double EscalateTightShare = 0.80;

	/// <summary>Usage from this share of the budget steps the world texture tier up to Source.</summary>
	public const double EscalateSourceShare = 0.95;

	/// <summary>Usage under this share of the budget lets the tier step back one level toward Full.</summary>
	public const double RelaxShare = 0.55;

	private static long _lastLook;
	private static bool _tierRead;
	private static TexMemoryTier? _pinned;
	private static bool _wasPinned;

	/// <summary>
	/// Trims made this session that freed at least 1 MB, for the dev overlay and tests. A pass that
	/// found nothing to drop is not counted (it used to be).
	/// </summary>
	public static int Trims { get; private set; }

	/// <summary>Times the world texture tier changed this session, for the dev overlay and tests.</summary>
	public static int TierChanges { get; private set; }

	/// <summary>Lines written by <see cref="Retune"/> go here when set (tests); otherwise the Godot log.</summary>
	internal static System.Action<string>? LogOverride { get; set; }

	/// <summary>
	/// The tier the setting pins, or null for <c>auto</c>. Anything unrecognised is <c>auto</c>; case is ignored.
	/// </summary>
	public static TexMemoryTier? ParseTierSetting(string? setting) =>
		(setting ?? string.Empty).Trim().ToLowerInvariant() switch
		{
			"full" => TexMemoryTier.Full,
			"tight" => TexMemoryTier.Tight,
			"source" => TexMemoryTier.Source,
			_ => null,
		};

	/// <summary>Stands in for the config file's tier setting when set (tests); otherwise the file is read.</summary>
	internal static System.Func<string?>? SettingOverride { get; set; }

	/// <summary>Forgets the read setting so the next <see cref="Retune"/> reads it again (tests, settings reload).</summary>
	public static void Reset()
	{
		_tierRead = false;
		_pinned = null;
		_wasPinned = false;
		_lastLook = 0;
	}

	private static TexMemoryTier? PinnedTier()
	{
		if (!_tierRead)
		{
			ReloadSetting();
		}

		return _pinned;
	}

	/// <summary>
	/// Reads the setting again (the config is cached by modification time, so this is cheap), so an
	/// edit made during the session is followed at the next region change.
	/// </summary>
	public static void ReloadSetting()
	{
		string setting = "auto";
		try
		{
			setting = SettingOverride is { } over
				? over() ?? "auto"
				: Engine_RefiiConfig.String(Engine_RefiiConfig.Read(out _), TierKey, "auto");
		}
		catch (System.Exception)
		{
			setting = "auto";
		}

		_pinned = ParseTierSetting(setting);
		_tierRead = true;
	}

	/// <summary>
	/// Applies a pinned tier without a reading of the card: the setting is read afresh and, when it
	/// pins a tier, the tier is set; <c>auto</c> right after a pin restarts the automatic choice from
	/// Full, and otherwise changes nothing. Called before the first world build
	/// and at each region change, so a pin holds from the first area and follows edits.
	/// </summary>
	public static void ApplyPin()
	{
		ReloadSetting();
		Retune(GpuMemoryInfo.Unknown);
	}

	/// <summary>
	/// The world texture tier for this reading of the card, given the current one. A card whose memory
	/// is not known (Android, a failed query) keeps the current tier.
	/// </summary>
	public static TexMemoryTier DecideTier(TexMemoryTier current, GpuMemoryInfo gpu)
	{
		if (!gpu.Known || gpu.UsageBytes <= 0)
		{
			return current;
		}

		double share = (double)gpu.UsageBytes / gpu.PlanBytes;
		if (share >= EscalateSourceShare)
		{
			return TexMemoryTier.Source;
		}

		if (share >= EscalateTightShare)
		{
			return current > TexMemoryTier.Tight ? current : TexMemoryTier.Tight;
		}

		if (share < RelaxShare && current != TexMemoryTier.Full)
		{
			return current - 1;
		}

		return current;
	}

	/// <summary>
	/// Sets <see cref="Engine_TexSemantic.WorldTier"/> from this reading of the card (or the pinned
	/// setting) and prints one line when it changes. Safe to call often.
	/// </summary>
	public static void Retune(GpuMemoryInfo gpu)
	{
		TexMemoryTier current = Engine_TexSemantic.WorldTier;
		TexMemoryTier? pin = PinnedTier();
		TexMemoryTier basis = current;
		if (pin is null && _wasPinned)
		{
			// Back to auto: the automatic choice starts again from Full, so a card at 55-80 % is not
			// left at the tier the pin set for the rest of the session.
			basis = TexMemoryTier.Full;
		}

		_wasPinned = pin is not null;
		TexMemoryTier next = pin ?? DecideTier(basis, gpu);
		if (next == current)
		{
			return;
		}

		Engine_TexSemantic.WorldTier = next;
		++TierChanges;
		string line = gpu.Known && gpu.PlanBytes > 0
			? string.Format(CultureInfo.InvariantCulture,
				"[vram] world texture tier {0} -> {1}: {2:N0} of {3:N0} MB in use",
				current, next, gpu.UsageBytes >> 20, gpu.PlanBytes >> 20)
			: string.Format(CultureInfo.InvariantCulture,
				"[vram] world texture tier {0} -> {1}: memory unknown", current, next);
		if (LogOverride is { } log)
		{
			log(line);
		}
		else
		{
			Godot.GD.Print(line);
		}
	}

	/// <summary>Whether this reading of the card is over <see cref="PressureShare"/> of its budget.</summary>
	public static bool UnderPressure(GpuMemoryInfo gpu)
	{
		long plan = gpu.PlanBytes;
		return plan > 0 && gpu.UsageBytes > 0 && gpu.UsageBytes > plan * PressureShare;
	}

	/// <summary>
	/// What the cache should be trimmed to, or null when there is nothing to trim (no pressure, or an empty
	/// cache): under pressure, the cache's bytes less the usage over <see cref="TargetShare"/>, and never below 0.
	/// </summary>
	public static long? TrimTarget(long cacheBytes, GpuMemoryInfo gpu)
	{
		long plan = gpu.PlanBytes;
		if (!UnderPressure(gpu) || cacheBytes <= 0)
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
			ApplyPin();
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

		Retune(gpu);

		if (!UnderPressure(gpu))
		{
			return;
		}

		long cache = Refii.Textures.Engine_TexLibrary.LiveBytes();
		if (TrimTarget(cache, gpu) is { } target)
		{
			TrimTextures(cache, target, gpu);
		}

		// These hold their own memory: trimmed even when the texture cache is empty.
		Refii.Ui.Engine_UiPresentationHost.ActiveInstance?.TrimTextureCache();
		Engine_LevelCaches.ReleaseIdleAuxiliaryCaches();
	}

	private static void TrimTextures(long cache, long target, GpuMemoryInfo gpu)
	{
		// Counted and said only when the trim frees something; a card that stays over budget with
		// nothing left to drop would otherwise repeat "0 MB trimmed to 0 MB" every interval.
		if (cache - target >= (1L << 20))
		{
			++Trims;
			Godot.GD.Print($"[vram] pressure: {gpu.UsageBytes >> 20} of {gpu.PlanBytes >> 20} MB in use; " +
				$"texture cache {cache >> 20} MB trimmed to {target >> 20} MB; world texture tier {Engine_TexSemantic.WorldTier}");
		}
		Refii.Textures.Engine_TexLibrary.TrimToBudget(Math.Max(1L, target));
	}
}
