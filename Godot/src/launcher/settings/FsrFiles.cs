using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Refii.Launcher.Updates;

namespace Refii.Launcher.Core;

/// <summary>AMD's files for FSR 4, from the AMD FSR SDK's own repository, by the rules of <see cref="VendorFiles"/>.</summary>
public static class FsrFiles
{
	/// <summary>The commit of AMD's repository that the engine's headers are from: AMD FSR SDK 2.4.0.</summary>
	public const string Commit = "7539ae8b6568ad29ed78a753404351daf3b5cca7";

	private const string Folder = "/Kits/FidelityFX/signedbin/";

	/// <summary>AMD's page with the two files.</summary>
	public const string PageUrl = "https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/tree/" + Commit + "/Kits/FidelityFX/signedbin";

	/// <summary>Where each file is downloaded from, followed by its name.</summary>
	public const string DownloadUrl = "https://raw.githubusercontent.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/" + Commit + Folder;

	/// <summary>What the two files take to download, in megabytes.</summary>
	public const int DownloadMegabytes = 58;

	/// <summary>The files, in the order they are placed. The last is <see cref="Refii.Core.Engine_Rtx.FsrLibraryName"/>, which loads the other.</summary>
	public static readonly IReadOnlyList<VendorFile> All =
	[
		new("amd_fidelityfx_upscaler_dx12.dll", 57_664_272, "aad4fccccb29084a655f9a4f9f613bd22c8c03fb4a0f8840148cc6543b4ccace"),
		new(Refii.Core.Engine_Rtx.FsrLibraryName, 39_184, "e2191d3c0828be45eb8affd4e3ec0378f2293adc345b772a7170edcf3b021ecb"),
	];

	/// <summary>Whether both files are in <paramref name="directory"/>.</summary>
	public static bool Installed(string directory) => VendorFiles.Installed(directory, All);

	/// <summary>Downloads the files from AMD into <paramref name="directory"/>. Empty on success, else a short English error.</summary>
	public static Task<string> InstallAsync(string directory, Action<long, long>? progress, CancellationToken cancel) =>
		InstallAsync(OpenAsync, All, directory, progress, cancel);

	/// <summary>The same for any source and list of files.</summary>
	internal static Task<string> InstallAsync(
		Func<string, CancellationToken, Task<Stream>> open, IReadOnlyList<VendorFile> files, string directory,
		Action<long, long>? progress, CancellationToken cancel) =>
		VendorFiles.InstallAsync(files, directory, "AMD", async (save, token) =>
		{
			foreach (VendorFile file in files)
			{
				await using Stream data = await open(file.Name, token).ConfigureAwait(false);
				if (!await save(data, file).ConfigureAwait(false))
				{
					return false;
				}
			}

			return true;
		}, progress, cancel);

	private static Task<Stream> OpenAsync(string name, CancellationToken cancel) =>
		ReleaseInstaller.Client.GetStreamAsync(DownloadUrl + name, cancel);
}
