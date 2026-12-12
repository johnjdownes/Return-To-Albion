using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Refii.Textures;

namespace Refii.Launcher.Core;

/// <summary>
/// Downloads a catalog model into the models folder: both files to temporaries, each hashed as it
/// streams, both checked against their pinned SHA-256, and only then moved into place.
/// </summary>
/// <remarks>
/// NOTHING HALF-INSTALLED. A model is listed once its .param sits beside its .bin, so the .bin is
/// placed first and the .param last, and only after both have passed their checksum; every failure
/// deletes the temporaries. Replacing an installed model deletes its old .param before the new .bin
/// is placed, so a failure between the two moves leaves the model unlisted, never the old graph
/// beside the new weights. Runs off the main thread and never touches Godot objects: the dialog
/// marshals progress and the result back itself.
/// </remarks>
public static class UpscalerModelDownloader
{
	/// <summary>A model file larger than this is refused: the catalog's models are a few megabytes.</summary>
	public const long MaxFileBytes = 256L << 20;

	/// <summary>The temporary suffix a file streams to before it is checked.</summary>
	public const string TempSuffix = ".download";

	/// <summary>The error for an entry whose URL or hash is still a placeholder.</summary>
	public const string NotPublishedError = "This model has not been published yet.";

	/// <summary>The error when the release has no such file (HTTP 404): the model is listed but not uploaded yet.</summary>
	public const string NotAvailableError = "This model is not available yet: its files are not on the download page. Nothing was installed.";

	/// <summary>The error for a file whose hash is not the pinned one.</summary>
	public const string ChecksumError = "The download did not match its checksum; nothing was installed.";

	private static readonly HttpClient Client = CreateClient();

	private static HttpClient CreateClient()
	{
		var client = new HttpClient();
		client.DefaultRequestHeaders.UserAgent.ParseAdd("refii-launcher");
		client.Timeout = TimeSpan.FromMinutes(10);
		return client;
	}

	/// <summary>Downloads <paramref name="model"/> into <paramref name="modelsDirectory"/>.</summary>
	/// <param name="progress">Called with (bytes so far, total bytes or 0 while unknown) across both files; from a worker thread.</param>
	/// <returns>Empty on success, else a short English error for the dialog.</returns>
	public static async Task<string> DownloadAsync(
		UpscalerModelDownload model, string modelsDirectory, Action<long, long>? progress, CancellationToken cancel)
	{
		// Refused before any network or disk work: a placeholder must never be fetched.
		if (!model.IsPublished)
		{
			return NotPublishedError;
		}

		string urlError = CheckUrl(model.Param.Url);
		if (urlError.Length == 0)
		{
			urlError = CheckUrl(model.Bin.Url);
		}

		if (urlError.Length != 0)
		{
			return urlError;
		}

		if (!Engine_UpscalerModels.IsValidName(model.Name))
		{
			return "The model's name is not valid.";
		}

		string paramFinal = Path.Combine(modelsDirectory, model.Name + ".param");
		string binFinal = Path.Combine(modelsDirectory, model.Name + ".bin");
		string paramTemp = paramFinal + TempSuffix;
		string binTemp = binFinal + TempSuffix;
		try
		{
			Directory.CreateDirectory(modelsDirectory);
			var counter = new ProgressCounter(progress);
			string error = await FetchAsync(model.Param.Url, paramTemp, model.Param.Sha256, counter, cancel).ConfigureAwait(false);
			if (error.Length == 0)
			{
				error = await FetchAsync(model.Bin.Url, binTemp, model.Bin.Sha256, counter, cancel).ConfigureAwait(false);
			}

			// Both files have passed their streamed checksum before either is placed; each is
			// checked once more from disk as it moves, .bin first and .param last.
			if (error.Length == 0)
			{
				// Unlist a model being replaced before its .bin changes: if the .param step then
				// fails, the old .param must not be left beside the new .bin (ncnn would load a
				// mismatched graph). A failed delete throws and nothing is placed.
				File.Delete(paramFinal);
				error = VerifyAndPlace(binTemp, binFinal, model.Bin.Sha256);
			}

			if (error.Length == 0)
			{
				error = VerifyAndPlace(paramTemp, paramFinal, model.Param.Sha256);
			}

			return error;
		}
		catch (OperationCanceledException) when (cancel.IsCancellationRequested)
		{
			return "The download was cancelled.";
		}
		catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException)
		{
			return exception is TaskCanceledException
				? "The download timed out. Try again."
				: "The download failed: " + exception.Message;
		}
		finally
		{
			TryDelete(paramTemp);
			TryDelete(binTemp);
		}
	}

	/// <summary>Empty for a success status, the not-available message for 404, else the refused message.</summary>
	internal static string StatusError(System.Net.HttpStatusCode status)
	{
		if (status == System.Net.HttpStatusCode.NotFound)
		{
			return NotAvailableError;
		}

		int code = (int)status;
		return code is >= 200 and < 300 ? string.Empty : "The download was refused (HTTP " + code + ").";
	}

	/// <summary>Empty for an absolute https URL, else why it is refused.</summary>
	internal static string CheckUrl(string url) =>
		Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length != 0
			? string.Empty
			: "The model's address is not a secure (https) link.";

	/// <summary>
	/// Checks <paramref name="tempPath"/> against <paramref name="expectedSha256"/> (hex, any case)
	/// and moves it over <paramref name="finalPath"/>; on a mismatch deletes it and installs nothing.
	/// </summary>
	/// <returns>Empty when placed, else the error.</returns>
	internal static string VerifyAndPlace(string tempPath, string finalPath, string expectedSha256)
	{
		string error = Verify(tempPath, expectedSha256);
		if (error.Length != 0)
		{
			TryDelete(tempPath);
			return error;
		}

		File.Move(tempPath, finalPath, overwrite: true);
		return string.Empty;
	}

	private static string Verify(string path, string expectedSha256)
	{
		if (!File.Exists(path))
		{
			return ChecksumError;
		}

		using FileStream stream = File.OpenRead(path);
		string actual = Refii.Core.Engine_Hash.Sha256Hex(stream);
		return string.Equals(actual, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase) ? string.Empty : ChecksumError;
	}

	/// <summary>
	/// Streams <paramref name="url"/> to <paramref name="path"/>, hashing as it goes, refusing past
	/// <see cref="MaxFileBytes"/>, and checks the hash against <paramref name="expectedSha256"/>.
	/// </summary>
	private static async Task<string> FetchAsync(
		string url, string path, string expectedSha256, ProgressCounter counter, CancellationToken cancel)
	{
		using HttpResponseMessage response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel)
			.ConfigureAwait(false);
		string statusError = StatusError(response.StatusCode);
		if (statusError.Length != 0)
		{
			return statusError;
		}

		long? length = response.Content.Headers.ContentLength;
		if (length > MaxFileBytes)
		{
			return "The model file is larger than expected; nothing was installed.";
		}

		counter.AddExpected(length ?? 0);
		// Engine_Hash, not System.Security.Cryptography: the platform hash needs OpenSSL, which
		// some builds lack (Engine_HashTests).
		using Refii.Core.Engine_Hash.Incremental hash = Refii.Core.Engine_Hash.CreateIncrementalSha256();
		long written = 0;
		await using (Stream source = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false))
		await using (var destination = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
		{
			var buffer = new byte[1 << 16];
			while (true)
			{
				int read = await source.ReadAsync(buffer, cancel).ConfigureAwait(false);
				if (read <= 0)
				{
					break;
				}

				written += read;
				if (written > MaxFileBytes)
				{
					return "The model file is larger than expected; nothing was installed.";
				}

				hash.AppendData(buffer.AsSpan(0, read));
				await destination.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
				counter.Add(read);
			}
		}

		if (length is > 0 && written != length)
		{
			return "The download ended early. Try again.";
		}

		// The streamed hash is the first check; VerifyAndPlace re-reads the file before it is placed.
		string actual = Convert.ToHexString(hash.GetHashAndReset());
		return string.Equals(actual, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase) ? string.Empty : ChecksumError;
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception)
		{
			// Best effort: a leftover .download is never listed as a model.
		}
	}

	/// <summary>Bytes across both files, reported to the caller's callback.</summary>
	private sealed class ProgressCounter(Action<long, long>? report)
	{
		private long _done;

		private long _total;

		public void AddExpected(long bytes)
		{
			_total += bytes;
			report?.Invoke(_done, _total);
		}

		public void Add(long bytes)
		{
			_done += bytes;
			report?.Invoke(_done, _total);
		}
	}
}
