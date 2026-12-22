namespace Refii.Tests.Core;

using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;
using Refii.Launcher.Core;
using Refii.Textures;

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

	[TestCase]
	public void DecideTierFollowsTheThresholdsAndRelaxesOneStepAtATime()
	{
		const long Plan = 10000 * Mb;
		GpuMemoryInfo At(double share) => Card(Plan, (long)(Plan * share));

		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Full, At(0.549))).IsEqual(TexMemoryTier.Full);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Tight, At(0.549))).IsEqual(TexMemoryTier.Full);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Source, At(0.549))).IsEqual(TexMemoryTier.Tight);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Tight, At(0.55))).IsEqual(TexMemoryTier.Tight);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Source, At(0.55))).IsEqual(TexMemoryTier.Source);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Full, At(0.60))).IsEqual(TexMemoryTier.Full);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Source, At(0.799))).IsEqual(TexMemoryTier.Source);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Full, At(0.799))).IsEqual(TexMemoryTier.Full);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Full, At(0.80))).IsEqual(TexMemoryTier.Tight);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Source, At(0.80))).IsEqual(TexMemoryTier.Source);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Full, At(0.949))).IsEqual(TexMemoryTier.Tight);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Full, At(0.95))).IsEqual(TexMemoryTier.Source);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Tight, At(1.4))).IsEqual(TexMemoryTier.Source);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Tight, GpuMemoryInfo.Unknown)).IsEqual(TexMemoryTier.Tight);
		AssertThat(Engine_VramPressure.DecideTier(TexMemoryTier.Source, Card(Plan, 0))).IsEqual(TexMemoryTier.Source);
	}

	[TestCase]
	public void TheTierSettingParsesAndJunkIsAuto()
	{
		AssertThat(Engine_VramPressure.ParseTierSetting("auto")).IsNull();
		AssertThat(Engine_VramPressure.ParseTierSetting(null)).IsNull();
		AssertThat(Engine_VramPressure.ParseTierSetting("banana")).IsNull();
		AssertThat(Engine_VramPressure.ParseTierSetting("full")).IsEqual(TexMemoryTier.Full);
		AssertThat(Engine_VramPressure.ParseTierSetting(" Tight ")).IsEqual(TexMemoryTier.Tight);
		AssertThat(Engine_VramPressure.ParseTierSetting("SOURCE")).IsEqual(TexMemoryTier.Source);
	}

	[TestCase]
	public void TheTierSettingIsAnAdvancedStringWithAuto()
	{
		AssertThat(RuntimeCVarSet.TryGet(Engine_VramPressure.TierKey, out RuntimeCVarDefinition? definition)).IsTrue();
		AssertThat(definition!.Type).IsEqual(RuntimeCVarType.String);
		AssertThat(definition.DefaultValue).IsEqual("auto");
	}

	[TestCase]
	public void RetunePrintsOncePerChangeAndNothingWhenUnchanged()
	{
		TexMemoryTier saved = Engine_TexSemantic.WorldTier;
		var lines = new System.Collections.Generic.List<string>();
		int changes = Engine_VramPressure.TierChanges;
		try
		{
			Engine_VramPressure.Reset();
			Engine_VramPressure.LogOverride = lines.Add;
			Engine_VramPressure.SettingOverride = () => "auto";
			Engine_TexSemantic.WorldTier = TexMemoryTier.Full;

			Engine_VramPressure.Retune(Card(10000 * Mb, 8200 * Mb));
			Engine_VramPressure.Retune(Card(10000 * Mb, 8300 * Mb));
			AssertThat(Engine_TexSemantic.WorldTier).IsEqual(TexMemoryTier.Tight);
			AssertThat(lines.Count).IsEqual(1);
			AssertThat(lines[0]).IsEqual("[vram] world texture tier Full -> Tight: 8,200 of 10,000 MB in use");
			AssertThat(Engine_VramPressure.TierChanges).IsEqual(changes + 1);

			Engine_VramPressure.Retune(Card(10000 * Mb, 9700 * Mb));
			AssertThat(Engine_TexSemantic.WorldTier).IsEqual(TexMemoryTier.Source);
			AssertThat(lines.Count).IsEqual(2);
		}
		finally
		{
			Engine_VramPressure.LogOverride = null;
			Engine_VramPressure.SettingOverride = null;
			Engine_VramPressure.Reset();
			Engine_TexSemantic.WorldTier = saved;
		}
	}

	[TestCase]
	public void APinnedTierAppliesWithoutAReadingAndFollowsAnEditedSetting()
	{
		TexMemoryTier saved = Engine_TexSemantic.WorldTier;
		var lines = new System.Collections.Generic.List<string>();
		string setting = "source";
		try
		{
			Engine_VramPressure.Reset();
			Engine_VramPressure.LogOverride = lines.Add;
			Engine_VramPressure.SettingOverride = () => setting;
			Engine_TexSemantic.WorldTier = TexMemoryTier.Full;

			// Before the first world build, with no reading of the card.
			Engine_VramPressure.ApplyPin();
			AssertThat(Engine_TexSemantic.WorldTier).IsEqual(TexMemoryTier.Source);
			AssertThat(lines.Count).IsEqual(1);
			AssertThat(lines[0]).IsEqual("[vram] world texture tier Full -> Source: memory unknown");

			// The setting is edited in session: the next apply (a region change) follows it.
			setting = "tight";
			Engine_VramPressure.ApplyPin();
			AssertThat(Engine_TexSemantic.WorldTier).IsEqual(TexMemoryTier.Tight);

			// Back to auto restarts the automatic choice from Full (no reading of the card yet).
			setting = "auto";
			Engine_VramPressure.ApplyPin();
			AssertThat(Engine_TexSemantic.WorldTier).IsEqual(TexMemoryTier.Full);
			AssertThat(lines.Count).IsEqual(3);

			// Auto alone, with no reading, changes nothing more.
			Engine_VramPressure.ApplyPin();
			AssertThat(lines.Count).IsEqual(3);
		}
		finally
		{
			Engine_VramPressure.LogOverride = null;
			Engine_VramPressure.SettingOverride = null;
			Engine_VramPressure.Reset();
			Engine_TexSemantic.WorldTier = saved;
		}
	}

	[TestCase]
	public void PinningBackToAutoRestartsTheAutomaticChoiceFromFull()
	{
		TexMemoryTier saved = Engine_TexSemantic.WorldTier;
		try
		{
			foreach ((long usage, TexMemoryTier expected) in new[] { (6000L, TexMemoryTier.Full), (9000L, TexMemoryTier.Tight) })
			{
				string setting = "source";
				Engine_VramPressure.Reset();
				Engine_VramPressure.LogOverride = _ => { };
				Engine_VramPressure.SettingOverride = () => setting;
				Engine_TexSemantic.WorldTier = TexMemoryTier.Full;

				Engine_VramPressure.ApplyPin();
				AssertThat(Engine_TexSemantic.WorldTier).IsEqual(TexMemoryTier.Source);

				setting = "auto";
				Engine_VramPressure.ReloadSetting();
				Engine_VramPressure.Retune(Card(10000 * Mb, usage * Mb));
				AssertThat(Engine_TexSemantic.WorldTier).IsEqual(expected);
			}
		}
		finally
		{
			Engine_VramPressure.LogOverride = null;
			Engine_VramPressure.SettingOverride = null;
			Engine_VramPressure.Reset();
			Engine_TexSemantic.WorldTier = saved;
		}
	}

	[TestCase]
	public void TargetScaleFollowsTheTierForWorldTexturesAndNeverForTheUi()
	{
		TexMemoryTier saved = Engine_TexSemantic.WorldTier;
		try
		{
			TexSemantic[] semantics = { TexSemantic.Albedo, TexSemantic.Normal, TexSemantic.Orm, TexSemantic.Specular };
			int[] sizes = { 128, 256, 512, 1024 };
			TexPolicy ui = Engine_TexSemantic.For(TexSemantic.Ui);

			Engine_TexSemantic.WorldTier = TexMemoryTier.Full;
			var full = new System.Collections.Generic.Dictionary<(TexSemantic, int), int>();
			var uiFull = new System.Collections.Generic.List<int>();
			foreach (int size in sizes)
			{
				uiFull.Add(Engine_TexSemantic.TargetScale(size, size, ui));
				foreach (TexSemantic semantic in semantics)
				{
					full[(semantic, size)] = Engine_TexSemantic.TargetScale(size, size, Engine_TexSemantic.For(semantic));
				}
			}

			// Today's answers.
			AssertThat(full[(TexSemantic.Albedo, 128)]).IsEqual(4);
			AssertThat(full[(TexSemantic.Albedo, 256)]).IsEqual(2);
			AssertThat(full[(TexSemantic.Albedo, 512)]).IsEqual(2);
			AssertThat(full[(TexSemantic.Albedo, 1024)]).IsEqual(1);
			AssertThat(full[(TexSemantic.Specular, 256)]).IsEqual(2);
			AssertThat(full[(TexSemantic.Specular, 512)]).IsEqual(1);

			Engine_TexSemantic.WorldTier = TexMemoryTier.Tight;
			AssertThat(Engine_TexSemantic.TargetScale(128, 128, Engine_TexSemantic.For(TexSemantic.Albedo))).IsEqual(4);
			AssertThat(Engine_TexSemantic.TargetScale(256, 256, Engine_TexSemantic.For(TexSemantic.Albedo))).IsEqual(2);
			AssertThat(Engine_TexSemantic.TargetScale(512, 512, Engine_TexSemantic.For(TexSemantic.Albedo))).IsEqual(1);
			AssertThat(Engine_TexSemantic.TargetScale(256, 256, Engine_TexSemantic.For(TexSemantic.Normal))).IsEqual(2);
			AssertThat(Engine_TexSemantic.TargetScale(512, 512, Engine_TexSemantic.For(TexSemantic.Normal))).IsEqual(1);
			AssertThat(Engine_TexSemantic.TargetScale(256, 256, Engine_TexSemantic.For(TexSemantic.Orm))).IsEqual(2);
			AssertThat(Engine_TexSemantic.TargetScale(256, 256, Engine_TexSemantic.For(TexSemantic.Specular))).IsEqual(1);
			AssertThat(Engine_TexSemantic.TargetScale(128, 128, Engine_TexSemantic.For(TexSemantic.Specular))).IsEqual(2);
			AssertThat(Engine_TexSemantic.For(TexSemantic.Albedo).Filter).IsEqual(TexFilterClass.Perceptual);

			Engine_TexSemantic.WorldTier = TexMemoryTier.Source;
			foreach (int size in sizes)
			{
				foreach (TexSemantic semantic in semantics)
				{
					TexPolicy policy = Engine_TexSemantic.For(semantic);
					AssertThat(Engine_TexSemantic.TargetScale(size, size, policy)).IsEqual(1);
					AssertThat(policy.Filter == TexFilterClass.None).IsFalse();
				}
			}

			foreach (TexMemoryTier tier in new[] { TexMemoryTier.Full, TexMemoryTier.Tight, TexMemoryTier.Source })
			{
				Engine_TexSemantic.WorldTier = tier;
				for (int i = 0; i < sizes.Length; ++i)
				{
					AssertThat(Engine_TexSemantic.TargetScale(sizes[i], sizes[i], Engine_TexSemantic.For(TexSemantic.Ui))).IsEqual(uiFull[i]);
				}
			}
		}
		finally
		{
			Engine_TexSemantic.WorldTier = saved;
		}
	}

	[TestCase]
	public void PressureIsTheCardsAloneWhateverTheCacheHolds()
	{
		AssertThat(Engine_VramPressure.UnderPressure(Card(8 * Gb, 8 * Gb))).IsTrue();
		AssertThat(Engine_VramPressure.TrimTarget(0, Card(8 * Gb, 8 * Gb))).IsNull();
		AssertThat(Engine_VramPressure.UnderPressure(Card(8 * Gb, 6 * Gb))).IsFalse();
		AssertThat(Engine_VramPressure.UnderPressure(GpuMemoryInfo.Unknown)).IsFalse();
	}
}
