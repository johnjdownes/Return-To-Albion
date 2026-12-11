using System;
using System.Collections.Generic;

namespace Refii.Launcher.Core;

/// <summary>One downloadable file of a model: where it is and the SHA-256 it must have.</summary>
/// <param name="Url">The absolute https URL of the release asset.</param>
/// <param name="Sha256">The file's SHA-256 as 64 hex characters.</param>
public sealed record UpscalerModelFile(string Url, string Sha256)
{
	/// <summary>
	/// Whether this record is real: an https URL with no <see cref="UpscalerModelCatalog.PlaceholderMarker"/>
	/// and a 64-hex-character hash. A placeholder must never reach the network.
	/// </summary>
	public bool IsPinned =>
		Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
		!Url.Contains(UpscalerModelCatalog.PlaceholderMarker, StringComparison.Ordinal) &&
		IsSha256(Sha256);

	private static bool IsSha256(string text)
	{
		if (text.Length != 64)
		{
			return false;
		}

		foreach (char c in text)
		{
			if (!Uri.IsHexDigit(c))
			{
				return false;
			}
		}

		return true;
	}
}

/// <summary>A model the launcher can download: what it is, its licence, and its two files.</summary>
/// <param name="Name">The base name the files are installed under (<c>&lt;Name&gt;.param</c>, <c>&lt;Name&gt;.bin</c>).</param>
/// <param name="Title">The name shown in the model manager.</param>
/// <param name="Licence">The SPDX id of the weights' licence.</param>
/// <param name="About">One or two sentences shown under the title.</param>
/// <param name="Param">The ncnn graph.</param>
/// <param name="Bin">The ncnn weights.</param>
public sealed record UpscalerModelDownload(
	string Name, string Title, string Licence, string About, UpscalerModelFile Param, UpscalerModelFile Bin)
{
	/// <summary>Whether both files are pinned, so the download can run.</summary>
	public bool IsPublished => Param.IsPinned && Bin.IsPinned;
}

/// <summary>
/// The models the launcher offers to download. The URLs and hashes are pinned in code: the
/// launcher fetches only these exact files and checks each against its SHA-256 before installing it.
/// </summary>
/// <remarks>
/// NO WEIGHTS IN THE RELEASE (decided 9 Dec 2026): desktop releases ship the native refii_upscaler
/// library only, and the weights are fetched on request from the project's own GitHub release,
/// or added from a local folder. Converted from the official Real-ESRGAN weights by
/// tools/upscaler/convert_realesr_general_x4v3.py.
/// </remarks>
public static class UpscalerModelCatalog
{
	/// <summary>Marks a URL or hash that has not been filled in yet; such an entry never downloads.</summary>
	public const string PlaceholderMarker = "PLACEHOLDER";

	/// <summary>Every model offered for download, in the order the dialog lists them.</summary>
	public static IReadOnlyList<UpscalerModelDownload> Models { get; } =
	[
		new UpscalerModelDownload(
			"realesr-general-x4v3",
			"Real-ESRGAN general x4 (v3)",
			"BSD-3-Clause",
			"General-purpose 4x model, about 2.4 MB. Converted to ncnn by this project from the official Real-ESRGAN weights.",

			// PLACEHOLDER (Decisions Log D-32): the converted model is not published yet. Publish the
			// .param and .bin made by tools/upscaler/convert_realesr_general_x4v3.py on the project's
			// GitHub release page, then put the asset URLs and the SHA-256 the script prints here.
			// For reference only (the values below stay placeholders until then): a conversion made
			// with torch 2.15.0 and pnnx 20261020, identical across runs, hashed to
			//   .param b41dac5ec6a213cc6983792f5e66b066e906aead0e6eaed9bc4644b281186921
			//   .bin   6e92abc6d75cd0e7f7a0a91e7514bc7694f3cbbfe31a5b2a1bbb04b3ee0bdee2
			new UpscalerModelFile(
				"https://github.com/PLACEHOLDER/PLACEHOLDER/releases/download/upscaler-models-v1/realesr-general-x4v3.param",
				"PLACEHOLDER-SHA256-OF-realesr-general-x4v3.param"),
			new UpscalerModelFile(
				"https://github.com/PLACEHOLDER/PLACEHOLDER/releases/download/upscaler-models-v1/realesr-general-x4v3.bin",
				"PLACEHOLDER-SHA256-OF-realesr-general-x4v3.bin")),
	];
}
