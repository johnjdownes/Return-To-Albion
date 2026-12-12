using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Refii.Save;

/// <summary>
/// A TITLE'S SAVED GAMES IN A PROFILE, as the Saves page shows them (AAA-35): one card per hero
/// (<c>&lt;Game&gt;/00000001/HeroNNN</c>, its header's display name, when it was written), and the
/// card's Clone, Rename and Delete. Every title alike; the slot limit is the title's own
/// (<see cref="Refii.Core.Engine_Title.SaveSlots"/>).
/// </summary>
/// <remarks>
/// Nothing is lost by a click: Delete moves the save to <c>&lt;Game&gt;/Backups/Deleted/</c> rather
/// than erasing it, a clone copies through a <c>.partial</c> folder that is renamed only once whole,
/// and Rename writes the header's display name alone, in place, its length unchanged.
/// </remarks>
public static class Engine_SaveSlots
{
	/// <summary>The folder in a title's game folder that holds backups and deleted saves.</summary>
	public const string BackupsFolderName = "Backups";

	/// <summary>Where Delete puts a save (inside <see cref="BackupsFolderName"/>).</summary>
	public const string DeletedFolderName = "Deleted";

	/// <summary>The longest display name a header holds: 128 UTF-16 characters.</summary>
	public const int DisplayNameLength = 128;

	private const int DisplayNameOffset = 8;

	/// <summary>One saved game: its package name, folder, header (null when it has none), display name and time.</summary>
	public sealed record Slot(string Name, string Directory, string? Header, string DisplayName, DateTime Modified);

	/// <summary>A title's saved games in a profile, newest first.</summary>
	public static List<Slot> List(string profileDirectory, uint titleId)
	{
		var list = new List<Slot>();
		string saves = Engine_SaveLayout.SaveGames(profileDirectory, titleId);
		if (!System.IO.Directory.Exists(saves))
		{
			return list;
		}

		string headers = Engine_SaveLayout.Headers(profileDirectory, titleId);
		foreach (string package in System.IO.Directory.EnumerateDirectories(saves))
		{
			string name = Path.GetFileName(package);
			if (name.StartsWith('.') || name.EndsWith(".partial", StringComparison.Ordinal))
			{
				continue;
			}

			string header = Path.Combine(headers, name + ".header");
			string? display = File.Exists(header) ? ReadDisplayName(header) : null;
			list.Add(new Slot(name, package, File.Exists(header) ? header : null, display ?? name, Newest(package)));
		}

		return list.OrderByDescending(slot => slot.Modified).ThenBy(slot => slot.Name, StringComparer.Ordinal).ToList();
	}

	/// <summary>The newest write in a package: its own time, or its newest file's.</summary>
	public static DateTime Newest(string directory)
	{
		DateTime newest = System.IO.Directory.GetLastWriteTimeUtc(directory);
		foreach (string file in System.IO.Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
		{
			DateTime time = File.GetLastWriteTimeUtc(file);
			if (time > newest)
			{
				newest = time;
			}
		}

		return newest;
	}

	/// <summary>
	/// Copies a save to the next free package name, its header with it under the new name and the
	/// display name "<paramref name="displayName"/>". Null, with <paramref name="error"/> said, when
	/// the title's slots are full or the copy failed; nothing half-made is left.
	/// </summary>
	public static Slot? Clone(string profileDirectory, uint titleId, Slot slot, string displayName, int slotLimit, out string error)
	{
		error = string.Empty;
		if (List(profileDirectory, titleId).Count >= slotLimit)
		{
			error = $"every save slot ({slotLimit}) is used: delete a save first";
			return null;
		}

		string saves = Engine_SaveLayout.SaveGames(profileDirectory, titleId);
		string headers = Engine_SaveLayout.Headers(profileDirectory, titleId);
		string name = Engine_SaveMigration.FreeName(saves, headers, slot.Name);
		string target = Path.Combine(saves, name);
		string partial = target + ".partial";
		string headerFinal = Path.Combine(headers, name + ".header");
		string headerScratch = headerFinal + ".partial";
		// True once THIS call put the header under its final name; only then may a failure delete it
		// (a header that was there before is never ours to delete).
		bool headerMade = false;
		try
		{
			DeleteIfThere(partial);
			CopyDirectory(slot.Directory, partial);
			if (slot.Header is not null)
			{
				System.IO.Directory.CreateDirectory(headers);
				string header = headerFinal;
				string headerPartial = headerScratch;
				File.Copy(slot.Header, headerPartial, overwrite: true);
				Engine_SaveMigration.RenameHeader(headerPartial, name);
				WriteDisplayName(headerPartial, displayName);
				File.Move(headerPartial, header, overwrite: false);
				headerMade = true;
			}

			System.IO.Directory.Move(partial, target);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// Nothing half-made is left: the header would otherwise stay with no package, and the name
			// would never be free again.
			DeleteIfThere(partial);
			// Separate tries: one failing cleanup must not skip the other. The clone failed already, so the
			// original error is the one to report.
			try
			{
				File.Delete(headerScratch);
			}
			catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
			{
			}

			if (headerMade)
			{
				try
				{
					File.Delete(headerFinal);
				}
				catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
				{
				}
			}

			error = exception.Message;
			return null;
		}

		string? newHeader = slot.Header is null ? null : Path.Combine(headers, name + ".header");
		return new Slot(name, target, newHeader, slot.Header is null ? name : displayName, Newest(target));
	}

	/// <summary>Gives a save a new display name in its header; false when it has no header or the write failed.</summary>
	public static bool Rename(Slot slot, string displayName, out string error)
	{
		error = string.Empty;
		if (slot.Header is null)
		{
			error = "this save has no header to name it";
			return false;
		}

		try
		{
			WriteDisplayName(slot.Header, displayName);
			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			error = exception.Message;
			return false;
		}
	}

	/// <summary>
	/// Moves a save and its header to <c>&lt;Game&gt;/Backups/Deleted/&lt;name&gt; &lt;time&gt;/</c>, out
	/// of the game's list but not erased. Returns where it went, or null with <paramref name="error"/>.
	/// </summary>
	public static string? Delete(string profileDirectory, uint titleId, Slot slot, DateTime now, out string error)
	{
		error = string.Empty;
		string deleted = Path.Combine(Engine_SaveLayout.GameDirectory(profileDirectory, titleId), BackupsFolderName, DeletedFolderName,
			slot.Name + " " + now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture));
		try
		{
			System.IO.Directory.CreateDirectory(deleted);
			System.IO.Directory.Move(slot.Directory, Path.Combine(deleted, slot.Name));
			if (slot.Header is not null && File.Exists(slot.Header))
			{
				File.Move(slot.Header, Path.Combine(deleted, slot.Name + ".header"));
			}

			return deleted;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			error = exception.Message;
			return null;
		}
	}

	/// <summary>A header's display name, or null when it holds none or cannot be read.</summary>
	public static string? ReadDisplayName(string header)
	{
		try
		{
			return Engine_SaveHeader.DisplayName(File.ReadAllBytes(header));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	/// <summary>
	/// Writes a display name into a header's field in place (UTF-16 big-endian, zero-padded to
	/// <see cref="DisplayNameLength"/> characters, longer names cut). A header too short to hold the
	/// field is left alone.
	/// </summary>
	public static void WriteDisplayName(string header, string displayName)
	{
		string name = displayName.Trim();
		if (name.Length > DisplayNameLength)
		{
			name = name[..DisplayNameLength];
		}

		byte[] field = new byte[DisplayNameLength * 2];
		Encoding.BigEndianUnicode.GetBytes(name, 0, name.Length, field, 0);
		using var stream = new FileStream(header, FileMode.Open, FileAccess.ReadWrite);
		if (stream.Length < DisplayNameOffset + field.Length)
		{
			return;
		}

		stream.Position = DisplayNameOffset;
		stream.Write(field);
		stream.Flush(flushToDisk: true);
	}

	/// <summary>Copies a folder and everything in it.</summary>
	public static void CopyDirectory(string source, string destination)
	{
		System.IO.Directory.CreateDirectory(destination);
		foreach (string directory in System.IO.Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
		{
			System.IO.Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
		}

		foreach (string file in System.IO.Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
		{
			File.Copy(file, Path.Combine(destination, Path.GetRelativePath(source, file)), overwrite: true);
		}
	}

	internal static void DeleteIfThere(string directory)
	{
		if (System.IO.Directory.Exists(directory))
		{
			System.IO.Directory.Delete(directory, recursive: true);
		}
	}
}
