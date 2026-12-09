using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Refii.Launcher.Native;

namespace Refii.Core;

/// <summary>Whether the GPU has memory of its own.</summary>
public enum GpuKind
{
	/// <summary>Not known: Android, an unrecognised driver, or before the first query.</summary>
	Unknown,

	/// <summary>Shares system memory (an iGPU or APU).</summary>
	Integrated,

	/// <summary>A card with its own video memory.</summary>
	Discrete,
}

/// <summary>The game's GPU and its video memory, as <see cref="Engine_GpuMemory"/> measured it.</summary>
/// <param name="Adapter">The adapter's name.</param>
/// <param name="Kind">Integrated or discrete.</param>
/// <param name="TotalBytes">Video memory on a discrete card; on an integrated GPU, the system memory it may borrow.</param>
/// <param name="BudgetBytes">What the OS lets the game use before it pages (Windows); 0 where the OS states none.</param>
/// <param name="UsageBytes">In use now: by the game on Windows, by the whole GPU on Linux; 0 when unread.</param>
/// <param name="Source">Where the figures came from (dxgi, sysfs, nvml, unknown), for logs.</param>
public readonly record struct GpuMemoryInfo(
	string Adapter,
	GpuKind Kind,
	long TotalBytes,
	long BudgetBytes,
	long UsageBytes,
	string Source)
{
	/// <summary>Nothing measured: Android, an unknown driver, or a failed query.</summary>
	public static GpuMemoryInfo Unknown { get; } = new(string.Empty, GpuKind.Unknown, 0, 0, 0, "unknown");

	/// <summary>Whether any size was read.</summary>
	public bool Known => PlanBytes > 0;

	/// <summary>What the game should plan to fit in: the OS budget where one is stated, else the total.</summary>
	public long PlanBytes => BudgetBytes > 0 ? BudgetBytes : TotalBytes;
}

/// <summary>
/// THE ONE VRAM QUERY (9B-1b S-6). The game's GPU, whether it is integrated, its video memory, the
/// OS budget and the usage now, for the VRAM budget bar (AAA-26), live texture-cache trimming
/// (AAA-27) and the first-run preset (AAA-28).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Windows: DXGI (<see cref="DxgiInterop"/>). <c>IDXGIAdapter3::QueryVideoMemoryInfo</c> gives
/// the OS budget and this process's usage; the same figures the D3D12 and Vulkan drivers page against.</item>
/// <item>Desktop Linux: the amdgpu and xe drivers' sysfs files (<c>mem_info_vram_total</c>,
/// <c>mem_info_vram_used</c>); for NVIDIA, NVML (<c>libnvidia-ml.so.1</c>), loaded at run time from the
/// driver, so nothing is shipped. Linux has no OS budget: the plan is the total.</item>
/// <item>Android and anything else: <see cref="GpuMemoryInfo.Unknown"/>. Callers fall back to
/// <see cref="Engine_MemoryTier"/> there.</item>
/// </list>
/// The adapter Godot renders on (<c>RenderingServer.GetVideoAdapterName</c>) is preferred when
/// several are present, and Godot's own device type settles integrated or discrete when it knows.
/// Queries cost a few hundred microseconds (NVML's first one tens of milliseconds), so callers ask
/// for <see cref="Current"/> and <see cref="Refresh"/> at most every <see cref="RefreshSeconds"/>,
/// never per frame. Nothing here runs from a static initializer: Godot natives would crash a test host.
/// </remarks>
public static class Engine_GpuMemory
{
	/// <summary>The least time between two real queries; <see cref="Refresh"/> answers the last one sooner.</summary>
	public const double RefreshSeconds = 5;

	/// <summary>A DXGI adapter with less dedicated memory than this is an integrated GPU's carve-out.</summary>
	public const long IntegratedDedicatedBytes = 512L << 20;

	/// <summary>An amdgpu card reporting less VRAM than this is an APU's carve-out.</summary>
	public const long IntegratedSysfsBytes = 1L << 30;

	private const string NvmlLibrary = "libnvidia-ml.so.1";

	private static readonly object Gate = new();
	private static GpuMemoryInfo? _current;
	private static long _queriedAt;
	private static Task? _prefetch;

	/// <summary>Replaces the real query (tests, tools).</summary>
	public static Func<GpuMemoryInfo>? QueryOverride { get; set; }

	/// <summary>The last measurement, querying once if there is none yet.</summary>
	public static GpuMemoryInfo Current
	{
		get
		{
			lock (Gate)
			{
				if (_current is { } known)
				{
					return known;
				}
			}

			return Refresh(force: true);
		}
	}

	/// <summary>A fresh measurement when the last is older than <see cref="RefreshSeconds"/> (or <paramref name="force"/>), else the last.</summary>
	public static GpuMemoryInfo Refresh(bool force = false)
	{
		lock (Gate)
		{
			if (!force && _current is { } recent &&
				Stopwatch.GetElapsedTime(_queriedAt).TotalSeconds < RefreshSeconds)
			{
				return recent;
			}
		}

		GpuMemoryInfo measured;
		try
		{
			measured = QueryOverride?.Invoke() ?? Query();
		}
		catch (Exception ex)
		{
			Godot.GD.Print($"[gpu-memory] query failed: {ex.Message}");
			measured = GpuMemoryInfo.Unknown;
		}

		lock (Gate)
		{
			bool first = _current is null;
			_current = measured;
			_queriedAt = Stopwatch.GetTimestamp();
			// The first real measurement goes to the log; an override (a test host, without Godot) is not printed.
			if (first && QueryOverride is null)
			{
				Godot.GD.Print($"[gpu-memory] {Describe(measured)}");
			}
		}

		return measured;
	}

	/// <summary>Starts the first query off the calling thread, so a page that shows the figures later finds them ready.</summary>
	public static void Prefetch()
	{
		lock (Gate)
		{
			if (_current is not null || _prefetch is not null)
			{
				return;
			}

			_prefetch = Task.Run(() => _ = Current);
		}
	}

	/// <summary>Forgets the last measurement (tests).</summary>
	public static void Reset()
	{
		lock (Gate)
		{
			_current = null;
			_prefetch = null;
		}
	}

	/// <summary>One line for logs.</summary>
	public static string Describe(GpuMemoryInfo info) =>
		info.Known
			? $"{info.Adapter} ({info.Kind}, {info.Source}): total {Mb(info.TotalBytes)} MB, budget {Mb(info.BudgetBytes)} MB, used {Mb(info.UsageBytes)} MB"
			: "video memory unknown on this platform";

	private static long Mb(long bytes) => bytes >> 20;

	// ---------------------------------------------------------------------------------------
	// THE QUERY.
	// ---------------------------------------------------------------------------------------

	private static GpuMemoryInfo Query()
	{
		(string name, GpuKind godotKind, string vendor) = GodotAdapter();
		GpuMemoryInfo found = GpuMemoryInfo.Unknown;
		if (OperatingSystem.IsWindows())
		{
			found = FromDxgi(DxgiInterop.Adapters(), name);
		}
		else if (Engine_Platform.IsDesktopLinux)
		{
			bool nvidia = vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
				name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase);
			found = nvidia ? ReadNvml() : ReadSysfs();
			if (!found.Known)
			{
				found = nvidia ? ReadSysfs() : ReadNvml();
			}
		}

		return found.Known ? WithKind(found, godotKind) : found;
	}

	/// <summary>Godot's own word on integrated or discrete wins over the size rule when it has one.</summary>
	public static GpuMemoryInfo WithKind(GpuMemoryInfo info, GpuKind godotKind) =>
		godotKind == GpuKind.Unknown ? info : info with { Kind = godotKind };

	private static (string Name, GpuKind Kind, string Vendor) GodotAdapter()
	{
		try
		{
			string name = Godot.RenderingServer.GetVideoAdapterName() ?? string.Empty;
			string vendor = Godot.RenderingServer.GetVideoAdapterVendor() ?? string.Empty;
			GpuKind kind = Godot.RenderingServer.GetVideoAdapterType() switch
			{
				Godot.RenderingDevice.DeviceType.IntegratedGpu => GpuKind.Integrated,
				Godot.RenderingDevice.DeviceType.DiscreteGpu => GpuKind.Discrete,
				_ => GpuKind.Unknown,
			};
			return (name, kind, vendor);
		}
		catch (Exception)
		{
			// No rendering server (a headless tool): the driver's figures decide alone.
			return (string.Empty, GpuKind.Unknown, string.Empty);
		}
	}

	// ---------------------------------------------------------------------------------------
	// WINDOWS: DXGI.
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// The adapter Godot renders on (by name), else the one with the most dedicated memory. An
	/// integrated GPU's total is the system memory it may borrow; its budget, as DXGI states it,
	/// already counts that.
	/// </summary>
	public static GpuMemoryInfo FromDxgi(IReadOnlyList<(DxgiAdapterDesc Desc, DxgiMemoryInfo? Memory)> adapters, string? preferredName)
	{
		if (adapters.Count == 0)
		{
			return GpuMemoryInfo.Unknown;
		}

		(DxgiAdapterDesc desc, DxgiMemoryInfo? memory) = adapters
			.Where(adapter => SameAdapter(adapter.Desc.Description, preferredName))
			.DefaultIfEmpty(adapters.OrderByDescending(adapter => adapter.Desc.DedicatedVideoBytes).First())
			.First();
		bool integrated = desc.DedicatedVideoBytes < IntegratedDedicatedBytes;
		return new GpuMemoryInfo(
			desc.Description,
			integrated ? GpuKind.Integrated : GpuKind.Discrete,
			integrated ? desc.SharedSystemBytes : desc.DedicatedVideoBytes,
			memory?.BudgetBytes ?? 0,
			memory?.UsageBytes ?? 0,
			"dxgi");
	}

	/// <summary>Godot and DXGI name the same adapter slightly differently ("NVIDIA GeForce RTX 4070" in both, give or take a suffix).</summary>
	public static bool SameAdapter(string description, string? godotName) =>
		!string.IsNullOrWhiteSpace(godotName) && !string.IsNullOrWhiteSpace(description) &&
		(description.Contains(godotName.Trim(), StringComparison.OrdinalIgnoreCase) ||
		 godotName.Contains(description.Trim(), StringComparison.OrdinalIgnoreCase));

	// ---------------------------------------------------------------------------------------
	// LINUX: SYSFS (amdgpu, xe) AND NVML (NVIDIA).
	// ---------------------------------------------------------------------------------------

	/// <summary>A sysfs number file's bytes; 0 when absent or unreadable.</summary>
	public static long ParseSysfsBytes(string? text) =>
		long.TryParse(text?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long bytes)
			? bytes
			: 0;

	/// <summary>
	/// The card with the most VRAM among <paramref name="cards"/> (each a <c>/sys/class/drm/cardN</c>
	/// directory), read through <paramref name="read"/> (a path to its text, or null).
	/// </summary>
	public static GpuMemoryInfo FromSysfs(IEnumerable<string> cards, Func<string, string?> read)
	{
		GpuMemoryInfo best = GpuMemoryInfo.Unknown;
		foreach (string card in cards)
		{
			string device = Path.Combine(card, "device");
			long total = ParseSysfsBytes(read(Path.Combine(device, "mem_info_vram_total")));
			if (total <= best.TotalBytes)
			{
				continue;
			}

			long used = ParseSysfsBytes(read(Path.Combine(device, "mem_info_vram_used")));
			string name = read(Path.Combine(device, "product_name"))?.Trim() is { Length: > 0 } product
				? product
				: Path.GetFileName(card);
			best = new GpuMemoryInfo(
				name,
				total < IntegratedSysfsBytes ? GpuKind.Integrated : GpuKind.Discrete,
				total,
				0,
				used,
				"sysfs");
		}

		return best;
	}

	private static GpuMemoryInfo ReadSysfs()
	{
		const string drm = "/sys/class/drm";
		if (!Directory.Exists(drm))
		{
			return GpuMemoryInfo.Unknown;
		}

		IEnumerable<string> cards = Directory.GetDirectories(drm, "card*")
			.Where(dir => Path.GetFileName(dir)[4..].All(char.IsAsciiDigit) && Path.GetFileName(dir).Length > 4);
		return FromSysfs(cards, path =>
		{
			try
			{
				return File.Exists(path) ? File.ReadAllText(path) : null;
			}
			catch (Exception)
			{
				return null;
			}
		});
	}

	/// <summary>An <c>nvmlMemory_t</c> (total, free, used; each 64-bit) for <paramref name="name"/>.</summary>
	public static GpuMemoryInfo FromNvml(ReadOnlySpan<byte> memory, string name)
	{
		long total = (long)BinaryPrimitives.ReadUInt64LittleEndian(memory);
		long used = (long)BinaryPrimitives.ReadUInt64LittleEndian(memory[16..]);
		return total <= 0
			? GpuMemoryInfo.Unknown
			: new GpuMemoryInfo(name, GpuKind.Discrete, total, 0, used, "nvml");
	}

	private static IntPtr _nvmlDevice;
	private static unsafe delegate* unmanaged<IntPtr, byte*, int> _nvmlMemoryInfo;
	private static string _nvmlName = "NVIDIA GPU";

	/// <summary>NVML's first device; the library stays loaded and initialised for the process, so later reads are one call.</summary>
	private static unsafe GpuMemoryInfo ReadNvml()
	{
		if (_nvmlDevice == IntPtr.Zero)
		{
			if (!NativeLibrary.TryLoad(NvmlLibrary, out IntPtr library) ||
				!NativeLibrary.TryGetExport(library, "nvmlInit_v2", out IntPtr init) ||
				!NativeLibrary.TryGetExport(library, "nvmlDeviceGetHandleByIndex_v2", out IntPtr byIndex) ||
				!NativeLibrary.TryGetExport(library, "nvmlDeviceGetMemoryInfo", out IntPtr memoryInfo))
			{
				return GpuMemoryInfo.Unknown;
			}

			if (((delegate* unmanaged<int>)init)() != 0)
			{
				return GpuMemoryInfo.Unknown;
			}

			IntPtr device;
			if (((delegate* unmanaged<uint, IntPtr*, int>)byIndex)(0, &device) != 0 || device == IntPtr.Zero)
			{
				return GpuMemoryInfo.Unknown;
			}

			if (NativeLibrary.TryGetExport(library, "nvmlDeviceGetName", out IntPtr getName))
			{
				byte* text = stackalloc byte[96];
				if (((delegate* unmanaged<IntPtr, byte*, uint, int>)getName)(device, text, 96) == 0)
				{
					_nvmlName = Marshal.PtrToStringUTF8((IntPtr)text) ?? _nvmlName;
				}
			}

			_nvmlMemoryInfo = (delegate* unmanaged<IntPtr, byte*, int>)memoryInfo;
			_nvmlDevice = device;
		}

		byte* memory = stackalloc byte[24];
		return _nvmlMemoryInfo(_nvmlDevice, memory) == 0
			? FromNvml(new ReadOnlySpan<byte>(memory, 24), _nvmlName)
			: GpuMemoryInfo.Unknown;
	}
}
