namespace Refii.Tests.Bnk;

using System;
using System.Collections.Generic;
using System.IO;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Bnk;
using Refii.Mods;

/// <summary>
/// Mount fixes on synthetic banks and mod folders: a load-order pin moves every spelling of the path,
/// a mod package's handle is released with the mount, and a bank nested in the title update's bank
/// wins over the game's like the update's other files do.
/// </summary>
[TestSuite]
public class BnkMountFixTests
{
	private static string NewTempDir()
	{
		string dir = Path.Combine(Refii.Tests.TestTemp.Root, "refii_mount_fix_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		// An empty pub-games folder keeps the Flash index on this fixture.
		Directory.CreateDirectory(Path.Combine(dir, "game", "data", Refii.Titles.Fable2.PubGames.PubGamesCatalog.FolderName));
		return dir;
	}

	private static void WriteLoose(string root, string relative, byte[] bytes)
	{
		string path = Path.Combine(root, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllBytes(path, bytes);
	}

	private static byte[]? Read(BnkFileSystem mount, string path) =>
		mount.TryGetFile(path, out BnkFile file) ? file.ReadAllBytes() : null;

	/// <summary>
	/// A pin on `art/x.bin` must also move `data/art/x.bin`: the spellings are separate nodes with their
	/// own alternates, and the guest may read either.
	/// </summary>
	[TestCase]
	public void TestAPinMovesEverySpellingOfThePath()
	{
		string dir = NewTempDir();
		try
		{
			string game = Path.Combine(dir, "game");
			string low = Path.Combine(dir, "low");
			string high = Path.Combine(dir, "high");
			WriteLoose(low, "data/art/x.bin", new byte[] { 1 });
			WriteLoose(high, "data/art/x.bin", new byte[] { 2 });

			using BnkFileSystem mount = BnkFileSystem.Mount(game, overlays: new[] { ("low", low), ("high", high) });
			AssertThat(Read(mount, "art/x.bin")).IsEqual(new byte[] { 2 });
			AssertThat(Read(mount, "data/art/x.bin")).IsEqual(new byte[] { 2 });

			AssertThat(mount.Promote("art/x.bin", "low")).IsTrue();
			AssertThat(Read(mount, "art/x.bin")).IsEqual(new byte[] { 1 });
			AssertThat(Read(mount, "data/art/x.bin")).IsEqual(new byte[] { 1 });
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	/// <summary>The mount keeps each `.f2mod` open for reads, and lets go of them when it is disposed.</summary>
	[TestCase]
	public void TestDisposeClosesTheModPackages()
	{
		string dir = NewTempDir();
		try
		{
			string game = Path.Combine(dir, "game");
			string pack = Path.Combine(dir, "mod.f2mod");
			AssertThat(F2ModPackage.Create(pack, new ModMetadata { Title = "Pack" },
				new List<(string Path, byte[] Bytes)> { ("art/p.bin", new byte[] { 7, 7 }) }, out _)).IsTrue();

			BnkFileSystem mount = BnkFileSystem.Mount(game, overlays: new[] { ("pack", pack) });
			AssertThat(Read(mount, "art/p.bin")).IsEqual(new byte[] { 7, 7 });
			AssertThat(mount.OpenPackageCount).IsEqual(1);
			mount.Dispose();
			AssertThat(mount.OpenPackageCount).IsEqual(0);
			File.Delete(pack);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	/// <summary>
	/// A bank inside the title update's bank wins over the game's copy of the same nested bank, as the
	/// update's plain files do. The update's file is the smaller one, so only the update's own rank (not size) can win.
	/// </summary>
	[TestCase]
	public void TestANestedBankInTheTitleUpdateWinsOverTheGame()
	{
		string dir = NewTempDir();
		try
		{
			string game = Path.Combine(dir, "game");
			string update = Path.Combine(dir, "update");
			Directory.CreateDirectory(update);
			byte[] Nested(byte[] bytes) => BnkWriter.Write(new[] { new BnkWriterEntry { Path = "world/a.bin", Bytes = bytes } });
			File.WriteAllBytes(Path.Combine(game, "outer.bnk"), BnkWriter.Write(new[]
			{
				new BnkWriterEntry { Path = "data/parent.bnk", Bytes = Nested(new byte[] { 1, 2, 3 }) },
			}));
			File.WriteAllBytes(Path.Combine(update, "tu.bnk"), BnkWriter.Write(new[]
			{
				new BnkWriterEntry { Path = "data/parent.bnk", Bytes = Nested(new byte[] { 9 }) },
			}));

			using BnkFileSystem mount = BnkFileSystem.Mount(game, updateRoot: update);
			AssertThat(Read(mount, "world/a.bin")).IsEqual(new byte[] { 9 });
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}
}
