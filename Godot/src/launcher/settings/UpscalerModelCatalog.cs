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
/// tools/upscaler/convert_realesr_general_x4v3.py (general model) and
/// tools/upscaler/convert_realesr_anime_models.py (the two anime models).
/// <para>
/// UPLOAD REQUIRED: the two anime models' files (realesr-animevideov3-x4 and
/// realesrgan-x4plus-anime-6b, .param and .bin) must be uploaded to the upscaler-models-v1 release
/// before their entries work. Until then the download fails with
/// <see cref="UpscalerModelDownloader.NotAvailableError"/> (HTTP 404) and nothing is installed. Every installed name must contain the scale ("x4"),
/// because the native upscaler reads the model scale from the name.
/// </para>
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

			// Published on the project's upscaler-models-v1 release (Decisions Log D-32). Made by
			// tools/upscaler/convert_realesr_general_x4v3.py (torch 2.15.0, pnnx 20261020). A new
			// conversion needs a new release tag, new URLs and new hashes here.
			new UpscalerModelFile(
				"https://github.com/johnjdownes/Return-To-Albion/releases/download/upscaler-models-v1/realesr-general-x4v3.param",
				"b41dac5ec6a213cc6983792f5e66b066e906aead0e6eaed9bc4644b281186921"),
			new UpscalerModelFile(
				"https://github.com/johnjdownes/Return-To-Albion/releases/download/upscaler-models-v1/realesr-general-x4v3.bin",
				"6e92abc6d75cd0e7f7a0a91e7514bc7694f3cbbfe31a5b2a1bbb04b3ee0bdee2")),
		new UpscalerModelDownload(
			"realesr-animevideov3-x4",
			"Real-ESRGAN anime video x4 (v3)",
			"BSD-3-Clause",
			"4x model tuned for drawn and painted art, about 1.2 MB. Roughly twice as fast as the general model, so it suits Fable 2's hand-painted textures when speed matters. Converted to ncnn by this project from the official Real-ESRGAN weights.",
			new UpscalerModelFile(
				"https://github.com/johnjdownes/Return-To-Albion/releases/download/upscaler-models-v1/realesr-animevideov3-x4.param",
				"7ba1e53c63d312abd1aca189518dfd6662ad87a3b348bcd52c0f21178dc80fc4"),
			new UpscalerModelFile(
				"https://github.com/johnjdownes/Return-To-Albion/releases/download/upscaler-models-v1/realesr-animevideov3-x4.bin",
				"3aa6f227bb87747bd3b5387304f0391ed7dbbb35ce9f9efdc15e5bfd14e48643")),
		new UpscalerModelDownload(
			"realesrgan-x4plus-anime-6b",
			"Real-ESRGAN x4plus anime 6B",
			"BSD-3-Clause",
			"4x model for painted art, about 8.5 MB. Highest quality of the three on hand-painted textures, but several times slower than the general model. Converted to ncnn by this project from the official Real-ESRGAN weights.",
			new UpscalerModelFile(
				"https://github.com/johnjdownes/Return-To-Albion/releases/download/upscaler-models-v1/realesrgan-x4plus-anime-6b.param",
				"8fb8b2a113e8310988e147fd1d25f4175766ec52a9416eff358b1ba1f1c5f6ed"),
			new UpscalerModelFile(
				"https://github.com/johnjdownes/Return-To-Albion/releases/download/upscaler-models-v1/realesrgan-x4plus-anime-6b.bin",
				"8ae291bcc76a4c0ef390e3083320de7f3beb43e82df689f6f2e4caa46e93516c")),
	];
}
