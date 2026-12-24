using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Refii.Core;

namespace Refii.Launcher.Core;

/// <summary>
/// "Save Test Report" in the File menu: one zip with what somebody needs to look into a test, so a tester sends one file.
/// Both games' newest logs and settings, the player's surface lists, the newest benchmark results and a page about the PC.
/// The phone has its own (<c>AndroidLogBundle</c>).
/// </summary>
/// <remarks>
/// NOTHING PRIVATE BY ITSELF: no saves, no game files, the online display name is emptied and the player's home folder,
/// which holds their Windows name, is written as <c>~</c>. Runs off the main thread and touches no Godot object.
/// </remarks>
public static class TestReport
{
	/// <summary>The most files of one kind, newest first: the logs of the last few runs.</summary>
	internal const int NewestKept = 12;

	/// <summary>A longer file keeps its start, with the hardware and settings, and its end, with what led up to a crash.</summary>
	internal const int StartBytes = 1 << 20, EndBytes = 15 << 20;

	private const string DisplayNameKey = "rexnet_display_name";
	private static readonly string[] TextSuffixes = { ".log", ".txt", ".json", ".jsonl", ".csv" };

	/// <summary>The files that go in, by their path in the zip.</summary>
	/// <param name="appRoot">The app's folder, whose files keep their place.</param>
	/// <param name="launcherLogs">The folder with the launcher's own engine logs, which go in as <c>launcher/</c>.</param>
	internal static List<(string Name, string Path)> Select(string appRoot, string launcherLogs)
	{
		var files = Newest(appRoot, "logs").ToList();
		foreach (Engine_Title title in Engine_Title.All)
		{
			files.AddRange(Newest(appRoot, "logs/" + title.Folder));
			files.Add(title.ConfigFileName);
			files.Add(Path.ChangeExtension(title.ConfigFileName, ".surfaces.txt"));
		}

		files.AddRange(Newest(appRoot, Engine_BenchmarkReport.FolderName));
		return files.Select(name => (name, Path.Combine(appRoot, name)))
			.Concat(Newest(launcherLogs, string.Empty).Select(name => ("launcher/" + name, Path.Combine(launcherLogs, name))))
			.Where(file => File.Exists(file.Item2)).ToList();
	}

	/// <summary>Writes the zip and returns its path.</summary>
	/// <param name="appRoot">The app's folder (<see cref="Engine_AppRoot.Path"/>).</param>
	/// <param name="launcherLogs">The folder with the launcher's own engine logs.</param>
	/// <param name="folder">Where the zip goes.</param>
	/// <param name="system">The page about the PC, <c>system.txt</c>.</param>
	/// <param name="home">The player's home folder; empty replaces nothing.</param>
	/// <param name="now">The local time it is named by.</param>
	/// <exception cref="IOException">The zip could not be written; nothing is left behind.</exception>
	public static string Write(string appRoot, string launcherLogs, string folder, string system, string home, DateTime now)
	{
		Directory.CreateDirectory(folder);
		string path = Path.Combine(folder, "refii-test-report-" + now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".zip");
		using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
		try
		{
			using var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true);
			Add(zip, "system.txt", Encoding.UTF8.GetBytes(WithoutHome(system, home)));
			var unreadable = new StringBuilder();
			foreach ((string name, string source) in Select(appRoot, launcherLogs))
			{
				try
				{
					// One character per byte, so whatever a log holds comes out as it went in.
					string text = WithoutHome(Encoding.Latin1.GetString(ReadEnds(source, StartBytes, EndBytes)),
						Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(home)));
					Add(zip, name, Encoding.Latin1.GetBytes(name.EndsWith(".toml", StringComparison.Ordinal) ? WithoutDisplayName(text) : text));
				}
				catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
				{
					unreadable.Append(name).Append(": ").AppendLine(WithoutHome(exception.Message, home));
				}
			}

			if (unreadable.Length != 0)
			{
				Add(zip, "unreadable.txt", Encoding.UTF8.GetBytes(unreadable.ToString()));
			}
		}
		catch
		{
			file.Dispose();
			File.Delete(path);
			throw;
		}

		return path;
	}

	/// <summary><paramref name="text"/> with <paramref name="home"/> as <c>~</c>, however its slashes are written. Pure.</summary>
	internal static string WithoutHome(string text, string home)
	{
		home = home.TrimEnd('/', '\\');
		if (home.Length < 4)
		{
			return text; // Not known, or a whole drive.
		}

		foreach (string written in new[] { home.Replace("\\", "\\\\"), home, home.Replace('\\', '/') }.Distinct())
		{
			text = text.Replace(written, "~", StringComparison.OrdinalIgnoreCase);
		}

		return text;
	}

	/// <summary>A settings file's text with the name shown to online friends emptied. Pure.</summary>
	internal static string WithoutDisplayName(string toml) => string.Join('\n', toml.Split('\n').Select(line =>
		line.TrimStart().StartsWith(DisplayNameKey, StringComparison.Ordinal) ? DisplayNameKey + " = \"\"" : line));

	/// <summary>A file's first <paramref name="start"/> and last <paramref name="end"/> bytes in whole lines, or all of it when it is no longer.</summary>
	internal static byte[] ReadEnds(string path, int start, int end)
	{
		// The game or this launcher may still be writing it.
		using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		if (file.Length <= start + end)
		{
			using var whole = new MemoryStream();
			file.CopyTo(whole);
			return whole.ToArray();
		}

		var first = new byte[start];
		file.ReadExactly(first);
		var last = new byte[end];
		file.Seek(-end, SeekOrigin.End);
		file.ReadExactly(last);
		int firstEnd = Array.LastIndexOf(first, (byte)'\n') + 1;
		int lastStart = Array.IndexOf(last, (byte)'\n') + 1;
		return [.. first[..firstEnd], .. "... the middle of this file was left out ...\n"u8, .. last[lastStart..]];
	}

	private static IEnumerable<string> Newest(string appRoot, string folder)
	{
		var directory = new DirectoryInfo(Path.Combine(appRoot, folder));
		return !directory.Exists ? Array.Empty<string>() : directory.EnumerateFiles()
			.Where(file => TextSuffixes.Any(suffix => file.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
				|| file.Name.Contains(suffix + ".", StringComparison.OrdinalIgnoreCase)))
			.OrderByDescending(file => file.LastWriteTimeUtc)
			.ThenBy(file => file.Name, StringComparer.Ordinal)
			.Take(NewestKept)
			.Select(file => folder.Length == 0 ? file.Name : folder + "/" + file.Name);
	}

	private static void Add(ZipArchive zip, string name, byte[] data)
	{
		using Stream stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
		stream.Write(data);
	}
}
