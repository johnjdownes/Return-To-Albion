namespace Refii.Core;

/// <summary>
/// Releases the caches that are scoped to a region but outlive it.
/// </summary>
/// <remarks>
/// EVERY ONE OF THESE WAS PROCESS-LIFETIME. Measured 2026-09-08 on a live session: 6.1 GB
/// resident with a further 3.5 GB in swap, of which roughly half was texture payload, and
/// 1,914 of the game's 1,935 packed material maps were resident at once — the whole game's
/// set, because nothing ever dropped the previous region's.
///
/// Each of these dictionaries is keyed by an asset path and holds the decoded or built result.
/// That is the right shape for a cache and the wrong shape for an owner, and none of them had
/// a caller for the clear they already defined.
///
/// Clearing removes cache references; it does not deterministically release native/GPU storage.
/// Materials and active callers retain borrowed resources. Region retirement waits for producers
/// and queued node deletion before clearing, then measures bounded collection and finalizer passes.
/// Never Dispose borrowed entries.
/// </remarks>
public static class Engine_LevelCaches
{
	/// <summary>The setting: how much of the texture cache a region change keeps for the next region.</summary>
	public const string RegionCacheBudgetKey = "region_cache_budget_mb";

	/// <summary>The least <c>auto</c> keeps however short video memory is, so a region change still finds its shared textures.</summary>
	public const long AutoFloorBytes = 64L << 20;

	/// <summary>Default cross-region texture cache budget in MB when <c>region_cache_budget_mb</c> is <c>auto</c>.</summary>
	public static int ResolveDefaultRegionCacheBudgetMb(bool isD3d12) => isD3d12 ? 256 : 512;

	/// <summary>
	/// What a region change keeps of the texture cache (9B-1b AAA-27). <c>auto</c> (or anything that is
	/// not a number) is <paramref name="defaultMb"/> — 256 MB on Direct3D 12 and on Medium-RAM systems,
	/// 512 MB on Vulkan — capped at half the video memory the GPU has free now, and never under
	/// <see cref="AutoFloorBytes"/>; a GPU whose memory is not known keeps the default. A number is
	/// megabytes, as stated; 0 (or less) keeps nothing.
	/// </summary>
	/// <remarks>
	/// A String with <c>auto</c>, not an Int: the config file states every setting, so an Int's
	/// default would be written out and pin one driver's figure for the other.
	/// </remarks>
	public static long ResolveRegionCacheBudgetBytes(string? setting, int defaultMb, GpuMemoryInfo gpu)
	{
		string text = (setting ?? string.Empty).Trim();
		if (int.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int statedMb))
		{
			return statedMb <= 0 ? 0 : (long)statedMb << 20;
		}

		long bytes = (long)System.Math.Max(0, defaultMb) << 20;
		if (gpu.Known && gpu.UsageBytes > 0)
		{
			long free = System.Math.Max(0, gpu.PlanBytes - gpu.UsageBytes);
			bytes = System.Math.Min(bytes, System.Math.Max(AutoFloorBytes, free / 2));
		}

		return bytes;
	}

	/// <summary>Drops every region-scoped cache. Idempotent.</summary>
	public static void ReleaseRegion() => ReleaseRegion(Engine_MemoryTier.IsLowRam);

	/// <summary>Drops every region-scoped cache, also permitting an actual desktop Godot lifecycle fixture.</summary>
	internal static void ReleaseRegion(bool lowRamClear)
	{
		// Materials and prop meshes pin underlying textures and hold 64 KB-aligned D3D12 buffers,
		// so clear them unconditionally while retaining only hot raw textures within budget.
		Refii.Models.Engine_MdlMaterial.ClearSharedCache();
		Refii.Level.Engine_PropStreamer.ClearCache();

		// One reading serves both the world texture tier and the cache budget, so a region change that
		// starts with the card nearly full loads its destination at the lower tier.
		GpuMemoryInfo gpu = default;
		Engine_VramPressure.ReloadSetting();
		if (!lowRamClear && !Refii.Models.Engine_ClassicMaterial.Active)
		{
			gpu = Engine_GpuMemory.Refresh();
			Engine_VramPressure.Retune(gpu);
		}
		else
		{
			// No reading of the card here (low memory clears the cache; Classic keeps its own): a
			// pinned tier still applies, and auto leaves the tier as it is.
			Engine_VramPressure.Retune(GpuMemoryInfo.Unknown);
		}

		if (lowRamClear || Refii.Models.Engine_ClassicMaterial.Active)
		{
			Refii.Textures.Engine_TexLibrary.Clear();
		}
		else
		{
			int defaultBudgetMb = Engine_MemoryTier.EffectiveTier == MemoryTier.Medium
				? 256
				: ResolveDefaultRegionCacheBudgetMb(Refii.Textures.Engine_TextureUpload.IsD3D12Driver);
			string setting = "auto";
			try
			{
				setting = Refii.Core.Engine_RefiiConfig.String(
					Refii.Core.Engine_RefiiConfig.Read(out _), RegionCacheBudgetKey, "auto");
			}
			catch (System.Exception)
			{
				setting = "auto";
			}

			long budgetBytes = ResolveRegionCacheBudgetBytes(setting, defaultBudgetMb, gpu);
			if (budgetBytes <= 0)
			{
				Refii.Textures.Engine_TexLibrary.Clear();
			}
			else
			{
				Refii.Textures.Engine_TexLibrary.TrimToBudget(budgetBytes);
			}
		}
		Refii.Level.Engine_LevelFx.ClearCaches();
		Refii.Level.Engine_TerrainSplatMaterial.ClearSharedCache();
		Refii.Lighting.Engine_LevelBakedLighting.ClearContainerCache();
		Refii.Lighting.Engine_LevelShadowMaps.Clear();
		Refii.Lighting.Engine_LevelAmbientOcclusion.Clear();
		Refii.Models.Engine_ModelSelfAo.ClearMemoryCache();
		Refii.Fx.FableFx.ClearRegionCaches();
		Refii.Fx.Engine_FxMeshTwins.ClearRegionCaches();
		Refii.Entities.Engine_EntityHighlight.Forget();
		Refii.Entities.Engine_EntityAppearance.ForgetAll();
		Refii.Entities.Engine_EntitySkeleton.ClearTopologyCache();
		Refii.Entities.Engine_ShadowProxy.Forget();
		Refii.Level.Engine_PropShadow.Forget();
		Refii.Level.Engine_PropFarShading.Forget();
		Refii.Entities.Engine_CharacterLevers.Forget();
		Refii.Fx.Engine_FxLightLimit.Prune();
		Refii.Level.Engine_StaticHiZCuller.Clear();
		Refii.Level.Engine_GpuIndirectFoliage.Clear();
		Refii.Entities.Engine_StaticWorldRegistry.Clear();
		Refii.Core.Engine_CullingAudit.Clear();
		Refii.Core.Engine_VisibilityOracle.Clear();
		Refii.Entities.Engine_EntityAttachments.ClearCaches();
		Refii.Hero.Engine_HeroTextureMorph.ReleaseRegionTextures();
		Refii.Physics.Engine_ClothPieces.Invalidate();
		Refii.Lighting.Engine_LevelBakedLighting.ReleaseRegionReferences();
		Refii.Level.Engine_TreeCards.Forget();
		Refii.Host.HostBridge.ClearEntityTextureLayers();
		Refii.Lighting.Engine_ShadowReach.ClearCaches();
		Refii.Models.Engine_ClassicZones.Clear();
		Refii.Lighting.Engine_LightZones.Clear();
		Refii.Entities.Engine_HiddenClusters.Clear();
		Refii.Models.Engine_HostWind.Reset();
		Refii.Models.Engine_SceneWind.Reset();
		Refii.Models.Engine_ClassicFur.Clear();
		Refii.Fx.Engine_DisplacementMeshes.Clear();
		Refii.Level.Engine_CelestialElements.ClearTextures();
		Refii.Level.Engine_SkyOverlay.Clear();
		Refii.Level.Engine_ClassicSkyDome.Clear();
		Refii.Level.Engine_ClassicSkyElements.Clear();
		Refii.Level.Engine_Clouds.ClearDensityAlpha();
		Refii.Level.Engine_WaterMaterial.ClearRegionCaches();
		if (lowRamClear)
		{
			// Keep global spell recipe textures/meshes warm across desktop region swaps so first-cast VFX don't stall.
			Refii.Fx.Engine_FxRecipePieces.Clear();
		}
		// Fable 2 keeps its decal textures for the next region (scorch and blood marks repeat), bounded;
		// every other title, and a low-RAM clear, drops them all as before.
		if (Refii.Fx.Engine_ModernDecalMath.KeepsTexturesAcrossRegions(
			Engine_TitleGame.Active.KeepsDecalTexturesAcrossRegions, lowRamClear))
		{
			Refii.Fx.Engine_ModernDecals.ReleaseRegion(keep: true);
		}
		else
		{
			Refii.Fx.Engine_ModernDecals.ClearTextures();
		}
		Engine_NodeNames.Clear();
		Refii.Lighting.Engine_LevelLights.ClearHostRecords();
		Refii.Models.Engine_ClassicFxBoneRoots.Clear();
		Refii.Models.Engine_ClassicMaterial.ClearRegionCaches();
		Refii.Models.Engine_ClassicDisplacement.ClearRegionCaches();
		Refii.Lighting.Engine_DepthPrepassMarker.ClearRegionCaches();
		Refii.Fx.Engine_PostFxHalos.ClearRegionCaches();
		Refii.Models.Engine_ClassicTransfer.ClearRegionCaches();
		Refii.Fx.Engine_FxDepthReads.ClearRegionCaches();
		Refii.Level.Engine_ClassicRoofs.ClearRegionCaches();
		Refii.Lighting.Engine_LightShadowBudget.ClearRegionCaches();
		Refii.Fx.Engine_DisplacementGate.ClearRegionCaches();
		Refii.Models.Engine_ModernFur.ClearRegionCaches();
		Refii.Level.Engine_PropFade.ClearRegionCaches();
		Refii.Models.Engine_ClassicLitInstances.ClearRegionCaches();
		Refii.Models.Engine_ClassicCasters.Clear();
		Refii.Entities.Engine_ShadowSkeletons.ClearRegionCaches();
		Refii.Fx.Engine_FxPlayer.StopAll();
		Refii.Level.Engine_ClassicVistaMist.ClearRegionCaches();
		Refii.Level.Engine_ClassicVistaShadow.ClearRegionCaches();
		Refii.Level.Engine_ClassicWater.ClearRegionCaches();
		Refii.Entities.Engine_EntityHighlightLayer.ClearRegionCaches();
		Refii.Ui.Engine_UiPresentationHost.ActiveInstance?.TrimTextureCache();
		ReleaseIdleAuxiliaryCaches();
		Refii.Textures.Engine_TextureUpload.DrainRetiredImages();
	}

	private static readonly object AuxiliaryHookGate = new();
	private static readonly System.Collections.Generic.List<System.Action> AuxiliaryReleaseHooks = new();

	/// <summary>Registers a callback invoked on region retirement and VRAM pressure trims to release idle feature caches.</summary>
	public static void RegisterAuxiliaryReleaseHook(System.Action hook)
	{
		if (hook is null)
		{
			return;
		}

		lock (AuxiliaryHookGate)
		{
			if (!AuxiliaryReleaseHooks.Contains(hook))
			{
				AuxiliaryReleaseHooks.Add(hook);
			}
		}
	}

	/// <summary>Invokes registered auxiliary cache-release hooks when safe.</summary>
	public static void ReleaseIdleAuxiliaryCaches()
	{
		System.Action[] hooks;
		lock (AuxiliaryHookGate)
		{
			if (AuxiliaryReleaseHooks.Count == 0)
			{
				return;
			}
			hooks = AuxiliaryReleaseHooks.ToArray();
		}

		for (int i = 0; i < hooks.Length; i++)
		{
			try
			{
				hooks[i]();
			}
			catch (System.Exception)
			{
			}
		}
	}
}
