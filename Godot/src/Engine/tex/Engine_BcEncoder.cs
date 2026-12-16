using System;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

using Refii.Core;

using Refii.Ui;

namespace Refii.Textures;

internal static class Engine_BcEncoder
{
    internal static byte[]? Encode(
        byte[] rgba, int width, int height, TexSurfaceFormat format, bool refined = false)
    {
        int size = EncodedBytes(width, height, format);
        if (size == 0)
        {
            return null;
        }

        var output = new byte[size];
        return EncodeInto(rgba, width, height, format, output, 0, refined) ? output : null;
    }

    /// <summary>Block bytes for one level, or 0 for a format this encoder does not write.</summary>
    internal static int EncodedBytes(int width, int height, TexSurfaceFormat format)
    {
        int blockBytes = BlockBytes(format);
        return blockBytes * Math.Max(1, (width + 3) / 4) * Math.Max(1, (height + 3) / 4);
    }

    private static int BlockBytes(TexSurfaceFormat format) => format switch
    {
        TexSurfaceFormat.Bc1 => 8,
        TexSurfaceFormat.Bc4 => 8,
        TexSurfaceFormat.Bc2 => 16,
        TexSurfaceFormat.Bc3 => 16,
        TexSurfaceFormat.Bc5 => 16,
        _ => 0,
    };

    /// <summary>Encodes one level into <paramref name="output"/> at <paramref name="offset"/>.</summary>
    /// <remarks>
    /// Reads a span so a mip chain is encoded level by level without copying each level out.
    /// <paramref name="refined"/> asks for <see cref="Bc1BlockRefined"/> on colour blocks. Only work
    /// whose result is kept on disk asks: the refined fit costs several times the bounds fit, and the hero
    /// composite and terrain arrays re-encode during play.
    /// </remarks>
    internal static bool EncodeInto(
        ReadOnlySpan<byte> rgba, int width, int height, TexSurfaceFormat format, byte[] output, int offset,
        bool refined = false)
    {
        int blocksW = Math.Max(1, (width + 3) / 4);
        int blocksH = Math.Max(1, (height + 3) / 4);
        int blockBytes = BlockBytes(format);

        if (blockBytes == 0 || rgba.Length < width * height * 4 ||
            output.Length - offset < blocksW * blocksH * blockBytes)
        {
            return false;
        }

        Span<byte> texels = stackalloc byte[16 * 4];
        Span<byte> target = output.AsSpan(offset);
        int cursor = 0;

        for (int by = 0; by < blocksH; ++by)
        {
            for (int bx = 0; bx < blocksW; ++bx)
            {
                GatherBlock(rgba, width, height, bx * 4, by * 4, texels);

                switch (format)
                {
                    case TexSurfaceFormat.Bc1:
                        WriteBlock(target, cursor, Bc1Block(texels, refined));
                        break;

                    case TexSurfaceFormat.Bc4:
                        WriteBlock(target, cursor, Bc4Block(texels, 4));
                        break;

                    case TexSurfaceFormat.Bc2:
                        WriteBlock(target, cursor, ExplicitAlphaBlock(texels));
                        WriteBlock(target, cursor + 8, Bc1Block(texels, refined));
                        break;

                    case TexSurfaceFormat.Bc3:
                        WriteBlock(target, cursor, Bc4Block(texels[3..], 4));
                        WriteBlock(target, cursor + 8, Bc1Block(texels, refined));
                        break;

                    case TexSurfaceFormat.Bc5:
                        WriteBlock(target, cursor, Bc4Block(texels, 4));
                        WriteBlock(target, cursor + 8, Bc4Block(texels[1..], 4));
                        break;
                }

                cursor += blockBytes;
            }
        }

        return true;
    }

    /// <summary>
    /// The 8-byte explicit alpha half of a BC2 (DXT3) block: each texel's alpha as <c>round(a / 17)</c> in a
    /// nibble, texel 0 in the low nibble of byte 0.
    /// </summary>
    private static ulong ExplicitAlphaBlock(ReadOnlySpan<byte> texels)
    {
        ulong block = 0;
        for (int i = 0; i < 16; ++i)
        {
            block |= (ulong)((texels[(i * 4) + 3] + 8) / 17) << (i * 4);
        }

        return block;
    }

    private static void WriteBlock(Span<byte> output, int at, ulong block) =>
        MemoryMarshal.Write(output.Slice(at, 8), in block);

    /// <summary>A block's 16 texels, four bytes each, the image's edge repeated past its end.</summary>
    internal static void GatherBlock(
        ReadOnlySpan<byte> rgba, int width, int height, int originX, int originY, Span<byte> texels)
    {
        if (originX + 4 <= width && originY + 4 <= height)
        {
            for (int y = 0; y < 4; ++y)
            {
                rgba.Slice(((originY + y) * width + originX) * 4, 16).CopyTo(texels.Slice(y * 16, 16));
            }

            return;
        }

        for (int y = 0; y < 4; ++y)
        {
            int sy = Math.Min(height - 1, originY + y);
            for (int x = 0; x < 4; ++x)
            {
                int sx = Math.Min(width - 1, originX + x);
                rgba.Slice(((sy * width) + sx) * 4, 4).CopyTo(texels.Slice((y * 16) + (x * 4), 4));
            }
        }
    }

    private static ulong Bc1Block(ReadOnlySpan<byte> texels, bool refined) =>
        refined ? Bc1BlockRefined(texels) : Bc1BlockBounds(texels);

    /// <summary>
    /// A BC1 block from the colours' PRINCIPAL AXIS rather than their bounding box: the box's
    /// corners lie off a diagonal gradient (red-to-green moss, a sky ramp), so every texel lands
    /// between palette entries and the block bands. The axis is the covariance's dominant
    /// eigenvector (power iteration), the endpoints the texels' extremes along it inset by a
    /// sixteenth of the range, then one least-squares fit of the endpoints to the chosen indices.
    /// The block with the lower squared error, this or <see cref="Bc1BlockBounds"/>, is the one
    /// kept, so no block is worse than before. Pure.
    /// </summary>
    internal static ulong Bc1BlockRefined(ReadOnlySpan<byte> texels)
    {
        ulong bounds = Bc1BlockBounds(texels);
        long boundsError = Bc1Error(texels, bounds);
        if (boundsError == 0)
        {
            return bounds;
        }

        double mr = 0, mg = 0, mb = 0;
        for (int i = 0; i < 16; ++i)
        {
            mr += texels[(i * 4) + 0];
            mg += texels[(i * 4) + 1];
            mb += texels[(i * 4) + 2];
        }

        mr /= 16; mg /= 16; mb /= 16;
        double crr = 0, cgg = 0, cbb = 0, crg = 0, crb = 0, cgb = 0;
        for (int i = 0; i < 16; ++i)
        {
            double r = texels[(i * 4) + 0] - mr, g = texels[(i * 4) + 1] - mg, b = texels[(i * 4) + 2] - mb;
            crr += r * r; cgg += g * g; cbb += b * b; crg += r * g; crb += r * b; cgb += g * b;
        }

        double ar = 0.9, ag = 1.0, ab = 0.7;
        for (int k = 0; k < 8; ++k)
        {
            double nr = (crr * ar) + (crg * ag) + (crb * ab);
            double ng = (crg * ar) + (cgg * ag) + (cgb * ab);
            double nb = (crb * ar) + (cgb * ag) + (cbb * ab);
            double len = Math.Sqrt((nr * nr) + (ng * ng) + (nb * nb));
            if (len < 1e-9)
            {
                return bounds;
            }

            ar = nr / len; ag = ng / len; ab = nb / len;
        }

        double lo = double.MaxValue, hi = double.MinValue;
        for (int i = 0; i < 16; ++i)
        {
            double t = ((texels[(i * 4) + 0] - mr) * ar) + ((texels[(i * 4) + 1] - mg) * ag) + ((texels[(i * 4) + 2] - mb) * ab);
            lo = Math.Min(lo, t);
            hi = Math.Max(hi, t);
        }

        double inset = (hi - lo) / 16.0;
        lo += inset;
        hi -= inset;
        ulong axis = Bc1FromEndpoints(texels,
            Pack565(Channel(mr + (ar * hi)), Channel(mg + (ag * hi)), Channel(mb + (ab * hi))),
            Pack565(Channel(mr + (ar * lo)), Channel(mg + (ag * lo)), Channel(mb + (ab * lo))));
        ulong fitted = Bc1LeastSquares(texels, axis);

        ulong best = bounds;
        long bestError = boundsError;
        foreach (ulong candidate in new[] { axis, fitted })
        {
            long error = Bc1Error(texels, candidate);
            if (error < bestError)
            {
                best = candidate;
                bestError = error;
            }
        }

        return best;
    }

    private static int Channel(double v) => (int)Math.Clamp(Math.Round(v), 0, 255);

    /// <summary>A four-colour block on two packed endpoints, ordered and indexed. Pure.</summary>
    private static ulong Bc1FromEndpoints(ReadOnlySpan<byte> texels, ushort high, ushort low)
    {
        if (high < low)
        {
            (high, low) = (low, high);
        }

        uint indices = 0;
        if (high != low)
        {
            Unpack565(high, out int r0, out int g0, out int b0);
            Unpack565(low, out int r1, out int g1, out int b1);
            indices = Bc1Indices(
                texels,
                Vector128.Create(r0, r1, ((2 * r0) + r1) / 3, (r0 + (2 * r1)) / 3),
                Vector128.Create(g0, g1, ((2 * g0) + g1) / 3, (g0 + (2 * g1)) / 3),
                Vector128.Create(b0, b1, ((2 * b0) + b1) / 3, (b0 + (2 * b1)) / 3));
        }

        return high | ((ulong)low << 16) | ((ulong)indices << 32);
    }

    /// <summary>
    /// The endpoints that best fit <paramref name="block"/>'s indices in least squares (each
    /// texel is w0·e0 + w1·e1 with weights 1/0, 0/1, 2/3·1/3, 1/3·2/3), re-indexed. Pure.
    /// </summary>
    private static ulong Bc1LeastSquares(ReadOnlySpan<byte> texels, ulong block)
    {
        uint indices = (uint)(block >> 32);
        if ((ushort)block == (ushort)(block >> 16))
        {
            return block;
        }

        double aa = 0, bb = 0, ab = 0;
        double ar = 0, ag = 0, abl = 0, br = 0, bg = 0, bbl = 0;
        for (int i = 0; i < 16; ++i)
        {
            int index = (int)((indices >> (i * 2)) & 3);
            double w0 = index switch { 0 => 1.0, 1 => 0.0, 2 => 2.0 / 3.0, _ => 1.0 / 3.0 };
            double w1 = 1.0 - w0;
            aa += w0 * w0; bb += w1 * w1; ab += w0 * w1;
            int r = texels[(i * 4) + 0], g = texels[(i * 4) + 1], b = texels[(i * 4) + 2];
            ar += w0 * r; ag += w0 * g; abl += w0 * b;
            br += w1 * r; bg += w1 * g; bbl += w1 * b;
        }

        double det = (aa * bb) - (ab * ab);
        if (Math.Abs(det) < 1e-9)
        {
            return block;
        }

        double inv = 1.0 / det;
        ushort e0 = Pack565(
            Channel(((ar * bb) - (br * ab)) * inv), Channel(((ag * bb) - (bg * ab)) * inv), Channel(((abl * bb) - (bbl * ab)) * inv));
        ushort e1 = Pack565(
            Channel(((br * aa) - (ar * ab)) * inv), Channel(((bg * aa) - (ag * ab)) * inv), Channel(((bbl * aa) - (abl * ab)) * inv));
        return Bc1FromEndpoints(texels, e0, e1);
    }

    /// <summary>A BC1 block's squared RGB error against its 16 texels, decoded as the GPU decodes it. Pure.</summary>
    internal static long Bc1Error(ReadOnlySpan<byte> texels, ulong block)
    {
        ushort c0 = (ushort)block;
        ushort c1 = (ushort)(block >> 16);
        uint indices = (uint)(block >> 32);
        Unpack565(c0, out int r0, out int g0, out int b0);
        Unpack565(c1, out int r1, out int g1, out int b1);
        Span<int> pr = stackalloc int[4];
        Span<int> pg = stackalloc int[4];
        Span<int> pb = stackalloc int[4];
        pr[0] = r0; pg[0] = g0; pb[0] = b0;
        pr[1] = r1; pg[1] = g1; pb[1] = b1;
        if (c0 > c1)
        {
            pr[2] = ((2 * r0) + r1) / 3; pg[2] = ((2 * g0) + g1) / 3; pb[2] = ((2 * b0) + b1) / 3;
            pr[3] = (r0 + (2 * r1)) / 3; pg[3] = (g0 + (2 * g1)) / 3; pb[3] = (b0 + (2 * b1)) / 3;
        }
        else
        {
            pr[2] = (r0 + r1) / 2; pg[2] = (g0 + g1) / 2; pb[2] = (b0 + b1) / 2;
            pr[3] = 0; pg[3] = 0; pb[3] = 0;
        }

        long error = 0;
        for (int i = 0; i < 16; ++i)
        {
            int index = (int)((indices >> (i * 2)) & 3);
            int dr = texels[(i * 4) + 0] - pr[index];
            int dg = texels[(i * 4) + 1] - pg[index];
            int db = texels[(i * 4) + 2] - pb[index];
            error += (dr * dr) + (dg * dg) + (db * db);
        }

        return error;
    }

    /// <summary>The bounding-box block: the per-channel minimum and maximum as endpoints. Pure.</summary>
    internal static ulong Bc1BlockBounds(ReadOnlySpan<byte> texels)
    {
        int minR = 255, minG = 255, minB = 255;
        int maxR = 0, maxG = 0, maxB = 0;

        for (int i = 0; i < 16; ++i)
        {
            int r = texels[(i * 4) + 0];
            int g = texels[(i * 4) + 1];
            int b = texels[(i * 4) + 2];
            minR = Math.Min(minR, r); maxR = Math.Max(maxR, r);
            minG = Math.Min(minG, g); maxG = Math.Max(maxG, g);
            minB = Math.Min(minB, b); maxB = Math.Max(maxB, b);
        }

        ushort high = Pack565(maxR, maxG, maxB);
        ushort low = Pack565(minR, minG, minB);

        if (high < low)
        {
            (high, low) = (low, high);
        }

        uint indices = 0;
        if (high != low)
        {
            Unpack565(high, out int r0, out int g0, out int b0);
            Unpack565(low, out int r1, out int g1, out int b1);
            indices = Bc1Indices(
                texels,
                Vector128.Create(r0, r1, ((2 * r0) + r1) / 3, (r0 + (2 * r1)) / 3),
                Vector128.Create(g0, g1, ((2 * g0) + g1) / 3, (g0 + (2 * g1)) / 3),
                Vector128.Create(b0, b1, ((2 * b0) + b1) / 3, (b0 + (2 * b1)) / 3));
        }

        return high | ((ulong)low << 16) | ((ulong)indices << 32);
    }

    /// <summary>
    /// For each of 16 RGBA texels the palette entry nearest by squared distance, the lowest
    /// index on a tie, packed two bits apiece.
    /// </summary>
    internal static uint Bc1Indices(
        ReadOnlySpan<byte> texels, Vector128<int> paletteR, Vector128<int> paletteG, Vector128<int> paletteB)
    {
        uint indices = 0;
        for (int i = 0; i < 16; ++i)
        {
            Vector128<int> dr = Vector128.Create((int)texels[(i * 4) + 0]) - paletteR;
            Vector128<int> dg = Vector128.Create((int)texels[(i * 4) + 1]) - paletteG;
            Vector128<int> db = Vector128.Create((int)texels[(i * 4) + 2]) - paletteB;
            Vector128<int> distance = (dr * dr) + (dg * dg) + (db * db);

            int best = 0;
            int bestDistance = distance.GetElement(0);
            int d1 = distance.GetElement(1);
            if (d1 < bestDistance) { bestDistance = d1; best = 1; }
            int d2 = distance.GetElement(2);
            if (d2 < bestDistance) { bestDistance = d2; best = 2; }
            if (distance.GetElement(3) < bestDistance) { best = 3; }

            indices |= (uint)best << (i * 2);
        }

        return indices;
    }

    /// <summary>
    /// A BC4 block over 16 values <paramref name="step"/> bytes apart: the extremes, then each
    /// value's 3-bit index.
    /// </summary>
    internal static ulong Bc4Block(ReadOnlySpan<byte> values, int step)
    {
        int min = 255;
        int max = 0;
        for (int i = 0; i < 16; ++i)
        {
            int v = values[i * step];
            min = Math.Min(min, v);
            max = Math.Max(max, v);
        }

        ulong block = (uint)max | ((ulong)(uint)min << 8);
        if (max == min)
        {
            return block;
        }

        int range = max - min;
        ReadOnlySpan<byte> nearest = Bc4Nearest.AsSpan(range * (range + 1) / 2, range + 1);
        ulong indices = 0;
        for (int i = 0; i < 16; ++i)
        {
            indices |= (ulong)nearest[values[i * step] - min] << (i * 3);
        }

        return block | (indices << 16);
    }

    /// <summary>
    /// The BC4 index of each value in each range: the palette entry nearest by absolute distance,
    /// the lowest index on a tie. Entry <c>range * (range + 1) / 2 + value - min</c>. The palette's
    /// offsets from its minimum depend on nothing but the range, so one table serves every block.
    /// </summary>
    private static readonly byte[] Bc4Nearest = BuildBc4Nearest();

    private static byte[] BuildBc4Nearest()
    {
        var table = new byte[256 * 257 / 2];
        Span<int> palette = stackalloc int[8];
        for (int range = 1; range < 256; ++range)
        {
            palette[0] = range;
            palette[1] = 0;
            for (int p = 1; p <= 6; ++p)
            {
                palette[p + 1] = (7 - p) * range / 7;
            }

            for (int value = 0; value <= range; ++value)
            {
                int best = 0;
                int bestDistance = int.MaxValue;
                for (int p = 0; p < 8; ++p)
                {
                    int distance = Math.Abs(value - palette[p]);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = p;
                    }
                }

                table[(range * (range + 1) / 2) + value] = (byte)best;
            }
        }

        return table;
    }

    private static ushort Pack565(int r, int g, int b) =>
        (ushort)(((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3));

    private static void Unpack565(ushort value, out int r, out int g, out int b)
    {
        int r5 = (value >> 11) & 0x1F;
        int g6 = (value >> 5) & 0x3F;
        int b5 = value & 0x1F;

        r = (r5 << 3) | (r5 >> 2);
        g = (g6 << 2) | (g6 >> 4);
        b = (b5 << 3) | (b5 >> 2);
    }
}
