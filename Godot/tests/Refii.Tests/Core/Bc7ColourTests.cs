namespace Refii.Tests.Core;

using System;
using GdUnit4;
using Refii.Textures;
using static GdUnit4.Assertions;

/// <summary>
/// The BC7 encoder's colour and packed profiles: what each one guarantees, checked without a GPU.
/// </summary>
[TestSuite]
public class Bc7ColourTests
{
	/// <summary>A smooth gradient with a little noise: what an enhanced colour map block looks like.</summary>
	private static void ColourBlock(Random random, byte[] texels, bool cutOut)
	{
		var start = new int[3];
		var slope = new int[3];
		for (int c = 0; c < 3; ++c)
		{
			start[c] = random.Next(20, 236);
			slope[c] = random.Next(-14, 15);
		}

		for (int i = 0; i < 16; ++i)
		{
			int along = (i % 4) + (i / 4);
			for (int c = 0; c < 3; ++c)
			{
				texels[(i * 4) + c] = (byte)Math.Clamp(start[c] + (slope[c] * along) + random.Next(-3, 4), 0, 255);
			}

			texels[(i * 4) + 3] = cutOut ? (byte)(random.Next(0, 2) == 0 ? 0 : 255) : (byte)255;
		}
	}

	private static void OrmBlock(Random random, byte[] texels, int run)
	{
		var start = new int[4];
		var slope = new int[4];
		for (int c = 0; c < 4; ++c)
		{
			start[c] = random.Next(0, 256);
			slope[c] = random.Next(-24, 25);
		}

		for (int i = 0; i < 16; ++i)
		{
			int axis = (run % 3 == 0) ? i % 4 : i / 4;
			for (int c = 0; c < 4; ++c)
			{
				int along = c % 2 == 0 ? axis : 3 - axis;
				texels[(i * 4) + c] = (byte)Math.Clamp(start[c] + (slope[c] * along) + random.Next(-3, 4), 0, 255);
			}
		}
	}

	private static long RgbError(byte[] texels, byte[] decoded)
	{
		long total = 0;
		for (int i = 0; i < 16; ++i)
		{
			for (int c = 0; c < 3; ++c)
			{
				int d = decoded[(i * 4) + c] - texels[(i * 4) + c];
				total += d * d;
			}
		}

		return total;
	}

	private static int Mode(byte[] block)
	{
		for (int bit = 0; bit < 8; ++bit)
		{
			if ((block[0] & (1 << bit)) != 0)
			{
				return bit;
			}
		}

		return 8;
	}

	/// <summary>An opaque colour block is mode 6 alone and decodes to alpha 255 for every texel.</summary>
	[TestCase]
	public void OpaqueColourBlocksUseMode6AndKeepAlpha255()
	{
		var random = new Random(11);
		var texels = new byte[64];
		var block = new byte[16];
		var decoded = new byte[64];
		for (int run = 0; run < 200; ++run)
		{
			ColourBlock(random, texels, cutOut: false);
			Engine_Bc7Encoder.EncodeBlock(texels, block, Bc7Content.Colour);
			AssertThat(Engine_Bc7Encoder.TryDecodeBlock(block, decoded)).IsTrue();
			AssertThat(Mode(block)).IsEqual(6);
			for (int i = 0; i < 16; ++i)
			{
				AssertThat((int)decoded[(i * 4) + 3]).IsEqual(255);
			}
		}
	}

	/// <summary>Colour BC7 makes less error than the refined BC1 fit, which is why it exists.</summary>
	[TestCase]
	public void ColourBc7BeatsRefinedBc1()
	{
		var random = new Random(12);
		var texels = new byte[64];
		var block = new byte[16];
		var decoded = new byte[64];
		long bc7Total = 0, bc1Total = 0;
		for (int run = 0; run < 200; ++run)
		{
			ColourBlock(random, texels, cutOut: false);
			Engine_Bc7Encoder.EncodeBlock(texels, block, Bc7Content.Colour);
			Engine_Bc7Encoder.TryDecodeBlock(block, decoded);
			bc7Total += RgbError(texels, decoded);
			bc1Total += Engine_BcEncoder.Bc1Error(texels, Engine_BcEncoder.Bc1BlockRefined(texels));
		}

		AssertThat(bc7Total).IsLess(bc1Total);
	}

	/// <summary>A 0/255 cut-out decodes exactly, and the colour error stays below BC3's colour block.</summary>
	[TestCase]
	public void CutOutAlphaIsExactAndColourBeatsBc3()
	{
		var random = new Random(13);
		var texels = new byte[64];
		var block = new byte[16];
		var decoded = new byte[64];
		long bc7Total = 0, bc3ColourTotal = 0;
		for (int run = 0; run < 200; ++run)
		{
			ColourBlock(random, texels, cutOut: true);
			Engine_Bc7Encoder.EncodeBlock(texels, block, Bc7Content.Colour);
			AssertThat(Engine_Bc7Encoder.TryDecodeBlock(block, decoded)).IsTrue();
			for (int i = 0; i < 16; ++i)
			{
				AssertThat((int)decoded[(i * 4) + 3]).IsEqual(texels[(i * 4) + 3]);
			}

			bc7Total += RgbError(texels, decoded);
			bc3ColourTotal += Engine_BcEncoder.Bc1Error(texels, Engine_BcEncoder.Bc1BlockRefined(texels));
		}

		AssertThat(bc7Total).IsGreaterEqual(0);
		AssertThat(bc7Total).IsLess(bc3ColourTotal);
	}

	/// <summary>The pruned packed search stays within 3% of the exhaustive one, and under BC3's colour block.</summary>
	[TestCase]
	public void PackedSearchIsWithinThreePercentOfExhaustive()
	{
		var random = new Random(14);
		var texels = new byte[64];
		var pruned = new byte[16];
		var full = new byte[16];
		var decoded = new byte[64];
		long prunedTotal = 0, fullTotal = 0, bc3ColourTotal = 0;
		for (int run = 0; run < 200; ++run)
		{
			OrmBlock(random, texels, run);
			Engine_Bc7Encoder.EncodeBlock(texels, pruned);
			AssertThat(Engine_Bc7Encoder.TryDecodeBlock(pruned, decoded)).IsTrue();
			for (int i = 0; i < 64; ++i)
			{
				int d = decoded[i] - texels[i];
				prunedTotal += d * d;
			}

			Engine_Bc7Encoder.EncodeBlockExhaustive(texels, full);
			Engine_Bc7Encoder.TryDecodeBlock(full, decoded);
			for (int i = 0; i < 64; ++i)
			{
				int d = decoded[i] - texels[i];
				fullTotal += d * d;
			}

			bc3ColourTotal += Engine_BcEncoder.Bc1Error(texels, Engine_BcEncoder.Bc1BlockRefined(texels));
		}

		AssertThat((double)prunedTotal).IsLessEqual(fullTotal * 1.03);
		AssertThat(prunedTotal).IsLess(bc3ColourTotal);
	}

	/// <summary>A flat block round-trips within one step in both profiles.</summary>
	[TestCase]
	public void FlatBlocksRoundTripInBothProfiles()
	{
		foreach (var content in new[] { Bc7Content.Packed, Bc7Content.Colour })
		{
			var texels = new byte[64];
			for (int i = 0; i < 16; ++i)
			{
				texels[(i * 4) + 0] = 200;
				texels[(i * 4) + 1] = 100;
				texels[(i * 4) + 2] = 50;
				texels[(i * 4) + 3] = 255;
			}

			var block = new byte[16];
			var decoded = new byte[64];
			Engine_Bc7Encoder.EncodeBlock(texels, block, content);
			AssertThat(Engine_Bc7Encoder.TryDecodeBlock(block, decoded)).IsTrue();
			for (int i = 0; i < 64; ++i)
			{
				AssertThat(Math.Abs(decoded[i] - texels[i])).IsLessEqual(1);
			}
		}
	}
}
