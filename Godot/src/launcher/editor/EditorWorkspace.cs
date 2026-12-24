using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;
using Refii.Core;

namespace Refii.Launcher.Editing;

/// <summary>What the modding editor needs, and whether it is here yet.</summary>
public enum EditorReadiness
{
	/// <summary>No game installed — the editor mounts the install and has nothing to open.</summary>
	NoGame,

	/// <summary>The project the editor opens is missing; the package did not stage it.</summary>
	NoSdk,

	/// <summary>The Godot editor has not been downloaded.</summary>
	NoEditor,

	/// <summary>No .NET SDK, which a C# project cannot open without.</summary>
	NoDotnet,

	Ready,
}

/// <summary>What version of what to fetch. Written by the package, read by the launcher.</summary>
public sealed class EditorPins
{
	/// <summary>The lowest Godot the project opens in — <c>project.godot</c>'s own feature tag.</summary>
	public string GodotFloor = "4.9";

	/// <summary>Which Godot build: the .NET one, because the project is C#.</summary>
	public string Flavour = "mono";

	/// <summary>The .NET major the assembly targets.</summary>
	public string DotnetMajor = "10";

	/// <summary>Release asset that lists the SHA-256 of each archive of an engine release (tools/godot-engine/build.py writes it).</summary>
	public string ChecksumAsset = "SHA256SUMS";
}

/// <summary>
/// THE MODDING EDITOR IS THIS PROJECT.
///
/// The plugins are C# inside the launcher's own assembly and lean on `Refii.*` throughout, so
/// there is nothing to extract into a separate add-on — and no reason to: the project carries no
/// game assets, so it ships as it is. What the package adds is a copy of it (`sdk/`) and the pins
/// naming the editor to fetch.
///
/// EVERYTHING RESOLVES FROM ONE PLACE. The editor is launched with `REFII_APP_ROOT` pointing at
/// the install, which <see cref="Engine_AppRoot"/> already honours, so `bin/`, `assets/game`,
/// `refii.toml` and `mods/` are the install's. Nothing is copied and the editor session and the
/// game share one install — a mod exported in the editor is the mod the launcher lists.
/// </summary>
public static class EditorWorkspace
{
	public const string PinsFilename = "pins.json";

	/// <summary>
	/// The project the editor opens: the package's `sdk/`, or this repository's `Godot/` when
	/// running from a development tree.
	///
	/// Resolved by looking for `project.godot` rather than by configuration — the same rule
	/// <see cref="Refii.Core.Engine_GameData"/> follows for game data.
	/// </summary>
	public static string SdkRoot
	{
		get
		{
			foreach (string candidate in SdkCandidates())
			{
				if (File.Exists(Path.Combine(candidate, "project.godot")))
				{
					return candidate;
				}
			}

			return Path.Combine(Engine_AppRoot.Path, "sdk");
		}
	}

	private static IEnumerable<string> SdkCandidates()
	{
		yield return Path.Combine(Engine_AppRoot.Path, "sdk");

		// A development tree runs the launcher from inside the project itself.
		string project = ProjectSettings.GlobalizePath("res://");
		if (project.Length != 0)
		{
			yield return project;
		}
	}

	public static string ToolsRoot => Path.Combine(Engine_AppRoot.Path, "tools");

	public static string GodotRoot => Path.Combine(ToolsRoot, "godot");

	public static string DotnetRoot => Path.Combine(ToolsRoot, "dotnet");

	public static bool SdkPresent => File.Exists(Path.Combine(SdkRoot, "project.godot"));

	/// <summary>
	/// The Godot editor this install downloaded, or null.
	///
	/// Matched by name — the archive unpacks into a versioned folder, and the version is not
	/// known ahead of time because the newest published engine is what gets fetched. An editor from
	/// before an update of the game is not one: it cannot open the project any more
	/// (<see cref="OpensProject"/>).
	/// </summary>
	public static string? FindEditor()
	{
		string floor = ReadPins().GodotFloor;
		if (!Directory.Exists(GodotRoot))
		{
			return null;
		}

		string[] candidates;
		try
		{
			candidates = Directory.GetFiles(GodotRoot, "Godot_v*", SearchOption.AllDirectories);
		}
		catch (Exception)
		{
			return null;
		}

		return PickEditor(candidates, floor, OperatingSystem.IsWindows());
	}

	/// <summary>
	/// Selects the highest matching editor binary from <paramref name="candidates"/>, preferring the GUI executable over
	/// <c>_console.exe</c> on Windows so opening the editor does not pop up a console window. Pure.
	/// </summary>
	internal static string? PickEditor(IEnumerable<string> candidates, string floor, bool windows)
	{
		string? best = null;
		string? bestConsole = null;
		foreach (string candidate in candidates)
		{
			string name = Path.GetFileName(candidate);
			if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
				name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
				!OpensProject(name, floor))
			{
				continue;
			}

			if (windows != name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			if (windows && name.EndsWith("_console.exe", StringComparison.OrdinalIgnoreCase))
			{
				if (bestConsole is null || string.CompareOrdinal(name, Path.GetFileName(bestConsole)) > 0)
				{
					bestConsole = candidate;
				}
			}
			else if (best is null || string.CompareOrdinal(name, Path.GetFileName(best)) > 0)
			{
				best = candidate;
			}
		}

		return best ?? bestConsole;
	}

	/// <summary>
	/// Whether an editor file, by its name, is our own .NET engine at or above the floor. The project's C# packages come
	/// with our engine alone, so Godot's official editors cannot build it. Pure.
	/// </summary>
	internal static bool OpensProject(string fileName, string floor)
	{
		const string Prefix = "Godot_v";
		int flavour = fileName.IndexOf("_mono", StringComparison.OrdinalIgnoreCase);
		if (flavour < Prefix.Length || !fileName.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		string version = fileName[Prefix.Length..flavour];
		return version.EndsWith("-refii", StringComparison.OrdinalIgnoreCase) && MeetsFloor(version, floor);
	}

	/// <summary>
	/// Whether the <c>dotnet</c> at <paramref name="path"/> has an SDK of at least <paramref name="major"/>: the SDKs are in
	/// a folder beside it, named by version. One without such a folder is some launcher of its own and is trusted.
	/// </summary>
	internal static bool HasSdk(string path, string major)
	{
		try
		{
			string real = File.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName ?? path;
			string sdks = Path.Combine(Path.GetDirectoryName(real)!, "sdk");
			if (!Directory.Exists(sdks) || !int.TryParse(major, out int wanted))
			{
				return true;
			}

			foreach (string sdk in Directory.EnumerateDirectories(sdks))
			{
				if (int.TryParse(Path.GetFileName(sdk).Split('.')[0], out int found) && found >= wanted)
				{
					return true;
				}
			}

			return false;
		}
		catch (Exception)
		{
			return true;
		}
	}

	/// <summary>The bundled .NET SDK if one was fetched, else one on PATH, else null. One too old for the project is passed over.</summary>
	public static string? FindDotnet()
	{
		string major = ReadPins().DotnetMajor;
		string bundled = Path.Combine(DotnetRoot, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
		if (File.Exists(bundled) && HasSdk(bundled, major))
		{
			return bundled;
		}

		string? path = System.Environment.GetEnvironmentVariable("PATH");
		if (path is null)
		{
			return null;
		}

		foreach (string directory in path.Split(Path.PathSeparator))
		{
			if (directory.Length == 0)
			{
				continue;
			}

			string candidate = Path.Combine(
				directory, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
			if (File.Exists(candidate) && HasSdk(candidate, major))
			{
				return candidate;
			}
		}

		return null;
	}

	/// <summary>
	/// Whether the editor can be opened for the active title, and what is missing when it cannot.
	/// </summary>
	public static EditorReadiness Readiness(out string missing) =>
		Readiness(Engine_Title.Active, out missing);

	/// <summary>
	/// Whether the editor can be opened for <paramref name="title"/>, and what is missing when it cannot.
	///
	/// The game is checked FIRST: the editor mounts the player's install, so offering it before
	/// there is one gives them an editor with nothing in it.
	/// </summary>
	public static EditorReadiness Readiness(Engine_Title title, out string missing)
	{
		missing = string.Empty;

		if (Refii.Launcher.Core.Installer.ResolveGameDataDirectory(title).Length == 0)
		{
			missing = $"Install {title.Name} first — the editor opens the assets it installed.";
			return EditorReadiness.NoGame;
		}

		if (!SdkPresent)
		{
			missing =
				$"The editor project is missing from {SdkRoot.Replace('\\', '/')}. " +
				"This package was built without it.";
			return EditorReadiness.NoSdk;
		}

		if (FindEditor() is null)
		{
			missing = "Godot has not been downloaded yet.";
			return EditorReadiness.NoEditor;
		}

		if (FindDotnet() is null)
		{
			missing =
				$"No .NET {ReadPins().DotnetMajor} SDK found. Godot cannot open a C# project " +
				"without one — install it from dotnet.microsoft.com, then press Open Editor again.";
			return EditorReadiness.NoDotnet;
		}

		return EditorReadiness.Ready;
	}

	/// <summary>
	/// The archive name for this host, for a given Godot version.
	///
	/// The names come from the same table the build's own fetch uses, so the launcher and the
	/// build ask for identically-built editors.
	/// </summary>
	public static string? ArchiveNameFor(string version, EditorPins pins)
	{
		string? platform = (OperatingSystem.IsWindows(), RuntimeInformation.ProcessArchitecture) switch
		{
			(true, Architecture.X64) => "win64",
			(true, Architecture.Arm64) => "windows_arm64",
			(false, Architecture.X64) => "linux_x86_64",
			(false, Architecture.Arm64) => "linux_arm64",
			_ => null,
		};

		return platform is null ? null : $"Godot_v{version}_{pins.Flavour}_{platform}.zip";
	}

	/// <summary>
	/// The pins the package wrote, or the defaults.
	///
	/// ONLY A FLOOR IS PINNED, not a version: the plugins are plugins, and a C# project has a
	/// lowest Godot it opens in rather than a highest. The build keeps its own exact pin for
	/// reproducible exports; the editor a player opens is the newest one published at or above this.
	/// </summary>
	public static EditorPins ReadPins()
	{
		var pins = new EditorPins();
		string path = Path.Combine(SdkRoot, PinsFilename);
		if (!File.Exists(path))
		{
			return pins;
		}

		try
		{
			using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(path));
			JsonElement root = document.RootElement;
			pins.GodotFloor = ReadString(root, "godotFloor", pins.GodotFloor);
			pins.Flavour = ReadString(root, "flavour", pins.Flavour);
			pins.DotnetMajor = ReadString(root, "dotnetMajor", pins.DotnetMajor);
			pins.ChecksumAsset = ReadString(root, "checksumAsset", pins.ChecksumAsset);
		}
		catch (Exception)
		{
		}

		return pins;
	}

	private static string ReadString(JsonElement element, string name, string fallback) =>
		element.TryGetProperty(name, out JsonElement value) &&
		value.ValueKind == JsonValueKind.String &&
		value.GetString() is { Length: > 0 } text
			? text
			: fallback;

	/// <summary>
	/// Whether <paramref name="version"/> is at or above the floor. Compares the numeric parts,
	/// so <c>4.10</c> is correctly newer than <c>4.9</c>.
	/// </summary>
	public static bool MeetsFloor(string version, string floor)
	{
		int[] left = Parts(version);
		int[] right = Parts(floor);
		for (int i = 0; i < Math.Max(left.Length, right.Length); i++)
		{
			int a = i < left.Length ? left[i] : 0;
			int b = i < right.Length ? right[i] : 0;
			if (a != b)
			{
				return a > b;
			}
		}

		return true;
	}

	private static int[] Parts(string version)
	{
		string trimmed = version.Split('-')[0];
		string[] pieces = trimmed.Split('.');
		var parts = new int[pieces.Length];
		for (int i = 0; i < pieces.Length; i++)
		{
			parts[i] = int.TryParse(pieces[i], out int value) ? value : 0;
		}

		return parts;
	}

	/// <summary>
	/// Builds the environment variable map passed to the Godot modding editor child process for <paramref name="title"/>.
	/// </summary>
	public static Dictionary<string, string> BuildLaunchEnvironment(Engine_Title title, string? dotnetPath = null)
	{
		var env = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["REFII_APP_ROOT"] = Engine_AppRoot.Path,
			[Engine_Title.EnvironmentVariable] = title.Key,
		};

		if (dotnetPath is not null && dotnetPath.StartsWith(DotnetRoot, StringComparison.Ordinal))
		{
			env["DOTNET_ROOT"] = DotnetRoot;
		}

		return env;
	}

	/// <summary>
	/// Opens the editor on the active title's install.
	/// </summary>
	public static bool Launch(out string error) =>
		Launch(Engine_Title.Active, out error);

	/// <summary>
	/// Opens the editor scoped to <paramref name="title"/>'s install.
	///
	/// <c>REFII_APP_ROOT</c> makes the editor session and the game share one install,
	/// <c>REFII_TITLE</c> tells <c>BnkMountPlugin</c> and the editor tools which game's banks and
	/// mod packages (<c>.f2mod</c> / <c>.f3mod</c>) to mount, and <c>DOTNET_ROOT</c> points the
	/// editor at the bundled SDK when there is one.
	/// </summary>
	public static bool Launch(Engine_Title title, out string error)
	{
		error = string.Empty;
		if (Readiness(title, out string missing) != EditorReadiness.Ready)
		{
			error = missing;
			return false;
		}

		string editor = FindEditor()!;
		try
		{
			EnsurePluginsBuilt();

			var start = new System.Diagnostics.ProcessStartInfo
			{
				FileName = editor,
				WorkingDirectory = SdkRoot,
				UseShellExecute = false,
			};
			start.ArgumentList.Add("-e");
			start.ArgumentList.Add("--path");
			start.ArgumentList.Add(SdkRoot);
			// The editor writes no log of its own (file logging is off in editor mode), and its
			// stdout is not ours to read: one crash left nothing but a core dump. The SDK project
			// is this app's project, so the editor's user:// is this user dir.
			start.ArgumentList.Add("--log-file");
			start.ArgumentList.Add(Path.Combine(OS.GetUserDataDir(), "logs", "editor.log"));

			foreach ((string key, string value) in BuildLaunchEnvironment(title, FindDotnet()))
			{
				start.Environment[key] = value;
			}

			System.Diagnostics.Process.Start(start);
			return true;
		}
		catch (Exception exception)
		{
			error = exception.Message;
			return false;
		}
	}

	/// <summary>
	/// Ensures the C# solution is compiled, and current, before Godot opens.
	///
	/// Godot C# plugins are loaded from the compiled assembly in <c>.godot/mono/temp/bin/Debug/</c>.
	/// If the assembly is missing when Godot opens, Godot fails to instantiate the plugins
	/// and disables them in <c>project.godot</c>. If it is older than the sources, the editor
	/// runs the OLD plugin code — Godot does not rebuild on open — which is how a fixed plugin
	/// kept crashing the editor through two package rebuilds.
	/// </summary>
	public static void EnsurePluginsBuilt()
	{
		if (PluginsCurrent)
		{
			return;
		}

		string? dotnet = FindDotnet();
		if (dotnet is null)
		{
			return;
		}

		try
		{
			var start = new System.Diagnostics.ProcessStartInfo
			{
				FileName = dotnet,
				WorkingDirectory = SdkRoot,
				UseShellExecute = false,
			};
			start.ArgumentList.Add("build");
			if (dotnet.StartsWith(DotnetRoot, StringComparison.Ordinal))
			{
				start.Environment["DOTNET_ROOT"] = DotnetRoot;
			}

			using System.Diagnostics.Process? process = System.Diagnostics.Process.Start(start);
			process?.WaitForExit();
		}
		catch (Exception)
		{
			// Best effort; if dotnet fails, launching Godot will report errors directly.
		}
	}

	/// <summary>Whether the compiled plugins are there and newer than their sources.</summary>
	internal static bool PluginsCurrent
	{
		get
		{
			string assembly = Path.Combine(SdkRoot, ".godot", "mono", "temp", "bin", "Debug", "refii-launcher.dll");
			return File.Exists(assembly) && !SourcesNewerThan(File.GetLastWriteTimeUtc(assembly));
		}
	}

	/// <summary>Whether a C# source or the project file under the SDK was written after <paramref name="built"/>.</summary>
	private static bool SourcesNewerThan(DateTime built)
	{
		string project = Path.Combine(SdkRoot, "refii-launcher.csproj");
		if (File.Exists(project) && File.GetLastWriteTimeUtc(project) > built)
		{
			return true;
		}

		foreach (string folder in new[] { "addons", "src" })
		{
			string root = Path.Combine(SdkRoot, folder);
			if (!Directory.Exists(root))
			{
				continue;
			}

			foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
			{
				if (File.GetLastWriteTimeUtc(file) > built)
				{
					return true;
				}
			}
		}

		return false;
	}
}
