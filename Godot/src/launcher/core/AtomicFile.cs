using System;
using System.IO;
using System.Text;

namespace Refii.Launcher.Core;

/// <summary>
/// Writes a file whole or not at all: the text goes to a temporary file beside the target, which
/// then replaces it in one rename. A crash, power cut or full disk mid-write leaves the previous
/// file as it was rather than an empty or truncated one — the difference between keeping and
/// losing a player's settings.
/// </summary>
public static class AtomicFile
{
	/// <summary>The temporary files this writes start with the target's name and end with this.</summary>
	public const string TemporarySuffix = ".refii-tmp";

	public static void WriteAllText(string path, string contents, Encoding encoding) =>
		Write(path, stream =>
		{
			using var writer = new StreamWriter(stream, encoding, bufferSize: 1 << 16, leaveOpen: true);
			writer.Write(contents);
		});

	public static void WriteAllBytes(string path, byte[] bytes) =>
		Write(path, stream => stream.Write(bytes, 0, bytes.Length));

	private static void Write(string path, Action<Stream> fill)
	{
		string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}

		// Beside the target, so the rename stays on one volume and is a rename, not a copy. The
		// whole GUID: two writers of one file must never pick the same temporary name.
		string temporary = path + "." + Guid.NewGuid().ToString("N") + TemporarySuffix;
		// Only a file this call made is this call's to delete. If CreateNew collided, the file
		// there belongs to another writer still filling it.
		bool created = false;
		try
		{
			using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				created = true;
				fill(stream);
				stream.Flush(flushToDisk: true);
			}

			File.Move(temporary, path, overwrite: true);
		}
		catch
		{
			if (created)
			{
				try
				{
					File.Delete(temporary);
				}
				catch (Exception)
				{
				}
			}

			throw;
		}
	}
}
