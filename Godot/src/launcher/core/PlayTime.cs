using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Refii.Core;

namespace Refii.Launcher.Core;

/// <summary>What the launcher remembers of a game's runs.</summary>
/// <param name="Seconds">How long it has run, all runs together.</param>
/// <param name="LastPlayedUtc">When the last run ended; null before the first.</param>
/// <param name="GraphicsDriverStopped">Whether the graphics driver stopped in the last run: the next one records what the card is doing.</param>
public readonly record struct PlayRecord(long Seconds, DateTime? LastPlayedUtc, bool GraphicsDriverStopped);

/// <summary>
/// Play time and the last run of each game, kept in <c>playtime.txt</c> beside the settings: one line per game with its key,
/// its seconds, the time the last run ended and how it ended, apart by tabs.
/// </summary>
/// <remarks>Nothing depends on it: a file that is missing or damaged only starts the count again. It never leaves the PC.</remarks>
public sealed class PlayTime
{
	/// <summary>The file's name.</summary>
	public const string FileName = "playtime.txt";

	private const string DriverStopped = "graphics-driver-stopped";
	private readonly string _path;
	private readonly Dictionary<string, PlayRecord> _records;

	/// <summary>Reads the record in <paramref name="folder"/>.</summary>
	public PlayTime(string folder)
	{
		_path = Path.Combine(folder, FileName);
		string text = string.Empty;
		try
		{
			if (File.Exists(_path))
			{
				text = File.ReadAllText(_path);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The count starts again.
		}

		_records = Parse(text);
	}

	/// <summary>What is known of <paramref name="title"/>.</summary>
	public PlayRecord Of(Engine_Title title) => _records.GetValueOrDefault(title.Key);

	/// <summary>Adds a run of <paramref name="title"/> and writes the file. Returns whether it could be written.</summary>
	public bool Add(Engine_Title title, DateTime startedUtc, DateTime endedUtc, GameEndCause cause)
	{
		long seconds = Math.Max(0, (long)(endedUtc - startedUtc).TotalSeconds);
		_records[title.Key] = new PlayRecord(Of(title).Seconds + seconds, endedUtc, cause == GameEndCause.GraphicsDriver);
		try
		{
			AtomicFile.WriteAllText(_path, Text(_records), new UTF8Encoding(false));
			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	/// <summary><paramref name="seconds"/> for the title card, or empty under a minute. Pure.</summary>
	public static string Describe(long seconds) =>
		seconds < 60 ? string.Empty
		: seconds < 3600 ? LauncherText.Format("launcher.played.minutes", seconds / 60)
		: LauncherText.Format("launcher.played.hours", seconds / 3600, seconds / 60 % 60);

	/// <summary>The records in <paramref name="text"/>; lines it does not know are left out. Pure.</summary>
	internal static Dictionary<string, PlayRecord> Parse(string text)
	{
		var records = new Dictionary<string, PlayRecord>(StringComparer.Ordinal);
		foreach (string line in text.Split('\n'))
		{
			string[] parts = line.TrimEnd('\r').Split('\t');
			if (parts.Length < 3 || parts[0].Length == 0 ||
				!long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long seconds) ||
				!DateTime.TryParse(parts[2], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime last))
			{
				continue;
			}

			records[parts[0]] = new PlayRecord(seconds, last, parts.Length > 3 && parts[3] == DriverStopped);
		}

		return records;
	}

	/// <summary>The file's text for <paramref name="records"/>. Pure.</summary>
	internal static string Text(IReadOnlyDictionary<string, PlayRecord> records)
	{
		var text = new StringBuilder();
		foreach ((string key, PlayRecord record) in records)
		{
			text.Append(key).Append('\t').Append(record.Seconds.ToString(CultureInfo.InvariantCulture)).Append('\t')
				.Append((record.LastPlayedUtc ?? DateTime.UnixEpoch).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
				.Append(record.GraphicsDriverStopped ? "\t" + DriverStopped : string.Empty).Append('\n');
		}

		return text.ToString();
	}
}
