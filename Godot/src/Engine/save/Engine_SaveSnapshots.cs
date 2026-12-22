using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace Refii.Save;

/// <summary>
/// A mod's copies of a hero's save, taken and loaded back mid-game: what a quicksave and a
/// quickload are made of (RefiiHost <c>save_snapshot</c> / <c>load_snapshot</c>).
/// </summary>
/// <remarks>
/// WHERE THEY ARE: `&lt;profile&gt;/&lt;game&gt;/refii-snapshots/&lt;save&gt;/&lt;key&gt;/` — in the title's own
/// folder beside its `00000001/`, so the load list (which enumerates `00000001/`) never shows one,
/// and per save, so a key loads back only into the hero it was taken from. A key is a
/// mod's own name: `"&lt;mod&gt;.&lt;name&gt;"`. A snapshot is every file of the save folder as it
/// stood, plus <see cref="TakenName"/>.
///
/// HOW ONE LOADS IN GAME: the guest's own fail-quest reload. `LoadFailQuestSave()` (the native
/// gameflow's region-lock box calls) loads `failquestsave.bin` in the running game — the same
/// load-from-save command a Continue runs, with the loading screen and no trip to the title — and
/// the file is a whole main save: `SaveFailQuestSave()` writes it byte for byte equal to
/// `mainsave.bin`. So <see cref="Stage"/> puts the snapshot's files into the save folder, its main
/// save also as the fail-quest save, and <see cref="Restore"/> puts the folder back once the level
/// stands: the quest's own fail-quest save and the player's main save are untouched by a load.
///
/// THE HOLD: the folder's own files wait under `refii-snapshots/&lt;save&gt;/.held/` with a
/// manifest of what was staged. A file the game wrote again after staging (a save made since) is
/// the game's and stays; a staged file still as staged goes back to the held one. A hold left by
/// a crash mid-load is put back before that save next starts (<see cref="Restore"/> on start_game).
/// The hold is copied into `.held.partial` and renamed to `.held` only once every file is in it, so a
/// `.held` is never a crash's truncated copy: a `.held.partial` is thrown away, never restored from,
/// because nothing in the save folder has changed while it exists.
/// </remarks>
public static class SaveSnapshots
{
	public const string FolderName = "refii-snapshots";
	public const string HeldName = ".held";

	/// <summary>The hold while it is being copied; renamed to <see cref="HeldName"/> once whole.</summary>
	public const string HeldPartialName = ".held.partial";

	/// <summary>A snapshot's own file: when it was taken, unix seconds. Never staged.</summary>
	public const string TakenName = "refii_snapshot.txt";

	/// <summary>
	/// Written last into the hold's partial copy, before it is renamed into place: a hold with it is
	/// whole. A hold without it was left by an older build that copied in place, and may be partial.
	/// </summary>
	public const string WholeName = "held.whole";

	/// <summary>The hold's record of the staged files: `name, length, write ticks` per line.</summary>
	public const string ManifestName = "staged.tsv";

	public const string MainSave = "mainsave.bin";
	public const string FailQuestSave = "failquestsave.bin";

	private static readonly Regex KeyPattern = new(@"^[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-.]+$", RegexOptions.CultureInvariant);

	/// <summary>A key a snapshot can be kept under: `&lt;mod&gt;.&lt;name&gt;`, letters, digits, `_ - .`, no `..`.</summary>
	public static bool ValidKey(string? key) =>
		key is { Length: > 0 and <= 128 } && KeyPattern.IsMatch(key) && !key.Contains("..", StringComparison.Ordinal) &&
		!key.EndsWith('.');

	/// <summary>`&lt;game&gt;/refii-snapshots/&lt;save&gt;/` for a save folder `&lt;game&gt;/00000001/&lt;save&gt;`; null otherwise.</summary>
	public static string? SaveFolder(string saveDirectory)
	{
		string save = Path.GetFileName(Path.TrimEndingDirectorySeparator(saveDirectory));
		DirectoryInfo? content = Directory.GetParent(Path.TrimEndingDirectorySeparator(saveDirectory));
		DirectoryInfo? game = content?.Parent;
		if (save.Length == 0 || game is null ||
			!string.Equals(content!.Name, Engine_SaveLayout.SaveGameType, StringComparison.Ordinal))
		{
			return null;
		}

		return Path.Combine(game.FullName, FolderName, save);
	}

	/// <summary>Where the snapshot under <paramref name="key"/> of this save is kept; null for a bad key or layout.</summary>
	public static string? SnapshotDirectory(string saveDirectory, string key) =>
		ValidKey(key) && SaveFolder(saveDirectory) is { } folder ? Path.Combine(folder, key) : null;

	/// <summary>The suffix of a snapshot set aside while its replacement moves in; no key can carry it.</summary>
	public const string AsideSuffix = "~old";

	/// <summary>The snapshot to read: the one under its own name, else the one a crash mid-swap left aside.</summary>
	private static string Standing(string directory) =>
		File.Exists(Path.Combine(directory, MainSave)) ? directory : directory + AsideSuffix;

	/// <summary>When the snapshot was taken (UTC), or null when there is none.</summary>
	public static DateTime? Taken(string saveDirectory, string key)
	{
		if (SnapshotDirectory(saveDirectory, key) is not { } named)
		{
			return null;
		}

		string directory = Standing(named);
		if (!File.Exists(Path.Combine(directory, MainSave)) || !File.Exists(Path.Combine(directory, TakenName)))
		{
			return null;
		}

		return long.TryParse(File.ReadAllText(Path.Combine(directory, TakenName)).Trim(), NumberStyles.Integer,
				CultureInfo.InvariantCulture, out long seconds)
			? DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime
			: null;
	}

	/// <summary>
	/// Copies the save folder's files into the snapshot under <paramref name="key"/>, replacing the
	/// last one only once the new copy is whole.
	/// </summary>
	public static bool Take(string saveDirectory, string key, DateTime now, out string error)
	{
		error = string.Empty;
		if (SnapshotDirectory(saveDirectory, key) is not { } directory)
		{
			error = $"'{key}' is not a snapshot key, or '{saveDirectory}' is not a save folder";
			return false;
		}

		if (!File.Exists(Path.Combine(saveDirectory, MainSave)))
		{
			error = $"no {MainSave} in '{saveDirectory}'";
			return false;
		}

		string partial = directory + ".partial";
		try
		{
			if (Directory.Exists(partial))
			{
				Directory.Delete(partial, true);
			}

			Directory.CreateDirectory(partial);
			var metadata = new List<(string Source, long Length, DateTime LastWriteTimeUtc)>();
			foreach (string file in Directory.EnumerateFiles(saveDirectory))
			{
				var before = new FileInfo(file);
				metadata.Add((file, before.Length, before.LastWriteTimeUtc));
				File.Copy(file, Path.Combine(partial, Path.GetFileName(file)));
			}

			foreach ((string source, long length, DateTime lastWriteTimeUtc) in metadata)
			{
				var after = new FileInfo(source);
				if (!after.Exists || after.Length != length || after.LastWriteTimeUtc != lastWriteTimeUtc)
				{
					if (Directory.Exists(partial))
					{
						Directory.Delete(partial, true);
					}

					error = $"'{Path.GetFileName(source)}' changed while the snapshot was being copied";
					return false;
				}
			}

			long seconds = new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc)).ToUnixTimeSeconds();
			WriteDurable(Path.Combine(partial, TakenName), seconds.ToString(CultureInfo.InvariantCulture));
			// The old one is set aside, not deleted, until the new one stands: a crash between leaves one of
			// them readable (Standing).
			string aside = directory + AsideSuffix;
			if (Directory.Exists(directory))
			{
				if (Directory.Exists(aside))
				{
					Directory.Delete(aside, true);
				}

				Directory.Move(directory, aside);
			}

			Directory.Move(partial, directory);
			try
			{
				if (Directory.Exists(aside))
				{
					Directory.Delete(aside, true);
				}
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				// The new snapshot stands; the next take clears the leftover.
			}

			return true;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			error = e.Message;
			return false;
		}
	}

	/// <summary>Whether a staged load is held for this save folder (its own files wait in the hold).</summary>
	public static bool IsStaged(string saveDirectory) =>
		SaveFolder(saveDirectory) is { } folder && Directory.Exists(Path.Combine(folder, HeldName));

	/// <summary>
	/// Puts the snapshot under <paramref name="key"/> into the save folder for the guest's
	/// fail-quest reload: the folder's own files into the hold, the snapshot's in, and its main save
	/// as the fail-quest save too. A hold already there is put back first.
	/// </summary>
	public static bool Stage(string saveDirectory, string key, out string error)
	{
		error = string.Empty;
		if (SnapshotDirectory(saveDirectory, key) is not { } named || SaveFolder(saveDirectory) is not { } folder)
		{
			error = $"'{key}' is not a snapshot key, or '{saveDirectory}' is not a save folder";
			return false;
		}

		string snapshot = Standing(named);

		if (!File.Exists(Path.Combine(snapshot, MainSave)))
		{
			error = $"no snapshot '{key}' for '{Path.GetFileName(saveDirectory)}'";
			return false;
		}

		string held = Path.Combine(folder, HeldName);
		string heldPartial = Path.Combine(folder, HeldPartialName);
		try
		{
			// A hold already there goes back first; inside the try, so a folder that cannot be put
			// back fails the stage instead of escaping it.
			Restore(saveDirectory);

			// The hold first, whole, before anything in the folder changes. It is copied aside and
			// renamed into place, so a crash mid-copy leaves a `.held.partial` that Restore throws
			// away rather than a `.held` whose truncated files Restore would copy over the save.
			if (Directory.Exists(heldPartial))
			{
				Directory.Delete(heldPartial, true);
			}

			Directory.CreateDirectory(heldPartial);
			foreach (string file in Directory.EnumerateFiles(saveDirectory))
			{
				File.Copy(file, Path.Combine(heldPartial, Path.GetFileName(file)), true);
			}

			WriteDurable(Path.Combine(heldPartial, WholeName), "1\n");
			Directory.Move(heldPartial, held);

			var wanted = new HashSet<string>(StringComparer.Ordinal);
			foreach (string file in Directory.EnumerateFiles(snapshot))
			{
				string name = Path.GetFileName(file);
				if (name == TakenName)
				{
					continue;
				}

				wanted.Add(name);
				CopyDurable(file, Path.Combine(saveDirectory, name));
			}

			wanted.Add(FailQuestSave);
			CopyDurable(Path.Combine(snapshot, MainSave), Path.Combine(saveDirectory, FailQuestSave));

			// A file the snapshot did not have (a player-store blob written since) is the hold's.
			foreach (string file in Directory.EnumerateFiles(saveDirectory))
			{
				if (!wanted.Contains(Path.GetFileName(file)))
				{
					File.Delete(file);
				}
			}

			var manifest = new List<string>();
			foreach (string file in Directory.EnumerateFiles(saveDirectory))
			{
				var info = new FileInfo(file);
				manifest.Add(string.Join('\t', info.Name, info.Length.ToString(CultureInfo.InvariantCulture),
					info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture)));
			}

			string manifestPath = Path.Combine(held, ManifestName);
			string manifestTemp = manifestPath + ".tmp";
			WriteDurable(manifestTemp, string.Join('\n', manifest) + "\n");
			File.Move(manifestTemp, manifestPath, overwrite: true);
			return true;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			error = e.Message;
			try
			{
				Restore(saveDirectory);
			}
			catch (Exception back) when (back is IOException or UnauthorizedAccessException)
			{
				// The hold stays for the next start (start_game puts it back before the game reads it).
				error += $"; the save folder could not be put back yet: {back.Message}";
			}

			return false;
		}
	}

	/// <summary>
	/// Puts a save folder back from its hold: a staged file the game has not written since goes
	/// back to the held one (or away, when the folder had none), a file the game wrote since stays,
	/// a held file missing from the folder comes back. Returns how many files changed; 0 with no
	/// hold.
	/// </summary>
	public static int Restore(string saveDirectory)
	{
		if (SaveFolder(saveDirectory) is not { } folder)
		{
			return 0;
		}

		// A hold a crash left half copied: the folder was not touched yet, and its files may be
		// truncated, so it is discarded and never copied back.
		string heldPartial = Path.Combine(folder, HeldPartialName);
		if (Directory.Exists(heldPartial))
		{
			Directory.Delete(heldPartial, true);
		}

		string held = Path.Combine(folder, HeldName);
		if (!Directory.Exists(held))
		{
			return 0;
		}

		// No manifest: staging stopped before the guest could load, so nothing in the folder is the game's.
		Dictionary<string, (long Length, long Ticks)>? staged = null;
		string manifestPath = Path.Combine(held, ManifestName);
		if (File.Exists(manifestPath))
		{
			staged = new Dictionary<string, (long, long)>(StringComparer.Ordinal);
			foreach (string line in File.ReadAllLines(manifestPath))
			{
				string[] parts = line.Split('\t');
				if (parts.Length == 3 &&
					long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long length) &&
					long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks))
				{
					staged[parts[0]] = (length, ticks);
				}
			}
		}

		bool whole = staged is not null || File.Exists(Path.Combine(held, WholeName));
		int restored = 0;
		foreach (string file in Directory.EnumerateFiles(saveDirectory))
		{
			string name = Path.GetFileName(file);
			if (name.EndsWith(CopySuffix, StringComparison.Ordinal))
			{
				// A durable copy a crash cut short: never the game's, never whole.
				File.Delete(file);
				continue;
			}

			var info = new FileInfo(file);
			bool asStaged = staged is null ||
				(staged.TryGetValue(name, out var s) && s.Length == info.Length && s.Ticks == info.LastWriteTimeUtc.Ticks);
			if (!asStaged)
			{
				continue;
			}

			string original = Path.Combine(held, name);
			if (File.Exists(original))
			{
				CopyDurable(original, file);
				restored++;
			}
			else if (whole)
			{
				// A whole hold lacks only what the snapshot brought, with or without a manifest: the
				// fail-quest save staged from the snapshot's main save among them, which must not
				// outlive the load. An older build's hold (no marker, no manifest) may be partial,
				// and then nothing is deleted.
				File.Delete(file);
				restored++;
			}
		}

		foreach (string original in Directory.EnumerateFiles(held))
		{
			string name = Path.GetFileName(original);
			string file = Path.Combine(saveDirectory, name);
			if (name != ManifestName && name != ManifestName + ".tmp" && name != WholeName && !File.Exists(file))
			{
				CopyDurable(original, file);
				restored++;
			}
		}

		Directory.Delete(held, true);
		return restored;
	}

	/// <summary>The suffix of a copy on its way into place (<see cref="CopyDurable"/>).</summary>
	public const string CopySuffix = ".refii-copy";

	/// <summary>
	/// Copies <paramref name="source"/> over <paramref name="destination"/> so the destination is
	/// always one whole file or the other: into a sibling first, flushed to the disk, then renamed
	/// over it. A crash leaves the old file and a stray copy <see cref="Restore"/> throws away.
	/// </summary>
	public static void CopyDurable(string source, string destination)
	{
		string temp = destination + CopySuffix;
		File.Copy(source, temp, true);
		using (var stream = new FileStream(temp, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
		{
			stream.Flush(true);
		}

		File.Move(temp, destination, overwrite: true);
	}

	/// <summary>Writes <paramref name="text"/> to <paramref name="path"/> and flushes it to the disk before returning.</summary>
	public static void WriteDurable(string path, string text)
	{
		using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
		byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
		stream.Write(bytes, 0, bytes.Length);
		stream.Flush(true);
	}
}
