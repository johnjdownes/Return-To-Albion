namespace Refii.Tests.Modding;

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Mods;
using Refii.Text;

/// <summary>
/// The Babel writer's too-long override and the text bank's fall-back to the next culture, on tiny
/// hand-built books (the same layout the writer emits). No Godot type.
/// </summary>
[TestSuite]
public class BabelTextFixTests
{
	private static void U32(Stream s, uint v)
	{
		Span<byte> w = stackalloc byte[4];
		BinaryPrimitives.WriteUInt32BigEndian(w, v);
		s.Write(w);
	}

	private static byte[] Encode(string value)
	{
		var bytes = new byte[4 + ((value.Length + 1) * 2)];
		BinaryPrimitives.WriteUInt32BigEndian(bytes, (uint)(value.Length + 1));
		for (int i = 0; i < value.Length; i++)
		{
			BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(4 + (i * 2)), value[i]);
		}

		return bytes;
	}

	/// <summary>A book with one block holding every string; <paramref name="badPage"/> stores a page that cannot be inflated.</summary>
	private static byte[] Book(IReadOnlyList<(uint Key, string Value)> strings, bool badPage = false)
	{
		var block = new MemoryStream();
		var records = new List<(uint, uint)>();
		foreach ((uint _, string value) in strings)
		{
			records.Add((0u, (uint)block.Length));
			byte[] e = Encode(value);
			block.Write(e, 0, e.Length);
		}

		byte[] raw = block.ToArray();
		byte[] compressed;
		if (badPage)
		{
			compressed = new byte[] { 0x78, 0x9C, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
		}
		else
		{
			using var output = new MemoryStream();
			using (var z = new ZLibStream(output, CompressionLevel.Optimal, true))
			{
				z.Write(raw, 0, raw.Length);
			}

			compressed = output.ToArray();
		}

		var file = new MemoryStream();
		U32(file, 0x5B010000u);
		U32(file, (uint)strings.Count);
		for (int i = 0; i < strings.Count; i++)
		{
			U32(file, strings[i].Key);
			U32(file, records[i].Item1);
			U32(file, records[i].Item2);
		}

		U32(file, 1);
		U32(file, 0);
		U32(file, (uint)compressed.Length);
		U32(file, (uint)raw.Length);
		file.Write(compressed, 0, compressed.Length);
		file.Write(new byte[16]);   // the tail: size hint, no speech links, no groups, no speaker names
		return file.ToArray();
	}

	/// <summary>
	/// An override too long for a block must not delete the string the game shipped: the key keeps its
	/// original text, the error is reported, and the row does not count as applied.
	/// </summary>
	[TestCase]
	public void TestAnOverLongOverrideKeepsTheShippedString()
	{
		byte[] original = Book(new[] { (1u, "hello"), (2u, "world") });
		var rows = new List<BabelOverlayRow>
		{
			new() { Key = "0x00000001", Value = new string('x', 40000) },
			new() { Key = "0x00000002", Value = "earth" },
		};

		BabelOverlayResult result = BabelOverlay.Apply(original, rows);
		AssertThat(result.Errors.Count).OverrideFailureMessage(string.Join("|", result.Errors)).IsEqual(1);
		AssertThat(result.Applied).OverrideFailureMessage(string.Join("|", result.Errors)).IsEqual(1);

		var written = Engine_BabelDatabase.Parse(result.Bytes).Entries().ToDictionary(e => e.Key, e => e.Value);
		AssertThat(written[1u]).IsEqual("hello");
		AssertThat(written[2u]).IsEqual("earth");
	}

	/// <summary>A first culture whose book has a good tag table but a page that cannot be inflated leaves nothing in the bank the next culture's book is read into.</summary>
	[TestCase]
	public void TestAFailedBookLeavesNothingForTheNextCulture()
	{
		byte[] bad = Book(new[] { (1u, "bad one"), (2u, "bad two") }, badPage: true);
		byte[] good = Book(new[] { (2u, "good two"), (3u, "good three") });
		int calls = 0;
		TextBank bank = TextBank.Load(_ => calls++ == 0 ? bad : good);

		AssertThat(bank.TagCount).IsEqual(2);
		AssertThat(bank.TryLookup(1u, out _)).IsFalse();
		AssertThat(bank.TryLookup(2u, out string two)).IsTrue();
		AssertThat(two).IsEqual("good two");
		AssertThat(bank.TryLookup(3u, out string three)).IsTrue();
		AssertThat(three).IsEqual("good three");
	}
}
