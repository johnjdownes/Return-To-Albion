namespace Refii.Tests.Material;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using GdUnit4;
using Refii.Launcher.Core;
using Refii.Models;
using Refii.Text;
using Refii.Ui;
using static GdUnit4.Assertions;

/// <summary>
/// Parallax Quality (parallax_quality): the setting, its presets, its words and its global; the
/// mapping from text to the shader's level; and the shader contracts (constant loop bound, no
/// implicit derivatives inside the march, today's offset path intact, the self-shadow reaching only
/// the sun, no <c>return</c> in light()). Shader text is checked without a GPU; the compile check
/// loads every shader that includes the two bodies.
/// </summary>
[TestSuite]
public class ParallaxQualityTests
{
	private const string Key = Engine_ParallaxQuality.Key;
	private const string MaterialBody = "src/Engine/material/standard_material_body.gdshaderinc";
	private const string TerrainBody = "src/Engine/level/terrain/terrain_splat_body.gdshaderinc";

	/// <summary>Desktop Forward+ for every test, as a saved desktop config is upgraded.</summary>
	[BeforeTest]
	public void StandInForADesktop() => SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;

	/// <summary>Back to the detected platform for the next suite.</summary>
	[AfterTest]
	public void RestorePlatform() => SettingMetadata.CapabilitiesOverride = null;

	// ------------------------------------------------------------------------------ mapping

	/// <summary>Off, offset, pom and pom_shadow are 0 to 3; anything else is offset, today's look.</summary>
	[TestCase]
	public void TheTextMapsToTheShaderLevel()
	{
		AssertThat(Engine_ParallaxQuality.Level("off")).IsEqual(0);
		AssertThat(Engine_ParallaxQuality.Level("offset")).IsEqual(1);
		AssertThat(Engine_ParallaxQuality.Level("pom")).IsEqual(2);
		AssertThat(Engine_ParallaxQuality.Level("pom_shadow")).IsEqual(3);
		AssertThat(Engine_ParallaxQuality.Level("POM_Shadow")).IsEqual(3);
		AssertThat(Engine_ParallaxQuality.Level("\"pom\"")).IsEqual(2);
		foreach (string unknown in new[] { "", "  ", "ultra", "pom+shadow", "2" })
		{
			AssertThat(Engine_ParallaxQuality.Level(unknown)).OverrideFailureMessage($"'{unknown}'").IsEqual(1);
		}

		AssertThat(Engine_ParallaxQuality.Level(null)).IsEqual(1);
	}

	/// <summary>The Mobile renderer holds anything above offset at offset and leaves off alone.</summary>
	[TestCase]
	public void TheMobileRendererKeepsOffsetAtMost()
	{
		AssertThat(Engine_ParallaxQuality.Effective(3, mobileRenderer: true)).IsEqual(1);
		AssertThat(Engine_ParallaxQuality.Effective(2, mobileRenderer: true)).IsEqual(1);
		AssertThat(Engine_ParallaxQuality.Effective(0, mobileRenderer: true)).IsEqual(0);
		AssertThat(Engine_ParallaxQuality.Effective(3, mobileRenderer: false)).IsEqual(3);
	}

	/// <summary>The project declares the global as an int that defaults to offset, the old look.</summary>
	[TestCase]
	public void TheProjectDeclaresTheGlobalAsAnIntDefaultingToOffset()
	{
		string project = RepoSourceHelper.ReadGodotFile("project.godot");
		Match block = Regex.Match(project, Engine_ParallaxQuality.GlobalName + @"=\{\s*""type"": ""int"",\s*""value"": 1\s*\}");
		AssertThat(block.Success).IsTrue();
	}

	/// <summary>The config subscription reacts to the setting's key and the preset key, in any case, and nothing else.</summary>
	[TestCase]
	public void TheConfigSubscriptionFiltersOnTheSettingAndThePreset()
	{
		AssertThat(Engine_ParallaxQuality.IsRelevantKey(Key)).IsTrue();
		AssertThat(Engine_ParallaxQuality.IsRelevantKey("PARALLAX_QUALITY")).IsTrue();
		AssertThat(Engine_ParallaxQuality.IsRelevantKey(GraphicsPresets.Key)).IsTrue();
		AssertThat(Engine_ParallaxQuality.IsRelevantKey("taa")).IsFalse();
		AssertThat(Engine_ParallaxQuality.IsRelevantKey(null)).IsFalse();
		AssertThat(Engine_ParallaxQuality.IsRelevantKey(string.Empty)).IsFalse();
	}

	/// <summary>The game starts the delivery where it applies its config, and the subscription is the one in the config event.</summary>
	[TestCase]
	public void TheGameStartsTheDeliveryAtConfigApply()
	{
		string window = RepoSourceHelper.ReadGodotFile("src/game/GameWindow.cs");
		AssertThat(window).Contains("Engine_ParallaxQuality.Start();");
		string source = RepoSourceHelper.ReadGodotFile("src/Engine/material/Engine_ParallaxQuality.cs");
		AssertThat(source).Contains("Engine_RefiiConfig.OnConfigChanged +=");
		AssertThat(source).Contains("IsRelevantKey(name)");
	}

	// ------------------------------------------------------------------------------ setting

	/// <summary>A string, offset by default, four values, Forward+, live; an Advanced row in the tuning section.</summary>
	[TestCase]
	public void TheDefinitionAndMetadataAreWhatTheLauncherShows()
	{
		AssertThat(RuntimeCVarSet.TryGet(Key, out RuntimeCVarDefinition? definition)).IsTrue();
		AssertThat(definition!.Type).IsEqual(RuntimeCVarType.String);
		AssertThat(definition.DefaultValue).IsEqual("offset");
		string[] allowed = definition.AllowedValues!.Split(',').Select(option => option.Split('|')[0]).ToArray();
		AssertThat(allowed).ContainsExactly("off", "offset", "pom", "pom_shadow");
		AssertThat(definition.ApplyTiming).IsEqual(SettingApplyTiming.Live);
		AssertThat(definition.Capabilities).IsEqual(SettingCapabilities.ForwardPlus);
		AssertThat(definition.Description).Contains("texture_orm_height_enabled");

		SettingPresentation presentation = SettingMetadata.Classify(definition);
		AssertThat(presentation.Tier).IsEqual(SettingTier.Advanced);
		AssertThat(presentation.Label).IsEqual("Parallax Quality");
		AssertThat(presentation.Summary!).Contains("Height Maps");
		AssertThat(SettingMetadata.ApplyTimingOf(Key)).IsEqual(SettingApplyTiming.Live);
		AssertThat(SettingMetadata.CostOf(Key) is { } cost && cost.Gpu != CostLevel.None).IsTrue();
	}

	/// <summary>The in-game row exists on the Graphics page, with its words in every culture, values included.</summary>
	[TestCase]
	public void TheInGameRowHasWordsInEveryCulture()
	{
		AssertThat(Engine_UiGraphicsOptions.PageRows().Any(spec => spec.Key == Key)).IsTrue();
		string[] words =
		{
			"REFII_SET_PARALLAX_QUALITY", "REFII_SET_PARALLAX_QUALITY_DESC",
			Engine_UiSettingsPage.ValueWord(Key, "off"), Engine_UiSettingsPage.ValueWord(Key, "offset"),
			Engine_UiSettingsPage.ValueWord(Key, "pom"), Engine_UiSettingsPage.ValueWord(Key, "pom_shadow"),
		};
		foreach (string culture in Engine_OwnWords.Cultures)
		{
			foreach (string word in words)
			{
				AssertThat(Engine_OwnWords.Shared.Get(word, culture) is { Length: > 0 })
					.OverrideFailureMessage($"{word} has no {culture} line").IsTrue();
			}
		}
	}

	// ------------------------------------------------------------------------------ presets

	/// <summary>The revision that brings the setting into saved presets.</summary>
	[TestCase]
	public void TheRevisionIs35() => AssertThat(GraphicsPresets.Revision).IsEqual(35);

	/// <summary>Every desktop preset states it, consistently with its heights; Mobile and touch presets state neither.</summary>
	[TestCase]
	public void EveryPresetStatesItConsistentlyWithItsHeights()
	{
		var expected = new Dictionary<string, string>
		{
			[GraphicsPresets.UltraLow] = "off",
			[GraphicsPresets.Low] = "off",
			[GraphicsPresets.Balanced] = "offset",
			[GraphicsPresets.High] = "pom",
			[GraphicsPresets.Ultra] = "pom_shadow",
		};
		foreach (string preset in GraphicsPresets.Order)
		{
			IReadOnlyDictionary<string, string> values = GraphicsPresets.Values(preset, SettingMetadata.DesktopForwardPlus)!;
			AssertThat(values.ContainsKey(Key)).OverrideFailureMessage($"{preset} does not state {Key}").IsTrue();
			AssertThat(values[Key]).OverrideFailureMessage(preset).IsEqual(expected[preset]);
			bool heights = values["texture_orm_height_enabled"] == "true";
			AssertThat(values[Key] != "off").OverrideFailureMessage($"{preset}: heights {heights}").IsEqual(heights);
		}

		foreach (SettingCapabilities capabilities in new[] { SettingMetadata.MobilePhone, SettingCapabilities.MobileRenderer | SettingCapabilities.DesktopWindow })
		{
			foreach (string preset in GraphicsPresets.Order)
			{
				IReadOnlyDictionary<string, string> values = GraphicsPresets.Values(preset, capabilities)!;
				AssertThat(values.ContainsKey(Key)).OverrideFailureMessage($"{preset} ({capabilities})").IsEqual(values.ContainsKey("texture_orm_height_enabled"));
			}
		}
	}

	/// <summary>A saved High at revision 34 picks up pom and moves to the current revision.</summary>
	[TestCase]
	public void ASavedHighPicksUpPom()
	{
		var values = new Dictionary<string, string>(
			GraphicsPresets.Values(GraphicsPresets.High, SettingMetadata.DesktopForwardPlus)!, StringComparer.Ordinal)
		{
			[GraphicsPresets.Key] = GraphicsPresets.High,
			[GraphicsPresets.RevisionKey] = "34",
		};
		values.Remove(Key);
		AssertThat(GraphicsPresets.Upgrade(values, SettingMetadata.DesktopForwardPlus)).IsTrue();
		AssertThat(values[Key]).IsEqual("pom");
		AssertThat(values[GraphicsPresets.RevisionKey]).IsEqual("35");
	}

	// ------------------------------------------------------------------------------ shader contracts

	/// <summary>The shader text with // and /* */ comments removed, so a comment cannot satisfy or break a check.</summary>
	private static string StripComments(string source) =>
		Regex.Replace(source, @"//[^\n]*|/\*.*?\*/", string.Empty, RegexOptions.Singleline);

	/// <summary>The text between the brace that opens at <paramref name="open"/> and its match.</summary>
	private static string Block(string source, int open)
	{
		int depth = 0;
		for (int i = open; i < source.Length; i++)
		{
			if (source[i] == '{')
			{
				depth++;
			}
			else if (source[i] == '}' && --depth == 0)
			{
				return source[open..(i + 1)];
			}
		}

		throw new InvalidOperationException("unbalanced braces");
	}

	/// <summary>The march's loop body, from its for statement's brace.</summary>
	private static string MarchLoop(string body)
	{
		int at = body.IndexOf("for (int pom_i = 0; pom_i < 32; pom_i++)", StringComparison.Ordinal);
		AssertThat(at).IsGreaterEqual(0);
		return Block(body, body.IndexOf('{', at));
	}

	/// <summary>The march has a constant bound, an early break, and fetches only with explicit gradients.</summary>
	[TestCase]
	public void TheMarchHasAConstantBoundAndNoImplicitDerivatives()
	{
		string body = RepoSourceHelper.ReadGodotFile(MaterialBody);
		string loop = MarchLoop(body);
		AssertThat(loop).Contains("break;");
		AssertThat(loop).Contains("textureGrad(orm_tex");
		AssertThat(Regex.IsMatch(loop, @"(?<![A-Za-z_])(texture|textureLod|texelFetch)\s*\(")).IsFalse();
		AssertThat(Regex.IsMatch(loop, @"\b(dFdx|dFdy|fwidth)\b")).IsFalse();

		// Every loop in both the Stage 1 parallax block and the Stage 2 post-scissor POM shadow block
		// is a for with a literal bound and zero implicit texture/derivative lookups.
		int start = body.IndexOf("if (fable_parallax_quality > 0", StringComparison.Ordinal);
		string parallax = Block(body, body.IndexOf('{', start));
		MatchCollection loops = Regex.Matches(parallax, @"\bfor\s*\(([^)]*)\)");
		AssertThat(loops.Count).IsEqual(1);

		int shadowStart = body.IndexOf("if (fable_parallax_quality >= 3)", start + parallax.Length, StringComparison.Ordinal);
		AssertThat(shadowStart).IsGreater(0);
		string pomShadow = Block(body, body.IndexOf('{', shadowStart));
		MatchCollection shadowLoops = Regex.Matches(pomShadow, @"\bfor\s*\(([^)]*)\)");
		AssertThat(shadowLoops.Count).IsEqual(1);

		foreach (Match loop2 in loops.Cast<Match>().Concat(shadowLoops.Cast<Match>()))
		{
			AssertThat(Regex.IsMatch(loop2.Groups[1].Value, @"<=?\s*\d+\s*;")).OverrideFailureMessage(loop2.Value).IsTrue();
		}

		AssertThat(Regex.IsMatch(parallax, @"(?<![A-Za-z_])(texture|textureLod|texelFetch)\s*\(")).IsFalse();
		AssertThat(Regex.IsMatch(pomShadow, @"(?<![A-Za-z_])(texture|textureLod|texelFetch)\s*\(")).IsFalse();
		AssertThat(pomShadow).Contains("break;");
	}

	/// <summary>Quality 1 still runs today's one-tap offset line, and quality 0 and the lite builds skip the block.</summary>
	[TestCase]
	public void OffsetMappingIsStillTodaysFormulaAndOffSkipsTheBlock()
	{
		string body = RepoSourceHelper.ReadGodotFile(MaterialBody);
		AssertThat(body).Contains("float relief = textureGrad(orm_tex, UV, base_uv_dx, base_uv_dy).a - 0.5;");
		AssertThat(body).Contains("uv = UV + (tangent_view.xy * (relief * parallax_scale * par_fade) / max(tangent_view.z, 0.4));");
		AssertThat(body).Contains("if (fable_parallax_quality > 0 && FABLE_HAS_ORM && has_height && parallax_scale > 0.0)");
		AssertThat(body).Contains("if (fable_parallax_quality >= 2)");
		AssertThat(body).Contains("if (fable_parallax_quality >= 3)");

		// The occlusion block sits inside #ifndef FABLE_LITE, as the offset did.
		int lite = body.IndexOf("#ifndef FABLE_LITE\n    if (fable_parallax_quality > 0", StringComparison.Ordinal);
		AssertThat(lite).IsGreater(0);
		AssertThat(body.IndexOf("#endif", lite, StringComparison.Ordinal)).IsGreater(body.IndexOf("pom_prev_p", lite, StringComparison.Ordinal));
	}

	/// <summary>The self-shadow reaches the light only through the directional light's attenuation; light() never returns.</summary>
	[TestCase]
	public void TheSelfShadowScalesOnlyTheSunAndLightNeverReturns()
	{
		string body = RepoSourceHelper.ReadGodotFile(MaterialBody);
		string code = StripComments(body);
		int lightAt = code.IndexOf("void light() {", StringComparison.Ordinal);
		AssertThat(lightAt).IsGreater(0);
		string beforeLight = code[..lightAt];
		string inLight = code[lightAt..];

		// Written only before light() (in fragment()), read only inside light() under LIGHT_IS_DIRECTIONAL.
		AssertThat(Regex.IsMatch(inLight, @"\bv_pom_shadow\s*=(?!=)")).IsFalse();
		MatchCollection reads = Regex.Matches(inLight, @"\bv_pom_shadow\b");
		AssertThat(reads.Count).IsEqual(1);
		AssertThat(Regex.IsMatch(inLight, @"if \(LIGHT_IS_DIRECTIONAL\) \{\s*atten \*= v_pom_shadow;\s*\}")).IsTrue();
		AssertThat(Regex.IsMatch(beforeLight, @"\bv_pom_shadow\s*=")).IsTrue();
		// Never folded into a colour term.
		AssertThat(Regex.IsMatch(code, @"(DIFFUSE_LIGHT|SPECULAR_LIGHT|EMISSION|ALBEDO)[^;\n]*v_pom_shadow")).IsFalse();

		// To the function's closing brace in column 0: its #if branches defeat brace counting.
		string lightBody = inLight[..inLight.IndexOf("\n}\n", StringComparison.Ordinal)];
		AssertThat(Regex.IsMatch(lightBody, @"\breturn\b")).IsFalse();
		AssertThat(lightBody).Contains("atten *= v_pom_shadow;");

		// The sun's direction is transformed the way the plan states: world to view to tangent.
		AssertThat(body).Contains("(VIEW_MATRIX * vec4(fable_sun_toward, 0.0)).xyz");
	}

	/// <summary>The terrain honours Off only: its offset block gates on the global, and it has no march.</summary>
	[TestCase]
	public void TheTerrainOnlyHonoursOff()
	{
		string terrain = RepoSourceHelper.ReadGodotFile(TerrainBody);
		AssertThat(terrain).Contains("global uniform int fable_parallax_quality;");
		AssertThat(terrain).Contains("if (fable_parallax_quality > 0 && has_height && parallax_scale > 0.0)");
		AssertThat(terrain).Contains("par_dir = tangent_view.xy * (parallax_scale * par_fade) / max(tangent_view.z, 0.4);");
		AssertThat(terrain.Contains("pom_", StringComparison.Ordinal)).IsFalse();
	}

	// ------------------------------------------------------------------------------ compile

	/// <summary>Every shader file that includes either body.</summary>
	private static IEnumerable<string> IncludingShaders()
	{
		string root = Path.Combine(RepoSourceHelper.RepoRoot, "Godot");
		foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.gdshader", SearchOption.AllDirectories))
		{
			string text = File.ReadAllText(file);
			// An #include line, not a mention in a comment.
			if (Regex.IsMatch(text, @"(?m)^\s*#include\s+""[^""]*(standard_material_body|terrain_splat_body)\.gdshaderinc"""))
			{
				yield return Path.GetRelativePath(root, file).Replace('\\', '/');
			}
		}
	}

	/// <summary>ShaderCheck compiles every shader that includes the two bodies, so one cannot break unseen.</summary>
	[TestCase]
	public void ShaderCheckListsEveryShaderThatIncludesTheBodies()
	{
		string check = RepoSourceHelper.ReadGodotFile("src/tools/ShaderCheck.cs");
		var covered = new HashSet<string>(StringComparer.Ordinal)
		{
			Engine_ShaderFamily.StandardCulledPath, Engine_ShaderFamily.StandardCutoutCulledPath,
			Engine_ShaderFamily.StandardTranslucentPath, Engine_ShaderFamily.StandardTranslucentCulledPath,
			Engine_ShaderFamily.StandardWindPath, Engine_ShaderFamily.StandardTreePath, Engine_ShaderFamily.StandardTreeMotionPath,
		};
		foreach (string shader in IncludingShaders())
		{
			string res = "res://" + shader;
			AssertThat(check.Contains("\"" + res + "\"", StringComparison.Ordinal) || (covered.Contains(res) && Regex.IsMatch(check, @"Engine_ShaderFamily\." + Regex.Escape(FamilyName(res)) + @"\b")))
				.OverrideFailureMessage($"{res} is not in ShaderCheck").IsTrue();
		}
	}

	private static string FamilyName(string res) => res switch
	{
		Engine_ShaderFamily.StandardCulledPath => nameof(Engine_ShaderFamily.StandardCulledPath),
		Engine_ShaderFamily.StandardCutoutCulledPath => nameof(Engine_ShaderFamily.StandardCutoutCulledPath),
		Engine_ShaderFamily.StandardTranslucentPath => nameof(Engine_ShaderFamily.StandardTranslucentPath),
		Engine_ShaderFamily.StandardTranslucentCulledPath => nameof(Engine_ShaderFamily.StandardTranslucentCulledPath),
		Engine_ShaderFamily.StandardWindPath => nameof(Engine_ShaderFamily.StandardWindPath),
		Engine_ShaderFamily.StandardTreePath => nameof(Engine_ShaderFamily.StandardTreePath),
		Engine_ShaderFamily.StandardTreeMotionPath => nameof(Engine_ShaderFamily.StandardTreeMotionPath),
		_ => "NotAFamily",
	};

	/// <summary>The shader's text with every <c>#include</c> replaced by its file, nested includes too.</summary>
	private static string Expand(string code) =>
		Regex.Replace(code, "#include \"res://([^\"]+)\"", match => Expand(RepoSourceHelper.ReadGodotFile(match.Groups[1].Value)));

	/// <summary>
	/// A FRONT-END PARSE of each shader that includes either body, nothing more: the includes are pasted in
	/// and the text is handed to Godot's shader compiler, which parses it headless. A failed parse still
	/// returns a Shader, but with no uniforms registered, so a count of zero is a failure. It does not
	/// check global parameters (a global missing from the project still parses; see
	/// <see cref="EveryGlobalTheBodiesDeclareIsInTheProject"/>), the lite or specialised builds, or the
	/// GPU compile; <c>res://debug/shader_check.tscn</c> does those.
	/// </summary>
	[TestCase, RequireGodotRuntime]
	public void EveryShaderThatIncludesTheBodiesParses()
	{
		var failed = new List<string>();
		int count = 0;
		foreach (string shader in IncludingShaders())
		{
			count++;
			using var compiled = new Shader { Code = Expand(RepoSourceHelper.ReadGodotFile(shader)) };
			if (compiled.GetShaderUniformList().Count == 0)
			{
				failed.Add(shader);
			}
		}

		AssertThat(count).IsGreaterEqual(9);
		AssertThat(failed.Count).OverrideFailureMessage("did not parse: " + string.Join(", ", failed)).IsEqual(0);
	}

	/// <summary>
	/// Every <c>global uniform</c> the two bodies declare is declared in project.godot's [shader_globals]
	/// with the same type, since a global the project does not know is a compile error in the game.
	/// </summary>
	[TestCase]
	public void EveryGlobalTheBodiesDeclareIsInTheProject()
	{
		string project = RepoSourceHelper.ReadGodotFile("project.godot");
		int start = project.IndexOf("[shader_globals]", StringComparison.Ordinal);
		AssertThat(start).IsGreater(-1);
		int end = project.IndexOf("\n[", start + 1, StringComparison.Ordinal);
		string section = end < 0 ? project[start..] : project[start..end];
		var declared = Regex.Matches(section, @"(?m)^(\w+)=\{\s*""type"": ""(\w+)""")
			.ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);

		int seen = 0;
		foreach (string path in new[] { MaterialBody, TerrainBody })
		{
			string code = RepoSourceHelper.ReadGodotFile(path);
			foreach (Match use in Regex.Matches(code, @"(?m)^\s*global uniform\s+(?:\w+\s+)?(\w+)\s+(\w+)\s*(?:\[[^\]]*\])?\s*(?:=[^;]*)?;"))
			{
				seen++;
				string type = use.Groups[1].Value;
				string name = use.Groups[2].Value;
				AssertThat(declared.ContainsKey(name)).OverrideFailureMessage($"{path}: {name} is not in [shader_globals]").IsTrue();
				AssertThat(declared[name]).OverrideFailureMessage($"{path}: {name}").IsEqual(type);
			}
		}

		AssertThat(seen).IsGreater(3);
	}
}
