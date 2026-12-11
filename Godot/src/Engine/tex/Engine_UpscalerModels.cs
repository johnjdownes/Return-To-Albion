using System;
using System.Collections.Generic;
using System.IO;

namespace Refii.Textures;

/// <summary>
/// Where Real-ESRGAN models (an ncnn <c>.param</c> + <c>.bin</c> pair) live, which one the game
/// loads, and the file work behind the launcher's model manager: import, remove, list.
/// </summary>
/// <remarks>
/// ONE PLACE FOR THE RULES. The game (Engine_TexEnhance) and the launcher (UpscalerModelsDialog)
/// both need "which models are there and which loads": two copies of that answer would drift, and
/// a launcher that showed one model "in use" while the game loaded another is exactly the
/// confusion this exists to end.
///
/// TWO FOLDERS, IN ORDER. Models the launcher downloads or imports go to
/// <c>&lt;install&gt;/assets/upscaler-models</c>, shared by every title; releases ship no weights
/// (they are fetched on request). The developer layout keeps them beside the native library
/// (Engine_AppRoot.BinDirectory), so that folder is searched second.
///
/// Pure apart from file I/O; no Godot objects, so it runs on any thread and in the test host.
/// </remarks>
public static class Engine_UpscalerModels
{
	/// <summary>The models folder's name under the install's <c>assets</c> directory.</summary>
	public const string FolderName = "upscaler-models";

	private const int MaxNameLength = 64;

	/// <summary>&lt;install&gt;/assets/upscaler-models: downloaded and imported models (shared by every title).</summary>
	public static string ModelsDirectory => Path.Combine(Refii.Core.Engine_AppRoot.AssetsDirectory, FolderName);

	/// <summary>
	/// Where the game looks, in order: the models folder, then beside the native library
	/// (Engine_AppRoot.BinDirectory, the developer layout).
	/// </summary>
	public static IReadOnlyList<string> SearchDirectories => [ModelsDirectory, Refii.Core.Engine_AppRoot.BinDirectory];

	/// <summary>One installed model.</summary>
	/// <param name="Name">The base name shared by its .param and .bin.</param>
	/// <param name="Directory">The folder holding both files.</param>
	/// <param name="Bytes">The two files' sizes together.</param>
	/// <param name="Scale">The upscale factor read from the name (<see cref="ScaleFromName"/>).</param>
	public readonly record struct UpscalerModelFiles(string Name, string Directory, long Bytes, int Scale);

	/// <summary>
	/// Every complete .param + .bin pair in the directories: name-sorted (ordinal) within a
	/// directory, directories in the order given; a name already found in an earlier directory is
	/// skipped; a lone .param or .bin is not a model; missing or unreadable directories are skipped.
	/// </summary>
	/// <remarks>
	/// Ordinal order keeps the choice STABLE: two machines with the same models load the same one
	/// and cache under the same id (a directory-order pick showed up only as unexplained cache misses).
	/// </remarks>
	public static IReadOnlyList<UpscalerModelFiles> List(IEnumerable<string> directories)
	{
		var found = new List<UpscalerModelFiles>();
		var seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (string directory in directories)
		{
			string[] parameters;
			try
			{
				if (string.IsNullOrEmpty(directory) || !System.IO.Directory.Exists(directory))
				{
					continue;
				}

				parameters = System.IO.Directory.GetFiles(directory, "*.param");
			}
			catch (Exception)
			{
				// An unreadable directory is the same answer as an empty one.
				continue;
			}

			Array.Sort(parameters, StringComparer.Ordinal);
			foreach (string parameterPath in parameters)
			{
				string name = Path.GetFileNameWithoutExtension(parameterPath);
				if (seen.Contains(name) || PairIn(directory, name) is not { } pair)
				{
					continue;
				}

				seen.Add(name);
				found.Add(pair);
			}
		}

		return found;
	}

	/// <summary>
	/// The model to load for the configured name: that name in the first directory that has it;
	/// else the first model in <see cref="List"/> order (so the models folder wins, then bin); null
	/// when there is none. The result always carries the file's on-disk name, as List does.
	/// </summary>
	/// <remarks>
	/// FALLS BACK TO WHATEVER IS THERE. The configured name is a default nobody chose; a session ran
	/// the classical path for a day because the setting named one model and another sat beside the
	/// build. Dropping a model in is enough to use it; the caller logs the switch.
	/// </remarks>
	public static UpscalerModelFiles? Locate(string requested, IEnumerable<string> directories)
	{
		var ordered = new List<string>(directories);
		if (IsValidName(requested))
		{
			foreach (string directory in ordered)
			{
				if (PairIn(directory, requested) is { } exact)
				{
					// The name as it is on disk, not as the settings spell it: on a case-insensitive
					// file system "RealESR-x4" finds realesr-x4.param, and the launcher's rows, the
					// scale and the cache id must all use the one name List reports.
					return exact with { Name = OnDiskName(directory, exact.Name) };
				}
			}
		}

		IReadOnlyList<UpscalerModelFiles> all = List(ordered);
		return all.Count > 0 ? all[0] : null;
	}

	/// <summary>
	/// The scale in the name, as the native ModelScale reads it (src/upscaler/src/upscaler.cpp):
	/// the first 'x' or 'X' followed by a digit 2-8; 4 otherwise.
	/// </summary>
	/// <remarks>Must match the native rule exactly: the launcher shows this number, the native side upscales by its own.</remarks>
	public static int ScaleFromName(string name)
	{
		for (int i = 0; i + 1 < name.Length; ++i)
		{
			if ((name[i] == 'x' || name[i] == 'X') && name[i + 1] >= '2' && name[i + 1] <= '8')
			{
				return name[i + 1] - '0';
			}
		}

		return 4;
	}

	/// <summary>
	/// A model name we accept to write or delete: 1-64 characters of [A-Za-z0-9._-], not starting
	/// with '.', no "..", and not a Windows device name (CON, PRN, AUX, NUL, COM1-9, LPT1-9, in any
	/// case, alone or before a '.').
	/// </summary>
	/// <remarks>
	/// The name becomes a file name under the models folder, so anything that could climb out of
	/// it (a separator, "..") or hide (a leading dot) is refused rather than cleaned up. A device
	/// name is refused on every system: on Windows "nul.x4.param" opens the NUL device, not a file,
	/// and a name valid on one machine must be valid on all of them.
	/// </remarks>
	public static bool IsValidName(string name)
	{
		if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || name[0] == '.' ||
			name.Contains("..", StringComparison.Ordinal) || IsWindowsDeviceName(name))
		{
			return false;
		}

		foreach (char c in name)
		{
			bool allowed = c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '.' or '_' or '-';
			if (!allowed)
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// Copies every complete pair from <paramref name="sourceFolder"/> into
	/// <paramref name="modelsDirectory"/> (created if missing).
	/// </summary>
	/// <remarks>
	/// Each file is copied to "&lt;final&gt;.part" and then moved over the final name, .bin first and
	/// .param second: a pair is only listed once its .param exists beside its .bin, so a crash
	/// mid-copy leaves nothing half-listed.
	///
	/// REPLACING A MODEL UNLISTS IT FIRST. An existing &lt;name&gt;.param is deleted before the new
	/// .bin is placed, so if the .param step then fails the old .param never sits beside the new
	/// .bin (ncnn would load the old graph with the new weights). The model is simply not listed
	/// until it is imported again; the old pair is not restored.
	///
	/// Names failing <see cref="IsValidName"/> are skipped. Importing from the models folder itself
	/// does nothing and says so (<see cref="UpscalerImportResult.AlreadyModelsFolder"/>).
	/// </remarks>
	/// <returns>The imported names and the skipped ones with a reason.</returns>
	public static UpscalerImportResult Import(string sourceFolder, string modelsDirectory)
	{
		var imported = new List<string>();
		var skipped = new List<UpscalerImportSkip>();
		if (string.IsNullOrWhiteSpace(sourceFolder))
		{
			return new UpscalerImportResult(imported, skipped);
		}

		if (SamePath(sourceFolder, modelsDirectory))
		{
			return new UpscalerImportResult(imported, skipped, AlreadyModelsFolder: true);
		}

		foreach (UpscalerModelFiles model in List([sourceFolder]))
		{
			if (!IsValidName(model.Name))
			{
				skipped.Add(new UpscalerImportSkip(model.Name, "the name may only use letters, digits, '.', '_' and '-'"));
				continue;
			}

			try
			{
				System.IO.Directory.CreateDirectory(modelsDirectory);

				// Unlist the old pair before its .bin is replaced (see the remarks).
				File.Delete(Path.Combine(modelsDirectory, model.Name + ".param"));
				CopyThenMove(Path.Combine(sourceFolder, model.Name + ".bin"), Path.Combine(modelsDirectory, model.Name + ".bin"));
				CopyThenMove(Path.Combine(sourceFolder, model.Name + ".param"), Path.Combine(modelsDirectory, model.Name + ".param"));
				imported.Add(model.Name);
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				skipped.Add(new UpscalerImportSkip(model.Name, e.Message));
			}
		}

		return new UpscalerImportResult(imported, skipped);
	}

	/// <summary>
	/// Deletes name.param and name.bin from <paramref name="modelsDirectory"/> only (never from bin).
	/// </summary>
	/// <returns>False when the name is invalid or neither file was there.</returns>
	public static bool Remove(string name, string modelsDirectory)
	{
		if (!IsValidName(name))
		{
			return false;
		}

		// .param first: once it is gone the pair is no longer listed, whatever happens to the .bin.
		bool removed = false;
		foreach (string extension in new[] { ".param", ".bin" })
		{
			string path = Path.Combine(modelsDirectory, name + extension);
			if (File.Exists(path))
			{
				File.Delete(path);
				removed = true;
			}
		}

		return removed;
	}

	/// <summary>
	/// Whether the native library is beside the game: refii_upscaler.dll, librefii_upscaler.dll,
	/// librefii_upscaler.so or librefii_upscaler.dylib in <paramref name="binDirectory"/>.
	/// </summary>
	/// <remarks>MinGW builds name the Windows library with the "lib" prefix, so both spellings count.</remarks>
	public static bool LibraryPresent(string binDirectory)
	{
		foreach (string file in new[] { "refii_upscaler.dll", "librefii_upscaler.dll", "librefii_upscaler.so", "librefii_upscaler.dylib" })
		{
			if (File.Exists(Path.Combine(binDirectory, file)))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// The base name <paramref name="name"/>.param has in <paramref name="directory"/>'s listing
	/// (its on-disk casing); <paramref name="name"/> itself when that exact spelling is listed or
	/// the listing cannot be read.
	/// </summary>
	/// <remarks>
	/// The listing is matched without regard to case on every system, so the Windows behaviour
	/// (a case-insensitive file system) is the same code the tests run here; an exact spelling
	/// wins when a case-sensitive folder holds more than one.
	/// </remarks>
	internal static string OnDiskName(string directory, string name)
	{
		try
		{
			// IsValidName has already refused '*' and '?', so the pattern is the literal file name.
			var options = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true };
			var listed = new List<string>();
			foreach (string path in System.IO.Directory.EnumerateFiles(directory, name + ".param", options))
			{
				string candidate = Path.GetFileNameWithoutExtension(path);
				if (string.Equals(candidate, name, StringComparison.Ordinal))
				{
					return name;
				}

				listed.Add(candidate);
			}

			if (listed.Count > 0)
			{
				listed.Sort(StringComparer.Ordinal);
				return listed[0];
			}
		}
		catch (Exception)
		{
			// Unreadable listing: the name that opened the files is still a working name.
		}

		return name;
	}

	/// <summary>Whether the part before the first '.' is CON, PRN, AUX, NUL, COM1-9 or LPT1-9 (any case).</summary>
	private static bool IsWindowsDeviceName(string name)
	{
		int dot = name.IndexOf('.', StringComparison.Ordinal);
		string stem = (dot < 0 ? name : name[..dot]).ToUpperInvariant();
		return stem is "CON" or "PRN" or "AUX" or "NUL" ||
			(stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) &&
				stem[3] is >= '1' and <= '9');
	}

	/// <summary>The pair <paramref name="name"/> in <paramref name="directory"/>, or null when either file is missing.</summary>
	private static UpscalerModelFiles? PairIn(string directory, string name)
	{
		try
		{
			var parameters = new FileInfo(Path.Combine(directory, name + ".param"));
			var weights = new FileInfo(Path.Combine(directory, name + ".bin"));
			return parameters.Exists && weights.Exists
				? new UpscalerModelFiles(name, directory, parameters.Length + weights.Length, ScaleFromName(name))
				: null;
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>Copies to "&lt;final&gt;.part" and moves it over <paramref name="final"/>, deleting the part on failure.</summary>
	private static void CopyThenMove(string source, string final)
	{
		string part = final + ".part";
		try
		{
			File.Copy(source, part, overwrite: true);
			File.Move(part, final, overwrite: true);
		}
		catch
		{
			TryDelete(part);
			throw;
		}
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception)
		{
			// Best effort: a leftover .part is never listed as a model.
		}
	}

	private static bool SamePath(string a, string b)
	{
		try
		{
			return string.Equals(
				Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
				Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
				OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
		}
		catch (Exception)
		{
			return false;
		}
	}
}

/// <summary>A model <see cref="Engine_UpscalerModels.Import"/> did not copy, and why.</summary>
/// <param name="Name">The model's base name in the source folder.</param>
/// <param name="Reason">A short English reason for the launcher to show.</param>
public sealed record UpscalerImportSkip(string Name, string Reason);

/// <summary>What <see cref="Engine_UpscalerModels.Import"/> did.</summary>
/// <param name="Imported">The names copied into the models folder, in name order.</param>
/// <param name="Skipped">The pairs left behind, each with a reason.</param>
/// <param name="AlreadyModelsFolder">True when the source was the models folder itself, so nothing was looked at.</param>
public sealed record UpscalerImportResult(
	IReadOnlyList<string> Imported, IReadOnlyList<UpscalerImportSkip> Skipped, bool AlreadyModelsFolder = false);
