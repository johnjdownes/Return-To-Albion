using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Refii.Launcher.Updates;

/// <summary>A file read in byte ranges: the published package over HTTP, or a local file in tests.</summary>
public interface IRangeSource
{
	/// <summary>Total length in bytes; null when the source cannot serve ranges (the caller falls back).</summary>
	Task<long?> GetLengthAsync(CancellationToken cancel);

	/// <summary>
	/// A stream of exactly the bytes [<paramref name="offset"/>, <paramref name="offset"/> +
	/// <paramref name="length"/>). Throws <see cref="IOException"/> on a refused, short or
	/// mismatched response. The caller disposes it.
	/// </summary>
	Task<Stream> OpenRangeAsync(long offset, long length, CancellationToken cancel);
}

/// <summary>
/// The published package served over HTTP range requests.
/// </summary>
/// <remarks>
/// The original URL is requested every time instead of the redirect target, because the signed
/// CDN address it redirects to expires. <c>If-Match</c> carries the ETag seen first: the nightly
/// is re-uploaded under the same name, and a replaced file answers 412, which is refused here so
/// two packages are never mixed. (The asset host ignores <c>If-Range</c>, so it is not used.) The
/// total length and any ETag in each answer are compared too. A HEAD request is never used; the
/// host refuses it.
/// </remarks>
public sealed class HttpRangeSource : IRangeSource
{
	private readonly HttpClient _client;
	private readonly string _url;
	private readonly long _expectedLength;
	private string? _etag;
	private long _total = -1;

	/// <summary>A refusal the code made itself (wrong status, wrong part, changed package): retrying cannot help.</summary>
	private sealed class RefusedException : IOException
	{
		public RefusedException(string message) : base(message) { }
	}

	private static readonly TimeSpan RangeRequestTimeout = TimeSpan.FromSeconds(60);

	/// <summary>Reads <paramref name="url"/> with <paramref name="client"/>; <paramref name="expectedLength"/> is the listed asset size (0 when unknown).</summary>
	public HttpRangeSource(HttpClient client, string url, long expectedLength)
	{
		_client = client;
		_url = url;
		_expectedLength = expectedLength;
	}

	/// <inheritdoc />
	public async Task<long?> GetLengthAsync(CancellationToken cancel)
	{
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
		timeout.CancelAfter(RangeRequestTimeout);
		using var request = new HttpRequestMessage(HttpMethod.Get, _url);
		request.Headers.Range = new RangeHeaderValue(0, 0);
		using HttpResponseMessage response =
			await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
		if (response.StatusCode != HttpStatusCode.PartialContent
			|| response.Content.Headers.ContentRange is not { Length: { } total, From: 0, To: 0 })
		{
			return null;
		}

		if (_expectedLength > 0 && total != _expectedLength)
		{
			return null;
		}

		_etag = response.Headers.ETag?.ToString();
		_total = total;
		await using Stream body = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
		var one = new byte[1];
		_ = await body.ReadAsync(one, timeout.Token).ConfigureAwait(false);
		return total;
	}

	/// <inheritdoc />
	public async Task<Stream> OpenRangeAsync(long offset, long length, CancellationToken cancel)
	{
		// One retry, only before any body byte was handed out: a retry later would repeat bytes.
		try
		{
			return await OpenOnceAsync(offset, length, cancel).ConfigureAwait(false);
		}
		catch (Exception exception) when ((exception is HttpRequestException || (exception is IOException && exception is not RefusedException) || exception is TaskCanceledException) && !cancel.IsCancellationRequested)
		{
			return await OpenOnceAsync(offset, length, cancel).ConfigureAwait(false);
		}
	}

	private const string ChangedMessage = "The package changed while it was being downloaded";

	private async Task<Stream> OpenOnceAsync(long offset, long length, CancellationToken cancel)
	{
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
		timeout.CancelAfter(RangeRequestTimeout);
		using var request = new HttpRequestMessage(HttpMethod.Get, _url);
		request.Headers.Range = new RangeHeaderValue(offset, offset + length - 1);
		// If-Match takes strong tags only; the host's tags are strong.
		if (_etag is not null && EntityTagHeaderValue.TryParse(_etag, out EntityTagHeaderValue? tag) && !tag.IsWeak)
		{
			request.Headers.IfMatch.Add(tag);
		}

		HttpResponseMessage response =
			await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
		try
		{
			if (response.StatusCode != HttpStatusCode.PartialContent)
			{
				throw new RefusedException(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.PreconditionFailed
					? ChangedMessage
					: "The download was refused (HTTP " + (int)response.StatusCode + ")");
			}

			if (response.Content.Headers.ContentRange is not { From: { } from, To: { } to } range
				|| from != offset || to - from + 1 != length)
			{
				throw new RefusedException("The server answered with the wrong part of the package");
			}

			if ((_total >= 0 && range.Length != _total)
				|| (_etag is not null && response.Headers.ETag is { } seen && seen.ToString() != _etag))
			{
				throw new RefusedException(ChangedMessage);
			}

			Stream body = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
			return new ExactStream(body, length, response);
		}
		catch
		{
			response.Dispose();
			throw;
		}
	}

	/// <summary>Yields exactly the promised bytes, and owns the response it reads from.</summary>
	private sealed class ExactStream : Stream
	{
		private readonly Stream _inner;
		private readonly HttpResponseMessage _response;
		private long _remaining;

		public ExactStream(Stream inner, long length, HttpResponseMessage response)
		{
			_inner = inner;
			_remaining = length;
			_response = response;
		}

		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => false;
		public override long Length => throw new NotSupportedException();
		public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
		public override void Flush() { }
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

		public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

		public override int Read(Span<byte> buffer)
		{
			if (_remaining == 0 || buffer.Length == 0)
			{
				return 0;
			}

			int read = _inner.Read(buffer[..(int)Math.Min(buffer.Length, _remaining)]);
			return Account(read);
		}

		public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
		{
			if (_remaining == 0 || buffer.Length == 0)
			{
				return 0;
			}

			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeout.CancelAfter(RangeRequestTimeout);
			try
			{
				int read = await _inner.ReadAsync(buffer[..(int)Math.Min(buffer.Length, _remaining)], timeout.Token).ConfigureAwait(false);
				return Account(read);
			}
			catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
			{
				throw new IOException("The download timed out");
			}
		}

		public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
			ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

		private int Account(int read)
		{
			if (read <= 0)
			{
				throw new IOException("The download ended early");
			}

			_remaining -= read;
			return read;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				_inner.Dispose();
				_response.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}

/// <summary>
/// A package zip's directory, read without downloading the zip, so single entries can be fetched.
/// </summary>
/// <remarks>
/// Only plain zips are read: no Zip64, one disk, no encryption, no data descriptors. Anything
/// else makes <see cref="OpenAsync"/> or <see cref="CanRead"/> say no and the caller downloads
/// the whole package instead. Each entry's <see cref="Entry.Extent"/> is the exact span from its
/// local header up to the next entry's, taken from the central directory, so the local header's
/// own extra-field length never has to be guessed.
/// </remarks>
public sealed class RemoteZip
{
	private const int EndRecordSize = 22;
	private const int MaxCommentSize = 65_535;
	private const uint EndSignature = 0x06054b50;
	private const uint EndLocatorSignature = 0x07064b50;
	private const uint CentralSignature = 0x02014b50;
	private const uint LocalSignature = 0x04034b50;

	/// <summary>One file in the package: its method and sizes, and where its bytes lie.</summary>
	/// <param name="Name">The entry's name inside the zip.</param>
	/// <param name="Method">0 stored, 8 deflated.</param>
	/// <param name="Flags">The general-purpose flags.</param>
	/// <param name="CompressedSize">Bytes of the entry's data.</param>
	/// <param name="Size">Bytes once unpacked.</param>
	/// <param name="LocalOffset">Where the entry's local header starts.</param>
	/// <param name="Extent">Bytes from <paramref name="LocalOffset"/> to the next entry (or the directory).</param>
	/// <param name="UnixMode">POSIX mode from the central directory (upper 16 bits of external attributes when made on Unix), or 0.</param>
	public sealed record Entry(
		string Name, int Method, int Flags, long CompressedSize, long Size, long LocalOffset, long Extent, int UnixMode = 0);

	private RemoteZip(IReadOnlyList<Entry> entries, long length)
	{
		Entries = entries;
		Length = length;
	}

	/// <summary>Every entry, in the order the directory lists them.</summary>
	public IReadOnlyList<Entry> Entries { get; }

	/// <summary>The whole zip's length in bytes.</summary>
	public long Length { get; }

	/// <summary>
	/// Reads the directory of the zip behind <paramref name="source"/>. Null when this zip cannot
	/// be read in parts (no range support, Zip64, several disks, a malformed directory).
	/// </summary>
	public static async Task<RemoteZip?> OpenAsync(IRangeSource source, CancellationToken cancel = default)
	{
		long? total = await source.GetLengthAsync(cancel).ConfigureAwait(false);
		if (total is not { } length || length < EndRecordSize)
		{
			return null;
		}

		long tailLength = Math.Min(length, EndRecordSize + MaxCommentSize);
		byte[] tail = await ReadAsync(source, length - tailLength, tailLength, cancel).ConfigureAwait(false);
		int end = -1;
		for (int i = tail.Length - EndRecordSize; i >= 0; i--)
		{
			if (U32(tail, i) == EndSignature && U16(tail, i + 20) == tail.Length - i - EndRecordSize)
			{
				end = i;
				break;
			}
		}

		if (end < 0)
		{
			return null;
		}

		int disk = U16(tail, end + 4);
		int directoryDisk = U16(tail, end + 6);
		int count = U16(tail, end + 10);
		uint directorySize = U32(tail, end + 12);
		uint directoryOffset = U32(tail, end + 16);
		bool locator = end >= 20 && U32(tail, end - 20) == EndLocatorSignature;
		if (disk != 0 || directoryDisk != 0 || locator || count == 0xFFFF
			|| directorySize == 0xFFFFFFFF || directoryOffset == 0xFFFFFFFF
			|| (long)directoryOffset + directorySize > length || directorySize == 0)
		{
			return null;
		}

		byte[] directory = await ReadAsync(source, directoryOffset, directorySize, cancel).ConfigureAwait(false);
		var parsed = new List<Entry>(count);
		int at = 0;
		for (int i = 0; i < count; i++)
		{
			if (at + 46 > directory.Length || U32(directory, at) != CentralSignature)
			{
				return null;
			}

			int versionMadeBy = U16(directory, at + 4);
			int flags = U16(directory, at + 8);
			int method = U16(directory, at + 10);
			long compressed = U32(directory, at + 20);
			long size = U32(directory, at + 24);
			int nameLength = U16(directory, at + 28);
			int extraLength = U16(directory, at + 30);
			int commentLength = U16(directory, at + 32);
			uint externalAttrs = U32(directory, at + 38);
			long localOffset = U32(directory, at + 42);
			if (at + 46 + nameLength + extraLength + commentLength > directory.Length || localOffset >= directoryOffset)
			{
				return null;
			}

			int unixMode = (versionMadeBy >> 8) == 3 ? (int)(externalAttrs >> 16) : 0;
			// The names are UTF-8 whether or not the flag says so; the packager writes them that way.
			string name = Encoding.UTF8.GetString(directory, at + 46, nameLength);
			parsed.Add(new Entry(name, method, flags, compressed, size, localOffset, 0, unixMode));
			at += 46 + nameLength + extraLength + commentLength;
		}

		// An entry's span runs to the next one's start, so the order of the directory is not trusted.
		var order = new int[parsed.Count];
		for (int i = 0; i < order.Length; i++)
		{
			order[i] = i;
		}

		Array.Sort(order, (a, b) => parsed[a].LocalOffset.CompareTo(parsed[b].LocalOffset));
		var entries = new Entry[parsed.Count];
		for (int i = 0; i < order.Length; i++)
		{
			Entry entry = parsed[order[i]];
			long next = i + 1 < order.Length ? parsed[order[i + 1]].LocalOffset : directoryOffset;
			if (next <= entry.LocalOffset)
			{
				return null;
			}

			entries[order[i]] = entry with { Extent = next - entry.LocalOffset };
		}

		return new RemoteZip(entries, length);
	}

	/// <summary>
	/// True when <paramref name="entry"/> can be unpacked from its own bytes: stored or deflated,
	/// not encrypted, no data descriptor (whose sizes would follow the data), no saturated size,
	/// and not a POSIX symlink (whose payload is a link target path rather than regular file data).
	/// </summary>
	public bool CanRead(Entry entry) =>
		(entry.Method == 0 || entry.Method == 8)
		&& (entry.Flags & 0x0001) == 0 && (entry.Flags & 0x0008) == 0
		&& (entry.UnixMode & 0xF000) != 0xA000
		&& entry.CompressedSize != 0xFFFFFFFF && entry.Size != 0xFFFFFFFF
		&& entry.CompressedSize + 30 <= entry.Extent;

	/// <summary>
	/// The unpacked data of <paramref name="entry"/>, read from <paramref name="extentStream"/>
	/// positioned at the entry's local header. Streams: the entry is never held whole, as the
	/// executable's is over 100 MB packed.
	/// </summary>
	public static Stream OpenEntryData(Stream extentStream, Entry entry)
	{
		var header = new byte[30];
		ReadFully(extentStream, header);
		if (U32(header, 0) != LocalSignature)
		{
			throw new InvalidDataException("A part of the package is not where its directory says");
		}

		long skip = U16(header, 26) + (long)U16(header, 28);
		if (30 + skip + entry.CompressedSize > entry.Extent)
		{
			throw new InvalidDataException("A part of the package is longer than its directory says");
		}

		var scratch = new byte[Math.Min(skip, 4096)];
		while (skip > 0)
		{
			int read = extentStream.Read(scratch, 0, (int)Math.Min(skip, scratch.Length));
			if (read <= 0)
			{
				throw new IOException("The download ended early");
			}

			skip -= read;
		}

		Stream data = new LimitedStream(extentStream, entry.CompressedSize);
		return entry.Method == 0 ? data : new DeflateStream(data, CompressionMode.Decompress);
	}

	/// <summary>
	/// Async counterpart to <see cref="OpenEntryData"/>: reads the local header and skips its name
	/// and extra fields asynchronously, honouring <paramref name="cancel"/>.
	/// </summary>
	public static async Task<Stream> OpenEntryDataAsync(Stream extentStream, Entry entry, CancellationToken cancel = default)
	{
		var header = new byte[30];
		await ReadFullyAsync(extentStream, header, cancel).ConfigureAwait(false);
		if (U32(header, 0) != LocalSignature)
		{
			throw new InvalidDataException("A part of the package is not where its directory says");
		}

		long skip = U16(header, 26) + (long)U16(header, 28);
		if (30 + skip + entry.CompressedSize > entry.Extent)
		{
			throw new InvalidDataException("A part of the package is longer than its directory says");
		}

		var scratch = new byte[Math.Min(skip, 4096)];
		while (skip > 0)
		{
			int want = (int)Math.Min(skip, scratch.Length);
			int read = await extentStream.ReadAsync(scratch.AsMemory(0, want), cancel).ConfigureAwait(false);
			if (read <= 0)
			{
				throw new IOException("The download ended early");
			}

			skip -= read;
		}

		Stream data = new LimitedStream(extentStream, entry.CompressedSize);
		return entry.Method == 0 ? data : new DeflateStream(data, CompressionMode.Decompress);
	}

	private static void ReadFully(Stream stream, byte[] buffer)
	{
		int done = 0;
		while (done < buffer.Length)
		{
			int read = stream.Read(buffer, done, buffer.Length - done);
			if (read <= 0)
			{
				throw new IOException("The download ended early");
			}

			done += read;
		}
	}

	private static async Task ReadFullyAsync(Stream stream, byte[] buffer, CancellationToken cancel)
	{
		int done = 0;
		while (done < buffer.Length)
		{
			int read = await stream.ReadAsync(buffer.AsMemory(done, buffer.Length - done), cancel).ConfigureAwait(false);
			if (read <= 0)
			{
				throw new IOException("The download ended early");
			}

			done += read;
		}
	}

	private static async Task<byte[]> ReadAsync(IRangeSource source, long offset, long length, CancellationToken cancel)
	{
		await using Stream stream = await source.OpenRangeAsync(offset, length, cancel).ConfigureAwait(false);
		var buffer = new byte[length];
		int done = 0;
		while (done < buffer.Length)
		{
			int read = await stream.ReadAsync(buffer.AsMemory(done), cancel).ConfigureAwait(false);
			if (read <= 0)
			{
				throw new IOException("The download ended early");
			}

			done += read;
		}

		return buffer;
	}

	private static int U16(byte[] b, int at) => b[at] | (b[at + 1] << 8);

	private static uint U32(byte[] b, int at) =>
		(uint)(b[at] | (b[at + 1] << 8) | (b[at + 2] << 16) | (b[at + 3] << 24));

	/// <summary>A read-only view of the next <c>length</c> bytes of a stream; it leaves the stream open.</summary>
	private sealed class LimitedStream : Stream
	{
		private readonly Stream _inner;
		private long _remaining;

		public LimitedStream(Stream inner, long length)
		{
			_inner = inner;
			_remaining = length;
		}

		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => false;
		public override long Length => throw new NotSupportedException();
		public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
		public override void Flush() { }
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

		public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

		public override int Read(Span<byte> buffer)
		{
			if (_remaining <= 0 || buffer.Length == 0)
			{
				return 0;
			}

			int read = _inner.Read(buffer[..(int)Math.Min(buffer.Length, _remaining)]);
			if (read <= 0)
			{
				throw new IOException("The download ended early");
			}

			_remaining -= read;
			return read;
		}

		public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
		{
			if (_remaining <= 0 || buffer.Length == 0)
			{
				return 0;
			}

			int read = await _inner.ReadAsync(buffer[..(int)Math.Min(buffer.Length, _remaining)], cancellationToken).ConfigureAwait(false);
			if (read <= 0)
			{
				throw new IOException("The download ended early");
			}

			_remaining -= read;
			return read;
		}

		public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
			ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}
}
