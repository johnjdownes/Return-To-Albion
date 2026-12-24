using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Refii.Launcher.Updates;

namespace Refii.Launcher.Core;

/// <summary>
/// NVIDIA's files for DLSS, Ray Reconstruction and Frame Generation, which no package of ours holds. A player who wants them has the
/// launcher fetch them from NVIDIA's own release page and put them beside the executable, the only place the
/// engine loads them from.
/// </summary>
/// <remarks>
/// Only the ten files are downloaded, about 58 of the archive's 276 MB (<see cref="RemoteZip"/>), by the rules of
/// <see cref="VendorFiles"/>.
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

	/// <summary>What the ten files take to download, in megabytes.</summary>
	public const int DownloadMegabytes = 58;

	/// <summary>Where the files lie in the archive. Beside them are development builds that draw a watermark.</summary>
	internal const string ArchiveFolder = "bin/x64/";

	/// <summary>The files, in the order they are placed. The last is <see cref="Refii.Core.Engine_Rtx.LibraryName"/>, which says the rest are there.</summary>
	public static readonly IReadOnlyList<VendorFile> All =
	[
		new("nvngx_dlss.dll", 58_956_912, "d00b5b0ab29c3ca101b70c3a5ecb3a01b7ef33766a3383a28a18623083e6123e"),
		new("nvngx_dlssd.dll", 48_343_664, "b49435ae346f227feafe7bbe937d88277ea0ee7323975ec06488f377fdb46cee"),
		new("nvngx_dlssg.dll", 7_506_544, "8d59d49b36410dd6b62fef2503a5871d347415bd85d943fa0848563a95dd50c7"),
		new("sl.common.dll", 843_904, "38eea3b4209afc455636ea372b5933d65fcc13becec6c84d101dcfc4d8648f75"),
		new("sl.dlss.dll", 422_016, "18871eea87c90345da97d8109faa81ea7d5840e8d99b51b55b0e46cfa177f84e"),
		new("sl.dlss_d.dll", 437_376, "8dff36fd063094eb1f659e8d4dcd52c7423859a9c4a3df3796084c48412d60ac"),
		new("sl.dlss_g.dll", 637_056, "3ed9538df724993bea8a050195a6a78b9c8c8a566d5b05ade477aab3c390e90f"),
		new("sl.reflex.dll", 388_736, "443577e869352436ff7ec8f4d9c90418d3e95368436ce219261e0f4f07a38122"),
		new("sl.pcl.dll", 360_064, "5698c38e722318681f215c9fe68e45b9bedd51378acc699d8eee26e961e57770"),
		new(Refii.Core.Engine_Rtx.LibraryName, 652_928, "b1d7395aebd7b9722841d64dcf7433680020b6a8e421f851c16d5ba0c2182edf"),
	];

	/// <summary>Whether every file is in <paramref name="directory"/> at its exact size, so a set from another release counts as missing.</summary>
	public static bool Installed(string directory) => VendorFiles.Installed(directory, All);

	/// <summary>Downloads the files from NVIDIA into <paramref name="directory"/>.</summary>
	/// <param name="directory">The executable's folder.</param>
	/// <param name="progress">Called with (bytes unpacked, bytes in all), from a worker thread.</param>
	/// <param name="cancel">Stops the download; nothing is installed then.</param>
	/// <returns>Empty on success, else a short English error for the dialog.</returns>
	public static Task<string> InstallAsync(string directory, Action<long, long>? progress, CancellationToken cancel) =>
		InstallAsync(new HttpRangeSource(ReleaseInstaller.Client, ArchiveUrl, ArchiveBytes), All, directory, progress, cancel);

	/// <summary>The same for any archive and list of files.</summary>
	internal static Task<string> InstallAsync(
		IRangeSource source, IReadOnlyList<VendorFile> files, string directory, Action<long, long>? progress, CancellationToken cancel) =>
		VendorFiles.InstallAsync(files, directory, "NVIDIA", async (save, token) =>
		{
			if (await RemoteZip.OpenAsync(source, token).ConfigureAwait(false) is not { } archive)
			{
				return false;
			}

			foreach (VendorFile file in files)
			{
				RemoteZip.Entry? entry = archive.Entries.FirstOrDefault(e => e.Name == ArchiveFolder + file.Name);
				if (entry is null || entry.Size != file.Size || !archive.CanRead(entry))
				{
					return false;
				}

				await using Stream extent = await source.OpenRangeAsync(entry.LocalOffset, entry.Extent, token).ConfigureAwait(false);
				await using Stream data = await RemoteZip.OpenEntryDataAsync(extent, entry, token).ConfigureAwait(false);
				if (!await save(data, file).ConfigureAwait(false))
				{
					return false;
				}
			}

			return true;
		}, progress, cancel);
}
