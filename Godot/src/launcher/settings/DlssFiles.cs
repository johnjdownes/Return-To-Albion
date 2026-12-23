using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Refii.Launcher.Updates;

namespace Refii.Launcher.Core;

/// <summary>One of NVIDIA's files: its name, its size and the SHA-256 it must have (hex).</summary>
public sealed record DlssFile(string Name, long Size, string Sha256);

/// <summary>
/// NVIDIA's files for DLSS and Frame Generation, which no package of ours holds. A player who wants them has the
/// launcher fetch them from NVIDIA's own release page and put them beside the executable, the only place the
/// engine loads them from.
/// </summary>
/// <remarks>
/// Only the eight files are downloaded, about 36 of the archive's 276 MB (<see cref="RemoteZip"/>). NOTHING
/// HALF-INSTALLED: each file is checked against its pinned hash before any is placed, and the one the engine looks
/// for goes last, after an older one was taken away first. Runs off the main thread and touches no Godot object.
/// </remarks>
public static class DlssFiles
{
	/// <summary>The Streamline release the engine is built for (<c>tools/godot-engine/build.py</c> has the same one).</summary>
	public const string Version = "2.14.16";

	/// <summary>NVIDIA's page for that release.</summary>
	public const string PageUrl = "https://github.com/NVIDIA-RTX/Streamline/releases/tag/v" + Version;

	/// <summary>NVIDIA's archive on that page.</summary>
	public const string ArchiveUrl =
		"https://github.com/NVIDIA-RTX/Streamline/releases/download/v" + Version + "/streamline-sdk-v" + Version + ".zip";

	/// <summary>The archive's exact length; a different one is not the release we know.</summary>
	public const long ArchiveBytes = 276_016_170;

	/// <summary>What the eight files take to download, in megabytes.</summary>
	public const int DownloadMegabytes = 36;

	/// <summary>Where the files lie in the archive. Beside them are development builds that draw a watermark.</summary>
	internal const string ArchiveFolder = "bin/x64/";

	/// <summary>The suffix a file has until all of them are checked.</summary>
	internal const string TempSuffix = ".download";

	internal const string ChangedError = "NVIDIA's download is not the one this game was made for. Nothing was installed.";

	/// <summary>The files, in the order they are placed. The last is <see cref="Refii.Core.Engine_Rtx.LibraryName"/>, which says the rest are there.</summary>
	public static readonly IReadOnlyList<DlssFile> All =
	[
		new("nvngx_dlss.dll", 58_956_912, "d00b5b0ab29c3ca101b70c3a5ecb3a01b7ef33766a3383a28a18623083e6123e"),
		new("nvngx_dlssg.dll", 7_506_544, "8d59d49b36410dd6b62fef2503a5871d347415bd85d943fa0848563a95dd50c7"),
		new("sl.common.dll", 843_904, "38eea3b4209afc455636ea372b5933d65fcc13becec6c84d101dcfc4d8648f75"),
		new("sl.dlss.dll", 422_016, "18871eea87c90345da97d8109faa81ea7d5840e8d99b51b55b0e46cfa177f84e"),
		new("sl.dlss_g.dll", 637_056, "3ed9538df724993bea8a050195a6a78b9c8c8a566d5b05ade477aab3c390e90f"),
		new("sl.reflex.dll", 388_736, "443577e869352436ff7ec8f4d9c90418d3e95368436ce219261e0f4f07a38122"),
		new("sl.pcl.dll", 360_064, "5698c38e722318681f215c9fe68e45b9bedd51378acc699d8eee26e961e57770"),
		new(Refii.Core.Engine_Rtx.LibraryName, 652_928, "b1d7395aebd7b9722841d64dcf7433680020b6a8e421f851c16d5ba0c2182edf"),
	];

	/// <summary>Whether every file is in <paramref name="directory"/> at its exact size, so a set from another release counts as missing.</summary>
	public static bool Installed(string directory, IReadOnlyList<DlssFile>? files = null) =>
		(files ?? All).All(file => new FileInfo(Path.Combine(directory, file.Name)) is { Exists: true } found && found.Length == file.Size);

	/// <summary>Downloads the files from NVIDIA into <paramref name="directory"/>.</summary>
	/// <param name="directory">The executable's folder.</param>
	/// <param name="progress">Called with (bytes unpacked, bytes in all), from a worker thread.</param>
	/// <param name="cancel">Stops the download; nothing is installed then.</param>
	/// <returns>Empty on success, else a short English error for the dialog.</returns>
	public static Task<string> InstallAsync(string directory, Action<long, long>? progress, CancellationToken cancel) =>
		InstallAsync(new HttpRangeSource(ReleaseInstaller.Client, ArchiveUrl, ArchiveBytes), All, directory, progress, cancel);

	/// <summary>The same for any archive and list of files.</summary>
	internal static async Task<string> InstallAsync(
		IRangeSource source, IReadOnlyList<DlssFile> files, string directory, Action<long, long>? progress, CancellationToken cancel)
	{
		long total = files.Sum(file => file.Size);
		if (ReleaseInstaller.WriteError(directory) is { Length: > 0 } writeError)
		{
			return writeError;
		}

		if (ReleaseInstaller.FreeBytes(directory) is { } free && free < total + ReleaseInstaller.SpaceMargin)
		{
			return "There is not enough free disk space for NVIDIA's files.";
		}

		try
		{
			if (await RemoteZip.OpenAsync(source, cancel).ConfigureAwait(false) is not { } archive)
			{
				return ChangedError;
			}

			long done = 0;
			foreach (DlssFile file in files)
			{
				RemoteZip.Entry? entry = archive.Entries.FirstOrDefault(e => e.Name == ArchiveFolder + file.Name);
				if (entry is null || entry.Size != file.Size || !archive.CanRead(entry))
				{
					return ChangedError;
				}

				await using Stream extent = await source.OpenRangeAsync(entry.LocalOffset, entry.Extent, cancel).ConfigureAwait(false);
				await using Stream data = await RemoteZip.OpenEntryDataAsync(extent, entry, cancel).ConfigureAwait(false);
				if (!await SaveAsync(data, file, Path.Combine(directory, file.Name + TempSuffix),
					read => progress?.Invoke(done += read, total), cancel).ConfigureAwait(false))
				{
					return ChangedError;
				}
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
			foreach (DlssFile file in files)
			{
				TryDelete(Path.Combine(directory, file.Name + TempSuffix));
			}
		}
	}

	/// <summary>Writes <paramref name="data"/> to <paramref name="path"/>; false when it is not <paramref name="file"/>.</summary>
	private static async Task<bool> SaveAsync(Stream data, DlssFile file, string path, Action<int> report, CancellationToken cancel)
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
	private static string Place(IReadOnlyList<DlssFile> files, string directory)
	{
		try
		{
			File.Delete(Path.Combine(directory, files[^1].Name));
			foreach (DlssFile file in files)
			{
				File.Move(Path.Combine(directory, file.Name + TempSuffix), Path.Combine(directory, file.Name), overwrite: true);
			}

			return string.Empty;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return "The files could not be put in place: " + exception.Message +
				" If the game is running, close it. If DLSS is on, choose another Upscaler and restart the launcher. Then try again.";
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
