using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Refii.Net;

/// <summary>
/// Co-op text chat over Refii's own co-op channel (the datagram channel the two machines already
/// use for player two's body, weather and real estate), switched on by <see cref="Key"/>.
/// </summary>
/// <remarks>
/// THE CHANNEL LOSES DATAGRAMS, so each line is numbered and restated until the other side
/// acknowledges it, and the receiver drops a number it has already shown. Wire forms:
/// <c>RefiiChat:&lt;n&gt;:&lt;base64 UTF-8 text&gt;</c> and <c>RefiiChatAck:&lt;n&gt;</c>. Base64 keeps a
/// colon or line break in the text from reading as framing.
///
/// BOTH SIDES MUST HAVE IT ON. With chat off nothing is sent and anything received is dropped
/// unread (and unacknowledged, so the sender gives up after <see cref="MaxTries"/>). A blocked
/// sender's lines are dropped the same way (<see cref="Engine_BlockList"/>).
///
/// PURE: the caller sends what <see cref="Outgoing"/> yields and hands in what arrives.
/// </remarks>
public sealed class Engine_CoopChat
{
	public const string Key = "coop_text_chat";

	public const string LinePrefix = "RefiiChat:";
	public const string AckPrefix = "RefiiChatAck:";

	/// <summary>Longest line a player can send, in characters.</summary>
	public const int MaxChars = 120;

	/// <summary>Lines kept for the page.</summary>
	public const int HistoryLines = 20;

	/// <summary>A line is restated this often until acknowledged.</summary>
	public const ulong RestateMs = 1000;

	/// <summary>Then given up on (the other side has chat off, or has gone).</summary>
	public const int MaxTries = 10;

	/// <summary>Numbers already shown are remembered this far back.</summary>
	private const int SeenWindow = 64;

	public static Engine_CoopChat Shared { get; } = new();

	public readonly record struct Line(bool Mine, string Text);

	private sealed class Pending
	{
		public uint Number;
		public string Wire = string.Empty;
		public int Tries;
		public ulong SentAt;
	}

	private readonly List<Pending> _pending = new();
	private readonly Queue<uint> _seenOrder = new();
	private readonly HashSet<uint> _seen = new();
	private readonly List<Line> _history = new();
	private readonly Queue<string> _acks = new();
	private readonly Queue<string> _arrived = new();
	private uint _next = 1;

	/// <summary>Lines sent and received this session, oldest first.</summary>
	public IReadOnlyList<Line> History => _history;

	/// <summary>The text cleaned for sending: one line, no control characters, at most <see cref="MaxChars"/>.</summary>
	public static string Clean(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return string.Empty;
		}

		var clean = new StringBuilder(Math.Min(text.Length, MaxChars));
		foreach (char c in text)
		{
			if (clean.Length >= MaxChars)
			{
				break;
			}

			clean.Append(char.IsControl(c) ? ' ' : c);
		}

		// Never end on half of a surrogate pair cut at the limit.
		if (clean.Length > 0 && char.IsHighSurrogate(clean[^1]))
		{
			clean.Length--;
		}

		return clean.ToString().Trim();
	}

	/// <summary>Queues a line to send. False when chat is off or the line is empty.</summary>
	public bool Send(string text, bool enabled)
	{
		string clean = Clean(text);
		if (!enabled || clean.Length == 0)
		{
			return false;
		}

		uint number = _next++;
		_pending.Add(new Pending
		{
			Number = number,
			Wire = LinePrefix + number.ToString(CultureInfo.InvariantCulture) + ":" +
				Convert.ToBase64String(Encoding.UTF8.GetBytes(clean)),
		});
		Remember(new Line(true, clean));
		return true;
	}

	/// <summary>What to put on the channel now: acknowledgements first, then lines due a (re)send.</summary>
	public List<string> Outgoing(ulong nowMs)
	{
		var messages = new List<string>();
		while (_acks.Count > 0)
		{
			messages.Add(_acks.Dequeue());
		}

		_pending.RemoveAll(p => p.Tries >= MaxTries);
		foreach (Pending line in _pending)
		{
			if (line.Tries == 0 || nowMs - line.SentAt >= RestateMs)
			{
				line.Tries++;
				line.SentAt = nowMs;
				messages.Add(line.Wire);
			}
		}

		return messages;
	}

	/// <summary>
	/// Takes a channel message. True when it was chat's (handled, shown or dropped); a new line
	/// from an unblocked partner with chat on is added to <see cref="History"/> and to
	/// <see cref="TakeArrived"/>.
	/// </summary>
	public bool Take(string message, bool enabled, bool senderBlocked)
	{
		if (message.StartsWith(AckPrefix, StringComparison.Ordinal))
		{
			if (uint.TryParse(message.AsSpan(AckPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out uint acked))
			{
				_pending.RemoveAll(p => p.Number == acked);
			}

			return true;
		}

		if (!message.StartsWith(LinePrefix, StringComparison.Ordinal))
		{
			return false;
		}

		if (!enabled || senderBlocked)
		{
			return true;
		}

		string body = message[LinePrefix.Length..];
		int colon = body.IndexOf(':');
		if (colon <= 0 ||
			!uint.TryParse(body.AsSpan(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out uint number))
		{
			return true;
		}

		string text;
		try
		{
			text = Clean(Encoding.UTF8.GetString(Convert.FromBase64String(body[(colon + 1)..])));
		}
		catch (FormatException)
		{
			return true;
		}

		// ACKED EVEN WHEN ALREADY SEEN: the first ack may be the datagram that was lost.
		_acks.Enqueue(AckPrefix + number.ToString(CultureInfo.InvariantCulture));
		if (text.Length == 0 || !_seen.Add(number))
		{
			return true;
		}

		_seenOrder.Enqueue(number);
		if (_seenOrder.Count > SeenWindow)
		{
			_seen.Remove(_seenOrder.Dequeue());
		}

		Remember(new Line(false, text));
		_arrived.Enqueue(text);
		return true;
	}

	/// <summary>The next received line to show as a notice, or null.</summary>
	public string? TakeArrived() => _arrived.Count > 0 ? _arrived.Dequeue() : null;

	/// <summary>A new co-op session: numbering, history and anything unsent start again.</summary>
	public void Reset()
	{
		_pending.Clear();
		_seen.Clear();
		_seenOrder.Clear();
		_history.Clear();
		_acks.Clear();
		_arrived.Clear();
		_next = 1;
	}

	private void Remember(Line line)
	{
		_history.Add(line);
		if (_history.Count > HistoryLines)
		{
			_history.RemoveAt(0);
		}
	}
}
