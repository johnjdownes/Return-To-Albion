using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using GdUnit4;
using Godot;
using Refii.Core;
using Refii.Game;
using Refii.Level;
using Refii.Models;
using Refii.Titles.Fable2;
using Refii.Titles.Fable2.PubGames;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>
/// Regression tests for the performance, VRAM, cache, shader, and diagnostic fixes added
/// during the post-patch graphics and engine optimization pass.
/// </summary>
[TestSuite]
public sealed class AuditOptimizationsTests
{
	private static string Source(string godotRelativePath) =>
		RepoSourceHelper.ReadGodotFile(godotRelativePath);

	[TestCase]
	public void SupersampledAndNativeScalingAvoidInvalidFsrAndNearestModes()
	{
		foreach (string scaler in new[] { "fsr", "fsr2", "nearest" })
		{
			var supersampled = GameWindowSettings.FromValues(new Dictionary<string, string>
			{
				["display_resolution"] = "native",
				["render_scaler"] = scaler,
				["render_scale_percent"] = "150",
			}, "refii.toml");

			var resolved = supersampled.ResolveRoot3DQuality(
				new Vector2I(1920, 1080), activeWorld: true, isMobileRenderer: false);
			AssertThat(resolved.ScalingScale > 1.0f).IsTrue();
			AssertThat(resolved.ScalingMode).OverrideFailureMessage($"scaler={scaler}")
				.IsEqual(Viewport.Scaling3DModeEnum.Bilinear);
		}

		var nearestAt100 = GameWindowSettings.FromValues(new Dictionary<string, string>
		{
			["display_resolution"] = "native",
			["render_scaler"] = "nearest",
			["render_scale_percent"] = "100",
		}, "refii.toml");
		var nativeNearest = nearestAt100.ResolveRoot3DQuality(
			new Vector2I(1920, 1080), activeWorld: true, isMobileRenderer: false);
		AssertThat(Mathf.Abs(nativeNearest.ScalingScale - 1.0f) < 1e-4f).IsTrue();
		AssertThat(nativeNearest.ScalingMode).IsEqual(Viewport.Scaling3DModeEnum.Bilinear);

		var subNativeFsr2 = GameWindowSettings.FromValues(new Dictionary<string, string>
		{
			["display_resolution"] = "native",
			["render_scaler"] = "fsr2",
			["render_scale_percent"] = "75",
		}, "refii.toml");
		var subResolved = subNativeFsr2.ResolveRoot3DQuality(
			new Vector2I(1920, 1080), activeWorld: true, isMobileRenderer: false);
		AssertThat(subResolved.ScalingScale < 1.0f).IsTrue();
		AssertThat(subResolved.ScalingMode).IsEqual(Viewport.Scaling3DModeEnum.Fsr2);
	}

	[TestCase]
	public void HudPrewarmOnlyAdmitsHudAndFrameDirectories()
	{
		AssertThat(GameUi.ShouldPrewarmHudTexture("art/gui/gameface/health.tex")).IsTrue();
		AssertThat(GameUi.ShouldPrewarmHudTexture(@"art\gui\persistant\compass.tex")).IsTrue();
		AssertThat(GameUi.ShouldPrewarmHudTexture("/ART/GUI/Controller/button_a.tex")).IsTrue();
		AssertThat(GameUi.ShouldPrewarmHudTexture("art/gui/frames/parchment.tex")).IsTrue();
		AssertThat(GameUi.ShouldPrewarmHudTexture("art/gui/hud/stamina.tex")).IsTrue();

		AssertThat(GameUi.ShouldPrewarmHudTexture("art/gui/loading/bw_market.tex")).IsFalse();
		AssertThat(GameUi.ShouldPrewarmHudTexture("art/gui/maps/albion_map.tex")).IsFalse();
		AssertThat(GameUi.ShouldPrewarmHudTexture("art/world/stone_d.tex")).IsFalse();
		AssertThat(GameUi.ShouldPrewarmHudTexture(string.Empty)).IsFalse();
	}

	[TestCase]
	public void NonMultipleOf4BlockDdsGuardRejectsUnalignedCompressedOnly()
	{
		static byte[] BuildDds(int width, int height, uint pfFlags, string fourCc)
		{
			var data = new byte[128];
			data[0] = (byte)'D';
			data[1] = (byte)'D';
			data[2] = (byte)'S';
			data[3] = (byte)' ';
			BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4, 4), 124);
			BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(12, 4), height);
			BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(16, 4), width);
			BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(80, 4), pfFlags);
			Encoding.ASCII.GetBytes(fourCc.PadRight(4).AsSpan(0, 4), data.AsSpan(84, 4));
			return data;
		}

		AssertThat(Engine_SwfAssets.IsUnsupportedNonMultipleOf4BlockDds(BuildDds(10, 10, 0x4u, "DXT5"))).IsTrue();
		AssertThat(Engine_SwfAssets.IsUnsupportedNonMultipleOf4BlockDds(BuildDds(7, 8, 0x4u, "DXT1"))).IsTrue();
		AssertThat(Engine_SwfAssets.IsUnsupportedNonMultipleOf4BlockDds(BuildDds(5, 12, 0x4u, "DX10"))).IsTrue();

		AssertThat(Engine_SwfAssets.IsUnsupportedNonMultipleOf4BlockDds(BuildDds(16, 16, 0x4u, "DXT5"))).IsFalse();
		AssertThat(Engine_SwfAssets.IsUnsupportedNonMultipleOf4BlockDds(BuildDds(10, 10, 0x40u, "RGBA"))).IsFalse();
		AssertThat(Engine_SwfAssets.IsUnsupportedNonMultipleOf4BlockDds(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' })).IsFalse();
	}

	[TestCase]
	public void TreeMotionShaderIsEligibleForFullSurfaceComposition()
	{
		AssertThat(Engine_ShaderVariant.IsFullSurfaceOrTerrainPath(Engine_ShaderFamily.StandardTreeMotionPath)).IsTrue();
	}

	[TestCase]
	public void DynamicSkyReadsScatteringAndSunFromGlobalsWhenComposed()
	{
		string raw = Source("src/Engine/level/environment/dynamic/dynamic_sky.gdshader");
		string composed = Engine_SkyGlobals.Compose(raw);
		string expanded = Engine_ShaderCeilingSource.Preprocess(
			composed,
			"res://src/Engine/level/environment/dynamic/dynamic_sky.gdshader",
			p => File.Exists(Path.Combine(RepoSourceHelper.RepoRoot, "Godot", p.Replace("res://", string.Empty)))
				? RepoSourceHelper.ReadGodotFile(p)
				: null);

		AssertThat(expanded).Contains("global uniform vec3 " + Engine_SkyGlobals.BetaRayleighGlobal + ";");
		AssertThat(expanded).Contains("global uniform vec3 " + Engine_SkyGlobals.BetaMieGlobal + ";");
		AssertThat(expanded).Contains("global uniform vec3 atmos_sun;");
		AssertThat(expanded).Contains("global uniform vec2 dynamic_sky_cloud_offset;");
		AssertThat(expanded).NotContains("uniform vec3 sun_engine");
		AssertThat(expanded).NotContains("uniform vec3 beta_rayleigh");
		AssertThat(expanded).Contains("if (dynamic_sky_lightning.w > 0.001)");
	}

	[TestCase]
	public void SunAgreementComputesDayNightOverrideAndFableSpacesAccurately()
	{
		// ModernMode daytime: LightDirection = ToGodot(sun), disc = sun, travel = -ToGodot(sun).
		var sun = new[] { 0.35f, 0.70f, -0.60f };
		Vector3 sunGodot = Engine_SkyFrame.ToGodot(sun);
		var day = Engine_SkyEnvironmentNode.ComputeSunAgreement(
			new[] { sunGodot.X, sunGodot.Y, sunGodot.Z },
			sun,
			-sunGodot,
			modernModel: true,
			overridesSun: false,
			sunTowardOverride: Vector3.Zero);
		AssertThat(Mathf.Abs(day.RigDot + 1.0f) < 1e-4f).IsTrue();
		AssertThat(day.RigVsDiscDeg < 0.1f).IsTrue();

		// ModernMode nighttime: LightDirection = ToGodot(moon), disc = set sun below horizon, travel = -ToGodot(moon).
		var moon = new[] { -0.4f, 0.8f, 0.45f };
		var setSun = new[] { 0.4f, -0.8f, -0.45f };
		Vector3 moonGodot = Engine_SkyFrame.ToGodot(moon);
		var night = Engine_SkyEnvironmentNode.ComputeSunAgreement(
			new[] { moonGodot.X, moonGodot.Y, moonGodot.Z },
			setSun,
			-moonGodot,
			modernModel: true,
			overridesSun: false,
			sunTowardOverride: Vector3.Zero);
		AssertThat(Mathf.Abs(night.RigDot + 1.0f) < 1e-4f).IsTrue();
		AssertThat(night.RigVsDiscDeg > 90f).IsTrue();

		// OverridesSun: uses sunTowardOverride for rig, travel = -sunTowardOverride.
		var overrideDir = new Vector3(0.2f, 0.9f, -0.35f).Normalized();
		var over = Engine_SkyEnvironmentNode.ComputeSunAgreement(
			new[] { 1f, 0f, 0f },
			sun,
			-overrideDir,
			modernModel: false,
			overridesSun: true,
			sunTowardOverride: overrideDir);
		AssertThat(Mathf.Abs(over.RigDot + 1.0f) < 1e-4f).IsTrue();

		// FableMode: both activeLightDirection and disc stay in engine coordinates.
		var rigEngine = new[] { 0.25f, 0.65f, 0.71f };
		Vector3 rigNorm = new Vector3(rigEngine[0], rigEngine[1], rigEngine[2]).Normalized();
		var fable = Engine_SkyEnvironmentNode.ComputeSunAgreement(
			rigEngine,
			sun,
			-rigNorm,
			modernModel: false,
			overridesSun: false,
			sunTowardOverride: Vector3.Zero);
		AssertThat(Mathf.Abs(fable.RigDot + 1.0f) < 1e-4f).IsTrue();
	}

	[TestCase]
	public void FramePhasesGateCountersAndFormatHitchesPastTop12Capacity()
	{
		AssertThat(Engine_FramePhases.ShouldSampleFrameCounters(tracyLive: false, hitchLogThresholdMs: 200.0)).IsTrue();
		AssertThat(Engine_FramePhases.ShouldSampleFrameCounters(tracyLive: true, hitchLogThresholdMs: 0.0)).IsTrue();
		AssertThat(Engine_FramePhases.ShouldSampleFrameCounters(tracyLive: false, hitchLogThresholdMs: 0.0)).IsFalse();
		AssertThat(Engine_FramePhases.ShouldSampleFrameCounters(tracyLive: false, hitchLogThresholdMs: double.PositiveInfinity)).IsFalse();

		double prevThreshold = Engine_FramePhases.HitchLogThresholdMs;
		try
		{
			Engine_FramePhases.ResetMetrics();
			Engine_FramePhases.HitchLogThresholdMs = double.PositiveInfinity;
			Engine_FramePhases.MarkFrameStart();
			for (int i = 0; i < 12; i++)
			{
				Engine_FramePhases.Hitches.Add(new Engine_FramePhases.Hitch
				{
					TotalMs = 900.0 + i,
					Phases = "heavy 900.0",
					Gap = "none",
				});
			}

			using (Engine_FramePhases.Measure("audit_phase"))
			{
				System.Threading.Thread.Sleep(2);
			}

			(string phases, string gap) = Engine_FramePhases.ResolveHitchSummaryForLog(250.0);
			AssertThat(phases).Contains("audit_phase");
			AssertThat(gap).Contains("audit_phase");
		}
		finally
		{
			Engine_FramePhases.HitchLogThresholdMs = prevThreshold;
			Engine_FramePhases.ResetMetrics();
		}
	}

	[TestCase]
	public void ShaderAndProjectGlobalContractsHoldAfterOptimizations()
	{
		AssertThat(Source("project.godot")).Contains("dynamic_sky_cloud_offset=");

		string ssaoTrace = Source("src/Engine/Lighting/fable_ssao_trace.glsl");
		AssertThat(ssaoTrace).Contains("shared float s_depth[12][12];");
		AssertThat(ssaoTrace).NotContains("project_view_to_uv");
		int barrierAt = ssaoTrace.IndexOf("barrier();", StringComparison.Ordinal);
		int earlyReturnAt = ssaoTrace.IndexOf("if (tp.x >= trace_size.x || tp.y >= trace_size.y)", StringComparison.Ordinal);
		AssertThat(barrierAt).IsGreater(0);
		AssertThat(earlyReturnAt).IsGreater(barrierAt);

		string ssaoBlur = Source("src/Engine/Lighting/fable_ssao_blur.glsl");
		AssertThat(ssaoBlur).Contains("lid < 36u");
		AssertThat(ssaoBlur).Contains("s_z");

		string postfx = Source("src/Engine/Lighting/fable_postfx_composite.glsl");
		AssertThat(postfx).Contains("FILMIC_KNEE_AT");
		AssertThat(postfx).Contains("GRADE_INV_TANH_SHARPNESS");
		AssertThat(postfx).Contains("params.grade1.w > 0.001");
		AssertThat(postfx).Contains("w > 1e-4");

		string water = Source("src/Engine/level/water/water.gdshader");
		AssertThat(water).Contains("textureGather(fable_static_shadow_atlas");
		AssertThat(water).Contains("linear_depth_raw(");
		AssertThat(water).NotContains("vec3 ro_view = VERTEX;");

		string body = Source("src/Engine/material/standard_material_body.gdshaderinc");
		int sideAt = body.IndexOf("fable_normal_side_precomputed(", StringComparison.Ordinal);
		int uvAt = body.IndexOf("vec2 uv = UV;", StringComparison.Ordinal);
		AssertThat(sideAt).IsGreater(0);
		AssertThat(uvAt).IsGreater(sideAt);

		int albedoAt = body.IndexOf("ALBEDO = alb.rgb;", StringComparison.Ordinal);
		int pomShadowAt = body.IndexOf("v_pom_shadow = mix(1.0, pom_lit, pom_par_fade);", StringComparison.Ordinal);
		AssertThat(albedoAt).IsGreater(0);
		AssertThat(pomShadowAt).IsGreater(albedoAt);

		AssertThat(body).Contains("v_see_focus_view");
		AssertThat(body).Contains("if (dynamic_surface_weather.w * surface_weather_response >= 0.001 && max(dynamic_surface_weather.x, dynamic_surface_weather.y) >= 0.001)");
	}
}
