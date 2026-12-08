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
}
