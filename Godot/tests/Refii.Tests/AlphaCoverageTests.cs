using System;
using System.Buffers.Binary;
using GdUnit4;
using Godot;
using Refii.Textures;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>Alpha coverage of the mip levels this code makes for cut-out textures (Engine_TexAlphaCoverage).</summary>
[TestSuite]
public sealed class AlphaCoverageTests
{
    private const int Edge = 128;

    /// <summary>Sparse one-texel strands: 255 at about one texel in five, the rest clear.</summary>
    private static byte[] Strands(int edge, int seed)
    {
        var random = new Random(seed);
        var alpha = new byte[edge * edge];
        for (int i = 0; i < alpha.Length; ++i)
        {
            alpha[i] = random.Next(5) == 0 ? (byte)255 : (byte)0;
        }

        return alpha;
    }

    private static double Coverage(ReadOnlySpan<byte> alpha, int count)
    {
        int passing = 0;
        for (int i = 0; i < count; ++i)
        {
            if (alpha[i] >= Engine_TexAlphaCoverage.PassingAlpha)
            {
                ++passing;
            }
        }

        return passing / (double)count;
    }

    [TestCase]
    public void ThinStrandsKeepTheirCoverageDownTheChain()
    {
        byte[] level = Strands(Edge, 7);
        AlphaCoverageTarget target = Engine_TexAlphaCoverage.Measure(level, 1, 0, level.Length, Engine_TexAlphaCoverage.AlphaTestFlag);
        AssertThat(target.Active).IsTrue();

        byte[] plain = (byte[])level.Clone();
        int w = Edge;
        for (int n = 1; n <= 3; ++n)
        {
            Engine_TexMipGen.Downscale(level, w, w, 1, level);
            Engine_TexMipGen.Downscale(plain, w, w, 1, plain);
            w /= 2;
            Engine_TexAlphaCoverage.Apply(level, 1, 0, w * w, target);
            AssertThat(Math.Abs(Coverage(level, w * w) - target.Fraction)).IsLess(0.05);
        }

        // The plain box filter has lost nearly all of it by level 3 (16x16): that is the thinning this fixes.
        AssertThat(Coverage(plain, 16 * 16)).IsLess(target.Fraction / 2);
        AssertThat(Coverage(level, 16 * 16)).IsGreater(target.Fraction / 2);
    }

    [TestCase]
    public void OpaqueClearAndBlendedTexturesAreLeftAlone()
    {
        var opaque = new byte[64];
        Array.Fill(opaque, (byte)255);
        AssertThat(Engine_TexAlphaCoverage.Measure(opaque, 1, 0, 64, 0).Active).IsFalse();
        AssertThat(Engine_TexAlphaCoverage.Measure(new byte[64], 1, 0, 64, Engine_TexAlphaCoverage.AlphaTestFlag).Active).IsFalse();

        // Without the alpha-test flag nothing is touched, whatever the alpha looks like.
        var ramp = new byte[256];
        for (int i = 0; i < 256; ++i)
        {
            ramp[i] = (byte)i;
        }

        AssertThat(Engine_TexAlphaCoverage.Measure(ramp, 1, 0, 256, 0).Active).IsFalse();
        AssertThat(Engine_TexAlphaCoverage.Measure(Strands(32, 3), 1, 0, 1024, 0).Active).IsFalse();
        byte[] before = (byte[])ramp.Clone();
        Engine_TexAlphaCoverage.Apply(ramp, 1, 0, 256, Engine_TexAlphaCoverage.Measure(ramp, 1, 0, 256, 0));
        AssertThat(ramp.AsSpan().SequenceEqual(before)).IsTrue();

        // The alpha-test flag marks a cut-out whatever its alpha looks like; the translucent flag never does.
        AssertThat(Engine_TexAlphaCoverage.Measure(ramp, 1, 0, 256, Engine_TexAlphaCoverage.AlphaTestFlag).Active).IsTrue();
        byte[] strands = Strands(32, 3);
        AssertThat(Engine_TexAlphaCoverage.Measure(strands, 1, 0, strands.Length, Engine_TexAlphaCoverage.TranslucentFlag).Active).IsFalse();
        AssertThat(Engine_TexAlphaCoverage.Measure(strands, 1, 0, strands.Length,
            Engine_TexAlphaCoverage.TranslucentFlag | Engine_TexAlphaCoverage.AlphaTestFlag).Active).IsFalse();

        // Already on target: no change.
        byte[] same = Strands(32, 3);
        byte[] copy = (byte[])same.Clone();
        Engine_TexAlphaCoverage.Apply(same, 1, 0, same.Length, Engine_TexAlphaCoverage.Measure(same, 1, 0, same.Length, 0));
        AssertThat(same.AsSpan().SequenceEqual(copy)).IsTrue();
    }

    /// <summary>The same walk on RGBA8 with a Godot mip chain; only alpha changes, only below level 0.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void GeneratedMipsOfACutoutImageKeepCoverage()
    {
        byte[] alpha = Strands(Edge, 11);
        var rgba = new byte[Edge * Edge * 4];
        for (int i = 0; i < alpha.Length; ++i)
        {
            rgba[(i * 4) + 0] = 10;
            rgba[(i * 4) + 1] = 20;
            rgba[(i * 4) + 2] = 30;
            rgba[(i * 4) + 3] = alpha[i];
        }

        using Image image = Image.CreateFromData(Edge, Edge, false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        AssertThat(Engine_TexAlphaCoverage.PreserveInImage(image, Engine_TexAlphaCoverage.AlphaTestFlag)).IsTrue();

        byte[] data = image.GetData();
        AssertThat(data.AsSpan(0, Edge * Edge * 4).SequenceEqual(rgba)).IsTrue();
        double target = Coverage(alpha, alpha.Length);
        int level = 3;
        int count = (Edge >> level) * (Edge >> level);
        var plane = new byte[count];
        int offset = (int)image.GetMipmapOffset(level);
        for (int i = 0; i < count; ++i)
        {
            plane[i] = data[offset + (i * 4) + 3];
        }

        AssertThat(Math.Abs(Coverage(plane, count) - target)).IsLess(0.07);

        // Opaque images are not touched.
        using Image solid = Image.CreateFromData(8, 8, false, Image.Format.Rgba8, MakeSolid());
        solid.GenerateMipmaps();
        AssertThat(Engine_TexAlphaCoverage.PreserveInImage(solid, 0)).IsFalse();
    }

    private static byte[] MakeSolid()
    {
        var bytes = new byte[8 * 8 * 4];
        Array.Fill(bytes, (byte)255);
        return bytes;
    }

    /// <summary>One texel at every alpha 0..255: after a rescale at a cut-off, the passing count is the count at or above it.</summary>
    [TestCase]
    public void ThePassingBoundaryIsExactAtEveryCutoff()
    {
        var all = new byte[256];
        for (int i = 0; i < 256; ++i)
        {
            all[i] = (byte)i;
        }

        AssertThat(Engine_TexAlphaCoverage.PassingAlpha).IsEqual(129);
        for (int cutoff = 33; cutoff <= 255; ++cutoff)
        {
            byte[] copy = (byte[])all.Clone();
            Engine_TexAlphaCoverage.Rescale(copy, 1, 0, 256, cutoff);
            AssertThat(Coverage(copy, 256) * 256).IsEqual(256 - cutoff);
        }

        // And CutoffFor lands on the cut-off whose count is the target's.
        var target = new AlphaCoverageTarget(true, 100 / 256.0);
        int chosen = Engine_TexAlphaCoverage.CutoffFor(all, 1, 0, 256, target);
        AssertThat(chosen).IsEqual(156);
    }

    private static byte[] Bc3Strands(int edge, int seed)
    {
        byte[] alpha = Strands(edge, seed);
        var rgba = new byte[edge * edge * 4];
        for (int i = 0; i < alpha.Length; ++i)
        {
            rgba[(i * 4) + 0] = (byte)(i % 251);
            rgba[(i * 4) + 1] = (byte)((i / edge) * 3);
            rgba[(i * 4) + 2] = 90;
            rgba[(i * 4) + 3] = alpha[i];
        }

        AssertThat(Engine_TexWriter.TryWrite(rgba, edge, edge, TexSurfaceFormat.Bc3, out byte[] file, out _)).IsTrue();
        return file;
    }

    private static byte[] WithFlags(byte[] file, int flags)
    {
        byte[] copy = (byte[])file.Clone();
        BinaryPrimitives.WriteInt32BigEndian(copy.AsSpan(0x0C), flags | 0x02);
        return copy;
    }

    /// <summary>Decompressed RGBA8 copy of an image, all levels.</summary>
    private static byte[] Rgba(Image image, out int levelCount)
    {
        using var copy = (Image)image.Duplicate();
        copy.Decompress();
        levelCount = copy.GetMipmapCount() + 1;
        return copy.GetData();
    }

    private static double LevelCoverage(byte[] rgba, int edge, int level, Image image)
    {
        using var copy = (Image)image.Duplicate();
        copy.Decompress();
        int offset = (int)copy.GetMipmapOffset(level);
        int count = Math.Max(1, edge >> level) * Math.Max(1, edge >> level);
        int passing = 0;
        for (int i = 0; i < count; ++i)
        {
            if (rgba[offset + (i * 4) + 3] >= Engine_TexAlphaCoverage.PassingAlpha)
            {
                ++passing;
            }
        }

        return passing / (double)count;
    }

    /// <summary>
    /// Through the public decode path: a one-level BC3 file is extended here. Flagged 0x20 it keeps coverage in
    /// the synthesized levels; flagless, blended (0x80) or both flags it is byte-identical to what it was before
    /// (no rescale), and the shipped level and every colour half are the same either way.
    /// </summary>
    [TestCase]
    [RequireGodotRuntime]
    public void ExtendedBc3ChainKeepsCoverageOnlyForAlphaTestedTextures()
    {
        const int edge = 64;
        byte[] file = Bc3Strands(edge, 21);
        Image? tested = Engine_TexImage.TryCreateImage(WithFlags(file, 0x20), out _, out _);
        Image? flagless = Engine_TexImage.TryCreateImage(WithFlags(file, 0), out _, out _);
        Image? blended = Engine_TexImage.TryCreateImage(WithFlags(file, 0x80), out _, out _);
        Image? both = Engine_TexImage.TryCreateImage(WithFlags(file, 0xA0), out _, out _);
        AssertThat(tested is not null && flagless is not null && blended is not null && both is not null).IsTrue();
        byte[] testedData = tested!.GetData();
        byte[] plainData = flagless!.GetData();
        AssertThat(blended!.GetData().AsSpan().SequenceEqual(plainData)).IsTrue();
        AssertThat(both!.GetData().AsSpan().SequenceEqual(plainData)).IsTrue();
        AssertThat(testedData.AsSpan().SequenceEqual(plainData)).IsFalse();
        AssertThat(testedData.Length).IsEqual(plainData.Length);

        // The shipped level (16 x 16 blocks of 16 bytes) is byte-identical; so is every block's colour half.
        int shipped = 16 * 16 * 16;
        AssertThat(testedData.AsSpan(0, shipped).SequenceEqual(plainData.AsSpan(0, shipped))).IsTrue();
        for (int block = 0; block < testedData.Length / 16; ++block)
        {
            AssertThat(testedData.AsSpan((block * 16) + 8, 8).SequenceEqual(plainData.AsSpan((block * 16) + 8, 8))).IsTrue();
        }

        byte[] testedRgba = Rgba(tested, out _);
        byte[] plainRgba = Rgba(flagless, out _);
        double target = LevelCoverage(testedRgba, edge, 0, tested);
        AssertThat(Math.Abs(LevelCoverage(testedRgba, edge, 3, tested) - target)).IsLess(0.1);
        AssertThat(LevelCoverage(plainRgba, edge, 3, flagless)).IsLess(target / 2);
    }

    /// <summary>A BC1 punch-through file (index 3 is clear), with its flags set, written the way the writer lays a raw file.</summary>
    private static byte[] Bc1PunchThrough(int edge, int flags, int seed)
    {
        int blocksWide = edge / 4;
        var random = new Random(seed);
        var linear = new byte[blocksWide * blocksWide * 8];
        for (int block = 0; block < blocksWide * blocksWide; ++block)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(linear.AsSpan(block * 8, 2), 0x1234);
            BinaryPrimitives.WriteUInt16LittleEndian(linear.AsSpan((block * 8) + 2, 2), 0xF00F);
            uint bits = 0;
            for (int texel = 0; texel < 16; ++texel)
            {
                uint index = random.Next(5) == 0 ? (uint)random.Next(2) : 3u;
                bits |= index << (texel * 2);
            }

            BinaryPrimitives.WriteUInt32LittleEndian(linear.AsSpan((block * 8) + 4, 4), bits);
        }

        byte[] payload = Engine_Xbox360Tiling.Tile(linear, blocksWide, blocksWide, 8);
        Engine_Xbox360Tiling.SwapWords16(payload);
        var file = new byte[Refii.Textures.TexHeader.Size + 4 + payload.Length];
        void Field(int at, int value) => BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(at, 4), value);
        Field(0x00, -1);
        Field(0x04, 4 + payload.Length);
        Field(0x08, 0);
        Field(0x0C, flags | 0x02);
        Field(0x10, edge);
        Field(0x14, edge);
        Field(0x18, (int)TexPixelFormat.Dxt1);
        Field(0x1C, 1);
        Field(0x20, Refii.Textures.TexHeader.Size);
        Field(0x50, 0);
        Field(Refii.Textures.TexHeader.Size, payload.Length);
        payload.CopyTo(file, Refii.Textures.TexHeader.Size + 4);
        return file;
    }

    /// <summary>The BC1 punch-through path regenerates a short chain; flagged 0x20 its levels keep coverage, flagless they do not.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void PunchThroughChainKeepsCoverageOnlyWhenAlphaTested()
    {
        const int edge = 64;
        Image? tested = Engine_TexImage.TryCreateImage(Bc1PunchThrough(edge, 0x20, 5), out _, out _);
        Image? flagless = Engine_TexImage.TryCreateImage(Bc1PunchThrough(edge, 0, 5), out _, out _);
        AssertThat(tested is not null && flagless is not null).IsTrue();
        byte[] testedRgba = Rgba(tested!, out _);
        byte[] plainRgba = Rgba(flagless!, out _);
        double target = LevelCoverage(testedRgba, edge, 0, tested!);
        AssertThat(target).IsGreater(0.05);
        AssertThat(Math.Abs(LevelCoverage(testedRgba, edge, 3, tested!) - target)).IsLess(0.12);
        AssertThat(LevelCoverage(plainRgba, edge, 3, flagless!)).IsLess(target / 2);
    }

    /// <summary>The generated levels of an RGBA8 image change in alpha only.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void PreserveInImageChangesOnlyAlphaBelowLevelZero()
    {
        byte[] alpha = Strands(Edge, 13);
        var rgba = new byte[Edge * Edge * 4];
        for (int i = 0; i < alpha.Length; ++i)
        {
            rgba[(i * 4) + 0] = (byte)(i % 200);
            rgba[(i * 4) + 1] = (byte)(i % 97);
            rgba[(i * 4) + 2] = (byte)(i % 53);
            rgba[(i * 4) + 3] = alpha[i];
        }

        using Image image = Image.CreateFromData(Edge, Edge, false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        byte[] before = image.GetData();
        AssertThat(Engine_TexAlphaCoverage.PreserveInImage(image, 0)).IsFalse();
        AssertThat(Engine_TexAlphaCoverage.PreserveInImage(image, 0x80 | 0x20)).IsFalse();
        AssertThat(image.GetData().AsSpan().SequenceEqual(before)).IsTrue();
        AssertThat(Engine_TexAlphaCoverage.PreserveInImage(image, 0x20)).IsTrue();
        byte[] after = image.GetData();
        AssertThat(after.AsSpan(0, Edge * Edge * 4).SequenceEqual(before.AsSpan(0, Edge * Edge * 4))).IsTrue();
        bool alphaChanged = false;
        for (int i = Edge * Edge * 4; i < after.Length; ++i)
        {
            if (after[i] != before[i])
            {
                AssertThat(i % 4).IsEqual(3);
                alphaChanged = true;
            }
        }

        AssertThat(alphaChanged).IsTrue();
    }

    /// <summary>The decode path hands the header's flags to its surface.</summary>
    [TestCase]
    public void DecodedSurfacesCarryTheHeaderFlags()
    {
        byte[] file = Bc3Strands(32, 2);
        AssertThat(Engine_TexData.TryDecodePooled(WithFlags(file, 0x20), out TexSurface tested, out _)).IsTrue();
        AssertThat(tested.HeaderFlags).IsEqual(0x22);
        Engine_TexData.Release(tested);
        AssertThat(Engine_TexData.TryDecodePooled(WithFlags(file, 0), out TexSurface flagless, out _)).IsTrue();
        AssertThat(flagless.HeaderFlags).IsEqual(0x02);
        Engine_TexData.Release(flagless);
    }

    /// <summary>The enhanced path measures the original before its upscale and applies it to the upscaled chain.</summary>
    [TestCase]
    public void TheEnhancedPathAppliesTheOriginalsCoverage()
    {
        string source = RepoSourceHelper.ReadGodotFile("res://src/Engine/tex/Engine_TexLibrary.cs");
        AssertThat(source).Contains("Engine_TexAlphaCoverage.PreserveInImage(upscaled, coverage);");
        AssertThat(source).Contains("TexHeader.TryParse(source, out TexHeader sourceHeader, out _)");
    }

    [TestCase]
    public void ACutoffAtOrBelowZeroLeavesTheLevelAsItIs()
    {
        byte[] level = { 0, 40, 200, 255 };
        Engine_TexAlphaCoverage.Rescale(level, 1, 0, level.Length, 0);
        Engine_TexAlphaCoverage.Rescale(level, 1, 0, level.Length, -5);
        AssertThat(level).IsEqual(new byte[] { 0, 40, 200, 255 });
    }
}
