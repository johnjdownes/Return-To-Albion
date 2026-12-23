namespace Refii.Tests.Core;

using System;
using System.IO;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The 4K graphics audit's fixes for Fable 2 desktop: what each one promises, checked without a GPU.
/// </summary>
[TestSuite]
public class GraphicsAuditTests
{
	private static string Source(params string[] parts) =>
		File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, Path.Combine(parts)));

	// ---------------------------------------------------------------- tree see-through

	/// <summary>
	/// The see-through block sits inside the tree-wind build, selects and view-transforms the focus
	/// once per vertex, only marks the fragment for the existing discard (it never discards itself),
	/// and tests the camera position against the view's eye.
	/// </summary>
	[TestCase]
	public void TheSeeThroughBlockIsTreeOnlyDiscardsThroughTheFlagAndTestsTheEye()
	{
		string body = Source("Godot", "src", "Engine", "material", "standard_material_body.gdshaderinc");

		// Vertex selection & VIEW_MATRIX transform.
		int vertStart = body.IndexOf("// See-through: select the active view's focus", StringComparison.Ordinal);
		AssertThat(vertStart).IsGreater(0);
		int vertOpen = body.LastIndexOf("#if !defined(FABLE_SOLID) && !defined(FABLE_DEBUG_CUTOUTS_OPAQUE) && defined(FABLE_TREE_WIND)", vertStart, StringComparison.Ordinal);
		AssertThat(vertOpen).IsGreater(0);
		int vertClose = body.IndexOf("#endif", vertStart, StringComparison.Ordinal);
		AssertThat(vertClose).IsGreater(vertStart);
		AssertThat(body.Substring(vertOpen + 1, vertStart - vertOpen - 1)).NotContains("#endif");
		string vertBlock = body.Substring(vertStart, vertClose - vertStart);
		AssertThat(vertBlock).Contains("fable_see_through_views[0].w > 0.0");
		AssertThat(vertBlock).Contains("see_focus = fable_see_through_views[0];");
		AssertThat(vertBlock).Contains("fable_see_through_views[2].w > 0.0");
		AssertThat(vertBlock).Contains("see_focus = fable_see_through_views[2];");
		AssertThat(vertBlock).Contains("distance(CAMERA_POSITION_WORLD, fable_see_through_views[1].xyz) < 1.0");
		AssertThat(vertBlock).Contains("distance(CAMERA_POSITION_WORLD, fable_see_through_views[3].xyz) < 1.0");
		AssertThat(vertBlock).Contains("v_see_focus_view = see_focus.w > 0.0");
		AssertThat(vertBlock).Contains("VIEW_MATRIX * vec4(see_focus.xyz, 1.0)");

		// Fragment capsule test & soft flag discard.
		int fragStart = body.IndexOf("// See-through: tree branches and leaves", StringComparison.Ordinal);
		AssertThat(fragStart).IsGreater(vertClose);
		int fragOpen = body.LastIndexOf("#ifdef FABLE_TREE_WIND", fragStart, StringComparison.Ordinal);
		AssertThat(fragOpen).IsGreater(vertClose);
		int fragClose = body.IndexOf("#endif", fragStart, StringComparison.Ordinal);
		AssertThat(fragClose).IsGreater(fragStart);
		AssertThat(body.Substring(fragOpen + 1, fragStart - fragOpen - 1)).NotContains("#endif");
		string fragBlock = body.Substring(fragStart, fragClose - fragStart);
		AssertThat(fragBlock).Contains("v_see_focus_view.w > 0.0");
		AssertThat(fragBlock).Contains("should_discard = true;");
		AssertThat(fragBlock).NotContains("discard;");
		AssertThat(Source("Godot", "project.godot")).Contains("fable_see_through_views=");
	}

	// ---------------------------------------------------------------- tree sway motion vectors

	/// <summary>The TIME mirror wraps where Godot's TIME wraps, and only there.</summary>
	[TestCase]
	public void TreeMotionMirrorWrapsAtTheRollover()
	{
		AssertThat(Refii.Models.Engine_TreeMotion.Advance(10.0, 0.5, 3600.0)).IsEqualApprox(10.5, 1e-9);
		AssertThat(Refii.Models.Engine_TreeMotion.Advance(3599.9, 0.2, 3600.0)).IsEqualApprox(0.1, 1e-6);
	}

	/// <summary>
	/// The clock's rate is its last frame's change per second, and nothing across a gap or a reset,
	/// so a pause or a region load never reports the clock jumping as motion.
	/// </summary>
	[TestCase]
	public void TreeMotionRateIsZeroAcrossGapsAndResets()
	{
		AssertThat(Refii.Models.Engine_TreeMotion.Rate(1f, 1.02f, 0.02, consecutive: true)).IsEqualApprox(1f, 1e-3f);
		AssertThat(Refii.Models.Engine_TreeMotion.Rate(1f, 1.02f, 0.02, consecutive: false)).IsEqual(0f);
		AssertThat(Refii.Models.Engine_TreeMotion.Rate(500f, 0f, 0.02, consecutive: true)).IsEqual(0f);
		AssertThat(Refii.Models.Engine_TreeMotion.Rate(0f, 1f, 0.0, consecutive: true)).IsEqual(0f);
		// The phase runs at the wind speed, up to 10 per second.
		AssertThat(Refii.Models.Engine_TreeMotion.Rate(0f, 0.2f, 0.02, consecutive: true)).IsEqualApprox(10f, 1e-3f);
	}

	/// <summary>
	/// Only the motion build reads TIME, so the static tree build stays un-animated for the lamps'
	/// cached shadow maps, and the motion build is the static build plus the clock rewind.
	/// </summary>
	[TestCase]
	public void OnlyTheTreeMotionBuildReadsTime()
	{
		string still = Source("Godot", "src", "Engine", "material", "standard_material_tree.gdshader");
		string motion = Source("Godot", "src", "Engine", "material", "standard_material_tree_motion.gdshader");
		string body = Source("Godot", "src", "Engine", "material", "standard_material_body.gdshaderinc");
		AssertThat(still).NotContains("FABLE_TREE_MOTION");
		AssertThat(motion).Contains("#define FABLE_TREE_WIND");
		AssertThat(motion).Contains("#define FABLE_TREE_MOTION");
		AssertThat(body).Contains("fable_tree_motion_clock(TIME)");
		int time = body.IndexOf("fable_tree_motion_clock(TIME)", StringComparison.Ordinal);
		AssertThat(body.LastIndexOf("#ifdef FABLE_TREE_MOTION", time, StringComparison.Ordinal)).IsGreater(0);
		AssertThat(Source("Godot", "project.godot")).Contains("fable_tree_clock_rate=");
	}

	/// <summary>
	/// The motion build is every title's (Step 8 item 1, opened to every title in 9B-1a): no title
	/// capability gates it, only temporal AA and the renderer.
	/// </summary>
	[TestCase]
	public void TreeMotionIsEveryTitlesWithNoTitleSwitch()
	{
		AssertThat(Source("Godot", "src", "Engine", "core", "Engine_TitleGame.cs")).NotContains("TreeSwayMotionVectors");
		AssertThat(Source("Godot", "src", "Titles", "Fable2", "Fable2Title.cs")).NotContains("TreeSwayMotionVectors");
		string motion = Source("Godot", "src", "Engine", "material", "Engine_TreeMotion.cs");
		int enabled = motion.IndexOf("public static bool Enabled =>", StringComparison.Ordinal);
		AssertThat(enabled).IsGreater(0);
		string rule = motion.Substring(enabled, motion.IndexOf(';', enabled) - enabled);
		AssertThat(rule).Contains("Temporal");
		AssertThat(rule).NotContains("Engine_TitleGame");
	}

	// ---------------------------------------------------------------- specular anti-aliasing

	/// <summary>
	/// Specular AA is every title's (Step 8 item 2, opened to every title in 9B-1a): on in
	/// project.godot, with no title capability or per-title override, and each of the three lobes
	/// takes the normal's derivatives outside the branch (D3D12 safety).
	/// </summary>
	[TestCase]
	public void SpecularAaIsEveryTitlesAndItsDerivativesAreUnbranched()
	{
		AssertThat(Source("Godot", "src", "Engine", "core", "Engine_TitleGame.cs")).NotContains("SpecularAntiAliasing");
		AssertThat(Source("Godot", "src", "Titles", "Fable2", "Fable2Title.cs")).NotContains("SpecularAntiAliasing");
		AssertThat(Source("Godot", "src", "game", "GameWindow.cs")).NotContains("\"fable_specular_aa\"");
		AssertThat(Source("Godot", "project.godot").ReplaceLineEndings("\n")).Contains("fable_specular_aa={\n\"type\": \"float\",\n\"value\": 1.0\n}");
		foreach (string[] file in new[]
		{
			new[] { "Godot", "src", "Engine", "material", "standard_material_body.gdshaderinc" },
			new[] { "Godot", "src", "Engine", "material", "standard_material_phong.gdshader" },
			new[] { "Godot", "src", "Engine", "level", "terrain", "terrain_splat_body.gdshaderinc" },
		})
		{
			string code = Source(file);
			int dx = code.IndexOf("vec3 spec_aa_dx = dFdx(", StringComparison.Ordinal);
			int gate = code.IndexOf("if (fable_specular_aa > 0.5", StringComparison.Ordinal);
			AssertThat(dx).IsGreater(0);
			AssertThat(gate).IsGreater(dx);
			AssertThat(code.Substring(gate, 400)).Contains("fable_specular_aa_power(");
		}
	}

	// ---------------------------------------------------------------- shaft rays and jitter

	/// <summary>The shaft rays' centre shift is the projection's Z column, and zero when it is not finite.</summary>
	[TestCase]
	public void ShaftCentreIsTheProjectionsCentreShift()
	{
		var projection = Godot.Projection.CreatePerspective(60f, 16f / 9f, 0.1f, 500f, false);
		AssertThat(Refii.Lighting.Engine_PostFxEffect.ShaftCentre(projection)).IsEqual(Godot.Vector2.Zero);
		projection.Z.X = 0.0012f;
		projection.Z.Y = -0.0007f;
		AssertThat(Refii.Lighting.Engine_PostFxEffect.ShaftCentre(projection)).IsEqual(new Godot.Vector2(0.0012f, -0.0007f));
		projection.Z.X = float.NaN;
		AssertThat(Refii.Lighting.Engine_PostFxEffect.ShaftCentre(projection).X).IsEqual(0f);
		AssertThat(Source("Godot", "src", "Engine", "Lighting", "fable_postfx_volumetric_shafts.glslinc"))
			.Contains("((2.0 * uv.x - 1.0) + push.centre_x) / px");
		AssertThat(Source("Godot", "src", "Engine", "Lighting", "Engine_PostFxEffect.Layers.cs"))
			.Contains("_shaftCentre = ShaftCentre(projection);");
	}

	// ---------------------------------------------------------------- warm-up and in-world AA

	private static Refii.Game.GameWindowSettings Settings(params (string Key, string Value)[] values)
	{
		var map = new System.Collections.Generic.Dictionary<string, string>();
		foreach ((string key, string value) in values)
		{
			map[key] = value;
		}

		return Refii.Game.GameWindowSettings.FromValues(map, "test.toml");
	}

	/// <summary>
	/// The world's temporal AA is TAA or FSR 2 from the settings, whatever the root does under a
	/// load cover, and never on the mobile renderer.
	/// </summary>
	[TestCase]
	public void TemporalInWorldReadsTheSettingsNotTheCover()
	{
		AssertThat(Settings().TemporalInWorld(isMobileRenderer: false)).IsFalse();
		AssertThat(Settings(("taa", "true")).TemporalInWorld(isMobileRenderer: false)).IsTrue();
		AssertThat(Settings(("render_scaler", "\"fsr2\"")).TemporalInWorld(isMobileRenderer: false)).IsTrue();
		AssertThat(Settings(("taa", "true")).TemporalInWorld(isMobileRenderer: true)).IsFalse();
		AssertThat(Settings(("msaa", "4")).MsaaInWorld(isMobileRenderer: false)).IsEqual(Godot.Viewport.Msaa.Msaa4X);
	}

	/// <summary>
	/// The warm-up draws the composed water, sky and tree-card builds the game draws, for every
	/// title, and its viewport takes the world's AA so the multisampled and motion-vector pipelines warm.
	/// </summary>
	[TestCase]
	public void WarmUpCoversTheComposedBuildsAndTheWorldsAa()
	{
		string warm = Source("Godot", "src", "Engine", "material", "Engine_ShaderWarmup.cs");
		foreach (string build in new[] { "\"water (composed)\"", "\"sky (composed)\"", "\"tree cards (composed)\"", "\"clouds (FABLE_CLOUDS_LOW)\"" })
		{
			AssertThat(warm).Contains(build);
		}

		AssertThat(warm).Contains("MirrorWorldAntiAliasing(_viewport);");
		AssertThat(warm).Contains("view.UseTaa = settings.TemporalInWorld(mobile);");
		int call = warm.IndexOf("AddComposedSurfaceShaders();", StringComparison.Ordinal);
		AssertThat(call).IsGreater(warm.IndexOf("AddBuiltEffectShaders();", StringComparison.Ordinal));
		AssertThat(warm.Substring(call - 200, 200)).Contains("}");
	}

	// ---------------------------------------------------------------- temporal AA presets

	private static System.Collections.Generic.IReadOnlyDictionary<string, string> Desktop(string preset) =>
		Refii.Launcher.Core.GraphicsPresets.Values(preset, Refii.Launcher.Core.SettingMetadata.DesktopForwardPlus)!;

	/// <summary>
	/// Desktop High and Ultra resolve with TAA at native resolution, SMAA off in both, and FSR 2
	/// stays opt-in; every desktop preset states `taa`, so switching presets always sets it. The
	/// presets are shared: every title gets the same values.
	/// </summary>
	[TestCase]
	public void HighAndUltraUseTemporalAa()
	{
		AssertThat(Desktop("high")["taa"]).IsEqual("true");
		AssertThat(Desktop("high")["screen_space_aa"]).IsEqual("off");
		AssertThat(Desktop("ultra")["taa"]).IsEqual("true");
		AssertThat(Desktop("ultra")["screen_space_aa"]).IsEqual("off");
		AssertThat(Desktop("ultra")["render_scaler"]).IsEqual("bilinear");
		foreach (string preset in Refii.Launcher.Core.GraphicsPresets.Order)
		{
			AssertThat(Desktop(preset).ContainsKey("taa")).IsTrue();
			AssertThat(Desktop(preset).ContainsKey("ssao_quality")).IsTrue();
		}

		AssertThat(Desktop("balanced")["taa"]).IsEqual("false");
		AssertThat(Desktop("balanced")["screen_space_aa"]).IsEqual("fxaa");
		AssertThat(Refii.Launcher.Core.GraphicsPresets.Summary("high", Refii.Launcher.Core.SettingMetadata.DesktopForwardPlus)).Contains("TAA");
		AssertThat(Source("Godot", "src", "Engine", "core", "Engine_TitleGame.cs")).NotContains("GraphicsPresetOverrides");
	}

	// ---------------------------------------------------------------- GTAO quality

	/// <summary>
	/// `ssao_quality` decouples GTAO from the ground AO bake: auto keeps the old coupling, high is
	/// full's rays at half resolution, and an unknown value is auto.
	/// </summary>
	[TestCase]
	public void SsaoQualityTiers()
	{
		var size = new Godot.Vector2I(3840, 2160);
		var half = new Godot.Vector2I(1920, 1080);
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.ResolveQualityTier(size, 8192, "auto"))
			.IsEqual((size, size, 4, 5));
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.ResolveQualityTier(size, 4096, "auto"))
			.IsEqual((half, size, 3, 3));
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.ResolveQualityTier(size, 8192, "high"))
			.IsEqual((half, size, 4, 5));
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.ResolveQualityTier(size, 2048, "full"))
			.IsEqual((size, size, 4, 5));
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.ResolveQualityTier(size, 2048, "low"))
			.IsEqual((half, size, 2, 3));
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.CanonicalQuality("\"Medium\"")).IsEqual("medium");
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.CanonicalQuality("bogus")).IsEqual("auto");
	}

	/// <summary>Desktop Ultra traces GTAO at High; the other desktop presets keep Auto.</summary>
	[TestCase]
	public void UltraTracesGtaoAtHigh()
	{
		AssertThat(Desktop("ultra")["ssao_quality"]).IsEqual("high");
		AssertThat(Desktop("high")["ssao_quality"]).IsEqual("auto");
	}

	// ---------------------------------------------------------------- BC1 endpoints

	/// <summary>
	/// The refined BC1 block is never worse than the bounding-box block, and on a diagonal gradient
	/// (the bounding box's worst case) it is clearly better.
	/// </summary>
	[TestCase]
	public void RefinedBc1IsNeverWorseAndBeatsTheBoxOnGradients()
	{
		var random = new Random(1234);
		byte[] texels = new byte[64];
		long boxTotal = 0, refinedTotal = 0;
		for (int block = 0; block < 2000; ++block)
		{
			bool gradient = block % 2 == 0;
			for (int i = 0; i < 16; ++i)
			{
				double t = i / 15.0;
				texels[(i * 4) + 0] = gradient ? (byte)(40 + (150 * t)) : (byte)random.Next(256);
				texels[(i * 4) + 1] = gradient ? (byte)(200 - (120 * t) + random.Next(6)) : (byte)random.Next(256);
				texels[(i * 4) + 2] = gradient ? (byte)(90 + (30 * t)) : (byte)random.Next(256);
				texels[(i * 4) + 3] = 255;
			}

			long box = Refii.Textures.Engine_BcEncoder.Bc1Error(texels, Refii.Textures.Engine_BcEncoder.Bc1BlockBounds(texels));
			long refined = Refii.Textures.Engine_BcEncoder.Bc1Error(texels, Refii.Textures.Engine_BcEncoder.Bc1BlockRefined(texels));
			AssertThat(refined).IsLessEqual(box);
			if (gradient)
			{
				boxTotal += box;
				refinedTotal += refined;
			}
		}

		AssertThat(refinedTotal * 10).IsLess(boxTotal * 9);
	}

	// ---------------------------------------------------------------- wrap-aware upscale

	/// <summary>The padded surface holds the opposite edges around the source, as a repeating sampler reads it.</summary>
	[TestCase]
	public void WrapPaddingRepeatsTheOppositeEdges()
	{
		const int w = 5, h = 4, pad = 2;
		var src = new byte[w * h * 4];
		for (int i = 0; i < w * h; ++i)
		{
			src[i * 4] = (byte)(i % w);
			src[(i * 4) + 1] = (byte)(i / w);
		}

		byte[] dst = Refii.Textures.Engine_TexLibrary.WrapPaddedBytes(src, w, h, pad);
		int pw = w + (2 * pad);
		AssertThat(dst.Length).IsEqual(pw * (h + (2 * pad)) * 4);
		for (int y = 0; y < h + (2 * pad); ++y)
		{
			for (int x = 0; x < pw; ++x)
			{
				int at = ((y * pw) + x) * 4;
				AssertThat((int)dst[at]).IsEqual((((x - pad) % w) + w) % w);
				AssertThat((int)dst[at + 1]).IsEqual((((y - pad) % h) + h) % h);
			}
		}
	}

	/// <summary>Eight texels of border, less on a tiny surface, none under 4; only repeating world surfaces.</summary>
	[TestCase]
	public void WrapPadAndSemantics()
	{
		AssertThat(Refii.Textures.Engine_TexLibrary.WrapPad(512, 256)).IsEqual(8);
		AssertThat(Refii.Textures.Engine_TexLibrary.WrapPad(8, 64)).IsEqual(4);
		AssertThat(Refii.Textures.Engine_TexLibrary.WrapPad(3, 64)).IsEqual(0);
		AssertThat(Refii.Textures.Engine_TexLibrary.WrapsForUpscale(Refii.Textures.TexSemantic.Albedo)).IsTrue();
		AssertThat(Refii.Textures.Engine_TexLibrary.WrapsForUpscale(Refii.Textures.TexSemantic.Normal)).IsTrue();
		AssertThat(Refii.Textures.Engine_TexLibrary.WrapsForUpscale(Refii.Textures.TexSemantic.Ui)).IsFalse();
		AssertThat(Source("Godot", "src", "Engine", "tex", "Engine_TexLibrary.cs")).Contains("bool wrap = WrapsForUpscale(semantic);");
	}

	/// <summary>The refined colour fit is asked for only by the cached upscale output, never by play-time encodes.</summary>
	[TestCase]
	public void RefinedBc1OnlyForTheCachedUpscale()
	{
		string library = Source("Godot", "src", "Engine", "tex", "Engine_TexLibrary.cs");
		AssertThat(library).Contains("\"enhanced\", refined: true);");
		AssertThat(System.Text.RegularExpressions.Regex.Matches(library, "refined: true").Count).IsEqual(1);
		foreach (string file in new[] { "Engine_HeroTextureMorph.cs", "Engine_TerrainSplatMaterial.cs" })
		{
			string path = Directory.GetFiles(Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src"), file, SearchOption.AllDirectories)[0];
			AssertThat(File.ReadAllText(path)).NotContains("refined");
		}
	}

	// ---------------------------------------------------------------- anisotropic world samplers

	/// <summary>Foam, canopy, tree cards and fur read at grazing angles, so they sample anisotropically.</summary>
	[TestCase]
	public void GrazingSurfacesSampleAnisotropically()
	{
		AssertThat(Source("Godot", "src", "Engine", "level", "water", "water.gdshader"))
			.Contains("foam_tex : hint_default_black, filter_linear_mipmap_anisotropic");
		AssertThat(Source("Godot", "src", "Engine", "material", "families", "tree_canopy.gdshader"))
			.Contains("albedo_tex : source_color, filter_linear_mipmap_anisotropic");
		AssertThat(Source("Godot", "src", "Engine", "material", "tree_cards.gdshader"))
			.Contains("tree_atlas : hint_default_transparent, filter_linear_mipmap_anisotropic");
		AssertThat(Source("Godot", "src", "Engine", "material", "fur_shell.gdshaderinc"))
			.Contains("fur_slices : hint_default_white, filter_linear_mipmap_anisotropic");
	}

	// ---------------------------------------------------------------- Toksvig, GTAO trace, warm-up, upscaler id

	/// <summary>Agreeing normals leave roughness alone; spread normals widen it, never narrow it.</summary>
	[TestCase]
	public void ToksvigWidensRoughnessWhereNormalsSpread()
	{
		AssertThat((int)Refii.Textures.Engine_TexOrm.ToksvigRoughness(60, 1f)).IsEqual(60);
		AssertThat((int)Refii.Textures.Engine_TexOrm.ToksvigRoughness(60, 0.8f)).IsGreater(60);
		AssertThat((int)Refii.Textures.Engine_TexOrm.ToksvigRoughness(255, 0.5f)).IsEqual(255);

		// 4x4 normals alternating +-45 degrees in x, a 2x2 ORM with one mip below (1x1).
		var normals = new byte[4 * 4 * 4];
		for (int i = 0; i < 16; ++i)
		{
			normals[i * 4] = (byte)((i % 2 == 0) ? 218 : 37);
			normals[(i * 4) + 1] = 128;
		}

		var chain = new byte[(2 * 2 * 4) + 4];
		for (int i = 1; i < chain.Length; i += 4)
		{
			chain[i] = 40;
		}

		Refii.Textures.Engine_TexOrm.ToksvigChain(chain, new[] { 0, 16 }, 2, 2, normals, 4, 4);
		AssertThat((int)chain[1]).IsGreater(40);
		AssertThat((int)chain[17]).IsGreater(40);
		AssertThat((int)chain[0]).IsEqual(0);
		AssertThat(Source("Godot", "src", "Engine", "tex", "Engine_TexOrm.cs")).Contains("$\"orm-v5{");
		AssertThat(System.Text.RegularExpressions.Regex.Matches(
			Source("Godot", "src", "Engine", "tex", "Engine_TexLibrary.cs"), "Engine_TexOrm.ApplyToksvig").Count).IsEqual(3);
	}

	/// <summary>The trace's cheap reconstruction matches the full inverse for the projections cameras build, and refuses others.</summary>
	[TestCase]
	public void GtaoReconstructionShapeAndNoiseTurns()
	{
		var perspective = Godot.Projection.CreatePerspective(60f, 16f / 9f, 0.05f, 500f, false);
		perspective.Z.X = 0.0013f;
		perspective.Z.Y = -0.0009f;
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.HasSeparableInverse(perspective.Inverse())).IsTrue();
		var ortho = Godot.Projection.CreateOrthogonal(-3f, 4f, -2f, 5f, 0.1f, 100f);
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.HasSeparableInverse(ortho.Inverse())).IsTrue();
		var skewed = perspective;
		skewed.Y.X = 0.3f;
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.HasSeparableInverse(skewed.Inverse())).IsFalse();

		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.NoiseRotation(false, 7)).IsEqual(Godot.Vector2.Zero);
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.NoiseRotation(true, 0)).IsEqual(Godot.Vector2.Zero);
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.NoiseRotation(true, 3)).IsNotEqual(Godot.Vector2.Zero);
		AssertThat(Refii.Lighting.Engine_ScreenSpaceAoEffect.NoiseRotation(true, 19))
			.IsEqual(Refii.Lighting.Engine_ScreenSpaceAoEffect.NoiseRotation(true, 3));

		string trace = Source("Godot", "src", "Engine", "Lighting", "fable_ssao_trace.glsl");
		AssertThat(trace).Contains("vec4 frame;");
		AssertThat(trace).NotContains("params.inv_projection * clip");
		AssertThat(trace).NotContains("so the 5x5 bilateral");
	}

	/// <summary>The warm-up also draws the hidden-cluster collapse, the entity overlays and the title's own built shaders.</summary>
	[TestCase]
	public void WarmUpCoversCodeBuiltShaders()
	{
		string warm = Source("Godot", "src", "Engine", "material", "Engine_ShaderWarmup.cs");
		AssertThat(warm).Contains("AddCodeBuiltShaders();");
		AssertThat(warm).Contains("Engine_HiddenClusters.CollapsedShaderForWarmup");
		AssertThat(warm).Contains("Engine_EntityAppearance.OverlayShaderForWarmup");
		AssertThat(warm).Contains("Engine_TitleGame.Active.BuiltShadersForWarmup");
		AssertThat(Source("Godot", "src", "Titles", "Fable2", "Fable2Title.cs")).Contains("SwfSceneClip.TintShaderForWarmup");
	}

	/// <summary>The upscaler's cache id carries the managed code's revision beside the weights' hash.</summary>
	[TestCase]
	public void UpscalerIdCarriesTheCodeRevision()
	{
		AssertThat(Source("Godot", "src", "Engine", "tex", "Engine_TexRealEsrgan.cs"))
			.Contains("public string Id => _id + \"-r\" + CodeRevision;");
	}

	// ---------------------------------------------------------------- BC7 for ORM maps

	/// <summary>A flat block survives BC7 within a step, in every channel.</summary>
	[TestCase]
	public void Bc7FlatBlockRoundTrips()
	{
		var texels = new byte[64];
		for (int i = 0; i < 16; ++i)
		{
			texels[i * 4] = 201;
			texels[(i * 4) + 1] = 37;
			texels[(i * 4) + 2] = 0;
			texels[(i * 4) + 3] = 128;
		}

		var block = new byte[16];
		var decoded = new byte[64];
		Refii.Textures.Engine_Bc7Encoder.EncodeBlock(texels, block);
		AssertThat(Refii.Textures.Engine_Bc7Encoder.TryDecodeBlock(block, decoded)).IsTrue();
		for (int i = 0; i < 64; ++i)
		{
			AssertThat(Math.Abs(decoded[i] - texels[i])).IsLessEqual(1);
		}
	}

	/// <summary>
	/// On ORM-like blocks (four unrelated channels, each with its own gradient and noise) BC7's
	/// whole-block error is below the error BC3's colour block alone makes on R, G and B.
	/// </summary>
	[TestCase]
	public void Bc7BeatsBc3OnUnrelatedChannels()
	{
		var random = new Random(23);
		long bc7Total = 0, bc3ColourTotal = 0;
		var texels = new byte[64];
		var block = new byte[16];
		var decoded = new byte[64];
		for (int run = 0; run < 300; ++run)
		{
			var start = new int[4];
			var slope = new int[4];
			for (int c = 0; c < 4; ++c)
			{
				start[c] = random.Next(0, 256);
				slope[c] = random.Next(-24, 25);
			}

			for (int i = 0; i < 16; ++i)
			{
				int axis = (run % 3 == 0) ? i % 4 : i / 4;
				for (int c = 0; c < 4; ++c)
				{
					int along = c % 2 == 0 ? axis : 3 - axis;
					texels[(i * 4) + c] = (byte)Math.Clamp(start[c] + (slope[c] * along) + random.Next(-3, 4), 0, 255);
				}
			}

			Refii.Textures.Engine_Bc7Encoder.EncodeBlock(texels, block);
			AssertThat(Refii.Textures.Engine_Bc7Encoder.TryDecodeBlock(block, decoded)).IsTrue();
			for (int i = 0; i < 64; ++i)
			{
				int d = decoded[i] - texels[i];
				bc7Total += d * d;
			}

			bc3ColourTotal += Refii.Textures.Engine_BcEncoder.Bc1Error(
				texels, Refii.Textures.Engine_BcEncoder.Bc1BlockRefined(texels));
		}

		AssertThat(bc7Total).IsLess(bc3ColourTotal);
	}

	/// <summary>ORM maps with height go BC7 off Android, and the ORM cache keys the choice.</summary>
	[TestCase]
	public void OrmUsesBc7WhereTheGpuDecodesIt()
	{
		string library = Source("Godot", "src", "Engine", "tex", "Engine_TexLibrary.cs");
		AssertThat(System.Text.RegularExpressions.Regex.Matches(
			library, "\"orm\", bc7: Engine_TexOrm.UsesBc7").Count).IsEqual(3);
		string orm = Source("Godot", "src", "Engine", "tex", "Engine_TexOrm.cs");
		AssertThat(orm).Contains("UsesBc7 ? \"-bc7\"");
		AssertThat(orm).Contains("public static bool UsesBc7 => !Refii.Core.Engine_Platform.IsMobileOs;");
		AssertThat(Source("Godot", "src", "Engine", "tex", "Engine_TexImage.cs"))
			.Contains("bool packedBc7 = bc7 && force is null && target == TexSurfaceFormat.Bc3;");
	}
}
