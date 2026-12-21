namespace Refii.Tests.Core;

using System;
using System.Text.RegularExpressions;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Configure-order facts of the native build and the project settings, read from the source tree
/// so a regression fails here instead of on the next fresh clone.
/// </summary>
[TestSuite]
public class BuildHygieneTests
{
	private static int IndexOf(string text, string pattern)
	{
		Match match = Regex.Match(text, pattern, RegexOptions.Multiline);
		return match.Success ? match.Index : -1;
	}

	/// <summary>
	/// REFII_TOOL_OUTPUT_DIR is read by src/extractor, Fable2/src/lua and src/shader. Set after
	/// them, it is empty on a fresh configure and every tool (refii-luac32 among them) lands in its
	/// own source subdirectory, which the Lua tests cannot find.
	/// </summary>
	[TestCase]
	public void ToolOutputDirectoryIsSetBeforeAnyToolSubdirectory()
	{
		string cmake = RepoSourceHelper.ReadRepoFile("CMakeLists.txt");
		int set = IndexOf(cmake, @"^set\(REFII_TOOL_OUTPUT_DIR\b");
		int option = IndexOf(cmake, @"^option\(REFII_BUILD_TOOLS\b");
		AssertThat(set).IsGreater(-1);
		AssertThat(option).IsGreater(-1);
		foreach (string dir in new[] { "src/extractor", "Fable2/src/lua", "src/shader" })
		{
			int add = IndexOf(cmake, @"^\s*add_subdirectory\(" + Regex.Escape(dir) + @"\)");
			AssertThat(add).IsGreater(-1);
			AssertThat(set).IsLess(add);
			AssertThat(option).IsLess(add);
		}
	}

	/// <summary>
	/// The game ends through TerminateProcess / _exit (GameExit.EndChildProcess), so Godot's
	/// exit-time pipeline-cache save never runs: only the chunked saves persist anything, and the
	/// desktop chunk must be small enough that a session's tail is not lost.
	/// </summary>
	[TestCase]
	public void DesktopPipelineCacheSavesInSmallChunks()
	{
		string project = RepoSourceHelper.ReadRepoFile("Godot/project.godot");
		Match match = Regex.Match(project,
			@"^rendering_device/pipeline_cache/save_chunk_size_mb=([0-9.]+)\s*$", RegexOptions.Multiline);
		AssertThat(match.Success).IsTrue();
		double mb = double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
		AssertThat(mb).IsLessEqual(0.5);
	}

	/// <summary>
	/// The player's machine builds the payload from the STAGED hook sources only, and a header is staged only
	/// when it is listed among its target's sources (cmake/refii_stage_hook_sources.cmake). A hook that
	/// includes a sibling header by its bare name, with the header left out of the list, compiles in the dev
	/// tree and fails every release build at the staged-include check.
	/// </summary>
	[TestCase]
	public void EveryHookHeaderIncludedByNameIsListedForStaging()
	{
		var missing = new System.Collections.Generic.List<string>();
		foreach ((string dir, string list) in new[]
		{
			("Fable2/src/vfs/src/hooks", "Fable2/src/vfs/CMakeLists.txt"),
			("Fable2/src/hooks/src", "Fable2/src/hooks/CMakeLists.txt"),
		})
		{
			string cmake = RepoSourceHelper.ReadRepoFile(list);
			string root = System.IO.Path.Combine(RepoSourceHelper.RepoRoot, dir);
			foreach (string file in System.IO.Directory.EnumerateFiles(root))
			{
				if (!Regex.IsMatch(file, @"\.(cpp|c|h)$"))
				{
					continue;
				}

				foreach (Match include in Regex.Matches(System.IO.File.ReadAllText(file), "^\\s*#\\s*include\\s+\"([^\"/]+)\"", RegexOptions.Multiline))
				{
					string name = include.Groups[1].Value;
					if (System.IO.File.Exists(System.IO.Path.Combine(root, name)) && !cmake.Contains("/" + name, StringComparison.Ordinal))
					{
						missing.Add($"{dir}/{System.IO.Path.GetFileName(file)}: {name}");
					}
				}
			}
		}

		AssertThat(missing.Count).OverrideFailureMessage("hook headers not listed for staging: " + string.Join(", ", missing)).IsEqual(0);
	}
}
