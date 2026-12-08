using System.Collections.Generic;
using System.IO;
using System.Text;
using GdUnit4;
using Refii.Game;
using static GdUnit4.Assertions;

namespace Refii.Tests.Game;

/// <summary>
/// The elevated relay's request file lives in the user's own data folder, written before the
/// permission prompt and read after it. The relay's command line carries the file's SHA-256, fixed
/// once Windows elevates it, and a file that does not match — one swapped in while the prompt was up
/// — is refused.
/// </summary>
[TestSuite]
public class ElevatedRelayRequestTests
{
	private static readonly byte[] Written =
		Encoding.UTF8.GetBytes("{\"WorkingDirectory\":\"C:\\\\Games\",\"Arguments\":[],\"Environment\":{}}");

	[TestCase]
	public void TheRelayArgumentsCarryTheFileAndItsHash()
	{
		(string? file, string? hash) = GameElevatedLaunch.ParseRelayArguments(
			new[] { "--headless", "--refii-elevated-relay", "/tmp/req.json", "abc123" });
		AssertThat(file).IsEqual("/tmp/req.json");
		AssertThat(hash).IsEqual("abc123");

		(file, hash) = GameElevatedLaunch.ParseRelayArguments(new[] { "--refii-elevated-relay", "/tmp/req.json" });
		AssertThat(file).IsEqual("/tmp/req.json");
		AssertThat(hash).IsNull();

		(file, hash) = GameElevatedLaunch.ParseRelayArguments(new[] { "--headless" });
		AssertThat(file).IsNull();
		AssertThat(hash).IsNull();
	}

	[TestCase]
	public void TheFileTheLauncherWroteIsAccepted()
	{
		string hash = GameElevatedLaunch.HashOf(Written);
		AssertThat(hash.Length).IsEqual(64);
		AssertThat(GameElevatedLaunch.RequestMatches(Written, hash)).IsTrue();
		AssertThat(GameElevatedLaunch.RequestMatches(Written, hash.ToUpperInvariant())).IsTrue();
	}

	[TestCase]
	public void AFileSwappedWhileThePromptWasUpIsRefused()
	{
		string hash = GameElevatedLaunch.HashOf(Written);
		byte[] swapped = Encoding.UTF8.GetBytes(
			"{\"WorkingDirectory\":\"C:\\\\Users\\\\x\",\"Arguments\":[\"--evil\"],\"Environment\":{}}");

		AssertThat(GameElevatedLaunch.RequestMatches(swapped, hash)).IsFalse();
	}

	[TestCase]
	public void ARelayStartedWithoutAHashRefusesEveryFile()
	{
		AssertThat(GameElevatedLaunch.RequestMatches(Written, null)).IsFalse();
		AssertThat(GameElevatedLaunch.RequestMatches(Written, string.Empty)).IsFalse();
	}
	private static readonly (string Key, string Module)[] Titles = { ("fable2", "fable2.dll"), ("fable3", "fable3.dll") };

	private static readonly string Root = Path.Combine(Path.GetTempPath(), "refii-relay-tests");

	private static readonly string OwnFile = Path.Combine(Root, "user", GameElevatedLaunch.RequestFileName);

	private static readonly string[] Logs = { Path.Combine(Root, "logs", "Fable2", "godot.log") };

	[TestCase]
	public void TheRelayAcceptsOnlyThisUsersOwnRequestFile()
	{
		AssertThat(GameElevatedLaunch.IsOwnRequestFile(OwnFile, OwnFile, ignoreCase: false)).IsTrue();
		AssertThat(GameElevatedLaunch.IsOwnRequestFile(
			Path.Combine(Root, "user", "..", "user", GameElevatedLaunch.RequestFileName), OwnFile, false)).IsTrue();

		// A protected path, a sibling, and nothing at all are refused: never read, never deleted.
		AssertThat(GameElevatedLaunch.IsOwnRequestFile(Path.Combine(Root, "Windows", "System32", "drivers", "x.sys"), OwnFile, false)).IsFalse();
		AssertThat(GameElevatedLaunch.IsOwnRequestFile(Path.Combine(Root, "user", "other.json"), OwnFile, false)).IsFalse();
		AssertThat(GameElevatedLaunch.IsOwnRequestFile(null, OwnFile, false)).IsFalse();
		AssertThat(GameElevatedLaunch.IsOwnRequestFile(string.Empty, OwnFile, false)).IsFalse();

		// Case folds only where the file system does.
		AssertThat(GameElevatedLaunch.IsOwnRequestFile(OwnFile.ToUpperInvariant(), OwnFile, ignoreCase: true)).IsTrue();
		AssertThat(GameElevatedLaunch.IsOwnRequestFile(OwnFile.ToUpperInvariant(), OwnFile, ignoreCase: false)).IsFalse();
	}

	[TestCase]
	public void TheLaunchersOwnArgumentsPass()
	{
		var arguments = new List<string>
		{
			"--log-file", Logs[0], "--render-thread", "separate", "--rendering-driver", "d3d12", "--gpu-profile",
		};
		List<string>? kept = GameElevatedLaunch.SanitizeArguments(arguments, null, Logs, false, out string reason);
		AssertThat(kept).IsNotNull();
		AssertThat(reason).IsEmpty();
		AssertThat(kept!).ContainsExactly(arguments);
	}

	[TestCase]
	public void InjectedGodotFlagsAreRefused()
	{
		string project = Path.Combine(Root, "project");
		foreach (string[] injected in new[]
		{
			new[] { "--script", "evil.gd" },
			new[] { "--main-pack", "evil.pck" },
			new[] { "--log-file", Path.Combine(Root, "Windows", "System32", "evil.dll") },
			new[] { "--rendering-driver", "opengl3" },
			new[] { "--path", Path.Combine(Root, "elsewhere") },
			new[] { "--headless" },
			new[] { "--rendering-driver" },
		})
		{
			List<string>? kept = GameElevatedLaunch.SanitizeArguments(injected, project, Logs, false, out string reason);
			AssertThat(kept).IsNull();
			AssertThat(reason).IsNotEmpty();
		}

		AssertThat(GameElevatedLaunch.SanitizeArguments(new[] { "--path", project }, project, Logs, false, out _)).IsNotNull();
		AssertThat(GameElevatedLaunch.SanitizeArguments(new[] { "--path", project }, null, Logs, false, out _)).IsNull();
	}

	[TestCase]
	public void TheChildsOwnEnvironmentPasses()
	{
		var environment = new Dictionary<string, string>
		{
			["REFII_GAME_CHILD"] = "1",
			["REFII_TITLE"] = "fable2",
			["REFII_PAYLOAD_MODULE"] = "fable2.dll",
			["REFII_SEPARATE_RENDER_THREAD"] = "1",
			["DOTNET_GCgen0size"] = "0x2000000",
			["DOTNET_gcServer"] = "1",
			["DOTNET_GCHeapCount"] = "4",
			["REFII_TICK_WAIT_SLEEP_US"] = "250",
		};
		Dictionary<string, string>? kept = GameElevatedLaunch.SanitizeEnvironment(environment, Titles, true, out string reason);
		AssertThat(kept).IsNotNull();
		AssertThat(reason).IsEmpty();
		AssertThat(kept!.Count).IsEqual(environment.Count);
	}

	[TestCase]
	public void InjectedEnvironmentIsRefused()
	{
		foreach ((string key, string value) in new[]
		{
			("DOTNET_STARTUP_HOOKS", @"C:\Users\x\hook.dll"),
			("CORECLR_PROFILER_PATH", @"C:\Users\x\p.dll"),
			("VK_ADD_LAYER_PATH", @"C:\Users\x"),
			("PATH", @"C:\Users\x"),
			("Path", @"C:\Users\x"),
			("REFII_RENDERDOC_LIB", @"C:\Users\x\renderdoc.dll"),
			("REFII_TICK_WAIT_SLEEP_US", @"..\evil"),
			("REFII_PAYLOAD_MODULE", "evil.dll"),
		})
		{
			var environment = new Dictionary<string, string> { [key] = value };
			AssertThat(GameElevatedLaunch.SanitizeEnvironment(environment, Titles, true, out string reason)).IsNull();
			AssertThat(reason).IsNotEmpty();
		}
	}

	[TestCase]
	public void PathAndPATHAreOneKeyOnWindows()
	{
		// Case-different duplicates of an allowed key are one variable on Windows: refused, not merged.
		var environment = new Dictionary<string, string> { ["REFII_GAME_CHILD"] = "1", ["refii_game_child"] = "0" };
		AssertThat(GameElevatedLaunch.SanitizeEnvironment(environment, Titles, ignoreCase: true, out _)).IsNull();
	}
}
