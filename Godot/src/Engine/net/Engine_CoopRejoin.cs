namespace Refii.Net;

/// <summary>
/// The rejoin offer after a dropped co-op game: the joiner keeps the host's join code while it
/// plays, and when the link drops without the player choosing to leave, the Multiplayer page
/// offers to join that game again.
/// </summary>
/// <remarks>
/// THE HOST STATES ITS CODE. A joiner's node knows the host's peer but not the code for its game,
/// so the host restates its own join code on the co-op channel (<see cref="Message"/>) every few
/// seconds while a partner stands. The channel is unreliable state, so a restatement is the whole
/// protocol: a lost one costs nothing.
///
/// PURE: the caller states the role and the clock; the class keeps the offer.
/// </remarks>
public sealed class Engine_CoopRejoin
{
	/// <summary>The co-op channel message: the prefix, then the host's join code.</summary>
	public const string Prefix = "RefiiJoinCode:";

	/// <summary>How often the host restates its code while a partner stands.</summary>
	public const ulong RestateMs = 5000;

	/// <summary>How long a dropped game is offered for. Past this the host has moved on.</summary>
	public const ulong OfferMs = 10 * 60 * 1000;

	public static Engine_CoopRejoin Shared { get; } = new();

	private string _hostCode = string.Empty;
	private string _hostName = string.Empty;
	private bool _wasJoined;
	private bool _leaving;
	private string _offerCode = string.Empty;
	private string _offerName = string.Empty;
	private ulong _offerAt;
	private ulong _restatedAt;
	private bool _restatedOnce;

	/// <summary>The host's code as last heard, empty when none.</summary>
	public string HostCode => _hostCode;

	/// <summary>
	/// The host's message when one is due, else null. <paramref name="code"/> is asked only when a
	/// restatement is due (it reads the node).
	/// </summary>
	public string? Restate(System.Func<string?> code, bool hostingWithPartner, ulong nowMs)
	{
		if (!hostingWithPartner)
		{
			_restatedOnce = false;
			return null;
		}

		if (_restatedOnce && nowMs - _restatedAt < RestateMs)
		{
			return null;
		}

		_restatedOnce = true;
		_restatedAt = nowMs;
		return code() is { Length: > 0 } written ? Prefix + written : null;
	}

	/// <summary>Takes a channel message: true when it was the host's code (kept for a rejoin).</summary>
	public bool Take(string message, string hostName)
	{
		if (!message.StartsWith(Prefix, System.StringComparison.Ordinal))
		{
			return false;
		}

		string code = message[Prefix.Length..];
		if (Engine_JoinCode.IsJoinCode(code))
		{
			_hostCode = code;
			_hostName = hostName;
		}

		return true;
	}

	/// <summary>The player chose to leave (or was refused): the drop that follows is not offered.</summary>
	public void Leaving() => _leaving = true;

	/// <summary>
	/// The joiner's state this frame. A fall from joined to not joined, not chosen by the player,
	/// with a code heard, raises the offer.
	/// </summary>
	public void Observe(bool joinedAsClient, ulong nowMs)
	{
		if (joinedAsClient)
		{
			_wasJoined = true;
			_leaving = false;
			_offerCode = string.Empty;
			return;
		}

		if (_wasJoined)
		{
			_wasJoined = false;
			if (!_leaving && _hostCode.Length != 0)
			{
				_offerCode = _hostCode;
				_offerName = _hostName;
				_offerAt = nowMs;
			}

			_leaving = false;
			_hostCode = string.Empty;
		}
	}

	/// <summary>The offer standing now, or null.</summary>
	public (string Name, string Code)? Offer(ulong nowMs)
	{
		if (_offerCode.Length == 0)
		{
			return null;
		}

		if (nowMs - _offerAt > OfferMs)
		{
			_offerCode = string.Empty;
			return null;
		}

		return (_offerName, _offerCode);
	}

	/// <summary>Takes the offer to act on it, clearing it.</summary>
	public (string Name, string Code)? TakeOffer(ulong nowMs)
	{
		(string Name, string Code)? offer = Offer(nowMs);
		_offerCode = string.Empty;
		return offer;
	}
}
