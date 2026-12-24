using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Refii.Models;
using static GdUnit4.Assertions;
using Finish = Refii.Models.Engine_SurfaceFinish.Finish;

namespace Refii.Tests.Material;

/// <summary>Which surfaces mirror under ray tracing, by the words in their names and by the player's own list.</summary>
[TestSuite]
public class SurfaceFinishTests
{
	private static readonly List<KeyValuePair<string, Finish>> NoList = new();

	/// <summary>A name's words decide, short ones only when they stand alone, and a name with two answers decides nothing.</summary>
	[TestCase("art/weapons/katana_steel_01.tex", Finish.Metal)]
	[TestCase(@"Art\Weapons\RustyIronSword_D.tex", Finish.Metal)]
	[TestCase("art/props/environment_prop.tex", Finish.ByHighlight)]
	[TestCase("art/props/setting_continue.tex", Finish.ByHighlight)]
	[TestCase("art/props/window_glass.tex", Finish.Polished)]
	[TestCase("art/props/marblefloor02.tex", Finish.Polished)]
	[TestCase("art/ironworks/villager_cloth.tex", Finish.Dull)]
	[TestCase("art/props/steel_cloth.tex", Finish.ByHighlight)]
	[TestCase("art/props/polished_steel.tex", Finish.Metal)]
	[TestCase("art/props/polished_steel_cloth.tex", Finish.ByHighlight)]
	[TestCase("art/props/wooden_table.tex", Finish.ByHighlight)]
	[TestCase("art/characters/heros/unclothed male/pictures/_sharedtextures/mhero_face_01.tex", Finish.Dull)]
	public void ANameSaysWhatASurfaceIs(string path, Finish expected) =>
		AssertThat(Engine_SurfaceFinish.Sort(path, false, NoList).Finish).IsEqual(expected);

	/// <summary>The player's list beats the name and a painted reflection, first line first; a painted reflection beats the name.</summary>
	[TestCase]
	public void ThePlayersListHasTheLastWord()
	{
		List<KeyValuePair<string, Finish>> list = Engine_SurfaceFinish.ParseList(new[]
		{
			"# my list", "", "katana_steel_01 = dull # too shiny", "*_floor_* = Polished", @"art\props\* = metal", "nonsense", "x = shiny", "= metal", "lamp = auto",
		});
		AssertThat(list.Count).IsEqual(4);
		AssertThat(Engine_SurfaceFinish.Sort("art/weapons/katana_steel_01.tex", true, list).Finish).IsEqual(Finish.Dull);
		AssertThat(Engine_SurfaceFinish.Sort("art/props/hall_floor_02.tex", false, list).Finish).IsEqual(Finish.Polished);
		AssertThat(Engine_SurfaceFinish.Sort(@"Art\Props\bucket.tex", false, list).Finish).IsEqual(Finish.Metal);
		AssertThat(Engine_SurfaceFinish.Sort("art/lamp.tex", false, list).Finish).IsEqual(Finish.ByHighlight);
		AssertThat(Engine_SurfaceFinish.Sort("art/a_cloth.tex", true, list).Finish).IsEqual(Finish.ByHighlight);
	}

	/// <summary>The report lists every surface once under its finish, metal first, with the reason and how to change it.</summary>
	[TestCase]
	public void TheReportSaysWhatWasDecidedAndWhy()
	{
		string text = Engine_SurfaceFinish.Report(new[] { "b_cloth.tex", "a_steel.tex", "plain.tex" }.Select(
			path => new KeyValuePair<string, (Finish, string)>(path, Engine_SurfaceFinish.Sort(path, false, NoList))), "refii.surfaces.txt");
		AssertThat(text).Contains("refii.surfaces.txt").Contains("a_steel.tex    \"steel\" in the name").Contains("Auto (1)");
		AssertThat(text.IndexOf("Metal (1)") < text.IndexOf("Dull (1)")).IsTrue();
		AssertThat(Engine_SurfaceFinish.Of("a_steel.tex", false)).IsEqual(Finish.ByHighlight); // no ray tracing in a stock engine
	}
}
