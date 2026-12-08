namespace Refii.Tests.Core;

using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GdUnit4;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// The Step 7 zero-stutter audit's fixes: what the telemetry can hold, and settings whose words
/// match what the code does.
/// </summary>
[TestSuite]
public class PerfAuditTests
{
	private static RuntimeCVarDefinition Setting(string name) =>
		RuntimeCVarsGodot.Definitions.Single(d => d.Name == name);

	/// <summary>A 10B playtest window of a minute at 120 FPS must still be whole when it is read back.</summary>
	[TestCase]
	public void GcFrameRowsHoldAMinuteAt120Fps()
	{
		AssertThat(Refii.Core.Engine_GcFrames.Capacity).IsGreaterEqual(120 * 60);
	}

	/// <summary>
	/// Surface LODs are kept on Direct3D 12 unless the diagnostic variable asks otherwise, so the
	/// settings that generate them must not say Direct3D 12 skips them.
	/// </summary>
	[TestCase]
	public void LodSettingsDoNotClaimADirect3D12Skip()
	{
		AssertThat(Refii.Core.Engine_ArrayMeshes.ShouldStripSurfaceLodsForD3d12(isD3d12: true)).IsFalse();
		foreach (string name in new[] { "mesh_auto_lod", "terrain_lod" })
		{
			AssertThat(Setting(name).Description).NotContains("skipped automatically on Direct3D 12");
		}
	}

	/// <summary>
	/// `loh_compaction_defer_seconds` is read by nothing; its description says so, and must stop
	/// saying so the day something reads it.
	/// </summary>
	[TestCase]
	public void TheLohDeferSettingSaysWhetherItIsRead()
	{
		string root = Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src");
		bool read = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
			.Where(f => !f.Contains(Path.Combine("launcher", "settings"), StringComparison.Ordinal))
			.Select(File.ReadAllText)
			.Any(text => Regex.Matches(text, @"\bDeferSecondsKey\b").Count >
				Regex.Matches(text, @"const string DeferSecondsKey\b").Count ||
				text.Contains("\"loh_compaction_defer_seconds\"", StringComparison.Ordinal) &&
				!text.Contains("const string DeferSecondsKey", StringComparison.Ordinal));
		string description = Setting("loh_compaction_defer_seconds").Description;
		AssertThat(description.Contains("has no effect", StringComparison.Ordinal)).IsEqual(!read);
	}

	/// <summary>Fable 2 keeps decal textures and warms its code-built effect shaders; Fable 3 is as it was.</summary>
	[TestCase]
	public void OnlyFable2KeepsDecalsAndWarmsBuiltEffects()
	{
		var fable2 = Refii.Core.Engine_TitleGame.For(Refii.Core.Engine_Title.Fable2);
		var fable3 = Refii.Core.Engine_TitleGame.For(Refii.Core.Engine_Title.Fable3);
		AssertThat(fable2.KeepsDecalTexturesAcrossRegions).IsTrue();
		AssertThat(fable2.WarmsEffectPipelines).IsTrue();
		AssertThat(fable3.KeepsDecalTexturesAcrossRegions).IsFalse();
		AssertThat(fable3.WarmsEffectPipelines).IsFalse();
	}

	/// <summary>The low-memory tier still drops decal textures at every region swap.</summary>
	[TestCase]
	public void DecalTexturesStayOnlyWhereTheTitleAsksAndMemoryAllows()
	{
		AssertThat(Refii.Fx.Engine_ModernDecalMath.KeepsTexturesAcrossRegions(true, lowRamClear: false)).IsTrue();
		AssertThat(Refii.Fx.Engine_ModernDecalMath.KeepsTexturesAcrossRegions(true, lowRamClear: true)).IsFalse();
		AssertThat(Refii.Fx.Engine_ModernDecalMath.KeepsTexturesAcrossRegions(false, lowRamClear: false)).IsFalse();
	}

	/// <summary>A kept cache drops its misses, and past the cap drops everything.</summary>
	[TestCase]
	public void RegionPruneDropsMissesAndRespectsTheCap()
	{
		var textures = new System.Collections.Generic.Dictionary<uint, (string? Texture, bool HasAlpha)>
		{
			[1] = ("scorch", true),
			[2] = (null, false),
		};
		Refii.Fx.Engine_ModernDecalMath.PruneForRegion(textures, keep: true);
		AssertThat(textures.ContainsKey(1u)).IsTrue();
		AssertThat(textures.ContainsKey(2u)).IsFalse();

		Refii.Fx.Engine_ModernDecalMath.PruneForRegion(textures, keep: false);
		AssertThat(textures.Count).IsEqual(0);

		for (uint i = 0; i <= Refii.Fx.Engine_ModernDecalMath.KeptTextureCap; i++)
		{
			textures[i + 10] = ("t", false);
		}
		Refii.Fx.Engine_ModernDecalMath.PruneForRegion(textures, keep: true);
		AssertThat(textures.Count).IsEqual(0);
	}

	/// <summary>During play a decal miss decodes on a worker; under the loading cover it decodes inline.</summary>
	[TestCase]
	public void DecalMissesDecodeOffTheMainThreadOnlyDuringPlay()
	{
		AssertThat(Refii.Fx.Engine_ModernDecalMath.DecodesOffThread(loadCoverActive: false, testHost: false)).IsTrue();
		AssertThat(Refii.Fx.Engine_ModernDecalMath.DecodesOffThread(loadCoverActive: true, testHost: false)).IsFalse();
		AssertThat(Refii.Fx.Engine_ModernDecalMath.DecodesOffThread(loadCoverActive: false, testHost: true)).IsFalse();
	}

	/// <summary>Every particle shader file that includes the soft fade has an FX_HARD build to warm.</summary>
	[TestCase]
	public void EveryFxShaderWithASoftFadeHasAHardBuildToWarm()
	{
		string fx = Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src", "Engine", "fx");
		string[] withSoft = Directory.GetFiles(fx, "*.gdshader")
			.Where(f => File.ReadAllText(f).Contains("fx_soft.gdshaderinc", StringComparison.Ordinal))
			.ToArray();
		AssertThat(withSoft.Length).IsGreater(0);
		foreach (string file in withSoft)
		{
			string res = "res://src/Engine/fx/" + Path.GetFileName(file);
			AssertThat(Refii.Models.Engine_ShaderWarmup.HasHardBuild(res, File.ReadAllText(file))).IsTrue();
		}
		AssertThat(Refii.Models.Engine_ShaderWarmup.HasHardBuild("res://src/Engine/ui/ui_quad.gdshader", "#include \"fx_soft.gdshaderinc\"")).IsFalse();
	}
}
