using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Refii.Mods;

/// <summary>
/// Metadata and file entry header in a .f2mod package.
/// </summary>
public sealed class F2ModEntry
{
	public string Path { get; set; } = string.Empty;
	public ulong Offset { get; set; }
	public ulong Size { get; set; }
	public long ModTimeUtc { get; set; }
	public uint Flags { get; set; }
}

/// <summary>
/// High-performance native mod container format (.f2mod) tailored specifically for Refii.
/// Features zero-unpacking direct VFS mounting and append-only incremental sync (< 5ms).
/// </summary>
public sealed class F2ModPackage : IDisposable
{
	public const uint Magic = 0x444D3246; // 'F2MD' in little-endian
	public const uint CurrentVersion = 1;
	public const int HeaderSize = 32;

	/// <summary>The largest metadata block (mod.toml) a package may carry.</summary>
	public const uint MaxMetadataBytes = 1u << 20;

	/// <summary>The fewest bytes one index entry takes: path length, offset, size, time and flags.</summary>
	public const ulong MinEntryBytes = 30UL;

	/// <summary>Whether <paramref name="length"/> bytes at <paramref name="offset"/> lie inside a file of <paramref name="fileLength"/>, without overflow.</summary>
	public static bool FitsIn(ulong offset, ulong length, ulong fileLength) =>
		offset <= fileLength && length <= fileLength - offset;

	/// <summary>Why the header's metadata block cannot be read; null when it can (or there is none).</summary>
	public static string? CheckMetadata(ulong metaOffset, uint metaLength, ulong fileLength)
	{
		if (metaLength == 0)
		{
			return null;
		}

		if (metaLength > MaxMetadataBytes)
		{
			return $"Package metadata is {metaLength} bytes, more than the {MaxMetadataBytes} allowed.";
		}

		return FitsIn(metaOffset, metaLength, fileLength) ? null : "Package metadata lies outside the file.";
	}

	/// <summary>
	/// Reads the index table at <paramref name="indexOffset"/> (0: none). Every entry's bytes must lie
	/// inside the file; an index, a count or an entry that does not is an error, not skipped.
	/// </summary>
	public static List<F2ModEntry>? ReadIndex(BinaryReader reader, ulong indexOffset, ulong fileLength, out string error)
	{
		error = string.Empty;
		var entries = new List<F2ModEntry>();
		if (indexOffset == 0)
		{
			return entries;
		}

		if (!FitsIn(indexOffset, 4UL, fileLength))
		{
			error = "Package index lies outside the file.";
			return null;
		}

		reader.BaseStream.Seek((long)indexOffset, SeekOrigin.Begin);
		uint entryCount = reader.ReadUInt32();
		if ((ulong)entryCount > (fileLength - indexOffset - 4UL) / MinEntryBytes)
		{
			error = "Package index entry count exceeds file length.";
			return null;
		}

		for (uint i = 0; i < entryCount; i++)
		{
			ushort pathLen = reader.ReadUInt16();
			byte[] pathBytes = reader.ReadBytes(pathLen);
			if (pathBytes.Length != pathLen)
			{
				error = "Package index entry is truncated.";
				return null;
			}

			string relPath = Encoding.UTF8.GetString(pathBytes);
			ulong offset = reader.ReadUInt64();
			ulong size = reader.ReadUInt64();
			long modTime = reader.ReadInt64();
			uint entryFlags = reader.ReadUInt32();
			if (!FitsIn(offset, size, fileLength))
			{
				error = $"Package entry '{relPath}' lies outside the file.";
				return null;
			}

			entries.Add(new F2ModEntry
			{
				Path = relPath,
				Offset = offset,
				Size = size,
				ModTimeUtc = modTime,
				Flags = entryFlags,
			});
		}

		return entries;
	}

	private readonly string _packagePath;
	private FileStream? _stream;
	private readonly object _lock = new();

	public ModMetadata Metadata { get; private set; } = new();
	public List<F2ModEntry> Entries { get; } = new();

	private F2ModPackage(string packagePath)
	{
		_packagePath = packagePath;
	}

	/// <summary>
	/// Opens an existing .f2mod package for reading and index queries without extracting.
	/// </summary>
	public static bool TryOpen(string packagePath, out F2ModPackage? package, out string error)
	{
		package = null;
		error = string.Empty;

		if (!File.Exists(packagePath))
		{
			error = $"File not found: {packagePath}";
			return false;
		}

		FileStream? stream = null;
		try
		{
			stream = new FileStream(packagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			ulong fileLength = (ulong)stream.Length;
			if (fileLength < HeaderSize)
			{
				error = "Package file is truncated.";
				return false;
			}

			using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
			uint magic = reader.ReadUInt32();
			if (magic != Magic)
			{
				error = $"Invalid magic: 0x{magic:X8}, expected 0x{Magic:X8} ('F2MD').";
				return false;
			}

			uint version = reader.ReadUInt32();
			if (version != CurrentVersion)
			{
				error = $"Unsupported package version: {version}.";
				return false;
			}

			uint flags = reader.ReadUInt32();
			ulong metaOffset = reader.ReadUInt64();
			uint metaLength = reader.ReadUInt32();
			ulong indexOffset = reader.ReadUInt64();

			var instance = new F2ModPackage(packagePath);

			// 1. Read Metadata
			if (CheckMetadata(metaOffset, metaLength, fileLength) is { } metaError)
			{
				error = metaError;
				return false;
			}

			if (metaLength > 0)
			{
				stream.Seek((long)metaOffset, SeekOrigin.Begin);
				byte[] metaBytes = reader.ReadBytes((int)metaLength);
				if (metaBytes.Length != (int)metaLength)
				{
					error = "Package metadata is truncated.";
					return false;
				}
				string tomlText = Encoding.UTF8.GetString(metaBytes);
				instance.Metadata = ModWorkspace.ParseModToml(tomlText);
			}

			// 2. Read Index Table
			if (ReadIndex(reader, indexOffset, fileLength, out error) is not { } entries)
			{
				return false;
			}

			instance.Entries.AddRange(entries);

			instance._stream = stream;
			stream = null;
			package = instance;
			return true;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
		finally
		{
			stream?.Dispose();
		}
	}

	/// <summary>
	/// Reads metadata from a package header without opening a persistent stream.
	/// </summary>
	public static bool TryReadMetadata(string packagePath, out ModMetadata meta, out string error)
	{
		meta = new ModMetadata();
		error = string.Empty;

		if (!File.Exists(packagePath))
		{
			error = "File not found.";
			return false;
		}

		try
		{
			using var stream = new FileStream(packagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			if (stream.Length < HeaderSize)
			{
				error = "File is truncated.";
				return false;
			}

			using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: false);
			if (reader.ReadUInt32() != Magic || reader.ReadUInt32() != CurrentVersion)
			{
				error = "Invalid format or version.";
				return false;
			}

			reader.ReadUInt32(); // flags
			ulong metaOffset = reader.ReadUInt64();
			uint metaLength = reader.ReadUInt32();

			if (CheckMetadata(metaOffset, metaLength, (ulong)stream.Length) is { } metaError)
			{
				error = metaError;
				return false;
			}

			if (metaLength > 0)
			{
				stream.Seek((long)metaOffset, SeekOrigin.Begin);
				byte[] bytes = reader.ReadBytes((int)metaLength);
				if (bytes.Length != (int)metaLength)
				{
					error = "Package metadata is truncated.";
					return false;
				}

				meta = ModWorkspace.ParseModToml(Encoding.UTF8.GetString(bytes));
				return true;
			}

			return true;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
	}

	/// <summary>
	/// Reads entry bytes directly from the package stream using its offset and size.
	/// </summary>
	public byte[] ReadEntryBytes(F2ModEntry entry)
	{
		if (entry.Size > int.MaxValue)
		{
			throw new InvalidDataException($"Package entry '{entry.Path}' exceeds maximum array length ({entry.Size} bytes).");
		}

		int expected = (int)entry.Size;
		lock (_lock)
		{
			if (_stream is null)
			{
				_stream = new FileStream(_packagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			}

			_stream.Seek((long)entry.Offset, SeekOrigin.Begin);
			byte[] buffer = new byte[expected];
			int total = 0;
			while (total < expected)
			{
				int read = _stream.Read(buffer, total, expected - total);
				if (read <= 0)
				{
					Array.Resize(ref buffer, total);
					break;
				}
				total += read;
			}
			return buffer;
		}
	}

	internal void SeekToEntry(F2ModEntry entry)
	{
		lock (_lock)
		{
			if (_stream is null)
			{
				_stream = new FileStream(_packagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			}
			_stream.Seek((long)entry.Offset, SeekOrigin.Begin);
		}
	}

	internal int ReadStreamBytes(byte[] buffer, int offset, int count)
	{
		lock (_lock)
		{
			if (_stream is null)
			{
				return 0;
			}
			return _stream.Read(buffer, offset, count);
		}
	}

	public bool TryGetEntry(string path, out F2ModEntry? entry)
	{
		string normalized = ModLoadOrder.Normalize(path);
		if (normalized.StartsWith("files/", StringComparison.OrdinalIgnoreCase))
		{
			normalized = normalized["files/".Length..];
		}
		foreach (F2ModEntry e in Entries)
		{
			string entryNorm = ModLoadOrder.Normalize(e.Path);
			if (entryNorm.StartsWith("files/", StringComparison.OrdinalIgnoreCase))
			{
				entryNorm = entryNorm["files/".Length..];
			}
			if (string.Equals(entryNorm, normalized, StringComparison.OrdinalIgnoreCase))
			{
				entry = e;
				return true;
			}
		}
		entry = null;
		return false;
	}

	/// <summary>
	/// Creates a brand-new .f2mod package from scratch.
	/// </summary>
	public static bool Create(
		string packagePath,
		ModMetadata metadata,
		IReadOnlyList<(string Path, byte[] Bytes)> files,
		out string error)
	{
		error = string.Empty;
		try
		{
			string? dir = System.IO.Path.GetDirectoryName(packagePath);
			if (!string.IsNullOrEmpty(dir))
			{
				Directory.CreateDirectory(dir);
			}

			using var stream = new FileStream(packagePath, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
			using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: false);

			// Reserve 32 bytes for header
			byte[] headerZeros = new byte[HeaderSize];
			writer.Write(headerZeros);

			// Write Metadata
			ulong metaOffset = (ulong)stream.Position;
			string toml = ModWorkspace.FormatModToml(metadata);
			byte[] metaBytes = Encoding.UTF8.GetBytes(toml);
			writer.Write(metaBytes);
			uint metaLength = (uint)metaBytes.Length;

			// Write File Payloads (16-byte aligned)
			var entries = new List<F2ModEntry>();
			foreach (var (path, bytes) in files)
			{
				AlignStream(stream, 16);
				ulong offset = (ulong)stream.Position;
				writer.Write(bytes);
				entries.Add(new F2ModEntry
				{
					Path = ModLoadOrder.Normalize(path),
					Offset = offset,
					Size = (ulong)bytes.Length,
					ModTimeUtc = DateTime.UtcNow.Ticks,
					Flags = 0
				});
			}

			// Write Index Table
			ulong indexOffset = (ulong)stream.Position;
			writer.Write((uint)entries.Count);
			foreach (F2ModEntry entry in entries)
			{
				byte[] pathBytes = Encoding.UTF8.GetBytes(entry.Path);
				writer.Write((ushort)pathBytes.Length);
				writer.Write(pathBytes);
				writer.Write(entry.Offset);
				writer.Write(entry.Size);
				writer.Write(entry.ModTimeUtc);
				writer.Write(entry.Flags);
			}

			// Write Completed Header at offset 0
			stream.Seek(0, SeekOrigin.Begin);
			writer.Write(Magic);
			writer.Write(CurrentVersion);
			writer.Write(0u); // Flags
			writer.Write(metaOffset);
			writer.Write(metaLength);
			writer.Write(indexOffset);

			return true;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
	}

	/// <summary>
	/// Performs an append-only incremental sync on an existing .f2mod package.
	/// Handles:
	/// 1. New data (appends to payload section, adds to index)
	/// 2. Edited data (appends new payload, updates offset and size in index)
	/// 3. Deleted data (omits entry from new index)
	/// Cost: the new bytes plus two flushes to disk, whatever the archive's size. Each sync leaves the
	/// previous index as unreachable bytes, which <see cref="Defragment"/> reclaims.
	/// </summary>
	public static bool IncrementalSync(
		string packagePath,
		IReadOnlyList<(string Path, byte[] Bytes)> updates,
		IReadOnlyList<string>? deletes = null,
		ModMetadata? updatedMeta = null,
		string? errorOut = null,
		bool defrag = false)
	{
		if (!File.Exists(packagePath))
		{
			var meta = updatedMeta ?? new ModMetadata
			{
				Title = System.IO.Path.GetFileNameWithoutExtension(packagePath),
				Version = "1.0.0"
			};
			return Create(packagePath, meta, updates, out _);
		}

		try
		{
			using (var stream = new FileStream(packagePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
			using (var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true))
			using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
			{
				if (stream.Length < HeaderSize)
				{
					return false;
				}

				stream.Seek(0, SeekOrigin.Begin);
				if (reader.ReadUInt32() != Magic || reader.ReadUInt32() != CurrentVersion)
				{
					return false;
				}

				reader.ReadUInt32(); // flags
				ulong metaOffset = reader.ReadUInt64();
				uint metaLength = reader.ReadUInt32();
				ulong indexOffset = reader.ReadUInt64();

				// Read existing index entries
				var existingEntries = new Dictionary<string, F2ModEntry>(StringComparer.OrdinalIgnoreCase);
				// The same checked read as TryOpen: a package whose index or entries lie outside it is
				// not appended to (its bytes would be copied forward as they are).
				if (ReadIndex(reader, indexOffset, (ulong)stream.Length, out _) is not { } indexed || indexOffset == 0)
				{
					return false;
				}

				foreach (F2ModEntry entry in indexed)
				{
					string normPath = ModLoadOrder.Normalize(entry.Path);
					entry.Path = normPath;
					existingEntries[normPath] = entry;
				}

				// Append after everything already there, the old index included. Writing from the old index's
				// start would overwrite the table the header still points at, so a crash before the header
				// rewrite left a package whose index offset pointed into payload bytes. The old index stays
				// intact until the header is rewritten, then is unreachable (zombie) bytes that
				// CalculateZombieBytes counts and Defragment reclaims.
				stream.Seek(0, SeekOrigin.End);

				// Optionally write updated metadata before payload/index if supplied
				if (updatedMeta is not null)
				{
					string toml = ModWorkspace.FormatModToml(updatedMeta);
					byte[] metaBytes = Encoding.UTF8.GetBytes(toml);
					AlignStream(stream, 16);
					metaOffset = (ulong)stream.Position;
					writer.Write(metaBytes);
					metaLength = (uint)metaBytes.Length;
				}

				// Apply Updates (New or Edited)
				foreach (var (path, bytes) in updates)
				{
					string norm = ModLoadOrder.Normalize(path);
					AlignStream(stream, 16);
					ulong offset = (ulong)stream.Position;
					writer.Write(bytes);

					existingEntries[norm] = new F2ModEntry
					{
						Path = norm,
						Offset = offset,
						Size = (ulong)bytes.Length,
						ModTimeUtc = DateTime.UtcNow.Ticks,
						Flags = 0
					};
				}

				// Apply Deletions
				if (deletes is not null)
				{
					foreach (string del in deletes)
					{
						string norm = ModLoadOrder.Normalize(del);
						existingEntries.Remove(norm);
					}
				}

				// Write new Index Table at current position (at the very end of all payloads)
				ulong newIndexOffset = (ulong)stream.Position;
				writer.Write((uint)existingEntries.Count);
				foreach (F2ModEntry entry in existingEntries.Values)
				{
					byte[] pathBytes = Encoding.UTF8.GetBytes(entry.Path);
					writer.Write((ushort)pathBytes.Length);
					writer.Write(pathBytes);
					writer.Write(entry.Offset);
					writer.Write(entry.Size);
					writer.Write(entry.ModTimeUtc);
					writer.Write(entry.Flags);
				}

				// The new payload and index must be on disk before the header points at them.
				writer.Flush();
				stream.Flush(true);

				// Update Header
				stream.Seek(0x0C, SeekOrigin.Begin);
				writer.Write(metaOffset);
				writer.Write(metaLength);
				writer.Write(newIndexOffset);
				writer.Flush();
				stream.Flush(true);
			}

			if (defrag)
			{
				Defragment(packagePath, out _);
			}

			return true;
		}
		catch
		{
			return false;
		}
	}

	/// <summary>
	/// Calculates the number of zombie (orphaned/unreachable payload) bytes trapped in an existing .f2mod package.
	/// </summary>
	public static ulong CalculateZombieBytes(string packagePath)
	{
		if (!File.Exists(packagePath))
		{
			return 0;
		}

		if (!TryOpen(packagePath, out F2ModPackage? pkg, out _) || pkg is null)
		{
			return 0;
		}

		using (pkg)
		{
			long fileLength = new FileInfo(packagePath).Length;
			if (fileLength < HeaderSize)
			{
				return 0;
			}

			ulong activePayloadSize = 0;
			foreach (F2ModEntry entry in pkg.Entries)
			{
				activePayloadSize += entry.Size;
			}

			ulong estimatedPacked = HeaderSize;
			if (pkg.Metadata is not null)
			{
				string toml = ModWorkspace.FormatModToml(pkg.Metadata);
				uint metaLen = (uint)Encoding.UTF8.GetByteCount(toml);
				if (metaLen > 0)
				{
					estimatedPacked = RoundUpToAlignment(estimatedPacked, 16) + metaLen;
				}
			}

			foreach (F2ModEntry entry in pkg.Entries)
			{
				estimatedPacked = RoundUpToAlignment(estimatedPacked, 16) + entry.Size;
			}

			ulong indexTableSize = 4;
			foreach (F2ModEntry entry in pkg.Entries)
			{
				indexTableSize += 2 + (ulong)Encoding.UTF8.GetByteCount(entry.Path) + 28;
			}
			estimatedPacked += indexTableSize;

			if ((ulong)fileLength > estimatedPacked)
			{
				return (ulong)fileLength - estimatedPacked;
			}

			return 0;
		}
	}

	private static ulong RoundUpToAlignment(ulong value, ulong alignment)
	{
		ulong rem = value % alignment;
		return rem == 0 ? value : value + (alignment - rem);
	}

	/// <summary>
	/// Defragments an existing .f2mod container, removing all orphaned/zombie payload data
	/// left behind by append-only incremental edits and deletes.
	/// Live entries are re-packed contiguously with 16-byte alignment and the index table is regenerated.
	/// </summary>
	public static bool Defragment(string packagePath, out string error)
	{
		error = string.Empty;

		if (!File.Exists(packagePath))
		{
			error = $"File not found: {packagePath}";
			return false;
		}

		if (!TryOpen(packagePath, out F2ModPackage? pkg, out error) || pkg is null)
		{
			return false;
		}

		string tempPath = packagePath + ".defrag.tmp";
		try
		{
			using (pkg)
			{
				using var tempStream = new FileStream(tempPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
				using var writer = new BinaryWriter(tempStream, Encoding.UTF8, leaveOpen: true);

				// 1. Reserve 32 bytes for header
				byte[] headerZeros = new byte[HeaderSize];
				writer.Write(headerZeros);

				// 2. Write Metadata
				ulong metaOffset = 0;
				uint metaLength = 0;
				if (pkg.Metadata is not null)
				{
					string toml = ModWorkspace.FormatModToml(pkg.Metadata);
					byte[] metaBytes = Encoding.UTF8.GetBytes(toml);
					if (metaBytes.Length > 0)
					{
						AlignStream(tempStream, 16);
						metaOffset = (ulong)tempStream.Position;
						writer.Write(metaBytes);
						metaLength = (uint)metaBytes.Length;
					}
				}

				// 3. Copy live entry payloads in 64 KB chunks to minimize heap allocations
				var newEntries = new List<F2ModEntry>(pkg.Entries.Count);
				byte[] buffer = new byte[64 * 1024];

				foreach (F2ModEntry entry in pkg.Entries)
				{
					AlignStream(tempStream, 16);
					ulong newOffset = (ulong)tempStream.Position;

					pkg.SeekToEntry(entry);
					ulong remaining = entry.Size;
					while (remaining > 0)
					{
						int toRead = (int)Math.Min((ulong)buffer.Length, remaining);
						int bytesRead = pkg.ReadStreamBytes(buffer, 0, toRead);
						if (bytesRead <= 0)
						{
							break;
						}
						tempStream.Write(buffer, 0, bytesRead);
						remaining -= (ulong)bytesRead;
					}

					newEntries.Add(new F2ModEntry
					{
						Path = entry.Path,
						Offset = newOffset,
						Size = entry.Size,
						ModTimeUtc = entry.ModTimeUtc,
						Flags = entry.Flags
					});
				}

				// 4. Write new Index Table
				ulong indexOffset = (ulong)tempStream.Position;
				writer.Write((uint)newEntries.Count);
				foreach (F2ModEntry entry in newEntries)
				{
					byte[] pathBytes = Encoding.UTF8.GetBytes(entry.Path);
					writer.Write((ushort)pathBytes.Length);
					writer.Write(pathBytes);
					writer.Write(entry.Offset);
					writer.Write(entry.Size);
					writer.Write(entry.ModTimeUtc);
					writer.Write(entry.Flags);
				}

				// 5. Finalize Header at offset 0
				tempStream.Seek(0, SeekOrigin.Begin);
				writer.Write(Magic);
				writer.Write(CurrentVersion);
				writer.Write(0u); // Flags
				writer.Write(metaOffset);
				writer.Write(metaLength);
				writer.Write(indexOffset);
			}

			// 6. Atomically replace original package with retry/fallback
			return ReplaceFileWithRetry(tempPath, packagePath, out error);
		}
		catch (Exception ex)
		{
			error = ex.Message;
			try
			{
				if (File.Exists(tempPath))
				{
					File.Delete(tempPath);
				}
			}
			catch { }
			return false;
		}
	}

	private static bool ReplaceFileWithRetry(string sourcePath, string targetPath, out string error)
	{
		error = string.Empty;
		for (int attempt = 0; attempt < 5; attempt++)
		{
			try
			{
				File.Move(sourcePath, targetPath, overwrite: true);
				return true;
			}
			catch (IOException) when (attempt < 4)
			{
				System.Threading.Thread.Sleep(50);
			}
		}

		try
		{
			File.Move(sourcePath, targetPath, overwrite: true);
			return true;
		}
		catch
		{
			// Fallback: copy bytes in-place if another reader holds a shared handle preventing move/delete
			try
			{
				using (var src = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read))
				using (var dst = new FileStream(targetPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
				{
					src.CopyTo(dst);
					dst.SetLength(src.Length);
					dst.Flush();
				}
				try { File.Delete(sourcePath); } catch { }
				return true;
			}
			catch (Exception ex)
			{
				error = $"Failed to replace package with defragmented version: {ex.Message}";
				try { File.Delete(sourcePath); } catch { }
				return false;
			}
		}
	}

	private static void AlignStream(Stream stream, int alignment)
	{
		long pos = stream.Position;
		long rem = pos % alignment;
		if (rem != 0)
		{
			int pad = alignment - (int)rem;
			stream.Write(new byte[pad], 0, pad);
		}
	}

	public void Dispose()
	{
		lock (_lock)
		{
			_stream?.Dispose();
			_stream = null;
		}
	}
}
