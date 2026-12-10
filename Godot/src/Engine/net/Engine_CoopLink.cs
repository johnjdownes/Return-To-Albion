using System.Collections.Generic;
using Refii.Host;

namespace Refii.Net;

/// <summary>
/// The co-op connection badge: how the link to the partner is doing, read from the node's own
/// view of its connections (<see cref="NetBridge.Network"/>), which until now only the F6
/// network tab showed.
/// </summary>
/// <remarks>
/// PURE. The caller hands it the links and the partner's name; nothing here reads the node, so
/// the states are tested without one.
///
/// "NAT" AS THE PLAYER MEETS IT: a link either punched through to the partner (direct) or rides a
/// relay because it could not. That is the whole of what the player can act on — a relayed link
/// costs latency and is the one worth telling them about — so the badge says direct or relayed
/// rather than naming NAT types the node does not report.
/// </remarks>
public static class Engine_CoopLink
{
	public enum State
	{
		/// <summary>No partner link: nothing to show.</summary>
		None,
		Connecting,
		Direct,
		Relayed,
		Lost,
	}

	public enum Quality
	{
		/// <summary>No round trip measured yet.</summary>
		Unknown,
		Good,
		Fair,
		Poor,
	}

	/// <summary>A round trip under this is good for co-op melee.</summary>
	public const uint GoodMs = 80;

	/// <summary>Under this it is playable; above it hits land late.</summary>
	public const uint FairMs = 150;

	public readonly record struct Badge(State State, uint RttMs, Quality Quality, bool Degraded, string PeerId, string Name);

	public static readonly Badge NoBadge = new(State.None, 0, Quality.Unknown, false, string.Empty, string.Empty);

	public static Quality Grade(uint rttMs) => rttMs == 0
		? Quality.Unknown
		: rttMs < GoodMs ? Quality.Good : rttMs < FairMs ? Quality.Fair : Quality.Poor;

	/// <summary>
	/// The badge for the partner's link. The partner is the link named <paramref name="partnerName"/>
	/// when one is; otherwise the best link there is (connected before pending before lost), because
	/// a co-op session has one partner and a name can be missing for a moment while it is learned.
	/// </summary>
	public static Badge Of(IReadOnlyList<NetBridge.Link>? links, string? partnerName)
	{
		if (links is null || links.Count == 0)
		{
			return NoBadge;
		}

		NetBridge.Link? chosen = null;
		if (!string.IsNullOrEmpty(partnerName))
		{
			foreach (NetBridge.Link link in links)
			{
				if (link.Name == partnerName && (chosen is null || Rank(link) > Rank(chosen.Value)))
				{
					chosen = link;
				}
			}
		}

		if (chosen is null)
		{
			foreach (NetBridge.Link link in links)
			{
				if (Rank(link) > 0 && (chosen is null || Rank(link) > Rank(chosen.Value)))
				{
					chosen = link;
				}
			}
		}

		if (chosen is not { } partner || Rank(partner) == 0)
		{
			return NoBadge;
		}

		State state = partner.Status switch
		{
			2 => partner.IsRelay ? State.Relayed : State.Direct,
			1 => State.Connecting,
			3 => State.Lost,
			_ => State.None,
		};
		uint rtt = state is State.Direct or State.Relayed ? partner.RttMs : 0;
		return new Badge(state, rtt, Grade(rtt), partner.Degraded, partner.PeerId, partner.Name);
	}

	/// <summary>Connected 3, pending 2, lost 1, idle 0 (not a partner).</summary>
	private static int Rank(NetBridge.Link link) => link.Status switch
	{
		2 => 3,
		1 => 2,
		3 => 1,
		_ => 0,
	};

	/// <summary>The badge as one line in the player's language, or empty when there is none.</summary>
	public static string Line(Badge badge)
	{
		string Say(string key, params object[] args) => Refii.Text.Engine_OwnWords.Say(key, args);

		switch (badge.State)
		{
			case State.Connecting:
				return Say("REFII_MP_LINK_CONNECTING");
			case State.Lost:
				return Say("REFII_MP_LINK_LOST");
			case State.Direct:
			case State.Relayed:
				string path = Say(badge.State == State.Direct ? "REFII_MP_LINK_DIRECT" : "REFII_MP_LINK_RELAYED");
				string quality = badge.Quality switch
				{
					Quality.Good => Say("REFII_MP_LINK_GOOD"),
					Quality.Fair => Say("REFII_MP_LINK_FAIR"),
					Quality.Poor => Say("REFII_MP_LINK_POOR"),
					_ => Say("REFII_MP_LINK_MEASURING"),
				};
				return badge.RttMs == 0
					? Say("REFII_MP_LINK_LINE_NO_PING", path, quality)
					: Say("REFII_MP_LINK_LINE", badge.RttMs.ToString(System.Globalization.CultureInfo.InvariantCulture), path, quality);
			default:
				return string.Empty;
		}
	}

	/// <summary>What the badge's page says: the line, then what the path means for play.</summary>
	public static string Detail(Badge badge) => badge.State switch
	{
		State.Direct => Refii.Text.Engine_OwnWords.Say("REFII_MP_LINK_ABOUT_DIRECT"),
		State.Relayed => Refii.Text.Engine_OwnWords.Say("REFII_MP_LINK_ABOUT_RELAYED"),
		State.Lost => Refii.Text.Engine_OwnWords.Say("REFII_MP_LINK_ABOUT_LOST"),
		State.Connecting => Refii.Text.Engine_OwnWords.Say("REFII_MP_LINK_ABOUT_CONNECTING"),
		_ => Refii.Text.Engine_OwnWords.Say("REFII_MP_LINK_ABOUT_NONE"),
	};
}
