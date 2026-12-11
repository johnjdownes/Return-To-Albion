using System;

namespace Refii.Net;

/// <summary>
/// A pasted join code, checked before it reaches the node, so the page can say what is wrong
/// with it rather than "that did not work".
/// </summary>
/// <remarks>
/// THE FORMS THE NODE READS (RexNet::JoinFromSecret, rexglue-net/shadow/.../rexnet.cpp):
/// <list type="bullet">
/// <item>REXJ4, the one it writes: base64url without padding, at most 127 characters, whose first
/// byte holds version 4 in its high nibble.</item>
/// <item>REXJ3 / REXJ2: <c>REXJ3|title|peer|session|shard|endpoint|token</c>, REXJ2 without the token.</item>
/// <item>The first cut: <c>peer|title|session</c>.</item>
/// </list>
/// The node re-checks everything (the title must be ours, the peer and session must parse), so this
/// is a SHAPE check: it never accepts what the node would refuse for its shape, and leaves the
/// rest to the node. It also recognises a friend code (<c>REXN-…</c>) pasted into the wrong row.
/// </remarks>
public static class Engine_JoinCode
{
	public enum Kind
	{
		/// <summary>Nothing pasted.</summary>
		Empty,
		/// <summary>Not a join code.</summary>
		Invalid,
		/// <summary>A friend code — it belongs on the Add a friend row.</summary>
		FriendCode,
		JoinCode,
	}

	/// <summary>The node's limit for a written code (Discord's, kJoinSecretMax).</summary>
	public const int MaxLength = 128;

	public const string FriendCodePrefix = "REXN-";

	private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

	/// <summary>
	/// The pasted text cleaned of what a chat app adds around it — surrounding spaces and line
	/// breaks, quotes, and a "Join code:" style label before the code — then classified.
	/// </summary>
	public static (Kind Kind, string Code) Read(string? pasted)
	{
		string text = (pasted ?? string.Empty).Trim().Trim('"', '\'', '`', '<', '>').Trim();
		if (text.Length == 0)
		{
			return (Kind.Empty, string.Empty);
		}

		// A LABEL IN FRONT ("Join code: XXXX"): the code is the last word on the line.
		int space = text.LastIndexOfAny(new[] { ' ', '\t', '\n', '\r' });
		if (space >= 0)
		{
			text = text[(space + 1)..].Trim('"', '\'', '`', '<', '>');
		}

		if (text.StartsWith(FriendCodePrefix, StringComparison.Ordinal))
		{
			return (Kind.FriendCode, text);
		}

		return IsJoinCode(text) ? (Kind.JoinCode, text) : (Kind.Invalid, text);
	}

	public static bool IsJoinCode(string text)
	{
		if (string.IsNullOrEmpty(text) || text.Length > MaxLength)
		{
			return false;
		}

		return text.Contains('|') ? IsTextForm(text) : IsWrittenForm(text);
	}

	/// <summary>REXJ4: base64url, and the first byte's high nibble is 4.</summary>
	private static bool IsWrittenForm(string text)
	{
		// The smallest REXJ4: head, title (4), a length-prefixed peer (1 + 1), session (16),
		// token (8) = 31 bytes, 42 characters. Anything shorter is not one.
		if (text.Length < 42 || text.Length % 4 == 1)
		{
			return false;
		}

		foreach (char c in text)
		{
			if (Alphabet.IndexOf(c) < 0)
			{
				return false;
			}
		}

		int first = Alphabet.IndexOf(text[0]);
		int second = Alphabet.IndexOf(text[1]);
		int head = (first << 2) | (second >> 4);
		return head >> 4 == 4;
	}

	private static bool IsTextForm(string text)
	{
		string[] parts = text.Split('|');
		(string title, string peer, string session) = parts switch
		{
			{ Length: 7 } when parts[0] == "REXJ3" => (parts[1], parts[2], parts[3]),
			{ Length: 6 } when parts[0] == "REXJ2" => (parts[1], parts[2], parts[3]),
			{ Length: 3 } => (parts[1], parts[0], parts[2]),
			_ => (string.Empty, string.Empty, string.Empty),
		};
		return IsHex(title, 1, 8) && peer.Length > 0 && IsHex(session, 32, 32);
	}

	private static bool IsHex(string text, int min, int max)
	{
		if (text.Length < min || text.Length > max)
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
