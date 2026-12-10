using System.Linq;
using GdUnit4;
using Godot;
using Refii.Fx;
using Refii.Lighting;
using Refii.Models;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>`android_pipeline_warmup`: the light combinations its plan draws.</summary>
[TestSuite]
public sealed class PipelineWarmupPlanTests
{
	private static string List(bool omni, bool spot, bool pinned) =>
		string.Join(" ", Engine_PipelineWarmup.CombosFor(omni, spot, pinned).Select(c => $"{c.Omni}{c.Spot}"));

	/// <summary>The list the plan walked before there was a pinned case, in its order.</summary>
	[TestCase]
	public void WithoutFillersEveryCombinationTheLightsCanMakeIsDrawn()
	{
		AssertThat(List(true, true, false)).IsEqual("00 10 20 01 11 21 02 12 22");
		AssertThat(List(true, false, false)).IsEqual("00 10 20");
		AssertThat(List(false, true, false)).IsEqual("00 01 02");
		AssertThat(List(false, false, false)).IsEqual("00");
	}

	[TestCase]
	public void WithFillersOneCombinationWithNoTestLightsIsDrawn()
	{
		AssertThat(List(true, true, true)).IsEqual("00");
		AssertThat(List(false, false, true)).IsEqual("00");
	}

	/// <summary>
	/// The reason one is enough: two fillers per type is Godot's "several", and a third light
	/// is too (`shader_count_for`: 0 none, 1 single, otherwise multiple).
	/// </summary>
	[TestCase]
	public void TheFillersReachSeveral() => AssertThat(Refii.Renderer.Mobile.MobileStableLightCounts.PerType).IsGreaterEqual(2);

	/// <summary>On the logs' 66 sources: 3 frames placing, then the last copies' 2, inside the 10 settle frames.</summary>
	[TestCase]
	public void PinnedFitsTheSettleFrames()
	{
		int draws = 66 * Engine_PipelineWarmup.CombosFor(true, true, true).Count();
		int frames = (draws + Engine_PipelineWarmup.CellsPerFrame - 1) / Engine_PipelineWarmup.CellsPerFrame;
		AssertThat(frames).IsEqual(3);
		AssertThat(frames + Engine_PipelineWarmup.KeepFrames).IsLessEqual(10);
	}

	[TestCase]
	public void SupportsMobileAndForwardPlusRenderingMethods()
	{
		AssertThat(Engine_PipelineWarmup.SupportsRenderingMethod("mobile")).IsTrue();
		AssertThat(Engine_PipelineWarmup.SupportsRenderingMethod("forward_plus")).IsTrue();
		AssertThat(Engine_PipelineWarmup.SupportsRenderingMethod("gl_compatibility")).IsFalse();
		AssertThat(Engine_PipelineWarmup.SupportsRenderingMethod(string.Empty)).IsFalse();
	}

	[TestCase]
	public void ForwardPlusUsesSingleClusteredComboAndMobileDependsOnFillers()
	{
		AssertThat(Engine_PipelineWarmup.IsSingleCombo("forward_plus", false)).IsTrue();
		AssertThat(Engine_PipelineWarmup.IsSingleCombo("mobile", false)).IsFalse();
		AssertThat(Engine_PipelineWarmup.IsSingleCombo("mobile", true)).IsTrue();
	}

	/// <summary>W-8: Mobile keys colour pipelines on a decal reaching the instance; Forward+ clusters them.</summary>
	[TestCase]
	public void TheDecalRoundRunsOnlyOnMobileUnderTheModernRenderer()
	{
		AssertThat(Engine_PipelineWarmup.HasDecalRound("mobile", false)).IsTrue();
		AssertThat(Engine_PipelineWarmup.HasDecalRound("mobile", true)).IsFalse();
		AssertThat(Engine_PipelineWarmup.HasDecalRound("forward_plus", false)).IsFalse();
	}

	/// <summary>W-8: a shadowed light needs casters and lights to shadow; unpinned, only an omni level meets its count.</summary>
	[TestCase]
	public void TheShadowedLightStandsOnlyWhereALevelCouldShadow()
	{
		AssertThat(Engine_PipelineWarmup.HasShadowLight(true, true, false, false)).IsTrue();
		AssertThat(Engine_PipelineWarmup.HasShadowLight(true, false, true, true)).IsTrue();
		AssertThat(Engine_PipelineWarmup.HasShadowLight(true, false, true, false)).IsFalse();
		AssertThat(Engine_PipelineWarmup.HasShadowLight(false, true, true, true)).IsFalse();
		AssertThat(Engine_PipelineWarmup.HasShadowLight(true, false, false, true)).IsFalse();
	}

	/// <summary>W-8: a cell's test decal must not reach the next cell's copy (0.06 m at most).</summary>
	[TestCase]
	public void ATestDecalStaysInItsCell()
	{
		AssertThat(Engine_PipelineWarmup.DecalEdge * 0.5f + 0.03f).IsLess(Engine_PipelineWarmup.Spacing - 0.03f);
		AssertThat(Engine_PipelineWarmup.BlockRadius).IsGreater(0f);
	}

	/// <summary>W-8: the effect quad has the particle batches' vertex format.</summary>
	[TestCase]
	[RequireGodotRuntime]
	public void TheEffectQuadHasTheBatchesVertexFormat()
	{
		ArrayMesh quad = Engine_FxSystem.WarmQuad();
		AssertThat(quad.GetSurfaceCount()).IsEqual(1);
		Mesh.ArrayFormat format = quad.SurfaceGetFormat(0);
		AssertThat((format & Mesh.ArrayFormat.FormatTexUV2) != 0).IsTrue();
		AssertThat((format & Mesh.ArrayFormat.FormatCustom0) != 0).IsTrue();
		AssertThat((format & Mesh.ArrayFormat.FormatCustom1) != 0).IsTrue();
		long custom0 = ((long)format >> (int)Mesh.ArrayFormat.FormatCustom0Shift) & 7L;
		long custom1 = ((long)format >> (int)Mesh.ArrayFormat.FormatCustom1Shift) & 7L;
		AssertThat(custom0).IsEqual((long)Mesh.ArrayCustomFormat.RgbaFloat);
		AssertThat(custom1).IsEqual((long)Mesh.ArrayCustomFormat.RgbaFloat);
	}

	/// <summary>
	/// W-8: every particle shader a batch can be built from is warmed, on its own world, and each
	/// file is in the project (the test host's res:// is its own, so the files are read from disk).
	/// </summary>
	[TestCase]
	public void EveryParticleShaderIsWarmedOnItsLayer()
	{
		var paths = Engine_FxWarmShaders.WarmShaderPaths;
		AssertThat(paths.Count(p => p.Layer == Engine_FxWarmShaders.WarmLayer.World)).IsEqual(5);
		AssertThat(paths.Single(p => p.Layer == Engine_FxWarmShaders.WarmLayer.Additive).Path).IsEqual(FableFx.AddLayerShaderPath);
		AssertThat(paths.Single(p => p.Layer == Engine_FxWarmShaders.WarmLayer.Displacement).Path).IsEqual(FableFx.DispShaderPath);
		AssertThat(paths.Select(p => p.Path).Distinct().Count()).IsEqual(paths.Length);

		string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(TestRoot(), "../.."));
		foreach ((_, string path) in paths)
		{
			AssertThat(System.IO.File.Exists(System.IO.Path.Combine(root, path["res://".Length..]))).IsTrue();
		}

		// Every mode LookupMaterial maps a key to has its file here.
		string fableFx = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "src/Engine/fx/FableFx.cs"));
		foreach (string name in new[] { "MixShaderPath", "AddShaderPath", "AddLayerShaderPath", "MixAlphaShaderPath",
			"DarkenShaderPath", "SubShaderPath", "DispShaderPath" })
		{
			AssertThat(fableFx).Contains("=> " + name + ",");
		}
	}

	private static string TestRoot([System.Runtime.CompilerServices.CallerFilePath] string source = "") =>
		System.IO.Path.GetDirectoryName(source)!;
}
