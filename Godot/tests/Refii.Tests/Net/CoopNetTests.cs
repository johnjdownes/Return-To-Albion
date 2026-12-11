namespace Refii.Tests.Net;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Host;
using Refii.Launcher.Core;
using Refii.Net;
using Refii.Text;

/// <summary>
/// 9B-6b AAA-41: the co-op connection badge, the join-code check, the rejoin offer, the block list and
/// the chat protocol over the co-op channel, plus the words and the setting behind them.
/// </summary>
[TestSuite]
public class CoopNetTests
{
	private static NetBridge.Link Link(string name, int status, bool relay = false, uint rtt = 0, string peer = "") =>
		new(peer.Length == 0 ? "peer-" + name : peer, name, 0x0A4D0001u, status, false, true, false, relay, rtt);

	[TestCase]
	public void TheBadgeReadsThePartnersLink()
	{
		AssertThat(Engine_CoopLink.Of(null, "Ann").State).IsEqual(Engine_CoopLink.State.None);
		AssertThat(Engine_CoopLink.Of(new List<NetBridge.Link>(), "Ann").State).IsEqual(Engine_CoopLink.State.None);

		// AN IDLE LINK IS NO PARTNER.
		AssertThat(Engine_CoopLink.Of(new[] { Link("Ann", 0) }, "Ann").State).IsEqual(Engine_CoopLink.State.None);

		Engine_CoopLink.Badge direct = Engine_CoopLink.Of(new[] { Link("Bob", 2, rtt: 40), Link("Ann", 2, rtt: 120) }, "Ann");
		AssertThat(direct.State).IsEqual(Engine_CoopLink.State.Direct);
		AssertThat(direct.RttMs).IsEqual(120u);
		AssertThat(direct.Quality).IsEqual(Engine_CoopLink.Quality.Fair);
		AssertThat(direct.PeerId).IsEqual("peer-Ann");

		Engine_CoopLink.Badge relayed = Engine_CoopLink.Of(new[] { Link("Ann", 2, relay: true, rtt: 210) }, "Ann");
		AssertThat(relayed.State).IsEqual(Engine_CoopLink.State.Relayed);
		AssertThat(relayed.Quality).IsEqual(Engine_CoopLink.Quality.Poor);

		// NO NAME YET: the best link there is, connected before pending before lost.
		Engine_CoopLink.Badge best = Engine_CoopLink.Of(new[] { Link("X", 3), Link("Y", 1), Link("Z", 2, rtt: 30) }, null);
		AssertThat(best.Name).IsEqual("Z");
		AssertThat(best.Quality).IsEqual(Engine_CoopLink.Quality.Good);
		AssertThat(Engine_CoopLink.Of(new[] { Link("X", 3), Link("Y", 1) }, "").State).IsEqual(Engine_CoopLink.State.Connecting);
		AssertThat(Engine_CoopLink.Of(new[] { Link("X", 3) }, "X").State).IsEqual(Engine_CoopLink.State.Lost);

		// A ROUND TRIP IS ONLY SHOWN ON A STANDING LINK, and 0 means not measured.
		AssertThat(Engine_CoopLink.Of(new[] { Link("X", 3, rtt: 50) }, "X").RttMs).IsEqual(0u);
		AssertThat(Engine_CoopLink.Grade(0)).IsEqual(Engine_CoopLink.Quality.Unknown);
		AssertThat(Engine_CoopLink.Grade(79)).IsEqual(Engine_CoopLink.Quality.Good);
		AssertThat(Engine_CoopLink.Grade(80)).IsEqual(Engine_CoopLink.Quality.Fair);
		AssertThat(Engine_CoopLink.Grade(150)).IsEqual(Engine_CoopLink.Quality.Poor);
	}

	[TestCase]
	public void TheBadgeLineNamesThePingPathAndQuality()
	{
		string line = Engine_CoopLink.Line(Engine_CoopLink.Of(new[] { Link("Ann", 2, rtt: 42) }, "Ann"));
		AssertThat(line).IsEqual("Connection: 42 ms, direct (good)");
		AssertThat(Engine_CoopLink.Line(Engine_CoopLink.Of(new[] { Link("Ann", 2, relay: true) }, "Ann")))
			.IsEqual("Connection: relayed (measuring)");
		AssertThat(Engine_CoopLink.Line(Engine_CoopLink.NoBadge)).IsEqual(string.Empty);
	}

	/// <summary>A REXJ4 code as the node writes it: version 4, an ed25519 peer, no shard or endpoint.</summary>
	private static string Rexj4(byte head = 0x48)
	{
		var bytes = new List<byte> { head, 0x4D, 0x53, 0x08, 0x3E };
		bytes.AddRange(Enumerable.Range(1, 32).Select(i => (byte)i));
		bytes.AddRange(Enumerable.Range(100, 16).Select(i => (byte)i));
		bytes.AddRange(new byte[] { 0, 0, 0, 0, 0x12, 0x34, 0x56, 0x78 });
		return Convert.ToBase64String(bytes.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
	}

	[TestCase]
	public void AJoinCodeIsCheckedBeforeTheNodeSeesIt()
	{
		string code = Rexj4();
		AssertThat(code.Length).IsLessEqual(Engine_JoinCode.MaxLength);
		AssertThat(Engine_JoinCode.Read(code)).IsEqual((Engine_JoinCode.Kind.JoinCode, code));

		// WHAT A CHAT APP ADDS AROUND IT is cleaned off.
		AssertThat(Engine_JoinCode.Read($"  Join code: \"{code}\"\n")).IsEqual((Engine_JoinCode.Kind.JoinCode, code));

		AssertThat(Engine_JoinCode.Read("").Kind).IsEqual(Engine_JoinCode.Kind.Empty);
		AssertThat(Engine_JoinCode.Read(null).Kind).IsEqual(Engine_JoinCode.Kind.Empty);
		AssertThat(Engine_JoinCode.Read("REXN-abcdef").Kind).IsEqual(Engine_JoinCode.Kind.FriendCode);
		AssertThat(Engine_JoinCode.Read("hello there").Kind).IsEqual(Engine_JoinCode.Kind.Invalid);

		// THE WRONG VERSION, A BAD CHARACTER, TOO SHORT OR TOO LONG.
		AssertThat(Engine_JoinCode.IsJoinCode(Rexj4(0x38))).IsFalse();
		AssertThat(Engine_JoinCode.IsJoinCode(code[..^1] + "+")).IsFalse();
		AssertThat(Engine_JoinCode.IsJoinCode(code[..30])).IsFalse();
		AssertThat(Engine_JoinCode.IsJoinCode(code + new string('A', 80))).IsFalse();

		// THE TEXT FORMS THE NODE STILL READS.
		string session = new('a', 32);
		AssertThat(Engine_JoinCode.IsJoinCode($"REXJ3|4D53083E|12D3KooWpeer|{session}|-|-|1234")).IsTrue();
		AssertThat(Engine_JoinCode.IsJoinCode($"REXJ2|4D53083E|12D3KooWpeer|{session}|-|-")).IsTrue();
		AssertThat(Engine_JoinCode.IsJoinCode($"12D3KooWpeer|4D53083E|{session}")).IsTrue();
		AssertThat(Engine_JoinCode.IsJoinCode($"REXJ3|4D53083E|12D3KooWpeer|{session}|-|-")).IsFalse();
		AssertThat(Engine_JoinCode.IsJoinCode($"12D3KooWpeer|NOTHEX|{session}")).IsFalse();
		AssertThat(Engine_JoinCode.IsJoinCode("12D3KooWpeer|4D53083E|abc")).IsFalse();
	}

	[TestCase]
	public void TheHostRestatesItsCodeAndADropIsOfferedBack()
	{
		var host = new Engine_CoopRejoin();
		string code = Rexj4();
		int asked = 0;
		string? Code()
		{
			asked++;
			return code;
		}

		AssertThat(host.Restate(Code, hostingWithPartner: false, 0)).IsNull();
		AssertThat(host.Restate(Code, true, 1000)).IsEqual(Engine_CoopRejoin.Prefix + code);
		AssertThat(host.Restate(Code, true, 1000 + Engine_CoopRejoin.RestateMs - 1)).IsNull();
		AssertThat(host.Restate(Code, true, 1000 + Engine_CoopRejoin.RestateMs)).IsNotNull();
		// THE NODE IS READ ONLY WHEN A RESTATEMENT IS DUE.
		AssertThat(asked).IsEqual(2);

		var joiner = new Engine_CoopRejoin();
		AssertThat(joiner.Take("SomethingElse:1", "Ann")).IsFalse();
		joiner.Observe(joinedAsClient: true, 0);
		AssertThat(joiner.Take(Engine_CoopRejoin.Prefix + code, "Ann")).IsTrue();
		AssertThat(joiner.HostCode).IsEqual(code);

		// A DROP NOT CHOSEN BY THE PLAYER IS OFFERED, for a while.
		joiner.Observe(false, 5000);
		AssertThat(joiner.Offer(6000)).IsEqual(("Ann", code));
		AssertThat(joiner.Offer(5000 + Engine_CoopRejoin.OfferMs + 1)).IsNull();

		// THE PLAYER'S OWN LEAVE IS NOT.
		joiner.Observe(true, 10_000_000);
		joiner.Take(Engine_CoopRejoin.Prefix + code, "Ann");
		joiner.Leaving();
		joiner.Observe(false, 10_000_100);
		AssertThat(joiner.Offer(10_000_200)).IsNull();

		// TAKING THE OFFER CLEARS IT; A NONSENSE CODE IS NEVER KEPT.
		joiner.Observe(true, 20_000_000);
		joiner.Take(Engine_CoopRejoin.Prefix + "not a code", "Ann");
		joiner.Take(Engine_CoopRejoin.Prefix + code, "Ann");
		joiner.Take(Engine_CoopRejoin.Prefix + "not a code", "Ann");
		joiner.Observe(false, 20_000_100);
		AssertThat(joiner.TakeOffer(20_000_200)).IsEqual(("Ann", code));
		AssertThat(joiner.Offer(20_000_300)).IsNull();
	}

	[TestCase]
	public void TheBlockListKeepsItsPlayersOnDisk()
	{
		string folder = Path.Combine(Path.GetTempPath(), "refii-block-" + Guid.NewGuid().ToString("N"));
		try
		{
			Engine_BlockList list = Engine_BlockList.At(folder);
			AssertThat(list.Count).IsEqual(0);
			AssertThat(list.Block("peer-b", "Bob")).IsTrue();
			AssertThat(list.Block("peer-a", "Ann\twith a tab")).IsTrue();
			AssertThat(list.Block("peer-b", "Bob")).IsFalse();
			AssertThat(list.Block("", "Nobody")).IsFalse();
			AssertThat(list.Block("bad\tpeer", "X")).IsFalse();
			AssertThat(list.IsBlocked("peer-a")).IsTrue();
			AssertThat(list.IsBlocked(null)).IsFalse();

			string path = Path.Combine(folder, Engine_BlockList.FileName);
			AssertThat(File.ReadAllText(path)).IsEqual("peer-a\tAnn with a tab\npeer-b\tBob\n");

			// READ BACK, with a hand-added comment and a blank line skipped.
			File.AppendAllText(path, "# a note\n\npeer-c\n");
			Engine_BlockList again = Engine_BlockList.At(folder);
			AssertThat(string.Join(",", again.Entries().Select(e => e.PeerId))).IsEqual("peer-c,peer-a,peer-b");
			AssertThat(again.Unblock("peer-b")).IsTrue();
			AssertThat(again.Unblock("peer-b")).IsFalse();
			AssertThat(Engine_BlockList.At(folder).IsBlocked("peer-b")).IsFalse();

			// NO FOLDER (a tool or a test without a profile): in memory only.
			var memory = new Engine_BlockList(string.Empty);
			AssertThat(memory.Block("p", "P")).IsTrue();
			AssertThat(memory.IsBlocked("p")).IsTrue();
		}
		finally
		{
			if (Directory.Exists(folder))
			{
				Directory.Delete(folder, true);
			}
		}
	}

	[TestCase]
	public void ChatLinesArriveOnceAndAreRestatedUntilAcknowledged()
	{
		var me = new Engine_CoopChat();
		var them = new Engine_CoopChat();

		AssertThat(me.Send("hello", enabled: false)).IsFalse();
		AssertThat(me.Send("   ", true)).IsFalse();
		AssertThat(me.Send("Hello: there\nfriend", true)).IsTrue();

		List<string> first = me.Outgoing(0);
		AssertThat(first.Count).IsEqual(1);
		AssertThat(first[0]).StartsWith(Engine_CoopChat.LinePrefix + "1:");

		// NOT RESENT BEFORE ITS TIME; RESENT AFTER.
		AssertThat(me.Outgoing(Engine_CoopChat.RestateMs - 1).Count).IsEqual(0);
		List<string> again = me.Outgoing(Engine_CoopChat.RestateMs);
		AssertThat(again).IsEqual(first);

		// THE OTHER SIDE SHOWS IT ONCE, ACKS EVERY COPY.
		AssertThat(them.Take(first[0], enabled: true, senderBlocked: false)).IsTrue();
		AssertThat(them.Take(again[0], true, false)).IsTrue();
		AssertThat(them.TakeArrived()).IsEqual("Hello: there friend");
		AssertThat(them.TakeArrived()).IsNull();
		AssertThat(them.History.Count).IsEqual(1);
		AssertThat(them.History[0].Mine).IsFalse();
		List<string> acks = them.Outgoing(0);
		AssertThat(acks).IsEqual(new List<string> { "RefiiChatAck:1", "RefiiChatAck:1" });

		// THE ACK STOPS THE RESTATEMENT.
		AssertThat(me.Take(acks[0], true, false)).IsTrue();
		AssertThat(me.Outgoing(10 * Engine_CoopChat.RestateMs).Count).IsEqual(0);
		AssertThat(me.History[0].Mine).IsTrue();

		// NEVER ACKED: given up after MaxTries sends.
		me.Send("anyone?", true);
		int sends = 0;
		for (ulong t = 0; t < 100; t++)
		{
			sends += me.Outgoing(t * Engine_CoopChat.RestateMs).Count;
		}

		AssertThat(sends).IsEqual(Engine_CoopChat.MaxTries);

		// CHAT OFF, OR A BLOCKED SENDER: taken (so nothing else reads it), never shown or acked.
		var off = new Engine_CoopChat();
		AssertThat(off.Take(first[0], enabled: false, senderBlocked: false)).IsTrue();
		AssertThat(off.Take(first[0], enabled: true, senderBlocked: true)).IsTrue();
		AssertThat(off.TakeArrived()).IsNull();
		AssertThat(off.Outgoing(0).Count).IsEqual(0);

		// NOT CHAT, OR BROKEN CHAT.
		AssertThat(off.Take("CoopHeroHeld:1:2", true, false)).IsFalse();
		AssertThat(off.Take(Engine_CoopChat.LinePrefix + "x:abc", true, false)).IsTrue();
		AssertThat(off.Take(Engine_CoopChat.LinePrefix + "5:%%%", true, false)).IsTrue();
		AssertThat(off.TakeArrived()).IsNull();

		// A NEW SESSION STARTS AGAIN.
		them.Reset();
		AssertThat(them.History.Count).IsEqual(0);
		them.Take(first[0], true, false);
		AssertThat(them.TakeArrived()).IsNotNull();
	}

	[TestCase]
	public void AChatLineIsCleanedAndCapped()
	{
		AssertThat(Engine_CoopChat.Clean(null)).IsEqual(string.Empty);
		AssertThat(Engine_CoopChat.Clean(" a\tb\r\nc ")).IsEqual("a b  c");
		AssertThat(Engine_CoopChat.Clean(new string('x', 500)).Length).IsEqual(Engine_CoopChat.MaxChars);

		// A SURROGATE PAIR CUT AT THE LIMIT IS DROPPED, never half sent.
		string emoji = new string('x', Engine_CoopChat.MaxChars - 1) + "\U0001F600";
		string clean = Engine_CoopChat.Clean(emoji);
		AssertThat(clean.Length).IsEqual(Engine_CoopChat.MaxChars - 1);
		AssertThat(char.IsHighSurrogate(clean[^1])).IsFalse();

		// UNICODE SURVIVES THE WIRE.
		var me = new Engine_CoopChat();
		var them = new Engine_CoopChat();
		me.Send("こんにちは, ça va?", true);
		them.Take(me.Outgoing(0)[0], true, false);
		AssertThat(them.TakeArrived()).IsEqual("こんにちは, ça va?");
	}

	[TestCase]
	public void TheCoopWordsAreInEveryLanguage()
	{
		string[] keys =
		{
			"REFII_MP_LINK_LINE", "REFII_MP_LINK_LINE_NO_PING", "REFII_MP_LINK_DIRECT", "REFII_MP_LINK_RELAYED",
			"REFII_MP_LINK_GOOD", "REFII_MP_LINK_FAIR", "REFII_MP_LINK_POOR", "REFII_MP_LINK_MEASURING",
			"REFII_MP_LINK_CONNECTING", "REFII_MP_LINK_LOST", "REFII_MP_LINK_ABOUT_DIRECT", "REFII_MP_LINK_ABOUT_RELAYED",
			"REFII_MP_LINK_ABOUT_LOST", "REFII_MP_LINK_ABOUT_CONNECTING", "REFII_MP_LINK_ABOUT_NONE",
			"REFII_MP_JOINCODE_ROW", "REFII_MP_JOINCODE_COPY", "REFII_MP_JOINCODE_COPIED", "REFII_MP_JOINCODE_NONE",
			"REFII_MP_JOINPASTE_ROW", "REFII_MP_JOINPASTE_OFFER", "REFII_MP_JOINPASTE_CONFIRM", "REFII_MP_JOINPASTE_EMPTY",
			"REFII_MP_JOINPASTE_FRIEND_CODE", "REFII_MP_JOINPASTE_INVALID", "REFII_MP_JOINPASTE_JOINING",
			"REFII_MP_JOINPASTE_REFUSED", "REFII_MP_REJOIN_ROW", "REFII_MP_REJOIN_ABOUT", "REFII_MP_REJOIN_REFUSED",
			"REFII_MP_CHAT_ROW", "REFII_MP_CHAT_ABOUT", "REFII_MP_CHAT_ENTRY", "REFII_MP_CHAT_FROM", "REFII_MP_CHAT_PARTNER",
			"REFII_MP_CHAT_YOU", "REFII_MP_CHAT_NOT_SENT", "REFII_MP_BLOCK_ROW", "REFII_MP_BLOCK_ABOUT", "REFII_MP_BLOCKED_NOW",
			"REFII_MP_UNBLOCK_ROW", "REFII_MP_UNBLOCK_ABOUT", "REFII_MP_UNBLOCKED_NOW", "REFII_SET_COOP_TEXT_CHAT",
			"REFII_SET_COOP_TEXT_CHAT_DESC",
		};
		foreach (string key in keys)
		{
			string english = Engine_OwnWords.Find(key, Engine_OwnWords.Cultures[0])!;
			int holes = Enumerable.Range(0, 4).Count(i => english.Contains("{" + i + "}", StringComparison.Ordinal));
			foreach (string culture in Engine_OwnWords.Cultures)
			{
				string? word = Engine_OwnWords.Find(key, culture);
				AssertThat(word).OverrideFailureMessage($"{key} in {culture}").IsNotNull();
				AssertThat(word!.Length).OverrideFailureMessage($"{key} in {culture} is too long").IsLessEqual(220);
				// EVERY TRANSLATION KEEPS THE SAME PLACEHOLDERS, or a name or number goes missing.
				for (int i = 0; i < holes; i++)
				{
					AssertThat(word.Contains("{" + i + "}", StringComparison.Ordinal))
						.OverrideFailureMessage($"{key} in {culture} lost {{{i}}}").IsTrue();
				}
			}
		}
	}

	[TestCase]
	public void TheChatSettingIsDefinedAndOnTheGameplayPage()
	{
		AssertThat(RuntimeCVarSet.TryGet(Engine_CoopChat.Key, out RuntimeCVarDefinition? definition)).IsTrue();
		AssertThat(definition!.DefaultValue).IsEqual("false");
		AssertThat(definition.ApplyTiming).IsEqual(SettingApplyTiming.Live);
		AssertThat(definition.Type).IsEqual(RuntimeCVarType.Bool);
		AssertThat(SettingMetadata.Classify(definition).Tier).IsEqual(SettingTier.Essential);
		AssertThat(Refii.Ui.Engine_UiGameplayOptions.PageRows().Any(row => row.Key == Engine_CoopChat.Key)).IsTrue();
	}

	[TestCase]
	public void TheJoinCodeExportsAreInTheBridgeAndTheAbiMoved()
	{
		string root = RepoSourceHelper.RepoRoot;
		string native = File.ReadAllText(Path.Combine(root, "src", "hostcore", "src", "rexnet.cpp"));
		string bridge = File.ReadAllText(Path.Combine(root, "Godot", "src", "host", "NetBridge.cs"));
		foreach (string export in new[] { "RefiiNetJoinSecret", "RefiiNetJoinFromSecret" })
		{
			AssertThat(native.Contains("REFII_HOST_ABI_EXPORT", StringComparison.Ordinal) &&
				native.Contains(export + "(", StringComparison.Ordinal)).OverrideFailureMessage(export).IsTrue();
			AssertThat(bridge.Contains("extern", StringComparison.Ordinal) && bridge.Contains(export + "(", StringComparison.Ordinal))
				.OverrideFailureMessage(export).IsTrue();
		}

		string exports = File.ReadAllText(Path.Combine(root, "src", "hostcore", "src", "host_exports.cpp"));
		AssertThat(exports.Contains($"{{ return {HostBridge.ExpectedAbiVersion}; }}", StringComparison.Ordinal)).IsTrue();
	}
}
