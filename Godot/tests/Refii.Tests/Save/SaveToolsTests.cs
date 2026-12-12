namespace Refii.Tests.Save;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Save;

/// <summary>
/// The save and profile manager (9B-5a AAA-35): export and import round trips through the shared
/// archive, rolling backups, the slot cards' clone, rename and delete, profile switching, the
/// pre-patch backups, and the crash-safe writes (a copy cut short is never taken for a backup or a
/// save). Every tree is synthetic, under the test temp root.
/// </summary>
[TestSuite]
public class SaveToolsTests
{
	private const uint Fable2 = 0x4D5307F1;
	private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Local);

	private static string NewRoot()
	{
		string root = Path.Combine(Refii.Tests.TestTemp.Root, "refii-savetools-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		return root;
	}

	private static void Put(string path, string text)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, text);
	}

	/// <summary>A 0x148-byte header: the display name (UTF-16BE at 8) and the package name (ASCII at 0x108).</summary>
	private static byte[] Header(string package, string display)
	{
		byte[] header = new byte[0x148];
		Encoding.BigEndianUnicode.GetBytes(display).CopyTo(header, 8);
		Encoding.ASCII.GetBytes(package).CopyTo(header, 0x108);
		return header;
	}

	/// <summary>A saved game in a profile: its package with two files, and its header.</summary>
	private static string Hero(string profile, string name, string display, string text)
	{
		string package = Path.Combine(Engine_SaveLayout.SaveGames(profile, Fable2), name);
		Put(Path.Combine(package, "mainsave.bin"), "main " + text);
		Put(Path.Combine(package, "herosave.bin"), "hero " + text);
		string header = Path.Combine(Engine_SaveLayout.Headers(profile, Fable2), name + ".header");
		Directory.CreateDirectory(Path.GetDirectoryName(header)!);
		File.WriteAllBytes(header, Header(name, display));
		return package;
	}

	private static string NewProfile(string root, string name = "Player")
	{
		string profile = Path.Combine(root, name);
		Engine_SaveProfiles.WriteIdFile(profile, Guid.NewGuid().ToString("N"), provisional: false);
		Put(Path.Combine(profile, "rexnet", "key.bin"), "secret");
		return profile;
	}

	[TestCase]
	public void AnExportImportsBackWholeOnAnotherMachineKeepingItsOwnIdentity()
	{
		string here = NewRoot();
		string profile = NewProfile(here);
		Hero(profile, "Hero000", "Sparrow", "one");
		Hero(profile, "Hero001", "Reaver", "two");
		string zip = Path.Combine(here, "out.zip");

		Engine_SaveArchive.Inspection exported = Engine_SaveArchive.Export(profile, zip);
		AssertThat(exported.Heroes).IsEqual(2);
		using (ZipArchive archive = ZipFile.OpenRead(zip))
		{
			// The machine's own identity and id never leave it.
			AssertThat(archive.Entries.Any(e => e.FullName.Contains("/rexnet/", StringComparison.Ordinal))).IsFalse();
			AssertThat(archive.Entries.Any(e => e.FullName.EndsWith("/.profile", StringComparison.Ordinal))).IsFalse();
		}

		string there = NewRoot();
		string other = NewProfile(there, "Other");
		Engine_SaveArchive.Result result = Engine_SaveArchive.Import(zip, other, () => throw new InvalidOperationException("nothing to back up"));
		AssertThat(result.Backup).IsNull();
		AssertThat(File.ReadAllText(Path.Combine(Engine_SaveLayout.SaveGames(other, Fable2), "Hero001", "mainsave.bin"))).IsEqual("main two");
		AssertThat(File.ReadAllText(Path.Combine(other, "rexnet", "key.bin"))).IsEqual("secret");
		AssertThat(Engine_SaveProfiles.ReadId(other)).IsNotNull();
	}

	[TestCase]
	public void AnImportBacksTheReplacedSaveUpAndKeepsTheTitlesBackups()
	{
		string root = NewRoot();
		string source = NewProfile(root, "Source");
		Hero(source, "Hero000", "New", "new");
		string zip = Path.Combine(root, "in.zip");
		Engine_SaveArchive.Export(source, zip);

		string profile = NewProfile(root, "Player");
		string old = Hero(profile, "Hero000", "Old", "old");
		AssertThat(Engine_SaveBackups.Take(old, 3, Now)).IsNotNull();
		string backupZip = Path.Combine(root, "before.zip");
		Engine_SaveArchive.Result result = Engine_SaveArchive.Import(zip, profile, () =>
		{
			Engine_SaveArchive.Export(profile, backupZip);
			return backupZip;
		});

		AssertThat(result.Backup).IsEqual(backupZip);
		AssertThat(File.Exists(backupZip)).IsTrue();
		AssertThat(File.ReadAllText(Path.Combine(old, "mainsave.bin"))).IsEqual("main new");
		// The rolling backup of the replaced save is still there, and an export never carries it.
		AssertThat(Engine_SaveBackups.List(old).Count).IsEqual(1);
		using ZipArchive archive = ZipFile.OpenRead(backupZip);
		AssertThat(archive.Entries.Any(e => e.FullName.Contains("/Backups/", StringComparison.Ordinal))).IsFalse();
	}

	[TestCase]
	public void AnArchiveThatIsNotASaveIsRefusedAndChangesNothing()
	{
		string root = NewRoot();
		string profile = NewProfile(root);
		string save = Hero(profile, "Hero000", "Mine", "mine");
		string zip = Path.Combine(root, "junk.zip");
		using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create))
		{
			using StreamWriter writer = new(archive.CreateEntry("readme.txt").Open());
			writer.Write("not a save");
		}

		AssertThrown(() => Engine_SaveArchive.Import(zip, profile, () => "unused")).IsInstanceOf<InvalidDataException>();
		AssertThat(File.ReadAllText(Path.Combine(save, "mainsave.bin"))).IsEqual("main mine");
		AssertThat(Directory.EnumerateDirectories(root, ".import-*").Any()).IsFalse();
	}

	[TestCase]
	public void RollingBackupsKeepTheNewestAndZeroTakesNone()
	{
		string profile = NewProfile(NewRoot());
		string save = Hero(profile, "Hero000", "Sparrow", "v0");
		for (int i = 1; i <= 5; i++)
		{
			File.WriteAllText(Path.Combine(save, "mainsave.bin"), "main v" + i);
			AssertThat(Engine_SaveBackups.Take(save, 3, Now.AddMinutes(i))).IsNotNull();
		}

		List<Engine_SaveBackups.Backup> kept = Engine_SaveBackups.List(save);
		AssertThat(kept.Count).IsEqual(3);
		AssertThat(File.ReadAllText(Path.Combine(kept[0].Directory, "Hero000", "mainsave.bin"))).IsEqual("main v5");
		AssertThat(File.ReadAllText(Path.Combine(kept[2].Directory, "Hero000", "mainsave.bin"))).IsEqual("main v3");
		AssertThat(File.Exists(Path.Combine(kept[0].Directory, "Hero000.header"))).IsTrue();

		AssertThat(Engine_SaveBackups.Take(save, 0, Now.AddHours(1))).IsNull();
		AssertThat(Engine_SaveBackups.List(save).Count).IsEqual(3);
	}

	[TestCase]
	public void TwoSavesInOneSecondKeepBothBackups()
	{
		string profile = NewProfile(NewRoot());
		string save = Hero(profile, "Hero000", "Sparrow", "v0");
		AssertThat(Engine_SaveBackups.Take(save, 5, Now)).IsNotNull();
		AssertThat(Engine_SaveBackups.Take(save, 5, Now)).IsNotNull();
		AssertThat(Engine_SaveBackups.List(save).Count).IsEqual(2);
	}

	[TestCase]
	public void ACopyCutShortIsNeverABackupAndIsClearedAtTheNextOne()
	{
		string profile = NewProfile(NewRoot());
		string save = Hero(profile, "Hero000", "Sparrow", "v0");
		string folder = Engine_SaveBackups.FolderOf(save);
		Put(Path.Combine(folder, "2026-12-10 11-00-00.partial", "Hero000", "mainsave.bin"), "half");

		AssertThat(Engine_SaveBackups.List(save).Count).IsEqual(0);
		Engine_SaveBackups.Take(save, 3, Now);
		AssertThat(Directory.EnumerateDirectories(folder).Count(d => d.EndsWith(".partial", StringComparison.Ordinal))).IsEqual(0);
		AssertThat(Engine_SaveBackups.List(save).Count).IsEqual(1);
	}

	[TestCase]
	public void ARestorePutsTheBackupBackAndKeepsTheSaveItReplaced()
	{
		string profile = NewProfile(NewRoot());
		string save = Hero(profile, "Hero000", "Sparrow", "good");
		Engine_SaveBackups.Take(save, 3, Now);
		File.WriteAllText(Path.Combine(save, "mainsave.bin"), "main broken");

		AssertThat(Engine_SaveBackups.Restore(profile, Fable2, Engine_SaveBackups.List(save)[0], Now.AddMinutes(1), out string error)).IsTrue();
		AssertThat(error).IsEmpty();
		AssertThat(File.ReadAllText(Path.Combine(save, "mainsave.bin"))).IsEqual("main good");
		string deleted = Path.Combine(Engine_SaveLayout.GameDirectory(profile, Fable2), Engine_SaveSlots.BackupsFolderName, Engine_SaveSlots.DeletedFolderName);
		string kept = Directory.EnumerateFiles(deleted, "mainsave.bin", SearchOption.AllDirectories).Single();
		AssertThat(File.ReadAllText(kept)).IsEqual("main broken");
	}

	[TestCase]
	public void TheSlotCardsListCloneRenameAndDelete()
	{
		string profile = NewProfile(NewRoot());
		Hero(profile, "Hero000", "Sparrow", "one");
		List<Engine_SaveSlots.Slot> slots = Engine_SaveSlots.List(profile, Fable2);
		AssertThat(slots.Count).IsEqual(1);
		AssertThat(slots[0].DisplayName).IsEqual("Sparrow");

		Engine_SaveSlots.Slot? copy = Engine_SaveSlots.Clone(profile, Fable2, slots[0], "Sparrow (copy)", 10, out string error);
		AssertThat(error).IsEmpty();
		AssertThat(copy!.Name).IsEqual("Hero001");
		AssertThat(File.ReadAllText(Path.Combine(copy.Directory, "herosave.bin"))).IsEqual("hero one");
		AssertThat(Engine_SaveSlots.ReadDisplayName(copy.Header!)).IsEqual("Sparrow (copy)");
		AssertThat(Encoding.ASCII.GetString(File.ReadAllBytes(copy.Header!), 0x108, 7)).IsEqual("Hero001");

		AssertThat(Engine_SaveSlots.Rename(copy, "Second Hero", out _)).IsTrue();
		AssertThat(Engine_SaveSlots.List(profile, Fable2).Single(s => s.Name == "Hero001").DisplayName).IsEqual("Second Hero");
		// The rename writes the display name alone: the package name beside it is untouched.
		AssertThat(Encoding.ASCII.GetString(File.ReadAllBytes(copy.Header!), 0x108, 7)).IsEqual("Hero001");

		string? moved = Engine_SaveSlots.Delete(profile, Fable2, copy, Now, out error);
		AssertThat(moved).IsNotNull();
		AssertThat(Directory.Exists(copy.Directory)).IsFalse();
		AssertThat(File.Exists(Path.Combine(moved!, "Hero001", "herosave.bin"))).IsTrue();
		AssertThat(File.Exists(Path.Combine(moved!, "Hero001.header"))).IsTrue();
		AssertThat(Engine_SaveSlots.List(profile, Fable2).Count).IsEqual(1);
	}

	[TestCase]
	public void ACloneIsRefusedWhenEverySlotIsUsedAndLeavesNothingHalfMade()
	{
		string profile = NewProfile(NewRoot());
		Hero(profile, "Hero000", "A", "a");
		Hero(profile, "Hero001", "B", "b");
		Engine_SaveSlots.Slot slot = Engine_SaveSlots.List(profile, Fable2)[0];

		AssertThat(Engine_SaveSlots.Clone(profile, Fable2, slot, "C", 2, out string error)).IsNull();
		AssertThat(error).Contains("slot");
		AssertThat(Directory.GetDirectories(Engine_SaveLayout.SaveGames(profile, Fable2)).Length).IsEqual(2);
	}

	/// <summary>
	/// A clone that fails after its header copy was made (a directory sits where the header goes, which the
	/// name check, looking for a file, does not see) leaves no header partial behind, no package partial,
	/// and does not touch what was there.
	/// </summary>
	[TestCase]
	public void AFailedCloneLeavesNoHeaderPartialBehind()
	{
		string profile = NewProfile(NewRoot());
		Hero(profile, "Hero000", "A", "a");
		Engine_SaveSlots.Slot slot = Engine_SaveSlots.List(profile, Fable2)[0];
		string saves = Engine_SaveLayout.SaveGames(profile, Fable2);
		string headers = Engine_SaveLayout.Headers(profile, Fable2);
		Directory.CreateDirectory(Path.Combine(headers, "Hero001.header"));

		AssertThat(Engine_SaveSlots.Clone(profile, Fable2, slot, "C", 10, out string error)).IsNull();
		AssertThat(error).IsNotEmpty();
		AssertThat(File.Exists(Path.Combine(headers, "Hero001.header.partial"))).IsFalse();
		AssertThat(Directory.Exists(Path.Combine(headers, "Hero001.header"))).IsTrue();
		AssertThat(Directory.Exists(Path.Combine(saves, "Hero001.partial"))).IsFalse();
		AssertThat(Directory.Exists(Path.Combine(saves, "Hero001"))).IsFalse();
		AssertThat(File.Exists(Path.Combine(headers, "Hero000.header"))).IsTrue();
	}

	[TestCase]
	public void ALongDisplayNameIsCutToTheHeadersField()
	{
		string profile = NewProfile(NewRoot());
		Hero(profile, "Hero000", "A", "a");
		Engine_SaveSlots.Slot slot = Engine_SaveSlots.List(profile, Fable2)[0];
		AssertThat(Engine_SaveSlots.Rename(slot, new string('x', 300), out _)).IsTrue();
		AssertThat(Engine_SaveSlots.ReadDisplayName(slot.Header!)!.Length).IsEqual(Engine_SaveSlots.DisplayNameLength);
		AssertThat(Encoding.ASCII.GetString(File.ReadAllBytes(slot.Header!), 0x108, 7)).IsEqual("Hero000");
	}

	[TestCase]
	public void SwitchingProfileChangesTheActiveFolderAndSurvivesAReload()
	{
		string root = NewRoot();
		string first = Engine_SaveProfiles.Ensure(root);
		Engine_SaveProfiles profiles = Engine_SaveProfiles.Load(root);
		Engine_SaveProfiles.Profile second = profiles.Create("Second Player", provisional: false);
		profiles.Save();
		AssertThat(Engine_SaveProfiles.ActiveDirectory(root)).IsEqual(Path.Combine(root, "Second Player"));

		profiles = Engine_SaveProfiles.Load(root);
		profiles.ActiveId = profiles.Profiles.First(p => p.Id != second.Id).Id;
		profiles.Save();
		AssertThat(Engine_SaveProfiles.ActiveDirectory(root)).IsEqual(first);
		AssertThat(Engine_SaveProfiles.Load(root).Profiles.Count).IsEqual(2);
		// The profiles file is written whole: no temporary file is left beside it.
		AssertThat(Directory.EnumerateFiles(root).Select(Path.GetFileName).ToArray()).ContainsExactly(Engine_SaveLayout.ProfilesFileName);
	}

	[TestCase]
	public void APatchBacksEveryProfileWithASaveUpAndKeepsTheNewestFive()
	{
		string root = NewRoot();
		string first = Engine_SaveProfiles.Ensure(root);
		Hero(first, "Hero000", "A", "a");
		Engine_SaveProfiles profiles = Engine_SaveProfiles.Load(root);
		profiles.Create("Empty", provisional: false);
		profiles.Save();

		for (int i = 0; i < 7; i++)
		{
			List<string> written = Engine_SaveBackups.BeforePatch(root, "Fable 2 title update", Now.AddMinutes(i));
			AssertThat(written.Count).IsEqual(1);
		}

		List<string> kept = Engine_SaveBackups.ListPrePatch(root);
		AssertThat(kept.Count).IsEqual(Engine_SaveBackups.PrePatchKeep);
		AssertThat(Path.GetFileName(kept[0])).StartsWith("2026-12-10 12-06-00 Fable 2 title update");
		using ZipArchive zip = ZipFile.OpenRead(kept[0]);
		AssertThat(Engine_SaveArchive.Inspect(zip).Heroes).IsEqual(1);
		// A pre-patch backup folder is never mistaken for a profile.
		AssertThat(Engine_SaveProfiles.Load(root).Profiles.Count).IsEqual(2);
	}

	[TestCase]
	public void AChangedPatchSetBacksUpOnceAndTheSameSetDoesNot()
	{
		string root = NewRoot();
		Hero(Engine_SaveProfiles.Ensure(root), "Hero000", "A", "a");

		AssertThat(Engine_SaveBackups.BeforePatchIfChanged(root, string.Empty, Now).Count).IsEqual(0);
		AssertThat(Engine_SaveBackups.BeforePatchIfChanged(root, "skip_intro=1", Now.AddMinutes(1)).Count).IsEqual(1);
		AssertThat(Engine_SaveBackups.BeforePatchIfChanged(root, "skip_intro=1", Now.AddMinutes(2)).Count).IsEqual(0);
		AssertThat(Engine_SaveBackups.BeforePatchIfChanged(root, "skip_intro=0", Now.AddMinutes(3)).Count).IsEqual(1);
	}

	[TestCase]
	public void TheBackupsSettingIsReadClamped()
	{
		AssertThat(Engine_SaveBackups.KeepOf(new Dictionary<string, string>())).IsEqual(Engine_SaveBackups.DefaultKeep);
		AssertThat(Engine_SaveBackups.KeepOf(new Dictionary<string, string> { [Engine_SaveBackups.Key] = "99" })).IsEqual(10);
		AssertThat(Engine_SaveBackups.KeepOf(new Dictionary<string, string> { [Engine_SaveBackups.Key] = "-4" })).IsEqual(0);
		AssertThat(Engine_SaveBackups.KeepOf(new Dictionary<string, string> { [Engine_SaveBackups.Key] = "x" })).IsEqual(3);
	}
}
