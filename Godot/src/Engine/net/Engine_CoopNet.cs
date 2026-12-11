using System;
using System.Collections.Generic;
using Refii.Core;
using Refii.Host;

namespace Refii.Net;

/// <summary>
/// The co-op extras (9B-6b AAA-41) on the co-op channel, in one place a title's co-op pump calls:
/// the host's join code restated for a rejoin (<see cref="Engine_CoopRejoin"/>), text chat
/// (<see cref="Engine_CoopChat"/>, <see cref="Engine_CoopChat.Key"/>) and the block list
/// (<see cref="Engine_BlockList"/>).
/// </summary>
/// <remarks>
/// A TITLE WIRES IT where it already drains the co-op channel: <see cref="Take"/> for each message,
/// <see cref="Pump"/> once a frame. Fable II's pump does (GameUi); a title without a co-op channel
/// drain sends and takes nothing, and the page rows that need a partner stay hidden.
/// </remarks>
public static class Engine_CoopNet
{
	private static bool _started;
	private static bool _chatEnabled;
	private static bool _peerWasStanding;
	private static string _partnerPeer = string.Empty;
	private static string _partnerName = string.Empty;

	/// <summary>Co-op text chat is on (the player's setting, followed live).</summary>
	public static bool ChatEnabled
	{
		get
		{
			Start();
			return _chatEnabled;
		}
	}

	/// <summary>A partner stands in an online co-op game, as the last pump saw it.</summary>
	public static bool PartnerStanding { get; private set; }

	/// <summary>The partner's peer id as the last pump saw it, empty when unknown.</summary>
	public static string PartnerPeer => _partnerPeer;

	public static string PartnerName => _partnerName;

	/// <summary>Reads the setting, follows its changes and opens the block list in the active profile.</summary>
	public static void Start()
	{
		if (_started)
		{
			return;
		}

		_started = true;
		_chatEnabled = Engine_RefiiConfig.Bool(Engine_RefiiConfig.Read(out _), Engine_CoopChat.Key, false);
		Engine_RefiiConfig.OnConfigChanged += (name, value) =>
		{
			if (name == Engine_CoopChat.Key)
			{
				_chatEnabled = Engine_RefiiConfig.Bool(new Dictionary<string, string> { [name] = value }, name, false);
			}
		};

		Engine_BlockList.Shared = Engine_BlockList.At(Engine_Title.Active.SaveDirectory);
	}

	/// <summary>
	/// Takes one co-op channel message: true when it was ours (the host's join code, or chat).
	/// </summary>
	public static bool Take(string message)
	{
		Start();
		if (Engine_CoopRejoin.Shared.Take(message, _partnerName))
		{
			return true;
		}

		return Engine_CoopChat.Shared.Take(message, _chatEnabled, Engine_BlockList.Shared.IsBlocked(_partnerPeer));
	}

	/// <summary>
	/// Once a frame from the title's co-op pump. <paramref name="send"/> puts one message on the
	/// co-op channel.
	/// </summary>
	public static void Pump(
		ulong nowMs, bool hosting, bool joinedAsClient, bool peerStanding, string? partnerName, Func<string, bool> send)
	{
		Start();
		PartnerStanding = peerStanding;
		_partnerName = partnerName ?? string.Empty;
		if (peerStanding)
		{
			Engine_CoopLink.Badge badge = Engine_CoopLink.Of(NetBridge.Network()?.Links, _partnerName);
			if (badge.PeerId.Length != 0)
			{
				_partnerPeer = badge.PeerId;
			}
		}

		// A NEW GAME STARTS THE CHAT AGAIN: numbering, history and anything unsent.
		if (_peerWasStanding && !peerStanding)
		{
			Engine_CoopChat.Shared.Reset();
			_partnerPeer = string.Empty;
		}

		_peerWasStanding = peerStanding;

		Engine_CoopRejoin.Shared.Observe(joinedAsClient, nowMs);
		if (Engine_CoopRejoin.Shared.Restate(NetBridge.JoinCode, hosting && peerStanding, nowMs) is { } restated)
		{
			send(restated);
		}

		if (!peerStanding)
		{
			return;
		}

		foreach (string message in Engine_CoopChat.Shared.Outgoing(nowMs))
		{
			send(message);
		}

		while (Engine_CoopChat.Shared.TakeArrived() is { } line)
		{
			string who = _partnerName.Length != 0 ? _partnerName : Text.Engine_OwnWords.Say("REFII_MP_CHAT_PARTNER");
			Refii.Ui.Engine_UiNetworkSource.Toast(Text.Engine_OwnWords.Say("REFII_MP_CHAT_FROM", who), line);
		}
	}

	/// <summary>Sends a line to the partner. False with chat off, no partner, or nothing to send.</summary>
	public static bool Say(string text) => PartnerStanding && Engine_CoopChat.Shared.Send(text, ChatEnabled);
}
