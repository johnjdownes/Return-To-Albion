using System;
using System.Collections.Generic;
using System.IO;
using GdUnit4;
using Refii.Mods;
using static GdUnit4.Assertions;

namespace Refii.Tests.Modding;

/// <summary>
/// A .f2mod whose header or index points outside the file is refused, never read past its end,
/// wrapped around, or cast to a negative length: the metadata, the index and every entry.
/// </summary>
[TestSuite]
public class F2ModPackageBoundsTests
{
	// Header: magic 0, version 4, flags 8, metaOffset 12, metaLength 20, indexOffset 24.
	private const int MetaOffsetAt = 12;
	private const int MetaLengthAt = 20;
	private const int IndexOffsetAt = 24;

	private static string NewPackage(out string root)
	{
		root = Path.Combine(Refii.Tests.TestTemp.Root, "refii-f2mod-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		string path = Path.Combine(root, "bounds.f2mod");
		var meta = new ModMetadata { Title = "Bounds", Version = "1.0.0" };
		var files = new List<(string Path, byte[] Bytes)> { ("data/a.txt", new byte[] { 1, 2, 3 }) };
		AssertThat(F2ModPackage.Create(path, meta, files, out string error)).IsTrue();
		AssertThat(error).IsEmpty();
		return path;
	}

	private static void Poke(string path, int at, byte[] bytes)
	{
		using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite);
		stream.Seek(at, SeekOrigin.Begin);
		stream.Write(bytes, 0, bytes.Length);
	}

	private static void Refused(string path)
	{
		AssertThat(F2ModPackage.TryOpen(path, out F2ModPackage? package, out string error)).IsFalse();
		AssertThat(package).IsNull();
		AssertThat(error).IsNotEmpty();
	}

	[TestCase]
	public void RangesDoNotWrapAround()
	{
		AssertThat(F2ModPackage.FitsIn(ulong.MaxValue - 1, 4, 100)).IsFalse();
		AssertThat(F2ModPackage.FitsIn(96, 4, 100)).IsTrue();
		AssertThat(F2ModPackage.FitsIn(97, 4, 100)).IsFalse();
		AssertThat(F2ModPackage.CheckMetadata(ulong.MaxValue, 16, 100)).IsNotNull();
		AssertThat(F2ModPackage.CheckMetadata(0, uint.MaxValue, ulong.MaxValue)).IsNotNull();
		AssertThat(F2ModPackage.CheckMetadata(0, 0, 0)).IsNull();
	}

	[TestCase]
	public void AWholePackageOpens()
	{
		string path = NewPackage(out string root);
		try
		{
			AssertThat(F2ModPackage.TryOpen(path, out F2ModPackage? package, out string error)).IsTrue();
			using (package)
			{
				AssertThat(package!.Entries.Count).IsEqual(1);
				AssertThat(package.Metadata.Title).IsEqual("Bounds");
			}
			AssertThat(F2ModPackage.TryReadMetadata(path, out ModMetadata meta, out error)).IsTrue();
			AssertThat(meta.Title).IsEqual("Bounds");
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}

	[TestCase]
	public void AnIndexOffsetThatWrapsIsRefused()
	{
		string path = NewPackage(out string root);
		try
		{
			Poke(path, IndexOffsetAt, BitConverter.GetBytes(ulong.MaxValue - 2));
			Refused(path);
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}

	[TestCase]
	public void AMetadataLengthPastTheIntRangeIsRefused()
	{
		string path = NewPackage(out string root);
		try
		{
			Poke(path, MetaLengthAt, BitConverter.GetBytes(uint.MaxValue));
			Refused(path);
			AssertThat(F2ModPackage.TryReadMetadata(path, out _, out string error)).IsFalse();
			AssertThat(error).IsNotEmpty();
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}

	[TestCase]
	public void AMetadataOffsetPastTheEndIsRefusedNotSkipped()
	{
		string path = NewPackage(out string root);
		try
		{
			Poke(path, MetaOffsetAt, BitConverter.GetBytes(ulong.MaxValue - 4));
			Refused(path);
			AssertThat(F2ModPackage.TryReadMetadata(path, out _, out _)).IsFalse();
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}

	[TestCase]
	public void AnEntryPastTheEndIsRefused()
	{
		string path = NewPackage(out string root);
		try
		{
			ulong indexOffset;
			using (var stream = File.OpenRead(path))
			using (var reader = new BinaryReader(stream))
			{
				stream.Seek(IndexOffsetAt, SeekOrigin.Begin);
				indexOffset = reader.ReadUInt64();
			}

			// The one entry: count (4), path length (2), "data/a.txt" (10), then its offset and size.
			int sizeAt = (int)indexOffset + 4 + 2 + "data/a.txt".Length + 8;
			Poke(path, sizeAt, BitConverter.GetBytes(ulong.MaxValue));
			Refused(path);
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}
}
