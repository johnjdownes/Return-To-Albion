using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Refii.Hero;
using Refii.Models;
using Refii.Textures;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>
/// The see-through character fixes: explicit (DXT3) alpha read as BC2 and rebuilt per texel, single-sided cards
/// kept out of the both-sides cull, parallax kept off cut-out surfaces, and the preview stage's cover.
/// </summary>
[TestSuite]
public sealed class TransparencyFixTests
{
    private const int HeaderBytes = 84;

    private static byte[] ConstantTexture(int width, int height, int codec, uint plane0, uint plane1)
    {
        var d = new byte[HeaderBytes + 48];
        void Put(int at, int value) => BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(at), value);
        Put(0x00, -2);
        Put(0x04, 48);
        Put(0x10, width);
        Put(0x14, height);
        Put(0x18, 39);
        Put(0x1C, 1);
        Put(0x20, HeaderBytes);
        Put(0x50, codec);
        Put(HeaderBytes, (int)plane0);
        Put(HeaderBytes + 4, 0x7F);
        Put(HeaderBytes + 12, (int)plane1);
        Put(HeaderBytes + 16, 0x7F);
        return d;
    }

    private static ulong Nibbles(params int[] values)
    {
        ulong result = 0;
        for (int i = 0; i < 16; ++i)
        {
            result |= (ulong)values[i % values.Length] << (i * 4);
        }

        return result;
    }

    private static ulong Indices(Func<int, int> index)
    {
        ulong packed = 0;
        for (int i = 0; i < 16; ++i)
        {
            packed |= (ulong)index(i) << (i * 3);
        }

        return packed;
    }

    /// <summary>Eight-level ramp (a0 greater than a1): every index quantised to its own nibble, texel 0 lowest.</summary>
    [TestCase]
    public void MixedAlphaBlockKeepsPerTexelAlphaOnTheEightLevelRamp()
    {
        ulong block = Engine_LhTexCodec.ExplicitAlphaFromRamp(255, 0, Indices(i => i & 7));
        AssertThat(block).IsEqual(Nibbles(15, 0, 13, 11, 9, 6, 4, 2));
    }

    /// <summary>Six-level ramp (a0 not greater than a1): the last two entries are 0 and 255.</summary>
    [TestCase]
    public void MixedAlphaBlockKeepsPerTexelAlphaOnTheSixLevelRamp()
    {
        ulong block = Engine_LhTexCodec.ExplicitAlphaFromRamp(0, 255, Indices(i => i & 7));
        AssertThat(block).IsEqual(Nibbles(0, 15, 3, 6, 9, 12, 0, 15));
    }

    /// <summary>Equal endpoints (the Fable 3 flat case, indices left at zero) give one flat alpha.</summary>
    [TestCase]
    public void FlatEndpointsGiveAFlatBlock()
    {
        AssertThat(Engine_LhTexCodec.ExplicitAlphaFromRamp(170, 170, 0UL)).IsEqual(Nibbles(10));
        AssertThat(Engine_LhTexCodec.ExplicitAlphaFromRamp(0, 0, 0UL)).IsEqual(0UL);
        AssertThat(Engine_LhTexCodec.ExplicitAlphaFromRamp(255, 255, 0UL)).IsEqual(ulong.MaxValue);
    }

    /// <summary>The nibbles rebuilt are the ones the BC2 reader widens back, texel by texel.</summary>
    [TestCase]
    public void RebuiltBlockReadsBackThroughTheExplicitAlphaReader()
    {
        ulong block = Engine_LhTexCodec.ExplicitAlphaFromRamp(255, 0, Indices(i => i & 7));
        var bytes = new byte[16];
        BitConverter.TryWriteBytes(bytes.AsSpan(0, 8), block);
        var gray = new byte[16];
        Engine_TexMipGen.DecodeExplicitAlphaInto(bytes, 16, 0, 4, 4, gray);
        int[] expected = { 15, 0, 13, 11, 9, 6, 4, 2 };
        for (int i = 0; i < 16; ++i)
        {
            AssertThat((int)gray[i]).IsEqual(expected[i & 7] * 17);
        }
    }

    /// <summary>Codec 1 is explicit alpha (BC2), codec 2 interpolated (BC3), codec 3 two BC4 planes (BC5).</summary>
    [TestCase]
    public void CodecsMapToTheirOwnBlockFormats()
    {
        AssertThat(Engine_TexData.TryDecode(
            ConstantTexture(32, 32, 1, Engine_TexPlanes.CompConstantFill, Engine_TexPlanes.CompConstantFill),
            out TexSurface explicitAlpha, out _)).IsTrue();
        AssertThat(explicitAlpha.Format).IsEqual(TexSurfaceFormat.Bc2);
        AssertThat(explicitAlpha.Data.Length).IsEqual(64 * 16);

        // A constant explicit-alpha plane is the same nibble-replicated bytes as before, in the block's first half.
        for (int i = 0; i < 8; ++i)
        {
            AssertThat((int)explicitAlpha.Data[i]).IsEqual(0x77);
        }

        AssertThat(Engine_TexData.TryDecode(
            ConstantTexture(32, 32, 2, Engine_TexPlanes.CompConstantFill, Engine_TexPlanes.CompConstantFill),
            out TexSurface interpolated, out _)).IsTrue();
        AssertThat(interpolated.Format).IsEqual(TexSurfaceFormat.Bc3);
        AssertThat((int)interpolated.Data[0]).IsEqual(0x7F);

        AssertThat(Engine_TexData.TryDecode(
            ConstantTexture(32, 32, 3, Engine_TexPlanes.CompConstantFill, Engine_TexPlanes.CompConstantFill),
            out TexSurface twoChannel, out _)).IsTrue();
        AssertThat(twoChannel.Format).IsEqual(TexSurfaceFormat.Bc5);
    }

    [TestCase]
    public void Bc2IsDxt3AndKeepsItsChain()
    {
        AssertThat(Engine_TexImage.ToGodotFormat(TexSurfaceFormat.Bc2)).IsEqual(Image.Format.Dxt3);
        var noLevels = new List<byte[]>();
        AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc2, noLevels, 1, 6)).IsFalse();
        AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc3, noLevels, 1, 6)).IsFalse();
        AssertThat(Engine_TexData.ShouldSynthesizeMips(TexSurfaceFormat.Bc4, noLevels, 1, 6)).IsTrue();
        AssertThat(Engine_TexCache.ConverterVersion).IsGreaterEqual(6);
    }

    /// <summary>The encoder writes explicit alpha a nibble per texel, within half a step of the source.</summary>
    [TestCase]
    public void Bc2EncodeRoundTripsAlphaToANibble()
    {
        var random = new Random(5);
        var rgba = new byte[8 * 8 * 4];
        random.NextBytes(rgba);
        byte[]? encoded = Engine_BcEncoder.Encode(rgba, 8, 8, TexSurfaceFormat.Bc2);
        AssertThat(encoded is not null).IsTrue();
        AssertThat(encoded!.Length).IsEqual(4 * 16);

        var gray = new byte[8 * 8];
        Engine_TexMipGen.DecodeExplicitAlphaInto(encoded, 16, 0, 8, 8, gray);
        for (int i = 0; i < 64; ++i)
        {
            AssertThat(Math.Abs(gray[i] - rgba[(i * 4) + 3])).IsLessEqual(8);
        }
    }

    /// <summary>A short codec-1 chain gets its tail with the alpha kept explicit, not turned into BC3 or dropped.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void ShortExplicitAlphaChainBuildsADxt3ImageWithMips()
    {
        byte[] texture = ConstantTexture(32, 32, 1, Engine_TexPlanes.CompConstantFill, Engine_TexPlanes.CompConstantFill);
        Image? image = Engine_TexImage.TryCreateImage(texture, out bool hasAlpha, out string error);
        AssertThat(image is not null).IsTrue();
        AssertThat(error).IsEqual(string.Empty);
        AssertThat(hasAlpha).IsTrue();
        AssertThat(image!.GetFormat()).IsEqual(Image.Format.Dxt3);
        AssertThat(image.HasMipmaps()).IsTrue();

        // The synthesized tail keeps the explicit alpha: a constant 0x77 source stays 0x77 in level 1
        // (an interpolated-alpha re-encode would write endpoints and indices there instead).
        byte[] data = image.GetData();
        int level1 = 64 * 16;
        for (int i = 0; i < 8; ++i)
        {
            AssertThat((int)data[level1 + i]).IsEqual(0x77);
        }
    }

    /// <summary>LSB-first bits packed into big-endian 32-bit words, as a variant body is read.</summary>
    private sealed class BodyWriter
    {
        private readonly List<uint> _words = new();
        private int _bit;

        public void Write(uint value, int bits)
        {
            for (int i = 0; i < bits; ++i, ++_bit)
            {
                if (_bit / 32 >= _words.Count)
                {
                    _words.Add(0);
                }

                if (((value >> i) & 1) != 0)
                {
                    _words[_bit / 32] |= 1u << (_bit % 32);
                }
            }
        }

        /// <summary>A Fable 3 frequency table of <paramref name="count"/> entries with one symbol of frequency 1.</summary>
        public void SingleSymbolTable(int count, int symbol)
        {
            for (int i = 0; i < count; ++i)
            {
                if (i == symbol)
                {
                    Write(1, 1);
                    Write(0, 1);
                    Write(1, 4);
                }
                else
                {
                    Write(0, 1);
                }
            }
        }

        public byte[] ToBody()
        {
            int words = Math.Max(_words.Count, 64);
            var body = new byte[words * 4];
            for (int i = 0; i < _words.Count; ++i)
            {
                BinaryPrimitives.WriteUInt32BigEndian(body.AsSpan(i * 4), _words[i]);
            }

            return body;
        }
    }

    /// <summary>
    /// A two-block (8x4) Fable 3 variant body whose every symbol table has one leaf, so the stream holds only
    /// the tables and each block's raw bits; <paramref name="writeBlocks"/> adds those.
    /// </summary>
    private static byte[] VariantBody(int opSymbol, Action<BodyWriter> writeBlocks)
    {
        var w = new BodyWriter();
        w.Write(0, 44);
        w.SingleSymbolTable(64, 32);
        w.SingleSymbolTable(32, 31);
        w.SingleSymbolTable(512, 1);
        w.SingleSymbolTable(32, opSymbol);
        writeBlocks(w);
        return w.ToBody();
    }

    /// <summary>
    /// An op-3 block of an explicit-alpha plane (mode 1) keeps its per-texel alpha. Endpoints 255 and 4, a ramp
    /// of levels 0,1,1,1 / 1,2,2,2 ... mapped to BC3 indices 1,7,7,7 / 7,6,6,6, quantised to nibbles; writing
    /// only the endpoints would give 0x04FF.
    /// </summary>
    [TestCase]
    public void VariantMixedBlockDecodesToPerTexelNibbles()
    {
        byte[] body = VariantBody(3 << 3, w =>
        {
            w.Write(0, 3);
            w.Write(0, 3);
        });
        AssertThat(Engine_LhTexCodec.TryDecodeVariant(
            body, 0, body.Length, 1, 8, 4, Engine_LhTexCodec.TexScheme.Fable3, out byte[] blocks, out string error)).IsTrue();
        AssertThat(error).IsEqual(string.Empty);
        AssertThat(blocks.Length).IsEqual(16);

        // Row 0: levels 0,1,1,1 -> a1, idx7, idx7, idx7; rows 1-3: 1,2,2,2 -> idx7, idx6, idx6, idx6.
        int a0 = 255;
        int a1 = 4;
        int idx7 = ((1 * a0) + (6 * a1)) / 7;
        int idx6 = ((2 * a0) + (5 * a1)) / 7;
        int[] row0 = { a1, idx7, idx7, idx7 };
        int[] rowN = { idx7, idx6, idx6, idx6 };
        ulong expected = 0;
        for (int texel = 0; texel < 16; ++texel)
        {
            int alpha = texel < 4 ? row0[texel] : rowN[texel & 3];
            expected |= (ulong)((alpha + 8) / 17) << (texel * 4);
        }

        AssertThat(BitConverter.ToUInt64(blocks, 0)).IsEqual(expected);
        AssertThat(BitConverter.ToUInt64(blocks, 8)).IsEqual(expected);
        AssertThat(expected).IsNotEqual(0x04FFUL);
    }

    /// <summary>An op-2 constant block of an explicit-alpha plane is its nibble replicated into all eight bytes.</summary>
    [TestCase]
    public void VariantConstantBlockReplicatesItsNibble()
    {
        byte[] body = VariantBody(2 << 3, w =>
        {
            w.Write(0x05, 8);
            w.Write(0x0A, 8);
        });
        AssertThat(Engine_LhTexCodec.TryDecodeVariant(
            body, 0, body.Length, 1, 8, 4, Engine_LhTexCodec.TexScheme.Fable3, out byte[] blocks, out _)).IsTrue();
        for (int i = 0; i < 8; ++i)
        {
            AssertThat((int)blocks[i]).IsEqual(0x55);
            AssertThat((int)blocks[8 + i]).IsEqual(0xAA);
        }
    }

    private static byte[] DecodeVariantBlocks(byte[] body, int mode, bool explicitAlpha)
    {
        AssertThat(Engine_LhTexCodec.TryDecodeVariant(
            body, 0, body.Length, mode, 8, 4, Engine_LhTexCodec.TexScheme.Fable3, explicitAlpha,
            out byte[] blocks, out string error)).IsTrue();
        AssertThat(error).IsEqual(string.Empty);
        return blocks;
    }

    /// <summary>A mode-2 constant block decoded for an explicit surface is the 8-bit value as replicated nibbles.</summary>
    [TestCase]
    public void ModeTwoConstantBlockIntoExplicitSurfaceIsNibbles()
    {
        byte[] body = VariantBody(2 << 3, w =>
        {
            w.Write(0xAA, 8);
            w.Write(0x80, 8);
        });
        byte[] blocks = DecodeVariantBlocks(body, 2, true);
        AssertThat(BitConverter.ToUInt64(blocks, 0)).IsEqual(0xAAAAAAAAAAAAAAAAUL);
        AssertThat(BitConverter.ToUInt64(blocks, 8)).IsEqual(Nibbles(8));
    }

    /// <summary>A mode-2 mixed block decoded for an explicit surface is the per-texel nibbles of its ramp.</summary>
    [TestCase]
    public void ModeTwoMixedBlockIntoExplicitSurfaceIsNibbles()
    {
        byte[] body = VariantBody(3 << 3, w =>
        {
            w.Write(0, 3);
            w.Write(0, 3);
        });
        byte[] layout = DecodeVariantBlocks(body, 2, false);
        ulong a0a1 = BitConverter.ToUInt64(layout, 0);
        int a0 = (int)(a0a1 & 0xFF);
        int a1 = (int)((a0a1 >> 8) & 0xFF);
        ulong packed = a0a1 >> 16;
        byte[] blocks = DecodeVariantBlocks(body, 2, true);
        AssertThat(BitConverter.ToUInt64(blocks, 0)).IsEqual(Engine_LhTexCodec.ExplicitAlphaFromRamp(a0, a1, packed));
        AssertThat(BitConverter.ToUInt64(blocks, 0)).IsNotEqual(a0a1);
    }

    /// <summary>A mode-1 constant block decoded for a BC3 surface is the constant endpoint pair, not nibbles.</summary>
    [TestCase]
    public void ModeOneConstantBlockIntoBc3SurfaceIsEndpoints()
    {
        byte[] body = VariantBody(2 << 3, w =>
        {
            w.Write(0x05, 8);
            w.Write(0x0A, 8);
        });
        byte[] blocks = DecodeVariantBlocks(body, 1, false);
        AssertThat(BitConverter.ToUInt64(blocks, 0)).IsEqual(0x55UL * 0x0101UL);
        AssertThat(BitConverter.ToUInt64(blocks, 8)).IsEqual(0xAAUL * 0x0101UL);
    }

    /// <summary>A mode-1 mixed block decoded for a BC3 surface is the endpoints and the packed indices.</summary>
    [TestCase]
    public void ModeOneMixedBlockIntoBc3SurfaceIsEndpointsAndIndices()
    {
        byte[] body = VariantBody(3 << 3, w =>
        {
            w.Write(0, 3);
            w.Write(0, 3);
        });
        ulong explicitBlock = BitConverter.ToUInt64(DecodeVariantBlocks(body, 1, true), 0);
        ulong bc3 = BitConverter.ToUInt64(DecodeVariantBlocks(body, 1, false), 0);
        AssertThat(bc3).IsNotEqual(explicitBlock);
        // The same body as mode 2 into BC3 is the identical layout: the layout is the surface's alone.
        AssertThat(bc3).IsEqual(BitConverter.ToUInt64(DecodeVariantBlocks(body, 2, false), 0));
    }

    private static byte[] VariantLevel(int codec, uint alphaComp, byte[] body)
    {
        var d = new byte[TexHeaderBytesForLevel + body.Length];
        BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(0), Engine_TexPlanes.CompConstantFill);
        BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(4), 0x07E0);
        BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(12), alphaComp);
        BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(16), TexHeaderBytesForLevel);
        BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(20), (uint)body.Length);
        body.CopyTo(d, TexHeaderBytesForLevel);
        return d;
    }

    private const int TexHeaderBytesForLevel = 48;

    /// <summary>
    /// A mode-2 alpha plane in a codec-1 level lands as BC2 nibbles (it used to land as two bytes and zeros, mostly
    /// transparent); a mode-1 alpha plane in a codec-2 level lands in the BC3 layout.
    /// </summary>
    [TestCase]
    public void LevelDecodeWritesTheAlphaPlaneInTheLayoutOfTheSurface()
    {
        byte[] constant = VariantBody(2 << 3, w =>
        {
            w.Write(0xAA, 8);
            w.Write(0xAA, 8);
        });

        var codec1 = new TexHeader { CodecId = 1, Width = 8, Height = 4 };
        byte[] level1 = VariantLevel(1, Engine_TexPlanes.CompVariantB, constant);
        AssertThat(Engine_TexPlanes.TryDecodeLevel(level1, 0, codec1, out byte[] surface1, out string error1)).IsTrue();
        AssertThat(error1).IsEqual(string.Empty);
        AssertThat(BitConverter.ToUInt64(surface1, 0)).IsEqual(0xAAAAAAAAAAAAAAAAUL);
        AssertThat(BitConverter.ToUInt64(surface1, 16)).IsEqual(0xAAAAAAAAAAAAAAAAUL);

        var codec2 = new TexHeader { CodecId = 2, Width = 8, Height = 4 };
        byte[] level2 = VariantLevel(2, Engine_TexPlanes.CompVariantA, VariantBody(2 << 3, w =>
        {
            w.Write(0x0A, 8);
            w.Write(0x0A, 8);
        }));
        AssertThat(Engine_TexPlanes.TryDecodeLevel(level2, 0, codec2, out byte[] surface2, out string error2)).IsTrue();
        AssertThat(error2).IsEqual(string.Empty);
        // Plane 1 is the alpha half, at offset 0 of the block (colour sits at 8). A mode-1 constant carries a
        // nibble (0xA), which is alpha 0xAA: as a BC3 constant block both endpoints are 0xAA, indices 0.
        AssertThat(BitConverter.ToUInt64(surface2, 0)).IsEqual(0xAAUL * 0x0101UL);
    }

    /// <summary>
    /// A dyed or morphed copy of a cut-out or blended surface must not turn parallax back on.
    /// </summary>
    [TestCase]
    [RequireGodotRuntime]
    public void MorphedCopyKeepsParallaxOffOnCutoutAndBlendedSurfaces()
    {
        var shader = new Shader { Code = "shader_type spatial;\nuniform bool alpha_scissor_on = false;\nvoid fragment() { ALBEDO = vec3(alpha_scissor_on ? 1.0 : 0.0); }" };
        var plain = new ShaderMaterial { Shader = shader };
        AssertThat(Engine_HeroTextureMorph.ParallaxAllowed(plain, true)).IsTrue();
        AssertThat(Engine_HeroTextureMorph.ParallaxAllowed(plain, false)).IsFalse();

        var cutout = new ShaderMaterial { Shader = shader };
        cutout.SetShaderParameter("alpha_scissor_on", true);
        AssertThat(Engine_HeroTextureMorph.ParallaxAllowed(cutout, true)).IsFalse();

        var blended = new ShaderMaterial { Shader = shader };
        blended.NextPass = new ShaderMaterial { Shader = shader };
        AssertThat(Engine_HeroTextureMorph.ParallaxAllowed(blended, true)).IsFalse();
    }

    /// <summary>
    /// Two poster pairs plus single-sided cards are not a both-sides mesh: the cull would remove the single cards
    /// from behind. A mesh that pairs all but a stray triangle still is.
    /// </summary>
    [TestCase]
    public void SingleSidedCardsKeepAMixedMeshTwoSided()
    {
        var positions = new List<float>();
        var indices = new List<uint>();
        void Quad(float x, float y, float z, bool twin)
        {
            uint at = (uint)(positions.Count / 3);
            float[] corners = { x, y, z, x + 1, y, z, x + 1, y + 1, z, x, y + 1, z };
            positions.AddRange(corners);
            indices.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
            if (twin)
            {
                uint back = (uint)(positions.Count / 3);
                positions.AddRange(corners);
                indices.AddRange(new[] { back, back + 2, back + 1, back, back + 3, back + 2 });
            }
        }

        // One poster pair (4 triangles) and four single cards (8 triangles): a third paired.
        Quad(0, 0, 0, twin: true);
        for (int i = 1; i <= 4; ++i)
        {
            Quad(i * 3, 0, 0, twin: false);
        }

        AssertThat(Engine_MdlGeometry.DetectExplicitBothSides(positions.ToArray(), indices.ToArray())).IsFalse();

        // 60 pairs plus one single card: 240 of 242 triangles pair, over the bar.
        positions.Clear();
        indices.Clear();
        for (int i = 0; i < 60; ++i)
        {
            Quad(i * 3, 0, 0, twin: true);
        }

        Quad(1000, 0, 0, twin: false);
        AssertThat(Engine_MdlGeometry.DetectExplicitBothSides(positions.ToArray(), indices.ToArray())).IsTrue();

        // 12 pairs plus a single card: 48 of 50 is under the bar.
        positions.Clear();
        indices.Clear();
        for (int i = 0; i < 12; ++i)
        {
            Quad(i * 3, 0, 0, twin: true);
        }

        Quad(1000, 0, 0, twin: false);
        AssertThat(Engine_MdlGeometry.DetectExplicitBothSides(positions.ToArray(), indices.ToArray())).IsFalse();
    }

    [TestCase]
    public void ParallaxStaysOffAlphaTestedAndBlendedSurfaces()
    {
        AssertThat(Engine_MdlMaterial.ParallaxHeightOn(true, false, false)).IsTrue();
        AssertThat(Engine_MdlMaterial.ParallaxHeightOn(true, true, false)).IsFalse();
        AssertThat(Engine_MdlMaterial.ParallaxHeightOn(true, false, true)).IsFalse();
        AssertThat(Engine_MdlMaterial.ParallaxHeightOn(false, false, false)).IsFalse();
    }

    [TestCase]
    public void StageCoverFollowsTheWorld()
    {
        // A blended next pass: tested opaque pass at the world's reference, unless the material states its own.
        UiStageCover fur = Engine_UiStageCoverRules.Choose(true, true, float.NaN, float.NaN);
        AssertThat(fur.Kind).IsEqual(UiStageCoverKind.Translucent);
        AssertThat(fur.Threshold).IsEqual(Engine_MdlMaterial.OpaquePassAlpha);
        AssertThat(Engine_UiStageCoverRules.Choose(true, true, 0.5f, float.NaN).Threshold).IsEqual(0.5f);

        // A cutout: its stated reference, else the world's cut-out reference (not 0.5).
        UiStageCover cutout = Engine_UiStageCoverRules.Choose(false, true, float.NaN, float.NaN);
        AssertThat(cutout.Kind).IsEqual(UiStageCoverKind.Cutout);
        AssertThat(cutout.Threshold).IsEqual(Engine_MdlMaterial.CutoutAlpha);
        AssertThat(Engine_UiStageCoverRules.Choose(false, true, 0.25f, float.NaN).Threshold).IsEqual(0.25f);

        // Classic states its test through xr_alpha_threshold.
        UiStageCover classic = Engine_UiStageCoverRules.Choose(false, false, float.NaN, 0.5f);
        AssertThat(classic.Kind).IsEqual(UiStageCoverKind.Cutout);
        AssertThat(classic.Threshold).IsEqual(0.5f);

        AssertThat(Engine_UiStageCoverRules.Choose(false, false, float.NaN, float.NaN).Kind).IsEqual(UiStageCoverKind.Solid);
        AssertThat(Engine_UiStageCoverRules.Choose(false, false, 0.5f, float.NaN).Kind).IsEqual(UiStageCoverKind.Solid);
    }
}
