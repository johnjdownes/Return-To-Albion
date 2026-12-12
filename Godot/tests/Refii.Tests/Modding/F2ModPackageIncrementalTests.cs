using System;
using System.Collections.Generic;
using System.IO;
using GdUnit4;
using Refii.Mods;
using static GdUnit4.Assertions;

namespace Refii.Tests.Modding;

/// <summary>An incremental save appends past the old index, so an interrupted one leaves the package readable.</summary>
[TestSuite]
public class F2ModPackageIncrementalTests
{
	private static byte[] Read(F2ModPackage package, string path)
	{
		foreach (F2ModEntry entry in package.Entries)
		{
			if (entry.Path.EndsWith(path, StringComparison.OrdinalIgnoreCase))
			{
				return package.ReadEntryBytes(entry);
			}
		}

		throw new InvalidOperationException("missing " + path);
	}

	private static string NewPackage(string root)
	{
		string path = Path.Combine(root, "inc.f2mod");
		var files = new List<(string Path, byte[] Bytes)>
		{
			("data/a.txt", new byte[] { 1, 2, 3 }),
			("data/gone.txt", new byte[] { 9 }),
		};
		AssertThat(F2ModPackage.Create(path, new ModMetadata { Title = "Inc", Version = "1.0.0" }, files, out _)).IsTrue();
		return path;
	}

	[TestCase]
	public void NewEditedAndDeletedEntriesRoundTrip()
	{
		string root = Path.Combine(Refii.Tests.TestTemp.Root, "refii-f2inc-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		try
		{
			string path = NewPackage(root);
			var updates = new List<(string Path, byte[] Bytes)>
			{
				("data/a.txt", new byte[] { 7, 7 }),
				("data/b.txt", new byte[] { 5, 6, 7, 8 }),
			};
			AssertThat(F2ModPackage.IncrementalSync(path, updates, new[] { "data/gone.txt" })).IsTrue();

			AssertThat(F2ModPackage.TryOpen(path, out F2ModPackage? package, out _)).IsTrue();
			using (package)
			{
				AssertThat(package!.Entries.Count).IsEqual(2);
				AssertThat(Read(package, "a.txt")).IsEqual(new byte[] { 7, 7 });
				AssertThat(Read(package, "b.txt")).IsEqual(new byte[] { 5, 6, 7, 8 });
			}

			// The old index is now unreachable bytes, which a defragment reclaims.
			AssertThat(F2ModPackage.CalculateZombieBytes(path)).IsGreater(0UL);
			AssertThat(F2ModPackage.Defragment(path, out _)).IsTrue();
			AssertThat(F2ModPackage.CalculateZombieBytes(path)).IsEqual(0UL);
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}

	/// <summary>A save cut off before the header rewrite leaves the old header, which must still reach the old index.</summary>
	[TestCase]
	public void AnInterruptedSyncLeavesTheOldPackageReadable()
	{
		string root = Path.Combine(Refii.Tests.TestTemp.Root, "refii-f2inc-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		try
		{
			string path = NewPackage(root);
			byte[] oldHeader = new byte[32];
			using (var stream = File.OpenRead(path))
			{
				stream.ReadExactly(oldHeader);
			}

			var updates = new List<(string Path, byte[] Bytes)> { ("data/a.txt", new byte[] { 7, 7, 7, 7, 7, 7, 7, 7 }) };
			AssertThat(F2ModPackage.IncrementalSync(path, updates, new[] { "data/gone.txt" })).IsTrue();

			// Put the old header back: the state a crash just before the header write leaves.
			using (var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite))
			{
				stream.Write(oldHeader, 0, oldHeader.Length);
			}

			AssertThat(F2ModPackage.TryOpen(path, out F2ModPackage? package, out string error)).IsTrue();
			AssertThat(error).IsEmpty();
			using (package)
			{
				AssertThat(package!.Entries.Count).IsEqual(2);
				AssertThat(Read(package, "a.txt")).IsEqual(new byte[] { 1, 2, 3 });
				AssertThat(Read(package, "gone.txt")).IsEqual(new byte[] { 9 });
			}
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}
}
