using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Godot;

namespace Refii.Game;

/// <summary>
/// The game as Administrator, for Tracy's advanced data on Windows.
/// </summary>
/// <remarks>
/// Sampling with call stacks and context switches come from Windows' kernel event tracing, which
/// only an elevated process may start. The launcher itself stays unelevated; Play asks first.
///
/// AN ELEVATED PROCESS DOES NOT INHERIT ITS PARENT'S ENVIRONMENT, and the game child is defined by
/// its environment: the child marker, the .NET GC budget, RenderDoc's layer. So elevation goes
/// through a relay — this executable, headless, started with `runas` and a file naming the real
/// launch. The relay is elevated; it starts the game child with the launcher's environment (the
/// child inherits the elevation), waits for it and exits with its code, so the launcher watches the
/// relay exactly as it would the game.
///
/// THE REQUEST FILE IS NOT TRUSTED ON ITS OWN. It sits in the user's own data folder, written before
/// the permission prompt and read after it, so any process running as the user could swap it in
/// between. The relay's command line is fixed once Windows elevates it, so it carries the SHA-256 of
/// the file as written; the relay refuses a file that does not match, and it always starts its own
/// executable rather than one the file names.
///
/// THE HASH IS NOT AUTHENTICATION. It is unkeyed and travels on a command line any unelevated
/// process can compose, so anything able to show the user a UAC prompt for this executable can
/// supply its own request and its matching hash. What keeps the elevated game from becoming that
/// process's tool is what the relay accepts, whatever the hash says:
/// <list type="bullet">
/// <item>the request file only at this user's own <c>user://elevated-launch.json</c>, never
/// through a reparse point, and deleted only once it is that file AND it matched
/// (<see cref="IsOwnRequestFile"/>): a relay pointed elsewhere neither reads nor deletes;</item>
/// <item>Godot flags only from a fixed set, each with a checked value (<see cref="SanitizeArguments"/>):
/// no <c>--script</c>, <c>--main-pack</c> or a log file outside the titles' own logs;</item>
/// <item>environment only from a fixed set of keys with plain values (<see cref="SanitizeEnvironment"/>),
/// never the launcher's whole environment: no <c>DOTNET_STARTUP_HOOKS</c>, profiler, Vulkan-layer or
/// RenderDoc library path, and no <c>PATH</c> — the relay builds that from its own;</item>
/// <item>the working directory is the executable's own folder, never one the file names.</item>
/// </list>
/// </remarks>
public static class GameElevatedLaunch
{
	private const string RelayArgument = "--refii-elevated-relay";

	/// <summary>ERROR_CANCELLED: the permission prompt was declined.</summary>
	private const int ErrorCancelled = 1223;

	private sealed record Request(
		string WorkingDirectory,
		List<string> Arguments,
		Dictionary<string, string> Environment);

	/// <summary>The request file's name in <c>user://</c>; the relay accepts no other.</summary>
	public const string RequestFileName = "elevated-launch.json";

	/// <summary>Godot flags the game child is started with that take no value.</summary>
	private static readonly HashSet<string> BareFlags = new(StringComparer.Ordinal)
	{
		"--gpu-profile", Refii.Core.Engine_Benchmark.CommandLineFlag, Refii.Core.Engine_BenchmarkComparison.CommandLineFlag,
	};

	/// <summary>Environment keys the launcher sets for the game child, and nothing else.</summary>
	public static readonly IReadOnlySet<string> AllowedEnvironmentKeys = new HashSet<string>(StringComparer.Ordinal)
	{
		"REFII_GAME_CHILD",
		Refii.Core.Engine_Title.EnvironmentVariable,
		Refii.Core.Engine_Title.PayloadEnvironmentVariable,
		Refii.Textures.Engine_TextureUpload.SeparateRenderThreadEnvironmentVariable,
		"REFII_YIELD_BACKOFF",
		"REFII_GUEST_SHORT_SLEEPS",
		"REFII_TICK_WAIT_SLEEP_US",
		"REFII_COMPLETION_PERIOD_MS",
		"REFII_REXNET_IDLE_WAIT_MS",
		"REFII_GUEST_WAIT_CHECK_MS",
		"DOTNET_GCgen0size",
		"DOTNET_gcServer",
		"DOTNET_GCHeapCount",
		"DOTNET_GCNoAffinitize",
		"DOTNET_GCGen0MaxBudget",
		"DOTNET_GCDynamicAdaptationMode",
	};

	/// <summary>A plain value: a number, a hex number or a flag word; never a path or a list.</summary>
	private static readonly System.Text.RegularExpressions.Regex PlainValue =
		new("^[A-Za-z0-9_.-]{0,64}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

	/// <summary>
	/// Whether <paramref name="file"/> is exactly <paramref name="expected"/> (this user's own request
	/// file), compared as full paths, case-insensitively where the file system is.
	/// </summary>
	public static bool IsOwnRequestFile(string? file, string expected, bool ignoreCase)
	{
		if (string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(expected))
		{
			return false;
		}

		try
		{
			string full = Path.GetFullPath(file);
			string own = Path.GetFullPath(expected);
			return string.Equals(full, own, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>Whether the file or the folder holding it is a reparse point (junction, symlink); true when unreadable.</summary>
	private static bool ThroughReparsePoint(string file)
	{
		try
		{
			string? folder = Path.GetDirectoryName(Path.GetFullPath(file));
			if (folder is null || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
			{
				return true;
			}

			return File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0;
		}
		catch (Exception)
		{
			return true;
		}
	}

	/// <summary>
	/// The request's Godot arguments if every one is a flag the launcher passes, with a value it would
	/// pass; null (and the reason) otherwise. <paramref name="projectPath"/> is the only <c>--path</c>
	/// accepted (null: none), <paramref name="logFiles"/> the only <c>--log-file</c> targets.
	/// </summary>
	public static List<string>? SanitizeArguments(
		IReadOnlyList<string>? arguments, string? projectPath, IReadOnlyCollection<string> logFiles,
		bool ignoreCase, out string reason)
	{
		reason = string.Empty;
		var kept = new List<string>();
		if (arguments is null)
		{
			return kept;
		}

		StringComparison paths = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
		for (int i = 0; i < arguments.Count; i++)
		{
			string flag = arguments[i] ?? string.Empty;
			if (BareFlags.Contains(flag))
			{
				kept.Add(flag);
				continue;
			}

			string? value = i + 1 < arguments.Count ? arguments[i + 1] : null;
			bool valid = flag switch
			{
				"--rendering-driver" => value is "d3d12" or "vulkan",
				"--render-thread" => value is "separate",
				"--log-file" => value is not null && logFiles.Any(log => SamePath(value, log, paths)),
				"--path" => value is not null && projectPath is not null && SamePath(value, projectPath, paths),
				_ => false,
			};
			if (!valid)
			{
				reason = value is null || !flag.StartsWith("--", StringComparison.Ordinal)
					? $"argument '{flag}' is not one the launcher passes"
					: $"argument '{flag} {value}' is not one the launcher passes";
				return null;
			}

			kept.Add(flag);
			kept.Add(value!);
			i++;
		}

		return kept;
	}

	private static bool SamePath(string a, string b, StringComparison comparison)
	{
		try
		{
			return string.Equals(
				Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
				Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), comparison);
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>
	/// The request's environment reduced to <see cref="AllowedEnvironmentKeys"/> with plain values, the
	/// title and its payload module a pair the titles name; null (and the reason) when anything else
	/// is asked for. Keys compare case-insensitively on Windows, where <c>Path</c> and <c>PATH</c> are one.
	/// </summary>
	public static Dictionary<string, string>? SanitizeEnvironment(
		IReadOnlyDictionary<string, string>? environment,
		IReadOnlyCollection<(string Key, string Module)> titles,
		bool ignoreCase, out string reason)
	{
		reason = string.Empty;
		StringComparer keys = ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
		var allowed = new HashSet<string>(AllowedEnvironmentKeys, keys);
		var kept = new Dictionary<string, string>(keys);
		if (environment is null)
		{
			return kept;
		}

		foreach ((string key, string value) in environment)
		{
			if (!allowed.Contains(key))
			{
				reason = $"environment variable '{key}' is not one the launcher sets";
				return null;
			}

			if (!PlainValue.IsMatch(value ?? string.Empty))
			{
				reason = $"environment variable '{key}' has a value the launcher does not set";
				return null;
			}

			if (kept.ContainsKey(key))
			{
				reason = $"environment variable '{key}' is named twice";
				return null;
			}

			kept[key] = value ?? string.Empty;
		}

		kept.TryGetValue(Refii.Core.Engine_Title.EnvironmentVariable, out string? title);
		kept.TryGetValue(Refii.Core.Engine_Title.PayloadEnvironmentVariable, out string? module);
		if (title is not null || module is not null)
		{
			bool known = titles.Any(t =>
				string.Equals(t.Key, title, StringComparison.OrdinalIgnoreCase) &&
				string.Equals(t.Module, module, StringComparison.OrdinalIgnoreCase));
			if (!known)
			{
				reason = $"title '{title}' with module '{module}' is not a title this build runs";
				return null;
			}
		}

		return kept;
	}

	/// <summary>
	/// Play has to ask: Windows, Tracy's advanced data wanted, and the launcher not already
	/// elevated (an elevated launcher's child is elevated anyway).
	/// </summary>
	public static bool Wanted(IReadOnlyDictionary<string, string> config) =>
		OperatingSystem.IsWindows()
		&& Refii.Core.Engine_RefiiConfig.Bool(config, "tracy", false)
		&& Refii.Core.Engine_RefiiConfig.Bool(config, "tracy_advanced", false)
		&& !IsAdministrator();

	/// <summary>True in the relay process: started by <see cref="Launch"/>, not by a player.</summary>
	public static bool IsRelay => RelayFile is not null;

	// Lazy: the command line is Godot's, and the type's other statics (the allowlists) must be
	// usable where no engine runs (the tests).
	private static readonly Lazy<(string? File, string? Hash)> RelayArguments =
		new(() => ParseRelayArguments(OS.GetCmdlineUserArgs()));

	private static (string? File, string? Hash) Relay => RelayArguments.Value;

	private static string? RelayFile => Relay.File;

	/// <summary>The relay's request file and the hash it must have, from the user arguments; nulls when absent.</summary>
	public static (string? File, string? Hash) ParseRelayArguments(string[] args)
	{
		int at = Array.IndexOf(args, RelayArgument);
		if (at < 0 || at + 1 >= args.Length)
		{
			return (null, null);
		}

		return (args[at + 1], at + 2 < args.Length ? args[at + 2] : null);
	}

	/// <summary>Lowercase hex SHA-256 of the request file's bytes, as the relay's command line carries it.</summary>
	public static string HashOf(byte[] content) =>
		Refii.Core.Engine_Hash.Sha256Hex(content);

	/// <summary>Whether the request file read is the one the launcher wrote; false without a hash.</summary>
	public static bool RequestMatches(byte[] content, string? expectedHash) =>
		!string.IsNullOrEmpty(expectedHash) &&
		System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
			Encoding.ASCII.GetBytes(HashOf(content)), Encoding.ASCII.GetBytes(expectedHash.ToLowerInvariant()));

	public static bool IsAdministrator()
	{
		if (!OperatingSystem.IsWindows())
		{
			return false;
		}

		using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
		return new System.Security.Principal.WindowsPrincipal(identity)
			.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
	}

	/// <summary>
	/// Starts the relay elevated, which starts the game as <paramref name="executable"/> with
	/// <paramref name="arguments"/> and the launcher's environment plus
	/// <paramref name="environment"/>. The handle is the relay's; it exits with the game.
	/// </summary>
	public static bool Launch(
		string executable,
		IReadOnlyList<string> arguments,
		IReadOnlyDictionary<string, string> environment,
		out Refii.Launcher.Core.ProcessHandle handle,
		out string error)
	{
		handle = new Refii.Launcher.Core.ProcessHandle();
		error = string.Empty;

		// NOT the launcher's environment: only the variables the game child is defined by, the same
		// set the relay will accept (SanitizeEnvironment). PATH is built by the relay from its own.
		bool ignoreCase = OperatingSystem.IsWindows();
		Dictionary<string, string>? forwarded = SanitizeEnvironment(
			environment
				.Where(kv => !string.Equals(kv.Key, "PATH", StringComparison.OrdinalIgnoreCase))
				.ToDictionary(kv => kv.Key, kv => kv.Value, ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal),
			KnownTitles(), ignoreCase, out string refused);
		if (forwarded is null)
		{
			error = "the Administrator launch was refused: " + refused +
				" (RenderDoc capture cannot run as Administrator).";
			return false;
		}

		string workingDirectory = ExecutableDirectory();
		var request = new Request(workingDirectory, arguments.ToList(), forwarded);
		string file = ProjectSettings.GlobalizePath("user://" + RequestFileName);

		try
		{
			byte[] content = JsonSerializer.SerializeToUtf8Bytes(request);
			File.WriteAllBytes(file, content);

			var startInfo = new ProcessStartInfo(executable)
			{
				UseShellExecute = true,
				Verb = "runas",
				WorkingDirectory = workingDirectory,
			};
			startInfo.ArgumentList.Add("--headless");
			if (OS.HasFeature("editor"))
			{
				startInfo.ArgumentList.Add("--path");
				startInfo.ArgumentList.Add(ProjectSettings.GlobalizePath("res://"));
			}

			startInfo.ArgumentList.Add("--");
			startInfo.ArgumentList.Add(RelayArgument);
			startInfo.ArgumentList.Add(file);
			startInfo.ArgumentList.Add(HashOf(content));

			Process? relay = Process.Start(startInfo);
			if (relay is null)
			{
				File.Delete(file);
				error = "the Administrator launch could not be started.";
				return false;
			}

			handle = new Refii.Launcher.Core.ProcessHandle { Process = relay, ProcessId = relay.Id };
			return true;
		}
		catch (System.ComponentModel.Win32Exception exception) when (exception.NativeErrorCode == ErrorCancelled)
		{
			TryDelete(file);
			error = "Windows was not given Administrator permission, so the game was not started. " +
				"Press Play again and choose to run without the advanced data, or turn tracy_advanced off.";
			return false;
		}
		catch (Exception exception)
		{
			TryDelete(file);
			error = "the Administrator launch failed: " + exception.Message;
			return false;
		}
	}

	/// <summary>The relay process's whole job; quits the tree with the game's exit code.</summary>
	public static void RunRelay(Node host)
	{
		SceneTree tree = host.GetTree();
		bool ignoreCase = OperatingSystem.IsWindows();
		string ownFile = ProjectSettings.GlobalizePath("user://" + RequestFileName);
		string? file = RelayFile;

		// Not this user's own request file, or reached through a junction: neither read nor deleted.
		// An elevated delete of whatever path the command line names would be an arbitrary delete.
		if (!IsOwnRequestFile(file, ownFile, ignoreCase) || ThroughReparsePoint(ownFile))
		{
			GD.PrintErr($"[launch] elevated relay: {file} is not this user's {RequestFileName}; refusing it");
			tree.Quit(1);
			return;
		}

		Request? request = null;
		bool matched = false;
		try
		{
			byte[] content = File.ReadAllBytes(ownFile);
			matched = RequestMatches(content, Relay.Hash);
			if (matched)
			{
				request = JsonSerializer.Deserialize<Request>(content);
			}
			else
			{
				GD.PrintErr($"[launch] elevated relay: {ownFile} is not the request the launcher wrote; refusing it");
			}
		}
		catch (Exception exception)
		{
			GD.PrintErr($"[launch] elevated relay: cannot read {ownFile}: {exception.Message}");
		}
		finally
		{
			// Only the file the launcher wrote, checked again just before: a mismatched or swapped
			// file is left where it is.
			if (matched && !ThroughReparsePoint(ownFile))
			{
				TryDelete(ownFile);
			}
		}

		if (request is null)
		{
			tree.Quit(1);
			return;
		}

		string? projectPath = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") : null;
		List<string>? arguments = SanitizeArguments(
			request.Arguments, projectPath, Refii.Core.Engine_Title.All.Select(t => t.GodotLogPath).ToList(),
			ignoreCase, out string argumentRefusal);
		Dictionary<string, string>? environment = SanitizeEnvironment(
			request.Environment, KnownTitles(), ignoreCase, out string environmentRefusal);
		if (arguments is null || environment is null)
		{
			GD.PrintErr("[launch] elevated relay: refusing the request: " +
				(arguments is null ? argumentRefusal : environmentRefusal));
			tree.Quit(1);
			return;
		}

		// The loader finds TracyClient.dll and the other delay-loaded libraries in bin/, ahead of
		// the relay's own (elevated) PATH; never a PATH the request names.
		string binDir = Refii.Core.Engine_AppRoot.BinDirectory;
		if (Directory.Exists(binDir))
		{
			environment["PATH"] = binDir + Path.PathSeparator +
				(System.Environment.GetEnvironmentVariable("PATH") ?? string.Empty);
		}

		// This executable, never one named by the file, in its own folder: the relay only ever starts
		// the game as itself.
		if (!Refii.Launcher.Core.Platform.LaunchProcess(
				ExecutableDirectory(),
				OS.GetExecutablePath(),
				arguments,
				environment,
				out Refii.Launcher.Core.ProcessHandle game,
				out string error))
		{
			GD.PrintErr("[launch] elevated relay: " + error);
			tree.Quit(1);
			return;
		}

		GD.Print($"[launch] elevated relay: started the game as Administrator (pid {game.ProcessId})");
		Engine.MaxFps = 2;
		TrimProcessWorkingSet();
		Process process = game.Process!;
		process.WaitForExitAsync().ContinueWith(_ =>
			Callable.From(() => tree.Quit(process.ExitCode)).CallDeferred());
	}

	[System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool K32EmptyWorkingSet(IntPtr hProcess);

	public static void TrimProcessWorkingSet()
	{
		try
		{
			System.Runtime.GCSettings.LargeObjectHeapCompactionMode =
				System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
			GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
			if (OperatingSystem.IsWindows())
			{
				using var current = Process.GetCurrentProcess();
				K32EmptyWorkingSet(current.Handle);
			}
		}
		catch (Exception)
		{
		}
	}

	private static IReadOnlyCollection<(string Key, string Module)> KnownTitles() =>
		Refii.Core.Engine_Title.All.Select(t => (t.Key, t.ModuleName)).ToList();

	private static string ExecutableDirectory() =>
		Path.GetDirectoryName(OS.GetExecutablePath()) ?? Directory.GetCurrentDirectory();

	private static void TryDelete(string file)
	{
		try
		{
			File.Delete(file);
		}
		catch (Exception)
		{
		}
	}
}
