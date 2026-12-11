namespace Refii.Tests.Core;

using System;
using System.IO;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;

/// <summary>
/// Finding the Godot project directory from the test host: the test project has its own project.godot,
/// so the game project (project.godot beside refii-launcher.csproj) wins over the nearest project.godot.
/// </summary>
[TestSuite]
public class NativeLibrariesProjectDirectoryTests
{
	private static string MakeRoot()
	{
		string root = Path.Combine(Path.GetTempPath(), "refii-projdir-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		return root;
	}

	[TestCase]
	public void TheGameProjectBeatsANearerProjectGodot()
	{
		string root = MakeRoot();
		try
		{
			string game = Path.Combine(root, "game");
			string sub = Path.Combine(game, "tests", "Sub");
			Directory.CreateDirectory(Path.Combine(sub, "bin", "Debug"));
			File.WriteAllText(Path.Combine(game, "project.godot"), "");
			File.WriteAllText(Path.Combine(game, "refii-launcher.csproj"), "");
			File.WriteAllText(Path.Combine(sub, "project.godot"), "");

			AssertThat(Engine_NativeLibraries.FindProjectDirectory(Path.Combine(sub, "bin", "Debug"))).IsEqual(game);
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}

	[TestCase]
	public void WithNoGameProjectTheNearestProjectGodotIsUsed()
	{
		string root = MakeRoot();
		try
		{
			string outer = Path.Combine(root, "outer");
			string inner = Path.Combine(outer, "inner");
			string deep = Path.Combine(inner, "bin");
			Directory.CreateDirectory(deep);
			File.WriteAllText(Path.Combine(outer, "project.godot"), "");
			File.WriteAllText(Path.Combine(inner, "project.godot"), "");

			AssertThat(Engine_NativeLibraries.FindProjectDirectory(deep)).IsEqual(inner);
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}

	[TestCase]
	public void ANullStartFindsNothing()
	{
		AssertThat(Engine_NativeLibraries.FindProjectDirectory(null)).IsNull();
	}

	[TestCase]
	public void TheRealTestHostFindsTheGameProject()
	{
		string? found = Engine_NativeLibraries.FindProjectDirectory(AppContext.BaseDirectory);

		AssertThat(found).IsNotNull();
		AssertThat(File.Exists(Path.Combine(found!, "refii-launcher.csproj"))).IsTrue();
	}
}
