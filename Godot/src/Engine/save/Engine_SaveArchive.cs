using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace Refii.Save;

/// <summary>
/// A SAVE PROFILE AS A ZIP (9B-5a AAA-35): the one format desktop export and import and the phone's
/// save transfer share, so a zip made on either opens on the other. Pure file work, no Godot.
/// </summary>
/// <remarks>
/// <para>Entries sit under <see cref="EntryRoot"/><c>&lt;profile&gt;/</c> (the phone's own layout,
/// <c>files/runtime/assets/saves/</c>). An export made before the save profiles has one content root
/// under <see cref="LegacyEntryRoot"/>; it is migrated into a fresh profile on import.</para>
/// <para>Every entry is checked before anything changes: only paths under the save root, no empty,
/// <c>.</c> or <c>..</c> segment, no absolute or backslashed path, no duplicate, sizes within
/// <see cref="MaxFileBytes"/> and <see cref="MaxTotalBytes"/>, and at least one hero's save header.
/// The profile's own <c>rexnet/</c> identity and <c>.profile</c> id never leave a machine and are
/// never taken in.</para>
/// <para>An import extracts into a fresh staging folder beside the profile, then swaps it in: a failure
/// before the swap leaves the profile untouched, and one during it puts it back.</para>
/// </remarks>
public static class Engine_SaveArchive
{
	/// <summary>Where a profile's files sit in the zip: <c>files/runtime/assets/saves/&lt;profile&gt;/</c>.</summary>
	public const string EntryRoot = "files/runtime/assets/" + Engine_SaveLayout.RootFolderName + "/";

	/// <summary>The one content root of an export made before the save profiles.</summary>
	public const string LegacyEntryRoot = "files/runtime/assets/save/";

	/// <summary>The largest one save file can be.</summary>
	public const long MaxFileBytes = 64L * 1024 * 1024;

	/// <summary>The largest a whole save can be.</summary>
	public const long MaxTotalBytes = 512L * 1024 * 1024;

	/// <summary>The most files a save can hold.</summary>
	public const int MaxFiles = 20000;

	/// <summary>A hero's save header in a profile: <c>&lt;game&gt;/Headers/&lt;type&gt;/HeroNNN.header</c>.</summary>
	private static readonly Regex HeroHeader = new(
		@"\A[^/]+/Headers/[0-9A-Fa-f]{8}/[^/]+\.header\z", RegexOptions.CultureInvariant);

	/// <summary>A hero's save header in a legacy content root: <c>&lt;xuid&gt;/&lt;title&gt;/Headers/&lt;type&gt;/HeroNNN.header</c>.</summary>
	private static readonly Regex LegacyHeroHeader = new(
		@"\A[0-9A-Fa-f]{16}/[0-9A-Fa-f]{8}/Headers/[0-9A-Fa-f]{8}/[^/]+\.header\z", RegexOptions.CultureInvariant);

	/// <summary>What a valid archive's save holds.</summary>
	/// <param name="Files">Save files.</param>
	/// <param name="Bytes">Their size in all.</param>
	/// <param name="Heroes">Hero save headers among them.</param>
	/// <param name="Legacy">Whether it is an export made before the save profiles.</param>
	public sealed record Inspection(int Files, long Bytes, int Heroes, bool Legacy = false);

	/// <summary>What an import did: what it took in, and the backup of the replaced save (null when there was none).</summary>
	public sealed record Result(Inspection Imported, string? Backup);

	/// <summary>Whether a profile-relative path is the machine's own (its RexNet identity or profile id), never archived.</summary>
	public static bool IsPrivate(string relative)
	{
		string first = relative.Split('/')[0];
		return relative == Engine_SaveLayout.ProfileIdFileName || first == Engine_SaveLayout.IdentityFolderName;
	}

	/// <summary>
	/// Whether a profile-relative path is in a title's backups (<c>&lt;Game&gt;/Backups/</c>, the rolling
	/// backups and deleted saves of <see cref="Engine_SaveBackups"/> and <see cref="Engine_SaveSlots"/>):
	/// this machine's safety net, never exported.
	/// </summary>
	public static bool IsBackup(string relative)
	{
		string[] parts = relative.Split('/');
		return parts.Length > 2 && parts[1] == Engine_SaveSlots.BackupsFolderName;
	}

	/// <summary>
	/// A save entry's path inside the profile (below the exporting machine's profile folder), or null
	/// when the entry is not a save file of an export of the save profiles.
	/// </summary>
	/// <exception cref="InvalidDataException">The name is under the save root but unsafe to extract.</exception>
	public static string? SaveRelativePath(string entryName)
	{
		if (Checked(entryName, EntryRoot) is not { } relative)
		{
			return null;
		}

		int slash = relative.IndexOf('/');
		if (slash <= 0)
		{
			return null;
		}

		string inside = relative[(slash + 1)..];
		return IsPrivate(inside) ? null : inside;
	}

	/// <summary>A save entry's path inside an export made before the save profiles, or null.</summary>
	/// <exception cref="InvalidDataException">The name is under the save root but unsafe to extract.</exception>
	public static string? LegacyRelativePath(string entryName)
	{
		if (Checked(entryName, LegacyEntryRoot) is not { } relative)
		{
			return null;
		}

		return relative.Split('/')[0] == Engine_SaveLayout.IdentityFolderName ? null : relative;
	}

	/// <summary>The entry's path below <paramref name="root"/>, checked safe; null when it is not below it or names a folder.</summary>
	private static string? Checked(string entryName, string root)
	{
		if (!entryName.StartsWith(root, StringComparison.Ordinal))
		{
			return null;
		}

		string relative = entryName[root.Length..];
		if (relative.Length == 0 || relative.EndsWith('/'))
		{
			return null;
		}

		if (relative.Contains('\\') || relative.Contains(':') || relative.StartsWith('/') || relative.Length > 400)
		{
			throw new InvalidDataException("The export has an unsafe file name: " + entryName);
		}

		foreach (string segment in relative.Split('/'))
		{
			if (segment.Length == 0 || segment == "." || segment == ".." || segment.Length > 200)
			{
				throw new InvalidDataException("The export has an unsafe file name: " + entryName);
			}
		}

		return relative;
	}

	/// <summary>Whether <paramref name="zip"/> is an export made before the save profiles: it has no entry under <see cref="EntryRoot"/>.</summary>
	private static bool IsLegacy(ZipArchive zip) =>
		!zip.Entries.Any(entry => entry.FullName.StartsWith(EntryRoot, StringComparison.Ordinal));

	private static string? RelativePath(string entryName, bool legacy) =>
		legacy ? LegacyRelativePath(entryName) : SaveRelativePath(entryName);

	/// <summary>Checks every save entry of <paramref name="zip"/> without extracting anything.</summary>
	/// <exception cref="InvalidDataException">The zip holds no save, or an unsafe or oversized one; the message says which.</exception>
	public static Inspection Inspect(ZipArchive zip)
	{
		bool legacy = IsLegacy(zip);
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var profiles = new HashSet<string>(StringComparer.Ordinal);
		int files = 0, heroes = 0;
		long bytes = 0;
		foreach (ZipArchiveEntry entry in zip.Entries)
		{
			if (RelativePath(entry.FullName, legacy) is not { } relative)
			{
				continue;
			}

			if (!legacy)
			{
				profiles.Add(entry.FullName[EntryRoot.Length..].Split('/')[0]);
			}

			if (!seen.Add(relative))
			{
				throw new InvalidDataException("The export has a save file twice: " + relative);
			}

			if (entry.Length < 0 || entry.Length > MaxFileBytes)
			{
				throw new InvalidDataException("The export has a save file too large to be one: " + relative);
			}

			files++;
			bytes += entry.Length;
			if (files > MaxFiles || bytes > MaxTotalBytes)
			{
				throw new InvalidDataException("The export's save is larger than any Fable save.");
			}

			if ((legacy ? LegacyHeroHeader : HeroHeader).IsMatch(relative))
			{
				heroes++;
			}
		}

		if (files == 0)
		{
			throw new InvalidDataException("This export has no save in it.");
		}

		if (profiles.Count > 1)
		{
			throw new InvalidDataException("This export holds more than one save profile.");
		}

		if (heroes == 0)
		{
			throw new InvalidDataException("This export's save folder has no hero's save in it.");
		}

		return new Inspection(files, bytes, heroes, legacy);
	}

	/// <summary>
	/// Writes the profile at <paramref name="profileDirectory"/> into a new zip at <paramref name="zipPath"/>
	/// (every file but its RexNet identity and id), written beside it and moved into place once whole.
	/// Answers what it holds, checked as an import would.
	/// </summary>
	/// <exception cref="InvalidDataException">The profile holds no hero's save.</exception>
	public static Inspection Export(string profileDirectory, string zipPath)
	{
		string profile = Path.GetFileName(Path.TrimEndingDirectorySeparator(profileDirectory));
		var files = new List<(string Path, string Relative)>();
		if (Directory.Exists(profileDirectory))
		{
			foreach (string file in Directory.EnumerateFiles(profileDirectory, "*", SearchOption.AllDirectories))
			{
				string relative = Path.GetRelativePath(profileDirectory, file).Replace(Path.DirectorySeparatorChar, '/');
				if (!IsPrivate(relative) && !IsBackup(relative) && !relative.StartsWith(".", StringComparison.Ordinal))
				{
					files.Add((file, relative));
				}
			}
		}

		files.Sort((a, b) => string.CompareOrdinal(a.Relative, b.Relative));
		string partial = zipPath + ".partial";
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(zipPath))!);
		try
		{
			using (var stream = new FileStream(partial, FileMode.Create, FileAccess.Write))
			using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
			{
				foreach ((string path, string relative) in files)
				{
					zip.CreateEntryFromFile(path, EntryRoot + profile + "/" + relative, CompressionLevel.Optimal);
				}
			}

			Inspection inspection;
			using (ZipArchive written = ZipFile.OpenRead(partial))
			{
				inspection = Inspect(written);
			}

			File.Move(partial, zipPath, overwrite: true);
			return inspection;
		}
		finally
		{
			if (File.Exists(partial))
			{
				File.Delete(partial);
			}
		}
	}

	/// <summary>
	/// Replaces the profile <paramref name="profileDirectory"/> (in the saves root, made when missing) with
	/// the archive at <paramref name="zipPath"/>, calling <paramref name="backup"/> first when there is a save
	/// to replace. A legacy export is migrated into the profile layout (Fable 2's title).
	/// </summary>
	/// <param name="backup">Writes the current save somewhere and answers where; a throw stops the import before anything changes.</param>
	/// <exception cref="InvalidDataException">The archive is not one that can be imported.</exception>
	public static Result Import(string zipPath, string profileDirectory, Func<string> backup)
	{
		string root = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(profileDirectory)))!;
		Directory.CreateDirectory(root);
		using ZipArchive zip = ZipFile.OpenRead(zipPath);
		Inspection inspection = Inspect(zip);

		string staging = Path.Combine(root, ".import-" + Guid.NewGuid().ToString("N"));
		string extracted = inspection.Legacy ? Path.Combine(staging, "legacy") : Path.Combine(staging, "profile");
		Directory.CreateDirectory(extracted);
		try
		{
			foreach (ZipArchiveEntry entry in zip.Entries)
			{
				if (RelativePath(entry.FullName, inspection.Legacy) is not { } relative)
				{
					continue;
				}

				string target = Path.GetFullPath(Path.Combine(extracted, relative.Replace('/', Path.DirectorySeparatorChar)));
				if (!target.StartsWith(extracted + Path.DirectorySeparatorChar, StringComparison.Ordinal))
				{
					throw new InvalidDataException("The export has an unsafe file name: " + entry.FullName);
				}

				Directory.CreateDirectory(Path.GetDirectoryName(target)!);
				using Stream source = entry.Open();
				using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
				CopyBounded(source, output, MaxFileBytes, relative);
			}

			string incoming = Path.Combine(staging, "profile");
			if (inspection.Legacy)
			{
				Engine_SaveMigration.MigrateInto(incoming, new[]
				{
					new Engine_SaveMigration.Source(extracted, "imported", Owned: true, Refii.Core.Engine_Title.Fable2.TitleId),
				}, root, DateTime.Now);
			}

			string? backupPath = HasSaveFiles(profileDirectory) ? backup() : null;
			Swap(profileDirectory, incoming, root);
			if (Directory.Exists(staging))
			{
				TryDelete(staging);
			}

			return new Result(inspection, backupPath);
		}
		catch
		{
			if (Directory.Exists(staging))
			{
				TryDelete(staging);
			}

			throw;
		}
	}

	/// <summary>Copies at most <paramref name="limit"/> bytes, failing when the entry holds more than its header said it would.</summary>
	private static void CopyBounded(Stream source, Stream output, long limit, string name)
	{
		byte[] buffer = new byte[81920];
		long total = 0;
		int read;
		while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
		{
			total += read;
			if (total > limit)
			{
				throw new InvalidDataException("The export has a save file too large to be one: " + name);
			}

			output.Write(buffer, 0, read);
		}
	}

	/// <summary>Moves <paramref name="staging"/> into place as <paramref name="profile"/>, carrying the machine's own <c>rexnet/</c>, <c>.profile</c> and each title's <c>Backups/</c> across.</summary>
	/// <remarks>The current profile is set aside first and put back if any step fails; it is deleted only once the new one stands.</remarks>
	private static void Swap(string profile, string staging, string root)
	{
		string? replaced = null;
		// The machine's own: its identity, its id, and each title's backups (never exported, so an
		// import must not drop them).
		var own = new List<string> { Engine_SaveLayout.IdentityFolderName, Engine_SaveLayout.ProfileIdFileName };
		if (Directory.Exists(profile))
		{
			foreach (string game in Directory.EnumerateDirectories(profile))
			{
				string backups = Path.Combine(Path.GetFileName(game), Engine_SaveSlots.BackupsFolderName);
				if (Directory.Exists(Path.Combine(profile, backups)) && !Exists(Path.Combine(staging, backups)))
				{
					own.Add(backups);
				}
			}
		}

		try
		{
			if (Directory.Exists(profile))
			{
				replaced = Path.Combine(root, ".replaced-" + Guid.NewGuid().ToString("N"));
				Directory.Move(profile, replaced);
				foreach (string name in own)
				{
					string target = Path.Combine(staging, name);
					Directory.CreateDirectory(Path.GetDirectoryName(target)!);
					MoveEntry(Path.Combine(replaced, name), target);
				}
			}

			Directory.Move(staging, profile);
		}
		catch
		{
			if (replaced != null && Directory.Exists(replaced) && !Directory.Exists(profile))
			{
				foreach (string name in own)
				{
					if (!Exists(Path.Combine(replaced, name)))
					{
						MoveEntry(Path.Combine(staging, name), Path.Combine(replaced, name));
					}
				}

				Directory.Move(replaced, profile);
			}

			throw;
		}

		if (replaced != null)
		{
			TryDelete(replaced);
		}
	}

	private static bool Exists(string path) => Directory.Exists(path) || File.Exists(path);

	private static void MoveEntry(string from, string to)
	{
		if (Directory.Exists(from))
		{
			Directory.Move(from, to);
		}
		else if (File.Exists(from))
		{
			File.Move(from, to);
		}
	}

	/// <summary>Whether the profile holds any file but its own identity and id: a save worth backing up.</summary>
	public static bool HasSaveFiles(string profile)
	{
		if (!Directory.Exists(profile))
		{
			return false;
		}

		foreach (string file in Directory.EnumerateFiles(profile, "*", SearchOption.AllDirectories))
		{
			if (!IsPrivate(Path.GetRelativePath(profile, file).Replace(Path.DirectorySeparatorChar, '/')))
			{
				return true;
			}
		}

		return false;
	}

	private static void TryDelete(string folder)
	{
		try
		{
			Directory.Delete(folder, recursive: true);
		}
		catch (Exception)
		{
			// Left for the next start's sweep; the import itself stands.
		}
	}
}
