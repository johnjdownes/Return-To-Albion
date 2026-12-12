using GdUnit4;
using Refii.Lua.Kore;
using Refii.Models;
using Refii.Textures;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>Small decoder fixes: a corrupt chunk length, a short BC1 chain with cut-outs, a triangle-list span.</summary>
[TestSuite]
public sealed class DecoderBoundsFixTests
{
	/// <summary>A string length near int.MaxValue made Position + n wrap and the slice threw past the reader's own error.</summary>
	[TestCase]
	public void AHugeStringLengthFailsTheChunkCleanly()
	{
		// Header: signature, 5.1, format 0, little-endian, int 4, size_t 4, Instruction 4, number 8, not integral.
		byte[] chunk =
		{
			0x1B, (byte)'L', (byte)'u', (byte)'a', 0x51, 0x00, 0x01, 0x04, 0x04, 0x04, 0x08, 0x00,
			0xF0, 0xFF, 0xFF, 0x7F,
		};
		AssertThat(Engine_KoreChunk.TryRead(chunk, out _, out string error)).IsFalse();
		AssertThat(error).Contains("truncated");
	}

	/// <summary>One BC1 block with a three-colour palette and index 3 everywhere: transparent texels.</summary>
	private static byte[] PunchThroughBlocks()
	{
		var blocks = new byte[8];
		blocks[0] = 0x00; blocks[1] = 0x00; // c0 = 0
		blocks[2] = 0x00; blocks[3] = 0x10; // c0 > c1 would be the opaque 4-colour mode; c0 <= c1 is the 3-colour mode
		blocks[4] = blocks[5] = blocks[6] = blocks[7] = 0xFF; // every index is 3
		return blocks;
	}

	[TestCase]
	public void AShortBc1ChainWithCutOutsIsLeftForTheImageBuilder()
	{
		byte[] cutOut = PunchThroughBlocks();
		AssertThat(Engine_TexImage.Bc1HasPunchThrough(cutOut)).IsTrue();
		AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc1, new[] { cutOut }, 1, 5)).IsFalse();

		// An opaque BC1 chain, and a BC4 one, are still extended; BC3 and a full chain never are.
		byte[] opaque = new byte[8];
		opaque[0] = 0xFF; opaque[1] = 0xFF;
		AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc1, new[] { opaque }, 1, 5)).IsTrue();
		AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc4, new[] { cutOut }, 1, 5)).IsTrue();
		AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc3, new[] { opaque }, 1, 5)).IsFalse();
		AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc1, new[] { opaque }, 5, 5)).IsFalse();

		// A cut-out that only the shipped level 1 has still keeps the chain from being extended.
		AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc1, new[] { opaque, cutOut }, 2, 5)).IsFalse();
		AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc1, new[] { opaque, opaque }, 2, 5)).IsTrue();

		// The fix changes the bytes a cached BC1 cut-out holds, so the cache epoch moved past v4.
		AssertThat(Engine_TexCache.ConverterVersion).IsGreaterEqual(5);
	}

	[TestCase]
	public void ATriangleListSectionIsCappedToItsFaces()
	{
		AssertThat(Engine_MdlGeometry.TriangleListIndexCount(30, 4)).IsEqual(12);
		AssertThat(Engine_MdlGeometry.TriangleListIndexCount(12, 4)).IsEqual(12);
		// A span that is not a whole number of triangles loses its tail; so does one with no face count.
		AssertThat(Engine_MdlGeometry.TriangleListIndexCount(11, 0)).IsEqual(9);
		AssertThat(Engine_MdlGeometry.TriangleListIndexCount(10, 4)).IsEqual(9);
	}
}
