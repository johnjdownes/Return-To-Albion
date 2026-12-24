using System;
using System.IO;
using System.Text;

namespace Refii.Launcher.Core;

/// <summary>How a run of the game ended, as far as the launcher can tell.</summary>
public enum GameEndCause
{
	/// <summary>The player quit, or the system asked the game to end.</summary>
	Normal,

	/// <summary>The graphics driver stopped or was reset.</summary>
	GraphicsDriver,

	/// <summary>Memory or video memory ran out.</summary>
	OutOfMemory,

	/// <summary>Any other failure.</summary>
	Error,
}

/// <summary>
/// Tells a crash from a normal end, so the launcher can say what happened when the game disappears.
/// </summary>
/// <remarks>
/// Every ordinary end of the game leaves exit code 0 (<see cref="Refii.Game.GameExit.EndChildProcess"/>), so any other code is
/// a failure, apart from the ones a system gives a program it asked to stop, and faults after the player chose to quit. What kind of failure is read from the end of the
/// game's own log: the engine names a lost graphics device there before it ends.
/// </remarks>
public static class GameEnding
{
	/// <summary>How much of the end of the log is read.</summary>
	internal const int TailBytes = 256 * 1024;

	/// <summary>Why a run that ended with <paramref name="exitCode"/> ended. Pure.</summary>
	/// <param name="exitCode">The exit code; null when the system did not say, which counts as normal.</param>
	/// <param name="log">The end of the run's log.</param>
	/// <param name="windows">Whether the code is a Windows one.</param>
	public static GameEndCause CauseOf(int? exitCode, string log, bool windows)
	{
		if (exitCode is not { } code || code == 0 || AskedToStop(code, windows) ||
			log.Contains(Refii.Game.GameExit.QuittingLine, StringComparison.Ordinal))
		{
			return GameEndCause.Normal;
		}

		int driver = log.LastIndexOf("device was lost", StringComparison.OrdinalIgnoreCase);
		if (driver >= 0)
		{
			return log.IndexOf("E_OUTOFMEMORY", driver, StringComparison.Ordinal) >= 0 ? GameEndCause.OutOfMemory : GameEndCause.GraphicsDriver;
		}

		// 137: Linux ends the program that uses the most memory when none is left.
		return (!windows && code == 137) || log.Contains("OutOfMemoryException", StringComparison.Ordinal) ||
			log.Contains("out of memory", StringComparison.OrdinalIgnoreCase)
			? GameEndCause.OutOfMemory
			: GameEndCause.Error;
	}

	/// <summary>Whether <paramref name="code"/> says the system or the player asked the program to end: Ctrl+C, a log-off, a shutdown. Pure.</summary>
	internal static bool AskedToStop(int code, bool windows) => windows
		? unchecked((uint)code) is 0xC000013A or 0x40010004
		: code is 129 or 130 or 143;

	/// <summary><paramref name="code"/> as people search for it: Windows' own codes in hexadecimal. Pure.</summary>
	public static string CodeText(int code) => code is < 0 or > 0xFFFF ? "0x" + unchecked((uint)code).ToString("X8") : code.ToString(System.Globalization.CultureInfo.InvariantCulture);

	/// <summary>The end of the log at <paramref name="path"/>; empty when it cannot be read or is older than <paramref name="startedUtc"/>.</summary>
	public static string LogTail(string path, DateTime startedUtc)
	{
		try
		{
			if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < startedUtc)
			{
				return string.Empty; // An earlier run's.
			}

			using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			file.Seek(-Math.Min(file.Length, TailBytes), SeekOrigin.End);
			using var reader = new StreamReader(file, Encoding.UTF8);
			return reader.ReadToEnd();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return string.Empty;
		}
	}
}
