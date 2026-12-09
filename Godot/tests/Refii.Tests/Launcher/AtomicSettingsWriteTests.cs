using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GdUnit4;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Launcher;

/// <summary>
/// The player's settings files (the launcher's config and each title's runtime config) are written
/// whole or not at all: a temporary file beside the target replaces it in one rename, so a crash or a
/// locked file never leaves an empty or truncated settings file, and a failed launcher save does not
/// throw out of the UI action that made it.
/// </summary>
[TestSuite]
public class AtomicSettingsWriteTests
{
	private static string NewDirectory()
	{
		string directory = Path.Combine(Refii.Tests.TestTemp.Root, "refii-atomic-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(directory);
		return directory;
	}

	private static string[] Leftovers(string directory) =>
		Directory.GetFiles(directory).Where(f => f.EndsWith(AtomicFile.TemporarySuffix, StringComparison.Ordinal)).ToArray();

	[TestCase]
	public void AWriteReplacesTheFileWholeAndLeavesNoTemporary()
	{
		string directory = NewDirectory();
		try
		{
			string path = Path.Combine(directory, "config.cfg");
			File.WriteAllText(path, "old contents that are longer than the new ones");

			AtomicFile.WriteAllText(path, "new", new UTF8Encoding(false));

			AssertThat(File.ReadAllText(path)).IsEqual("new");
			AssertThat(Leftovers(directory).Length).IsEqual(0);
		}
		finally
		{
			Directory.Delete(directory, true);
		}
	}

	[TestCase]
	public void AWriteSweepsItsOwnStaleTemporariesAndNoOthers()
	{
		string directory = NewDirectory();
		try
		{
			string path = Path.Combine(directory, "save.bin");
			string guid() => Guid.NewGuid().ToString("N");
			string staleOwn = path + "." + guid() + AtomicFile.TemporarySuffix;
			string freshOwn = path + "." + guid() + AtomicFile.TemporarySuffix;
			string staleOther = Path.Combine(directory, "other.bin." + guid() + AtomicFile.TemporarySuffix);
			foreach (string file in new[] { staleOwn, freshOwn, staleOther })
			{
				File.WriteAllText(file, "partial");
			}

			DateTime old = DateTime.UtcNow - AtomicFile.StaleAfter - TimeSpan.FromMinutes(1);
			File.SetLastWriteTimeUtc(staleOwn, old);
			File.SetLastWriteTimeUtc(staleOther, old);

			AtomicFile.WriteAllBytes(path, new byte[] { 1, 2, 3 });

			// A crashed write of this file is gone; one possibly still in flight, and another file's, stay.
			AssertThat(File.Exists(staleOwn)).IsFalse();
			AssertThat(File.Exists(freshOwn)).IsTrue();
			AssertThat(File.Exists(staleOther)).IsTrue();
			AssertThat(File.ReadAllBytes(path)).IsEqual(new byte[] { 1, 2, 3 });
		}
		finally
		{
			Directory.Delete(directory, true);
		}
	}

	[TestCase]
	public void AWriteThatCannotLandThrowsAndLeavesNoTemporary()
	{
		string directory = NewDirectory();
		try
		{
			// The target's name is taken by a directory: the final rename fails.
			string path = Path.Combine(directory, "config.cfg");
			Directory.CreateDirectory(path);

			bool threw = false;
			try
			{
				AtomicFile.WriteAllText(path, "new", new UTF8Encoding(false));
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				threw = true;
			}

			AssertThat(threw).IsTrue();
			AssertThat(Directory.Exists(path)).IsTrue();
			AssertThat(Leftovers(directory).Length).IsEqual(0);
		}
		finally
		{
			Directory.Delete(directory, true);
		}
	}

	[TestCase]
	public void ALauncherSaveThatCannotWriteReportsInsteadOfThrowing()
	{
		string directory = NewDirectory();
		string blocked = Path.Combine(directory, "blocked.cfg");
		string good = Path.Combine(directory, "good.cfg");
		try
		{
			Directory.CreateDirectory(blocked);
			Ini.LoadFromText("[Launcher]\nActiveTitle=refii\n", blocked);
			AssertThat(Ini.Save()).IsFalse();
			AssertThat(Ini.LastSaveError.Length > 0).IsTrue();

			Ini.LoadFromText("[Launcher]\nActiveTitle=refii\n", good);
			AssertThat(Ini.Save()).IsTrue();
			AssertThat(Ini.LastSaveError).IsEqual(string.Empty);
			AssertThat(File.ReadAllText(good)).Contains("ActiveTitle=refii");
			AssertThat(Leftovers(directory).Length).IsEqual(0);
		}
		finally
		{
			Ini.LoadFromText(string.Empty, good);
			Directory.Delete(directory, true);
		}
	}

	[TestCase]
	public void ARuntimeConfigEditLandsWholeAndLeavesNoTemporary()
	{
		string directory = NewDirectory();
		try
		{
			string path = Path.Combine(directory, "refii.toml");
			File.WriteAllText(path, "# settings\nvsync_mode = \"mailbox\"\n");

			bool ok = RuntimeConfig.EditValues(
				path, new Dictionary<string, string> { ["vsync_mode"] = "fifo" }, Array.Empty<string>(), out string error);

			AssertThat(ok).IsTrue();
			AssertThat(error).IsEqual(string.Empty);
			AssertThat(File.ReadAllText(path)).Contains("fifo");
			AssertThat(Leftovers(directory).Length).IsEqual(0);
		}
		finally
		{
			Directory.Delete(directory, true);
		}
	}
}
