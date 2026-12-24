using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Refii.Launcher.Updates;

namespace Refii.Launcher.Core;

/// <summary>One file of a graphics card maker: its name, its size and the SHA-256 it must have (hex).</summary>
public sealed record VendorFile(string Name, long Size, string Sha256);

/// <summary>
/// A set of files that a graphics card maker publishes and no package of ours holds: <see cref="Dlss"/> or
/// <see cref="Fsr"/>. The launcher fetches them from the maker's own page and puts them beside the executable, the only
/// place the engine loads them from.
/// </summary>
/// <remarks>
/// NOTHING HALF-INSTALLED: each file is checked against its pinned hash before any is placed, and the one the engine
/// looks for goes last, after an older one was taken away first. Runs off the main thread and touches no Godot object.
/// </remarks>
/// <param name="Title">The dialog's title, English as all of the launcher.</param>
/// <param name="Intro">What the files are for and what happens.</param>
/// <param name="Note">The card they need, and whose they are.</param>
/// <param name="PageButton">The button that opens <paramref name="PageUrl"/>.</param>
/// <param name="PageUrl">The maker's page for the files.</param>
/// <param name="Next">What to do once they are installed.</param>
/// <param name="Install">Fetches them into a folder: progress as (bytes unpacked, bytes in all) from a worker thread. Empty on success, else a short error.</param>
public sealed record VendorFiles(
	string Title, string Intro, string Note, string PageButton, string PageUrl, string Next,
	Func<string, Action<long, long>?, CancellationToken, Task<string>> Install)
{
	/// <summary>The suffix a file has until all of them are checked.</summary>
	internal const string TempSuffix = ".download";

	/// <summary>NVIDIA's files for DLSS, Ray Reconstruction and Frame Generation.</summary>
	public static VendorFiles Dlss { get; } = new(
		"Install DLSS Files",
		"NVIDIA DLSS, Ray Reconstruction and Frame Generation need ten files that do not come with the game. " +
			$"This downloads them from NVIDIA's own page ({DlssFiles.DownloadMegabytes} MB) and puts them beside the game.",
		"You need a GeForce RTX card. The files are NVIDIA's, under NVIDIA's licence.",
		"Open NVIDIA's Page", DlssFiles.PageUrl,
		"Installed. Choose NVIDIA DLSS as the Upscaler, or turn on Frame Generation, then start the game.",
		DlssFiles.InstallAsync);

	/// <summary>AMD's files for FSR 4.</summary>
	public static VendorFiles Fsr { get; } = new(
		"Install FSR 4 Files",
		"AMD FSR 4 needs two files that do not come with the game. " +
			$"This downloads them from AMD's own page ({FsrFiles.DownloadMegabytes} MB) and puts them beside the game.",
		"FSR 4 itself needs a recent Radeon card; every other card gets FSR 3.1 from the same files. They are AMD's, under AMD's licence.",
		"Open AMD's Page", FsrFiles.PageUrl,
		"Installed. Choose AMD FSR 4 as the Upscaler, then start the game.",
		FsrFiles.InstallAsync);

	/// <summary>The error when the maker's download is not what was pinned.</summary>
	internal static string ChangedError(string maker) => $"{maker}'s download is not the one this game was made for. Nothing was installed.";

	/// <summary>Whether every file is in <paramref name="directory"/> at its exact size, so a set from another release counts as missing.</summary>
	public static bool Installed(string directory, IReadOnlyList<VendorFile> files) =>
		files.All(file => new FileInfo(Path.Combine(directory, file.Name)) is { Exists: true } found && found.Length == file.Size);

	/// <summary>Fetches <paramref name="files"/> into <paramref name="directory"/>, all of them or none.</summary>
	/// <param name="files">The files, in the order they are placed. The last says to the engine that the rest are there.</param>
	/// <param name="directory">The executable's folder.</param>
	/// <param name="maker">Whose files they are, for the errors.</param>
	/// <param name="fetch">Hands each file's data to its argument, which is false for a file that is not the pinned one; false when something is not as pinned.</param>
	/// <param name="progress">Called with (bytes unpacked, bytes in all), from a worker thread.</param>
	/// <param name="cancel">Stops the download; nothing is installed then.</param>
	/// <returns>Empty on success, else a short English error for the dialog.</returns>
	internal static async Task<string> InstallAsync(
		IReadOnlyList<VendorFile> files, string directory, string maker,
		Func<Func<Stream, VendorFile, Task<bool>>, CancellationToken, Task<bool>> fetch, Action<long, long>? progress, CancellationToken cancel)
	{
		long total = files.Sum(file => file.Size);
		if (ReleaseInstaller.WriteError(directory) is { Length: > 0 } writeError)
		{
			return writeError;
		}

		if (ReleaseInstaller.FreeBytes(directory) is { } free && free < total + ReleaseInstaller.SpaceMargin)
		{
			return $"There is not enough free disk space for {maker}'s files.";
		}

		try
		{
			long done = 0;
			if (!await fetch((data, file) => SaveAsync(data, file, Path.Combine(directory, file.Name + TempSuffix),
				read => progress?.Invoke(done += read, total), cancel), cancel).ConfigureAwait(false))
			{
				return ChangedError(maker);
			}

			cancel.ThrowIfCancellationRequested();
			return Place(files, directory);
		}
		catch (OperationCanceledException) when (cancel.IsCancellationRequested)
		{
			return "The download was cancelled.";
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException
			or UnauthorizedAccessException or OperationCanceledException)
		{
			return exception is OperationCanceledException
				? "The download timed out. Try again."
				: "The download failed: " + exception.Message;
		}
		finally
		{
			foreach (VendorFile file in files)
			{
				TryDelete(Path.Combine(directory, file.Name + TempSuffix));
			}
		}
	}

	/// <summary>Writes <paramref name="data"/> to <paramref name="path"/>; false when it is not <paramref name="file"/>.</summary>
	private static async Task<bool> SaveAsync(Stream data, VendorFile file, string path, Action<int> report, CancellationToken cancel)
	{
		// Engine_Hash, not System.Security.Cryptography: the platform hash needs OpenSSL, which some builds lack.
		using Refii.Core.Engine_Hash.Incremental hash = Refii.Core.Engine_Hash.CreateIncrementalSha256();
		long written = 0;
		await using (var destination = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
		{
			var buffer = new byte[1 << 16];
			int read;
			while ((read = await data.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
			{
				written += read;
				if (written > file.Size)
				{
					return false;
				}

				hash.AppendData(buffer.AsSpan(0, read));
				await destination.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
				report(read);
			}
		}

		return written == file.Size &&
			string.Equals(Convert.ToHexString(hash.GetHashAndReset()), file.Sha256, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>Moves the checked files into place. Windows refuses while the launcher itself has an older set loaded.</summary>
	private static string Place(IReadOnlyList<VendorFile> files, string directory)
	{
		try
		{
			File.Delete(Path.Combine(directory, files[^1].Name));
			foreach (VendorFile file in files)
			{
				File.Move(Path.Combine(directory, file.Name + TempSuffix), Path.Combine(directory, file.Name), overwrite: true);
			}

			return string.Empty;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return "The files could not be put in place: " + exception.Message +
				" If the game is running, close it. If DLSS or FSR 4 is on, choose another Upscaler and restart the launcher. Then try again.";
		}
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception)
		{
			// Best effort: the engine never loads a file with this suffix, and the next try writes over it.
		}
	}
}
