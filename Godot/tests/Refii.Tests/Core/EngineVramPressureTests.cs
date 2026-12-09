namespace Refii.Tests.Core;

using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Launcher.Core;

/// <summary>
/// Live VRAM-pressure eviction and the region cache budget (9B-1b AAA-27): 'auto' resolves to the
/// driver's 256/512 MB and is capped by the GPU's free memory, a stated number is kept, 0 still
/// clears, and between regions a trim happens only under pressure and takes no more than the cache holds.
/// </summary>
[TestSuite]
public class EngineVramPressureTests
{
	private const long Mb = 1L << 20;
	private const long Gb = 1L << 30;

	private static GpuMemoryInfo Card(long budget, long usage) =>
		new("Test GPU", GpuKind.Discrete, budget, budget, usage, "test");

	[TestCase]
	public void AutoIsTheDriversDefaultCappedByFreeMemory()
	{
		AssertThat(Engine_LevelCaches.ResolveRegionCacheBudgetBytes("auto", 512, GpuMemoryInfo.Unknown)).IsEqual(512 * Mb);
		AssertThat(Engine_LevelCaches.ResolveRegionCacheBudgetBytes("auto", 256, Card(8 * Gb, 2 * Gb))).IsEqual(256 * Mb);
		AssertThat(Engine_LevelCaches.ResolveRegionCacheBudgetBytes("auto", 512, Card(8 * Gb, 7 * Gb + 600 * Mb))).IsEqual(212 * Mb);
		AssertThat(Engine_LevelCaches.ResolveRegionCacheBudgetBytes("auto", 512, Card(8 * Gb, 8 * Gb))).IsEqual(Engine_LevelCaches.AutoFloorBytes);
		AssertThat(Engine_LevelCaches.ResolveRegionCacheBudgetBytes(null, 512, Card(8 * Gb, 0))).IsEqual(512 * Mb);
		AssertThat(Engine_LevelCaches.ResolveDefaultRegionCacheBudgetMb(isD3d12: true)).IsEqual(256);
		AssertThat(Engine_LevelCaches.ResolveDefaultRegionCacheBudgetMb(isD3d12: false)).IsEqual(512);
	}

	[TestCase]
	public void AStatedNumberIsKeptAndZeroStillClears()
	{
		AssertThat(Engine_LevelCaches.ResolveRegionCacheBudgetBytes("1024", 256, Card(8 * Gb, 8 * Gb))).IsEqual(1024 * Mb);
		AssertThat(Engine_LevelCaches.ResolveRegionCacheBudgetBytes(" 0 ", 512, GpuMemoryInfo.Unknown)).IsEqual(0L);
		AssertThat(Engine_LevelCaches.ResolveRegionCacheBudgetBytes("-5", 512, GpuMemoryInfo.Unknown)).IsEqual(0L);
	}

	[TestCase]
	public void TheSettingIsAStringWithAutoSoTheFileDoesNotPinADriversFigure()
	{
		AssertThat(RuntimeCVarSet.TryGet(Engine_LevelCaches.RegionCacheBudgetKey, out RuntimeCVarDefinition? definition)).IsTrue();
		AssertThat(definition!.Type).IsEqual(RuntimeCVarType.String);
		AssertThat(definition.DefaultValue).IsEqual("auto");
		AssertThat(definition.ApplyTiming).IsEqual(SettingApplyTiming.NextLevelLoad);
		AssertThat(definition.AllowedValues!.StartsWith("auto|Auto,0|")).IsTrue();

		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		try
		{
			SettingPresentation place = SettingMetadata.Classify(definition);
			AssertThat(place.Tab).IsEqual(SettingsTab.Graphics);
			AssertThat(place.Section).IsEqual(SettingMetadata.PerformanceTuningSection);
			AssertThat(place.Tier).IsEqual(SettingTier.Advanced);
		}
		finally
		{
			SettingMetadata.CapabilitiesOverride = null;
		}
	}

	[TestCase]
	public void ATrimHappensOnlyUnderPressureAndTakesNoMoreThanTheCache()
	{
		AssertThat(Engine_VramPressure.TrimTarget(800 * Mb, Card(8 * Gb, 6 * Gb))).IsNull();
		AssertThat(Engine_VramPressure.TrimTarget(800 * Mb, GpuMemoryInfo.Unknown)).IsNull();
		AssertThat(Engine_VramPressure.TrimTarget(0, Card(8 * Gb, 8 * Gb))).IsNull();

		// 7.6 GB of 8 GB in use: 0.8 GB over the 85% target (6.8 GB), out of an 800 MB+ cache.
		long budget = 8000 * Mb;
		long? target = Engine_VramPressure.TrimTarget(1000 * Mb, Card(budget, 7600 * Mb));
		AssertThat(target).IsEqual(1000 * Mb - (7600 * Mb - (long)(budget * Engine_VramPressure.TargetShare)));
		AssertThat(Engine_VramPressure.TrimTarget(300 * Mb, Card(budget, 7900 * Mb))).IsEqual(0L);
	}
}
