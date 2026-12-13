namespace Refii.Tests.Material;

using System;
using System.Linq;
using GdUnit4;
using Refii.Hero;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// Skin Scattering: which diffuse paths count as skin, that the setting is registered and off by
/// default, that off leaves a material exactly as it was, and that the shader gate is the only
/// thing standing between a surface and the effect.
/// </summary>
[TestSuite]
public class SkinSurfacesTests
{
    private const string HeroFolder = "art/characters/heros/unclothed male/pictures/_sharedtextures/";
    private const string HeroFemaleFolder = "art/characters/heros/unclothed female/pictures/_sharedtextures/";

    [TestCase]
    public void TheHeroFaceTorsoAndLegsSheetsAreSkin()
    {
        foreach (string part in new[] { "face", "torso", "legs" })
        {
            AssertThat(Engine_SkinSurfaces.IsSkin(HeroFolder + "mhero_" + part + "_01.tex")).OverrideFailureMessage(part).IsTrue();
            AssertThat(Engine_SkinSurfaces.IsSkin(HeroFemaleFolder + "fhero_" + part + "_02.tex")).OverrideFailureMessage(part).IsTrue();
        }
    }

    [TestCase]
    public void CaseAndSlashDirectionDoNotMatter()
    {
        AssertThat(Engine_SkinSurfaces.IsSkin("ART/Characters/Heros/Unclothed Male/Pictures/_SharedTextures/MHero_Face_01.TEX")).IsTrue();
        AssertThat(Engine_SkinSurfaces.IsSkin(@"art\characters\heros\unclothed female\pictures\_sharedtextures\fhero_torso_02.tex")).IsTrue();
        AssertThat(Engine_SkinSurfaces.IsSkin(@"Art\Characters\Heros\Unclothed Male/pictures\_sharedtextures/mhero_legs_01.tex")).IsTrue();
        // The tan slider's old rule, kept: under the folder, the last path part names the sheet.
        AssertThat(Engine_SkinSurfaces.IsSkin(HeroFolder + "sub/mhero_face_01.tex")).IsTrue();
    }

    [TestCase]
    public void ClothingPropsAndNearMissesAreNotSkin()
    {
        string[] notSkin =
        {
            "art/characters/heros/clothing/pictures/mhero_face_01.tex",
            "Art/Characters/Heros/Clothing/Pictures/Coat_01.tex",
            HeroFolder + "mhero_face_01_pale_01.tex",
            HeroFolder + "mhero_hands_01.tex",
            HeroFolder + "fhero_face_02.tex",
            HeroFemaleFolder + "mhero_face_01.tex",
            HeroFolder + "mhero_face_02.tex",
            "art/props/barrel_01.tex",
            "art/characters/ch_somebody_head_01/head.tex",
        };
        foreach (string path in notSkin)
        {
            AssertThat(Engine_SkinSurfaces.IsSkin(path)).OverrideFailureMessage(path).IsFalse();
        }

        AssertThat(Engine_SkinSurfaces.IsSkin(null)).IsFalse();
        AssertThat(Engine_SkinSurfaces.IsSkin(string.Empty)).IsFalse();
    }

    [TestCase]
    public void TheSkinSliderAndTheClassifierShareTheHeroList()
    {
        // The slider repaints exactly the sheets the classifier names: nothing is listed twice.
        string source = RepoSourceHelper.ReadGodotFile("src/Engine/hero/texture/Engine_HeroTextureMorph.cs");
        AssertThat(source.Contains("mhero_", StringComparison.Ordinal)).IsFalse();
        AssertThat(source.Contains("Engine_SkinSurfaces.TryHeroSheet", StringComparison.Ordinal)).IsTrue();
    }

    [TestCase]
    public void AnNpcRuleSlotsInAsDataAndOnlyMatchesWhatItNames()
    {
        var rules = new[] { new Engine_SkinSurfaces.SkinRule("art/characters/", "_head_", ".tex") };
        AssertThat(Engine_SkinSurfaces.IsSkin("Art\\Characters\\Pictures\\CH_Bob_Head_01\\face.tex", rules)).IsTrue();
        AssertThat(Engine_SkinSurfaces.IsSkin("Art\\Characters\\Pictures\\CH_Bob_Head_01.tex", rules)).IsTrue();
        AssertThat(Engine_SkinSurfaces.IsSkin("art/characters/pictures/ch_bob_head_01.tex", rules)).IsTrue();
        AssertThat(Engine_SkinSurfaces.IsSkin("art/props/ch_bob_head_01.tex", rules)).IsFalse();
        AssertThat(Engine_SkinSurfaces.IsSkin("art/characters/pictures/ch_bob_body_01.tex", rules)).IsFalse();
        AssertThat(Engine_SkinSurfaces.IsSkin("art/characters/pictures/ch_bob_head_01.tga", rules)).IsFalse();
        // The hero still matches beside a rule list.
        AssertThat(Engine_SkinSurfaces.IsSkin(HeroFolder + "mhero_face_01.tex", rules)).IsTrue();
        // No NPC pattern is shipped until a survey names one.
        AssertThat(Engine_SkinSurfaces.Rules.Length).IsEqual(0);
    }

    [TestCase]
    public void OffLeavesTheMaterialUntouched()
    {
        string hero = HeroFolder + "mhero_face_01.tex";
        AssertThat(Engine_SkinSurfaces.ParameterFor(false, true, hero)).IsEqual(0f);
        AssertThat(Engine_SkinSurfaces.KeyPart(false, true, hero)).IsEqual(string.Empty);
        // On: skin gets it, anything else does not.
        AssertThat(Engine_SkinSurfaces.ParameterFor(true, true, hero)).IsEqual(1f);
        AssertThat(Engine_SkinSurfaces.KeyPart(true, true, hero)).IsEqual("s");
        AssertThat(Engine_SkinSurfaces.ParameterFor(true, true, "art/props/barrel_01.tex")).IsEqual(0f);
        AssertThat(Engine_SkinSurfaces.KeyPart(true, true, "art/props/barrel_01.tex")).IsEqual(string.Empty);
        // The mobile lite builds compile the effect out, so no parameter is written for them.
        AssertThat(Engine_SkinSurfaces.ParameterFor(true, false, hero)).IsEqual(0f);
    }

    [TestCase]
    public void TheLiteBuildsAndTheMobileRendererHaveNoSkin()
    {
        AssertThat(Engine_SkinSurfaces.ShaderHasSkin(false, false)).IsTrue();
        AssertThat(Engine_SkinSurfaces.ShaderHasSkin(true, false)).IsFalse();
        AssertThat(Engine_SkinSurfaces.ShaderHasSkin(false, true)).IsFalse();
        AssertThat(Engine_SkinSurfaces.ShaderHasSkin(true, true)).IsFalse();
        AssertThat(Engine_SkinSurfaces.ParameterFor(true, Engine_SkinSurfaces.ShaderHasSkin(false, true), HeroFolder + "mhero_face_01.tex")).IsEqual(0f);
    }

    [TestCase]
    public void TheSharedMaterialKeyIsUnchangedOffAndDiffersOn()
    {
        var info = new Refii.Models.MdlInfo();
        var skinMaterial = new Refii.Models.MdlMaterial { Diffuse = HeroFolder + "mhero_face_01.tex" };
        string before = Refii.Models.Engine_MdlMaterial.BuildSharedKey(skinMaterial, info, false);
        string off = Refii.Models.Engine_MdlMaterial.BuildSharedKey(skinMaterial, info, false, skin: false);
        string on = Refii.Models.Engine_MdlMaterial.BuildSharedKey(skinMaterial, info, false, skin: true);
        AssertThat(off).IsEqual(before);
        AssertThat(on).IsNotEqual(off);
        AssertThat(on.Length).IsEqual(off.Length + 1);
    }

    [TestCase]
    public void TheMaterialBuilderSetsTheParameterOnlyThroughTheOffGate()
    {
        string source = RepoSourceHelper.ReadGodotFile("src/Engine/material/Engine_MdlMaterial.cs");
        AssertThat(source.Contains("Engine_SkinSurfaces.ParameterFor(", StringComparison.Ordinal)).IsTrue();
        AssertThat(source.Contains("float skin = SkinFor(material);", StringComparison.Ordinal)).IsTrue();
        AssertThat(source.Contains("SetShaderParameter(\"skin_scatter\"", StringComparison.Ordinal)).IsFalse();
        AssertThat(source.Contains("SetShaderParameter(Refii.Hero.Engine_SkinSurfaces.ShaderParameter", StringComparison.Ordinal)).IsTrue();
    }

    [TestCase]
    public void TheShaderDefaultsToNoSkinAndIsGatedByTheModernLookAndTheLiteBuild()
    {
        string body = RepoSourceHelper.ReadGodotFile("src/Engine/material/standard_material_body.gdshaderinc");
        AssertThat(body.Contains("uniform float skin_scatter : hint_range(0.0, 1.0) = 0.0;", StringComparison.Ordinal)).IsTrue();
        AssertThat(body.Contains("float skin = FABLE_UNIFIED > 0.5 ? skin_scatter : 0.0;", StringComparison.Ordinal)).IsTrue();
        // With no skin the wrapped dot is the plain one.
        AssertThat(body.Contains("skin > 0.0 ? max(ndotl, (ndotl + SKIN_WRAP) / (1.0 + SKIN_WRAP)) : ndotl;", StringComparison.Ordinal)).IsTrue();

        // The uniform sits inside an open "#ifndef FABLE_LITE" block: walk the preprocessor lines up to it.
        int uniform = body.IndexOf("uniform float skin_scatter", StringComparison.Ordinal);
        var open = new System.Collections.Generic.Stack<string>();
        foreach (string raw in body[..uniform].Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("#ifndef ", StringComparison.Ordinal) || line.StartsWith("#ifdef ", StringComparison.Ordinal) || line.StartsWith("#if ", StringComparison.Ordinal))
            {
                open.Push(line);
            }
            else if (line.StartsWith("#endif", StringComparison.Ordinal) && open.Count > 0)
            {
                open.Pop();
            }
        }

        AssertThat(open.Contains("#ifndef FABLE_LITE")).OverrideFailureMessage("skin_scatter is outside #ifndef FABLE_LITE").IsTrue();
        AssertThat(Engine_SkinSurfaces.ShaderParameter).IsEqual("skin_scatter");
    }

    [TestCase]
    public void TheSettingIsRegisteredOffByDefaultAndAppliesAtTheNextLevelLoad()
    {
        AssertThat(Engine_SkinSurfaces.Key).IsEqual("skin_scattering");
        AssertThat(RuntimeCVarSet.TryGet(Engine_SkinSurfaces.Key, out RuntimeCVarDefinition? definition)).IsTrue();
        AssertThat(definition!.Type).IsEqual(RuntimeCVarType.Bool);
        AssertThat(definition.DefaultValue).IsEqual("false");
        AssertThat(definition.ApplyTiming).IsEqual(SettingApplyTiming.NextLevelLoad);
        AssertThat(definition.Description.Contains("Classic", StringComparison.Ordinal)).IsTrue();
        AssertThat(definition.Description.Contains("Ultra Low", StringComparison.Ordinal)).IsTrue();
        AssertThat(definition.Description.Contains("negligible", StringComparison.Ordinal)).IsTrue();
        AssertThat(SettingMetadata.CostOf(Engine_SkinSurfaces.Key).HasValue).IsTrue();

        SettingPresentation presentation = SettingMetadata.Classify(definition);
        AssertThat(presentation.Tab).IsEqual(SettingsTab.Graphics);
        AssertThat(presentation.Tier).IsEqual(SettingTier.Essential);
        AssertThat(presentation.Label).IsEqual("Skin Scattering");
    }

    [TestCase]
    public void TheInGameGraphicsPageHasTheRowInAllThirteenLanguages()
    {
        AssertThat(Refii.Ui.Engine_UiGraphicsOptions.PageRows().Any(row => row.Key == Engine_SkinSurfaces.Key)).IsTrue();
        foreach (string key in new[] { "REFII_SET_SKIN_SCATTERING", "REFII_SET_SKIN_SCATTERING_DESC" })
        {
            string source = RepoSourceHelper.ReadGodotFile("src/Engine/text/Engine_OwnWords.Skin.cs");
            AssertThat(source.Contains("\"" + key + "\"", StringComparison.Ordinal)).IsTrue();
        }

        AssertThat(RepoSourceHelper.ReadGodotFile("src/Engine/text/Engine_OwnWords.cs")
            .Contains("WithSkinWords(", StringComparison.Ordinal)).IsTrue();
    }

    [TestCase]
    public void AskingForSkinAllocatesNothing()
    {
        string hero = HeroFolder + "mhero_face_01.tex";
        string other = "Art\\Props\\Barrel_01.tex";
        bool sink = false;
        for (int i = 0; i < 100; i++)
        {
            sink ^= Engine_SkinSurfaces.IsSkin(hero) ^ Engine_SkinSurfaces.IsSkin(other);
        }

        GC.Collect(0, GCCollectionMode.Forced, true);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            sink ^= Engine_SkinSurfaces.IsSkin(hero) ^ Engine_SkinSurfaces.IsSkin(other);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        AssertThat(allocated).OverrideFailureMessage($"allocated {allocated} bytes {sink}").IsEqual(0L);
    }
}
