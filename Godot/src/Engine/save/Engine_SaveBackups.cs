using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Refii.Save;

/// <summary>
/// ROLLING SAVE BACKUPS (AAA-35, <c>save_backups</c>) and THE BACKUP BEFORE A PATCH (AAA-18).
/// </summary>
/// <remarks>
/// <para>Each time the game writes a save, a copy of it goes to
/// <c>&lt;Game&gt;/Backups/&lt;HeroNNN&gt;/&lt;time&gt;/</c> (the package and its header), and only the
/// newest <c>save_backups</c> of that save are kept; 0 takes none and leaves the old ones be. A copy
/// is written to a <c>.partial</c> folder and renamed only once whole, so a crash mid-copy leaves
/// nothing that looks like a backup.</para>
/// <para>Before a patch or a title update is installed, every profile is exported as one zip
/// (<see cref="Engine_SaveArchive.Export"/>) to <c>&lt;saves&gt;/Backups/</c>, the newest
/// <see cref="PrePatchKeep"/> kept: the Saves page's Import puts one back.</para>
/// </remarks>
public static class Engine_SaveBackups
{
	/// <summary>The setting: how many backups of each save to keep.</summary>
	public const string Key = "save_backups";

	public const int DefaultKeep = 3;
	public const int MaxKeep = 10;

	/// <summary>How many pre-patch archives to keep.</summary>
	public const int PrePatchKeep = 5;

	private const string StampFormat = "yyyy-MM-dd HH-mm-ss";

	/// <summary>One backup of a save: its folder and when it was taken.</summary>
	public sealed record Backup(string Directory, DateTime Taken);

	/// <summary>The setting's value read from a config, clamped to 0..<see cref="MaxKeep"/>.</summary>
	public static int KeepOf(IReadOnlyDictionary<string, string> config) =>
		config.TryGetValue(Key, out string? text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int keep)
			? Math.Clamp(keep, 0, MaxKeep)
			: DefaultKeep;

	/// <summary>Where a save package's backups go: <c>&lt;Game&gt;/Backups/&lt;package&gt;</c>.</summary>
	public static string FolderOf(string saveDirectory)
	{
		string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(saveDirectory));
		string game = Path.GetDirectoryName(Path.GetDirectoryName(full)!)!;
		return Path.Combine(game, Engine_SaveSlots.BackupsFolderName, Path.GetFileName(full));
	}

	/// <summary>A save package's header (<c>&lt;Game&gt;/Headers/00000001/&lt;package&gt;.header</c>).</summary>
	public static string HeaderOf(string saveDirectory)
	{
		string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(saveDirectory));
		string type = Path.GetDirectoryName(full)!;
		string game = Path.GetDirectoryName(type)!;
		return Path.Combine(game, Engine_SaveLayout.HeadersFolderName, Path.GetFileName(type), Path.GetFileName(full) + ".header");
	}

	/// <summary>
	/// Copies a save the game just wrote to a new backup and drops the oldest beyond
	/// <paramref name="keep"/>. Null when <paramref name="keep"/> is 0 or the save is not there.
	/// </summary>
	public static string? Take(string saveDirectory, int keep, DateTime now)
	{
		if (keep <= 0 || !Directory.Exists(saveDirectory))
		{
			return null;
		}

		string folder = FolderOf(saveDirectory);
		string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(saveDirectory)));
		string stamp = now.ToString(StampFormat, CultureInfo.InvariantCulture);
		string target = Path.Combine(folder, stamp);
		for (int n = 2; Directory.Exists(target); n++)
		{
			target = Path.Combine(folder, stamp + " " + n.ToString(CultureInfo.InvariantCulture));
		}

		string partial = target + ".partial";
		try
		{
			Engine_SaveSlots.DeleteIfThere(partial);
			Engine_SaveSlots.CopyDirectory(saveDirectory, Path.Combine(partial, name));
			string header = HeaderOf(saveDirectory);
			if (File.Exists(header))
			{
				File.Copy(header, Path.Combine(partial, name + ".header"), overwrite: true);
			}

			Directory.Move(partial, target);
		}
		catch
		{
			Engine_SaveSlots.DeleteIfThere(partial);
			throw;
		}

		Prune(folder, keep);
		return target;
	}

	/// <summary>A save package's backups, newest first (the <c>.partial</c> of a copy cut short is not one).</summary>
	public static List<Backup> List(string saveDirectory)
	{
		string folder = FolderOf(saveDirectory);
		if (!Directory.Exists(folder))
		{
			return new List<Backup>();
		}

		return Directory.EnumerateDirectories(folder)
			.Where(d => !d.EndsWith(".partial", StringComparison.Ordinal))
			.Select(d => new Backup(d, Directory.GetCreationTimeUtc(d)))
			.OrderByDescending(b => Path.GetFileName(b.Directory), StringComparer.Ordinal)
			.ToList();
	}

	/// <summary>Drops a folder's backups beyond the newest <paramref name="keep"/>, and any copy cut short.</summary>
	public static void Prune(string folder, int keep)
	{
		if (!Directory.Exists(folder))
		{
			return;
		}

		List<string> stamped = Directory.EnumerateDirectories(folder)
			.OrderByDescending(d => Path.GetFileName(d), StringComparer.Ordinal)
			.ToList();
		int kept = 0;
		foreach (string directory in stamped)
		{
			if (directory.EndsWith(".partial", StringComparison.Ordinal) || ++kept > keep)
			{
				Directory.Delete(directory, recursive: true);
			}
		}
	}

	/// <summary>
	/// Puts a backup back in its save's place: the save as it stands goes to the Deleted folder first
	/// (<see cref="Engine_SaveSlots.Delete"/>), so a restore can itself be undone.
	/// </summary>
	public static bool Restore(string profileDirectory, uint titleId, Backup backup, DateTime now, out string error)
	{
		error = string.Empty;
		string? package = Directory.EnumerateDirectories(backup.Directory).FirstOrDefault();
		if (package is null)
		{
			error = "the backup holds no save";
			return false;
		}

		string name = Path.GetFileName(package);
		string saves = Engine_SaveLayout.SaveGames(profileDirectory, titleId);
		string target = Path.Combine(saves, name);
		string header = Path.Combine(Engine_SaveLayout.Headers(profileDirectory, titleId), name + ".header");
		if (Directory.Exists(target))
		{
			var current = new Engine_SaveSlots.Slot(name, target, File.Exists(header) ? header : null, name, now);
			if (Engine_SaveSlots.Delete(profileDirectory, titleId, current, now, out error) is null)
			{
				return false;
			}
		}

		string partial = target + ".partial";
		try
		{
			Engine_SaveSlots.DeleteIfThere(partial);
			Engine_SaveSlots.CopyDirectory(package, partial);
			string backupHeader = Path.Combine(backup.Directory, name + ".header");
			if (File.Exists(backupHeader))
			{
				Directory.CreateDirectory(Path.GetDirectoryName(header)!);
				File.Copy(backupHeader, header, overwrite: true);
			}

			Directory.Move(partial, target);
			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			Engine_SaveSlots.DeleteIfThere(partial);
			error = exception.Message;
			return false;
		}
	}

	/// <summary>Where the pre-patch archives go: <c>&lt;saves&gt;/Backups</c>.</summary>
	public static string PrePatchFolder(string savesRoot) => Path.Combine(savesRoot, Engine_SaveSlots.BackupsFolderName);

	/// <summary>
	/// Exports every profile that holds a save to <c>&lt;saves&gt;/Backups/&lt;label&gt; &lt;time&gt; - &lt;profile&gt;.zip</c>
	/// before a patch or title update (<paramref name="label"/> names it), keeping the newest
	/// <see cref="PrePatchKeep"/> sets. Answers the archives written.
	/// </summary>
	public static List<string> BeforePatch(string savesRoot, string label, DateTime now)
	{
		var written = new List<string>();
		if (!Directory.Exists(savesRoot))
		{
			return written;
		}

		string folder = PrePatchFolder(savesRoot);
		string stamp = now.ToString(StampFormat, CultureInfo.InvariantCulture);
		string safeLabel = Engine_SaveLayout.SanitizeFolderName(label) is { Length: > 0 } safe ? safe : "patch";
		Engine_SaveProfiles profiles = Engine_SaveProfiles.Load(savesRoot);
		foreach (Engine_SaveProfiles.Profile profile in profiles.Profiles)
		{
			string directory = profiles.DirectoryOf(profile);
			if (!Engine_SaveArchive.HasSaveFiles(directory))
			{
				continue;
			}

			string zip = Path.Combine(folder, $"{stamp} {safeLabel} - {profile.Folder}.zip");
			Engine_SaveArchive.Export(directory, zip);
			written.Add(zip);
		}

		PrunePrePatch(folder, PrePatchKeep);
		return written;
	}

	/// <summary>The file that remembers the patch set the last launch ran with (a SHA-256 of it).</summary>
	public const string LastPatchesFileName = "last-patches.txt";

	/// <summary>
	/// Before a launch: when the launcher's patch set differs from the one the last launch ran with,
	/// the saves are backed up (<see cref="BeforePatch"/>, labelled "patches") and the new set
	/// remembered. A first launch with no patch on only remembers. Answers the archives written.
	/// </summary>
	public static List<string> BeforePatchIfChanged(string savesRoot, string patchConfig, DateTime now)
	{
		string folder = PrePatchFolder(savesRoot);
		string marker = Path.Combine(folder, LastPatchesFileName);
		string hash = Refii.Core.Engine_Hash.Sha256Hex(System.Text.Encoding.UTF8.GetBytes(patchConfig));
		string? last = File.Exists(marker) ? File.ReadAllText(marker).Trim() : null;
		if (string.Equals(last, hash, StringComparison.OrdinalIgnoreCase))
		{
			return new List<string>();
		}

		List<string> written = last is null && patchConfig.Trim().Length == 0
			? new List<string>()
			: BeforePatch(savesRoot, "patches", now);
		Directory.CreateDirectory(folder);
		Refii.Launcher.Core.AtomicFile.WriteAllText(marker, hash + "\n", new System.Text.UTF8Encoding(false));
		return written;
	}

	/// <summary>The pre-patch archives, newest first.</summary>
	public static List<string> ListPrePatch(string savesRoot)
	{
		string folder = PrePatchFolder(savesRoot);
		return Directory.Exists(folder)
			? Directory.EnumerateFiles(folder, "*.zip").OrderByDescending(Path.GetFileName, StringComparer.Ordinal).ToList()
			: new List<string>();
	}

	/// <summary>Keeps the archives of the newest <paramref name="keep"/> stamps (a stamp is one patch's set, one zip per profile).</summary>
	private static void PrunePrePatch(string folder, int keep)
	{
		if (!Directory.Exists(folder))
		{
			return;
		}

		List<string> stamps = Directory.EnumerateFiles(folder, "*.zip")
			.Select(f => Path.GetFileName(f)[..Math.Min(StampFormat.Length, Path.GetFileName(f).Length)])
			.Distinct(StringComparer.Ordinal)
			.OrderByDescending(s => s, StringComparer.Ordinal)
			.ToList();
		var dropped = new HashSet<string>(stamps.Skip(keep), StringComparer.Ordinal);
		foreach (string file in Directory.EnumerateFiles(folder, "*.zip"))
		{
			string name = Path.GetFileName(file);
			if (dropped.Contains(name[..Math.Min(StampFormat.Length, name.Length)]))
			{
				File.Delete(file);
			}
		}
	}
}
