namespace Refii.Tests.Core;

using System;
using System.Collections.Generic;
using System.Text;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Launcher.Native;

/// <summary>
/// The one VRAM query (9B-1b S-6), from fixtures: DXGI's adapter, output and memory structures as
/// 64-bit Windows lays them out, the amdgpu sysfs files, and NVML's memory struct; which adapter is
/// the game's; integrated or discrete; and the throttle on fresh queries.
/// </summary>
[TestSuite]
public class EngineGpuMemoryTests
{
	private const long Gb = 1L << 30;
	private const long Mb = 1L << 20;

	private static byte[] AdapterDesc(string name, uint vendor, ulong dedicated, ulong shared, uint flags)
	{
		var raw = new byte[DxgiInterop.AdapterDesc1Size];
		Encoding.Unicode.GetBytes(name).CopyTo(raw, 0);
		BitConverter.GetBytes(vendor).CopyTo(raw, 256);
		BitConverter.GetBytes(dedicated).CopyTo(raw, 272);
		BitConverter.GetBytes(64UL * (ulong)Mb).CopyTo(raw, 280);
		BitConverter.GetBytes(shared).CopyTo(raw, 288);
		BitConverter.GetBytes(flags).CopyTo(raw, 304);
		return raw;
	}

	[TestCase]
	public void TheAdapterDescriptionReadsAtWindowsOffsets()
	{
		DxgiAdapterDesc desc = DxgiInterop.ParseAdapterDesc1(AdapterDesc("NVIDIA GeForce RTX 4070", 0x10DE, 12UL * Gb, 16UL * Gb, 0));
		AssertThat(desc.Description).IsEqual("NVIDIA GeForce RTX 4070");
		AssertThat(desc.VendorId).IsEqual(0x10DEu);
		AssertThat(desc.DedicatedVideoBytes).IsEqual(12 * Gb);
		AssertThat(desc.SharedSystemBytes).IsEqual(16 * Gb);
		AssertThat(desc.Software).IsFalse();
		AssertThat(DxgiInterop.ParseAdapterDesc1(AdapterDesc("Microsoft Basic Render Driver", 0x1414, 0, 8UL * Gb, 2)).Software).IsTrue();
	}

	[TestCase]
	public void TheOutputAndMemoryDescriptionsReadAtWindowsOffsets()
	{
		var output = new byte[DxgiInterop.OutputDesc1Size];
		BitConverter.GetBytes(DxgiInterop.ColorSpaceHdr10).CopyTo(output, 100);
		BitConverter.GetBytes(0.05f).CopyTo(output, 136);
		BitConverter.GetBytes(1015f).CopyTo(output, 140);
		DxgiOutputDesc desc = DxgiInterop.ParseOutputDesc1(output);
		AssertThat(desc.ColorSpace).IsEqual(DxgiInterop.ColorSpaceHdr10);
		AssertThat(desc.MaxLuminance).IsEqual(1015f);
		AssertThat(Refii.Launcher.Native.HdrDisplayDetector.Classify(desc).IsHdrActive).IsTrue();
		AssertThat(Refii.Launcher.Native.HdrDisplayDetector.Classify(desc with { ColorSpace = 0 }).IsHdrActive).IsFalse();
		AssertThat(Refii.Launcher.Native.HdrDisplayDetector.Classify(desc with { ColorSpace = 0, MaxLuminance = 100f }).Success).IsFalse();

		var memory = new byte[32];
		BitConverter.GetBytes(11UL * (ulong)Gb).CopyTo(memory, 0);
		BitConverter.GetBytes(3UL * (ulong)Gb).CopyTo(memory, 8);
		AssertThat(DxgiInterop.ParseMemoryInfo(memory)).IsEqual(new DxgiMemoryInfo(11 * Gb, 3 * Gb));
	}

	[TestCase]
	public void TheGamesAdapterIsTheOneGodotNamesElseTheLargest()
	{
		var adapters = new List<(DxgiAdapterDesc, DxgiMemoryInfo?)>
		{
			(new DxgiAdapterDesc("Intel(R) UHD Graphics 770", 0x8086, 128 * Mb, 16 * Gb, false), new DxgiMemoryInfo(8 * Gb, 0)),
			(new DxgiAdapterDesc("NVIDIA GeForce RTX 4070", 0x10DE, 12 * Gb, 16 * Gb, false), new DxgiMemoryInfo(11 * Gb, 2 * Gb)),
		};

		GpuMemoryInfo named = Engine_GpuMemory.FromDxgi(adapters, "Intel(R) UHD Graphics 770");
		AssertThat(named.Kind).IsEqual(GpuKind.Integrated);
		AssertThat(named.TotalBytes).IsEqual(16 * Gb);
		AssertThat(named.PlanBytes).IsEqual(8 * Gb);

		GpuMemoryInfo largest = Engine_GpuMemory.FromDxgi(adapters, null);
		AssertThat(largest.Adapter).IsEqual("NVIDIA GeForce RTX 4070");
		AssertThat(largest.Kind).IsEqual(GpuKind.Discrete);
		AssertThat(largest.TotalBytes).IsEqual(12 * Gb);
		AssertThat(largest.BudgetBytes).IsEqual(11 * Gb);
		AssertThat(largest.UsageBytes).IsEqual(2 * Gb);
		AssertThat(largest.PlanBytes).IsEqual(11 * Gb);

		AssertThat(Engine_GpuMemory.FromDxgi(adapters, "Some Other GPU").Adapter).IsEqual("NVIDIA GeForce RTX 4070");
		AssertThat(Engine_GpuMemory.FromDxgi(Array.Empty<(DxgiAdapterDesc, DxgiMemoryInfo?)>(), null).Known).IsFalse();
	}

	[TestCase]
	public void SysfsPicksTheCardWithTheMostVramAndCallsAnApuIntegrated()
	{
		var files = new Dictionary<string, string>
		{
			["/sys/class/drm/card0/device/mem_info_vram_total"] = "536870912\n",
			["/sys/class/drm/card0/device/mem_info_vram_used"] = "104857600\n",
			["/sys/class/drm/card1/device/mem_info_vram_total"] = "17163091968\n",
			["/sys/class/drm/card1/device/mem_info_vram_used"] = "2147483648\n",
			["/sys/class/drm/card1/device/product_name"] = "Radeon RX 7800 XT\n",
		};
		Func<string, string?> read = path => files.TryGetValue(path, out string? text) ? text : null;

		GpuMemoryInfo both = Engine_GpuMemory.FromSysfs(new[] { "/sys/class/drm/card0", "/sys/class/drm/card1" }, read);
		AssertThat(both.Adapter).IsEqual("Radeon RX 7800 XT");
		AssertThat(both.Kind).IsEqual(GpuKind.Discrete);
		AssertThat(both.TotalBytes).IsEqual(17163091968L);
		AssertThat(both.UsageBytes).IsEqual(2 * Gb);
		AssertThat(both.BudgetBytes).IsEqual(0L);
		AssertThat(both.PlanBytes).IsEqual(17163091968L);

		GpuMemoryInfo apu = Engine_GpuMemory.FromSysfs(new[] { "/sys/class/drm/card0" }, read);
		AssertThat(apu.Kind).IsEqual(GpuKind.Integrated);
		AssertThat(apu.Adapter).IsEqual("card0");

		AssertThat(Engine_GpuMemory.FromSysfs(new[] { "/sys/class/drm/card9" }, read).Known).IsFalse();
		AssertThat(Engine_GpuMemory.ParseSysfsBytes(" 42\n")).IsEqual(42L);
		AssertThat(Engine_GpuMemory.ParseSysfsBytes("-1")).IsEqual(0L);
		AssertThat(Engine_GpuMemory.ParseSysfsBytes(null)).IsEqual(0L);
	}

	[TestCase]
	public void NvmlMemoryAndGodotsKindAreRead()
	{
		var memory = new byte[24];
		BitConverter.GetBytes(8UL * (ulong)Gb).CopyTo(memory, 0);
		BitConverter.GetBytes(5UL * (ulong)Gb).CopyTo(memory, 8);
		BitConverter.GetBytes(3UL * (ulong)Gb).CopyTo(memory, 16);
		GpuMemoryInfo nvml = Engine_GpuMemory.FromNvml(memory, "NVIDIA GeForce RTX 3060 Ti");
		AssertThat(nvml.TotalBytes).IsEqual(8 * Gb);
		AssertThat(nvml.UsageBytes).IsEqual(3 * Gb);
		AssertThat(nvml.Kind).IsEqual(GpuKind.Discrete);
		AssertThat(Engine_GpuMemory.FromNvml(new byte[24], "x").Known).IsFalse();

		AssertThat(Engine_GpuMemory.WithKind(nvml, GpuKind.Integrated).Kind).IsEqual(GpuKind.Integrated);
		AssertThat(Engine_GpuMemory.WithKind(nvml, GpuKind.Unknown).Kind).IsEqual(GpuKind.Discrete);
		AssertThat(GpuMemoryInfo.Unknown.Known).IsFalse();
		AssertThat(Engine_GpuMemory.SameAdapter("NVIDIA GeForce RTX 4070 SUPER", "NVIDIA GeForce RTX 4070 SUPER")).IsTrue();
		AssertThat(Engine_GpuMemory.SameAdapter("AMD Radeon RX 7800 XT", "")).IsFalse();
	}

	[TestCase]
	public void AFreshQueryWaitsForTheRefreshInterval()
	{
		int queries = 0;
		Engine_GpuMemory.Reset();
		Engine_GpuMemory.QueryOverride = () =>
		{
			++queries;
			return new GpuMemoryInfo("Test GPU", GpuKind.Discrete, 8 * Gb, 7 * Gb, queries * Gb, "test");
		};
		try
		{
			AssertThat(Engine_GpuMemory.Current.UsageBytes).IsEqual(1 * Gb);
			AssertThat(Engine_GpuMemory.Current.UsageBytes).IsEqual(1 * Gb);
			AssertThat(Engine_GpuMemory.Refresh().UsageBytes).IsEqual(1 * Gb);
			AssertThat(Engine_GpuMemory.Refresh(force: true).UsageBytes).IsEqual(2 * Gb);
			AssertThat(queries).IsEqual(2);
		}
		finally
		{
			Engine_GpuMemory.QueryOverride = null;
			Engine_GpuMemory.Reset();
		}
	}
}
