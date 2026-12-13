namespace Refii.Tests;

using System;
using System.Linq;
using GdUnit4;
using Refii.Entities;
using Refii.Models;
using static GdUnit4.Assertions;
using Survey = Refii.Models.Engine_CharacterTextureSurvey;

/// <summary>The character texture survey's pure parts: the character test, the TSV rows, the order, the tally and the header.</summary>
[TestSuite]
public sealed class CharacterTextureSurveyTests
{
	private static Survey.Row RowOf(string model, string diffuse, string mesh = "m") =>
		new(model, mesh, 0, 20, true, false, diffuse, "n", "s", "", "", "env", "");

	private static MdlInfo Info(int bones, bool skinned, params (string Mesh, string Diffuse)[] meshes)
	{
		var info = new MdlInfo();
		for (int i = 0; i < bones; ++i)
		{
			info.Bones.Add(new MdlBone { Name = "b" + i });
		}

		foreach ((string name, string diffuse) in meshes)
		{
			var mesh = new MdlMesh { Name = name };
			mesh.Materials.Add(new MdlMaterial { Diffuse = diffuse });
			info.Meshes.Add(mesh);
		}

		if (skinned)
		{
			info.MeshBuffers.Add(new MdlMeshBuffer { MeshIndex = 0, IsEngineSkinned = true });
		}

		return info;
	}

	[TestCase]
	public void SkinnedModelOnAFullRigIsACharacter()
	{
		AssertThat(Survey.IsCharacter("art/props/x.mdl", Engine_CharacterCensus.CharacterBones, true, out bool pathOnly)).IsTrue();
		AssertThat(pathOnly).IsFalse();
	}

	[TestCase]
	public void SkinnedModelOnAShortRigOutsideTheFolderIsNot()
	{
		AssertThat(Survey.IsCharacter("art/props/x.mdl", Engine_CharacterCensus.CharacterBones - 1, true, out _)).IsFalse();
	}

	[TestCase]
	public void RigidModelWithManyBonesIsNot()
	{
		AssertThat(Survey.IsCharacter("art/props/x.mdl", 40, false, out _)).IsFalse();
	}

	[TestCase]
	public void CharacterFolderAdmitsAModelThatFailsTheBoneTestAnyCase()
	{
		AssertThat(Survey.IsCharacter("Art/Characters/Hero/Body.MDL", 2, false, out bool pathOnly)).IsTrue();
		AssertThat(pathOnly).IsTrue();
		AssertThat(Survey.IsCharacterPath("art\\characters\\a.mdl")).IsTrue();
		AssertThat(Survey.IsCharacterPath("art/charactersx/a.mdl")).IsFalse();
		AssertThat(Survey.IsCharacterPath("art/creatures/wolf/wolf.mdl")).IsTrue();
		AssertThat(Survey.IsCharacterPath("art/props/x.mdl")).IsFalse();
	}

	[TestCase]
	public void ClassifyReadsRowsAndMarksOnlySkinnedMeshes()
	{
		MdlInfo info = Info(Engine_CharacterCensus.CharacterBones, true, ("skin", "a.tex"), ("coat", "b.tex"));
		Survey.CharacterModel? model = Survey.Classify("art/x/y.mdl", info);
		AssertThat(model).IsNotNull();
		AssertThat(model!.Rows.Count).IsEqual(2);
		AssertThat(model.Rows[0].Skinned).IsTrue();
		AssertThat(model.Rows[1].Skinned).IsFalse();
		AssertThat(model.Rows[1].Mesh).IsEqual("coat");
		AssertThat(Survey.Classify("art/x/y.mdl", Info(3, false, ("m", "a.tex")))).IsNull();
		AssertThat(Survey.Classify("art/characters/y.mdl", Info(3, false, ("m", "a.tex")))!.ByPathOnly).IsTrue();
	}

	[TestCase]
	public void MeshWithNoMaterialsGetsAMarkedRowAndMaterialsCarryIndexAndEnvMap()
	{
		MdlInfo info = Info(Engine_CharacterCensus.CharacterBones, true, ("skin", "a.tex"));
		info.Meshes[0].Materials.Add(new MdlMaterial { Diffuse = "b.tex", EnvironmentMap = "cube" });
		info.Meshes.Add(new MdlMesh { Name = "fuzz", Fur = new float[17] });
		info.Meshes.Add(new MdlMesh { Name = "bare" });
		Survey.CharacterModel model = Survey.Classify("art/x/y.mdl", info)!;
		AssertThat(model.Rows.Count).IsEqual(4);
		AssertThat(model.Rows[1].MaterialIndex).IsEqual(1);
		AssertThat(model.Rows[1].EnvironmentMap).IsEqual("cube");
		AssertThat(model.Rows[2].Note).IsEqual("fur");
		AssertThat(model.Rows[3].Note).IsEqual("no materials");
		AssertThat(Survey.FormatRow(model.Rows[2]).Split('\t')[2]).IsEqual(string.Empty);
	}

	[TestCase]
	public void FailedBankNamesKeepTheFileNameAndNeverAFolder()
	{
		var names = Survey.FailedBankNames(new[]
		{
			@"C:\Users\Someone\Program Files\Fable2\game\data\a.bnk: bad header",
			"/home/someone/b.BNK (loose): nope", "no bank here",
		});
		AssertThat(names.ToArray()).IsEqual(new[] { "a.bnk", "b.BNK" });
	}

	[TestCase]
	public void HeaderStatesStubsAndMountFailures()
	{
		string report = Survey.BuildReport("t", new DateTime(2026, 12, 12), "game",
			new Survey.Counts(5, 2, 1, 3, 2, new[] { "a.bnk" }), Array.Empty<Survey.CharacterModel>());
		AssertThat(report).Contains("# stub models");
		AssertThat(report).Contains(": 3\n");
		AssertThat(report).Contains("# mount failures: 2");
		AssertThat(report).Contains("# failed bank files: a.bnk");
	}

	[TestCase]
	public void TabsAndNewlinesInANameCannotBreakARow()
	{
		string line = Survey.FormatRow(RowOf("a\tb.mdl", "x\ny\r.tex", "me\tsh"));
		AssertThat(line.Contains('\n')).IsFalse();
		AssertThat(line.Contains('\r')).IsFalse();
		AssertThat(line.Split('\t').Length).IsEqual(13);
	}

	[TestCase]
	public void DiffuseTallyCountsModelsNotRowsAndSortsByPath()
	{
		var models = new[]
		{
			new Survey.CharacterModel("m1", false, new[] { RowOf("m1", "b.tex"), RowOf("m1", "b.tex"), RowOf("m1", "a.tex") }),
			new Survey.CharacterModel("m2", false, new[] { RowOf("m2", "b.tex"), RowOf("m2", "") }),
		};
		var tally = Survey.TallyDiffuse(models);
		AssertThat(tally.Select(p => p.Key + "=" + p.Value).ToArray()).IsEqual(new[] { "a.tex=1", "b.tex=2" });
	}

	[TestCase]
	public void ReportIsSortedAndIdenticalWhateverTheInputOrder()
	{
		var a = new Survey.CharacterModel("art/a.mdl", false, new[] { RowOf("art/a.mdl", "a.tex") });
		var b = new Survey.CharacterModel("art/b.mdl", true, new[] { RowOf("art/b.mdl", "b.tex") });
		var counts = new Survey.Counts(5, 2, 1);
		string one = Survey.BuildReport("1.0", new DateTime(2026, 12, 12), "game", counts, new[] { a, b });
		string two = Survey.BuildReport("1.0", new DateTime(2026, 12, 12), "game", counts, new[] { b, a });
		AssertThat(two).IsEqual(one);
		AssertThat(one.IndexOf("art/a.mdl\t", StringComparison.Ordinal) < one.IndexOf("art/b.mdl\t", StringComparison.Ordinal)).IsTrue();
		AssertThat(one).Contains("# models surveyed: 5");
		AssertThat(one).Contains("# character models: 2");
		AssertThat(one).Contains("# unreadable models: 1");
	}

	[TestCase]
	public void HeaderNeverCarriesARootedPath()
	{
		string windows = Survey.BuildReport("1.0", new DateTime(2026, 12, 12), @"C:\Users\Someone\Games\Fable2\game", new Survey.Counts(0, 0, 0), Array.Empty<Survey.CharacterModel>());
		string unix = Survey.BuildReport("1.0", new DateTime(2026, 12, 12), "/home/someone/Fable2/game/", new Survey.Counts(0, 0, 0), Array.Empty<Survey.CharacterModel>());
		AssertThat(windows).Contains("# data root folder: game\n");
		AssertThat(windows.Contains("Someone")).IsFalse();
		AssertThat(unix).Contains("# data root folder: game\n");
		AssertThat(unix.Contains("someone")).IsFalse();
		AssertThat(Survey.FolderNameOnly(@"D:\")).IsEqual(string.Empty);
	}
}
