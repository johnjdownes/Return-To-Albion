using System;

namespace Refii.Textures;

/// <summary>What the four channels of a block hold; the encoder searches differently for each.</summary>
internal enum Bc7Content
{
	/// <summary>Four unrelated channels (the ORM map: occlusion, roughness, metallic, height).</summary>
	Packed,

	/// <summary>A colour map: RGB correlated, alpha a separate coverage or cut-out channel.</summary>
	Colour,
}

/// <summary>
/// A BC7 (BPTC RGBA) block encoder for packed material maps and colour maps: modes 5 and 6, the
/// best of a short list of searches by decoded error, block by block.
/// </summary>
/// <remarks>
/// WHY THESE TWO MODES. An ORM map's four channels (occlusion, roughness, metallic, height) are
/// unrelated, and BC3 stores three of them on one colour line of four 5:6:5 steps, so each bleeds
/// into the others. Mode 6 fits all four on one line but with sixteen steps and near-8-bit
/// endpoints; mode 5 splits one channel off (any of the four, by rotation) onto a line of its own
/// with 8-bit endpoints. Same 16 bytes a block as BC3. The partitioned modes would add more but
/// are a much larger search; these two already make less error over a set of ORM-like blocks than
/// BC3's colour block alone (GraphicsAuditTests), and Godot's own BPTC decoder reads every block
/// exactly as TryDecodeBlock does.
///
/// TWO PROFILES (<see cref="Bc7Content"/>). Packed (ORM): mode 6, mode 5 with alpha on its own
/// line (rotation 0), then ONE more mode 5 rotation, the one that isolates the colour channel mode
/// 6 fitted worst. Three searches instead of five; Bc7ColourTests holds the result to
/// <see cref="EncodeBlockExhaustive"/>. Colour, opaque blocks: two separate decisions.
/// CORRECTNESS: alpha is pinned to decode as exactly 255 (both p-bits 1, both alpha ends 127),
/// because a colour map's alpha is a cut-out or a specular map's exponent selector and must not
/// move by a step. SPEED: only mode 6 is searched. Mode 5 with rotation 0 would also decode alpha
/// as 255, so leaving it out costs nothing in correctness; it saves a second fit per block for
/// little gain where RGB moves together, since one sixteen-step line gives every texel's colour
/// one of sixteen steps where mode 5 has four. A colour block with any alpha below 255 tries mode
/// 6 and mode 5 with rotation 0 (alpha on its own line with 8-bit ends, which holds a 0/255
/// cut-out exactly) and keeps the lower error.
///
/// SPEED AND ERROR (Release, one core, one 1024x1024 level, synthetic data, December 2026; mean
/// squared error per RGBA channel). The old five-search encoder ran at about 0.9 megapixels a
/// second on everything. Packed ORM-like noise: 1.5 MP/s, error 43.7 against the exhaustive
/// 42.3 (+3.4% on the 1024² harness). Opaque colour: about 5 MP/s (5.5x). On a gradient whose noise moves the three
/// channels together (what photographed and painted colour mostly does) its error is 0.24
/// against the exhaustive 0.26 and refined BC1's 2.67; on noise that is independent per channel
/// it is 4.9 against 2.6, since mode 5 could split one channel off, and still under refined
/// BC1's 7.3. It runs only where the result is cached on disk (Engine_TexImage.CompressBlocks
/// with <c>bc7: true</c> or <c>colourBc7: true</c>), once per map, on a worker. Stateless; safe on
/// any thread.
/// </remarks>
internal static class Engine_Bc7Encoder
{
	private static readonly int[] Weights2 = { 0, 21, 43, 64 };
	private static readonly int[] Weights4 = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

	/// <summary>Encodes one level (RGBA8) into <paramref name="output"/> at <paramref name="offset"/>.</summary>
	/// <param name="content">What the four channels hold; picks the search (see <see cref="Bc7Content"/>).</param>
	internal static bool EncodeInto(
		ReadOnlySpan<byte> rgba, int width, int height, byte[] output, int offset, Bc7Content content = Bc7Content.Packed)
	{
		int blocksW = Math.Max(1, (width + 3) / 4);
		int blocksH = Math.Max(1, (height + 3) / 4);
		if (rgba.Length < width * height * 4 || output.Length - offset < blocksW * blocksH * 16)
		{
			return false;
		}

		Span<byte> texels = stackalloc byte[64];
		int cursor = offset;
		for (int by = 0; by < blocksH; ++by)
		{
			for (int bx = 0; bx < blocksW; ++bx)
			{
				Engine_BcEncoder.GatherBlock(rgba, width, height, bx * 4, by * 4, texels);
				EncodeBlock(texels, output.AsSpan(cursor, 16), content);
				cursor += 16;
			}
		}

		return true;
	}

	/// <summary>The cheapest search that suits <paramref name="content"/> for 16 RGBA texels.</summary>
	/// <remarks>Each mode returns the exact squared error of the block it wrote (its palette is the decoder's).</remarks>
	internal static void EncodeBlock(ReadOnlySpan<byte> texels, Span<byte> block, Bc7Content content = Bc7Content.Packed)
	{
		if (content == Bc7Content.Colour)
		{
			bool opaque = true;
			for (int i = 0; i < 16; ++i)
			{
				if (texels[(i * 4) + 3] != 255)
				{
					opaque = false;
					break;
				}
			}

			long error6 = Mode6(texels, block, opaque);
			if (!opaque && error6 > 0)
			{
				Span<byte> candidate = stackalloc byte[16];
				if (Mode5(texels, 0, candidate) < error6)
				{
					candidate.CopyTo(block);
				}
			}

			return;
		}

		Span<byte> alt = stackalloc byte[16];
		long best = Mode6(texels, block, false);
		if (best <= 0)
		{
			return;
		}

		// Mode 6's per-channel error says which colour channel most wants a line of its own. Read
		// it from the decoded mode 6 block before mode 5 can replace it.
		int worst = WorstColourChannel(texels, block);

		long error = Mode5(texels, 0, alt);
		if (error < best)
		{
			best = error;
			alt.CopyTo(block);
		}

		if (best <= 0)
		{
			return;
		}

		// Rotation 1, 2 or 3 swaps R, G or B into the lone channel. Run even when alpha was mode 6's
		// worst channel: rotation 0 gave alpha its own line but left R, G and B on four steps, and
		// skipping this search measured 3.3% over the exhaustive error on Bc7ColourTests' blocks
		// against under 2.3% with it.
		if (Mode5(texels, worst + 1, alt) < best)
		{
			alt.CopyTo(block);
		}
	}

	/// <summary>The colour channel (0-2, R G B) with the largest squared error in <paramref name="block"/>'s decode.</summary>
	private static int WorstColourChannel(ReadOnlySpan<byte> texels, ReadOnlySpan<byte> block)
	{
		Span<byte> decoded = stackalloc byte[64];
		if (!TryDecodeBlock(block, decoded))
		{
			return 0;
		}

		Span<long> channelError = stackalloc long[4];
		for (int i = 0; i < 64; ++i)
		{
			int d = texels[i] - decoded[i];
			channelError[i & 3] += (long)d * d;
		}

		int worst = 0;
		for (int c = 1; c < 3; ++c)
		{
			if (channelError[c] > channelError[worst])
			{
				worst = c;
			}
		}

		return worst;
	}

	/// <summary>
	/// Mode 6 and mode 5 with all four rotations, keeping the lowest error: the search the encoder
	/// ran before the pruned one. Kept so a test can hold <see cref="EncodeBlock"/> to it.
	/// </summary>
	internal static void EncodeBlockExhaustive(ReadOnlySpan<byte> texels, Span<byte> block)
	{
		Span<byte> candidate = stackalloc byte[16];
		long best = Mode6(texels, block, false);
		for (int rotation = 0; rotation < 4 && best > 0; ++rotation)
		{
			long error = Mode5(texels, rotation, candidate);
			if (error < best)
			{
				best = error;
				candidate.CopyTo(block);
			}
		}
	}

	// ------------------------------------------------------------------ mode 6

	/// <summary>
	/// Mode 6 on one line through all four channels. With <paramref name="opaque"/> the alpha is
	/// pinned to decode as exactly 255 (both p-bits 1, both alpha ends 127) and the fit uses RGB only.
	/// </summary>
	private static long Mode6(ReadOnlySpan<byte> texels, Span<byte> block, bool opaque)
	{
		int count = opaque ? 3 : 4;
		Span<float> e0 = stackalloc float[4];
		Span<float> e1 = stackalloc float[4];
		Span<int> q0 = stackalloc int[4];
		Span<int> q1 = stackalloc int[4];
		Span<int> idx = stackalloc int[16];
		Span<int> bestIdx = stackalloc int[16];
		Span<int> bestQ0 = stackalloc int[4];
		Span<int> bestQ1 = stackalloc int[4];
		int bestP0 = 0, bestP1 = 0;
		long bestError = long.MaxValue;

		LineEndpoints(texels, 0, count, e0, e1);
		if (opaque)
		{
			e0[3] = e1[3] = 255f;
		}

		for (int pass = 0; pass < 3; ++pass)
		{
			int p0 = QuantizeWithPBit(e0, q0, opaque);
			int p1 = QuantizeWithPBit(e1, q1, opaque);
			long error = IndicesMode6(texels, q0, p0, q1, p1, idx);
			if (error < bestError)
			{
				bestError = error;
				idx.CopyTo(bestIdx);
				q0.CopyTo(bestQ0);
				q1.CopyTo(bestQ1);
				bestP0 = p0;
				bestP1 = p1;
			}

			if (!LeastSquares(texels, 0, count, idx, Weights4, e0, e1))
			{
				break;
			}

			if (opaque)
			{
				e0[3] = e1[3] = 255f;
			}
		}

		// The anchor's top index bit is implicit 0: swap the ends if it would be 1.
		if (bestIdx[0] >= 8)
		{
			for (int c = 0; c < 4; ++c)
			{
				(bestQ0[c], bestQ1[c]) = (bestQ1[c], bestQ0[c]);
			}

			(bestP0, bestP1) = (bestP1, bestP0);
			for (int i = 0; i < 16; ++i)
			{
				bestIdx[i] = 15 - bestIdx[i];
			}
		}

		var bits = new BitWriter();
		bits.Write(1 << 6, 7);
		for (int c = 0; c < 4; ++c)
		{
			bits.Write(bestQ0[c], 7);
			bits.Write(bestQ1[c], 7);
		}

		bits.Write(bestP0, 1);
		bits.Write(bestP1, 1);
		for (int i = 0; i < 16; ++i)
		{
			bits.Write(bestIdx[i], i == 0 ? 3 : 4);
		}

		bits.CopyTo(block);
		return bestError;
	}

	/// <summary>
	/// Quantizes one mode 6 end to 7 bits plus a shared p-bit. When <paramref name="opaque"/> the
	/// p-bit is forced to 1 and alpha to 127 so the end decodes to alpha 255 whatever the colour.
	/// </summary>
	private static int QuantizeWithPBit(ReadOnlySpan<float> e, Span<int> q, bool opaque)
	{
		if (opaque)
		{
			for (int c = 0; c < 3; ++c)
			{
				q[c] = Math.Clamp((int)MathF.Round((e[c] - 1f) / 2f), 0, 127);
			}

			q[3] = 127;
			return 1;
		}

		int bestP = 0;
		float bestErr = float.MaxValue;
		Span<int> trial = stackalloc int[4];
		for (int p = 0; p < 2; ++p)
		{
			float err = 0f;
			for (int c = 0; c < 4; ++c)
			{
				trial[c] = Math.Clamp((int)MathF.Round((e[c] - p) / 2f), 0, 127);
				float d = ((trial[c] << 1) | p) - e[c];
				err += d * d;
			}

			if (err < bestErr)
			{
				bestErr = err;
				bestP = p;
				trial.CopyTo(q);
			}
		}

		return bestP;
	}

	private static long IndicesMode6(ReadOnlySpan<byte> texels, ReadOnlySpan<int> q0, int p0, ReadOnlySpan<int> q1, int p1, Span<int> idx)
	{
		Span<int> palette = stackalloc int[64];
		for (int k = 0; k < 16; ++k)
		{
			for (int c = 0; c < 4; ++c)
			{
				int a = (q0[c] << 1) | p0;
				int b = (q1[c] << 1) | p1;
				palette[(k * 4) + c] = Interpolate(a, b, Weights4[k]);
			}
		}

		return NearestOnLine(texels, palette, 4, 16, idx);
	}

	/// <summary>
	/// Each texel's nearest palette entry: its projection onto the end-to-end line picks a step,
	/// and that step and its neighbours are compared exactly. The palette is monotonic along the
	/// line, so the nearest entry is always one of the three.
	/// </summary>
	private static long NearestOnLine(ReadOnlySpan<byte> texels, ReadOnlySpan<int> palette, int channels, int steps, Span<int> idx)
	{
		int last = (steps - 1) * channels;
		float lengthSq = 0f;
		Span<float> dir = stackalloc float[4];
		for (int c = 0; c < channels; ++c)
		{
			dir[c] = palette[last + c] - palette[c];
			lengthSq += dir[c] * dir[c];
		}

		float scale = lengthSq > 1e-6f ? (steps - 1) / lengthSq : 0f;
		long total = 0;
		for (int i = 0; i < 16; ++i)
		{
			float t = 0f;
			for (int c = 0; c < channels; ++c)
			{
				t += (texels[(i * 4) + c] - palette[c]) * dir[c];
			}

			int guess = Math.Clamp((int)MathF.Round(t * scale), 0, steps - 1);
			long best = long.MaxValue;
			for (int k = Math.Max(0, guess - 1); k <= Math.Min(steps - 1, guess + 1); ++k)
			{
				long err = 0;
				for (int c = 0; c < channels; ++c)
				{
					int d = texels[(i * 4) + c] - palette[(k * channels) + c];
					err += d * d;
				}

				if (err < best)
				{
					best = err;
					idx[i] = k;
				}
			}

			total += best;
		}

		return total;
	}

	// ------------------------------------------------------------------ mode 5

	private static long Mode5(ReadOnlySpan<byte> source, int rotation, Span<byte> block)
	{
		// Rotation swaps alpha with R (1), G (2) or B (3): the swapped-in channel rides alone.
		Span<byte> texels = stackalloc byte[64];
		source.CopyTo(texels);
		if (rotation != 0)
		{
			int other = rotation - 1;
			for (int i = 0; i < 16; ++i)
			{
				(texels[(i * 4) + other], texels[(i * 4) + 3]) = (texels[(i * 4) + 3], texels[(i * 4) + other]);
			}
		}

		Span<float> e0 = stackalloc float[3];
		Span<float> e1 = stackalloc float[3];
		Span<int> q0 = stackalloc int[3];
		Span<int> q1 = stackalloc int[3];
		Span<int> idx = stackalloc int[16];
		Span<int> bestIdx = stackalloc int[16];
		Span<int> bestQ0 = stackalloc int[3];
		Span<int> bestQ1 = stackalloc int[3];
		long bestError = long.MaxValue;

		LineEndpoints(texels, 0, 3, e0, e1);
		for (int pass = 0; pass < 3; ++pass)
		{
			for (int c = 0; c < 3; ++c)
			{
				q0[c] = Quantize7(e0[c]);
				q1[c] = Quantize7(e1[c]);
			}

			long error = IndicesMode5Colour(texels, q0, q1, idx);
			if (error < bestError)
			{
				bestError = error;
				idx.CopyTo(bestIdx);
				q0.CopyTo(bestQ0);
				q1.CopyTo(bestQ1);
			}

			if (!LeastSquares(texels, 0, 3, idx, Weights2, e0, e1))
			{
				break;
			}
		}

		// The lone channel: its own range, its own 2-bit indices, 8-bit ends.
		Span<float> a0 = stackalloc float[1];
		Span<float> a1 = stackalloc float[1];
		Span<int> aIdx = stackalloc int[16];
		Span<int> bestAIdx = stackalloc int[16];
		int bestA0 = 0, bestA1 = 0;
		long bestAError = long.MaxValue;
		int lo = 255, hi = 0;
		for (int i = 0; i < 16; ++i)
		{
			lo = Math.Min(lo, texels[(i * 4) + 3]);
			hi = Math.Max(hi, texels[(i * 4) + 3]);
		}

		a0[0] = lo;
		a1[0] = hi;
		for (int pass = 0; pass < 3; ++pass)
		{
			int qa0 = Math.Clamp((int)MathF.Round(a0[0]), 0, 255);
			int qa1 = Math.Clamp((int)MathF.Round(a1[0]), 0, 255);
			long error = 0;
			for (int i = 0; i < 16; ++i)
			{
				long best = long.MaxValue;
				for (int k = 0; k < 4; ++k)
				{
					int d = texels[(i * 4) + 3] - Interpolate(qa0, qa1, Weights2[k]);
					if ((long)d * d < best)
					{
						best = (long)d * d;
						aIdx[i] = k;
					}
				}

				error += best;
			}

			if (error < bestAError)
			{
				bestAError = error;
				aIdx.CopyTo(bestAIdx);
				bestA0 = qa0;
				bestA1 = qa1;
			}

			if (!LeastSquares(texels, 3, 1, aIdx, Weights2, a0, a1))
			{
				break;
			}
		}

		if (bestIdx[0] >= 2)
		{
			for (int c = 0; c < 3; ++c)
			{
				(bestQ0[c], bestQ1[c]) = (bestQ1[c], bestQ0[c]);
			}

			for (int i = 0; i < 16; ++i)
			{
				bestIdx[i] = 3 - bestIdx[i];
			}
		}

		if (bestAIdx[0] >= 2)
		{
			(bestA0, bestA1) = (bestA1, bestA0);
			for (int i = 0; i < 16; ++i)
			{
				bestAIdx[i] = 3 - bestAIdx[i];
			}
		}

		var bits = new BitWriter();
		bits.Write(1 << 5, 6);
		bits.Write(rotation, 2);
		for (int c = 0; c < 3; ++c)
		{
			bits.Write(bestQ0[c], 7);
			bits.Write(bestQ1[c], 7);
		}

		bits.Write(bestA0, 8);
		bits.Write(bestA1, 8);
		for (int i = 0; i < 16; ++i)
		{
			bits.Write(bestIdx[i], i == 0 ? 1 : 2);
		}

		for (int i = 0; i < 16; ++i)
		{
			bits.Write(bestAIdx[i], i == 0 ? 1 : 2);
		}

		bits.CopyTo(block);
		return bestError + bestAError;
	}

	private static int Quantize7(float value)
	{
		int best = 0;
		float bestErr = float.MaxValue;
		int guess = Math.Clamp((int)MathF.Round(value * 127f / 255f), 0, 127);
		for (int q = Math.Max(0, guess - 1); q <= Math.Min(127, guess + 1); ++q)
		{
			float d = Expand7(q) - value;
			if (d * d < bestErr)
			{
				bestErr = d * d;
				best = q;
			}
		}

		return best;
	}

	private static long IndicesMode5Colour(ReadOnlySpan<byte> texels, ReadOnlySpan<int> q0, ReadOnlySpan<int> q1, Span<int> idx)
	{
		Span<int> palette = stackalloc int[12];
		for (int k = 0; k < 4; ++k)
		{
			for (int c = 0; c < 3; ++c)
			{
				palette[(k * 3) + c] = Interpolate(Expand7(q0[c]), Expand7(q1[c]), Weights2[k]);
			}
		}

		return NearestOnLine(texels, palette, 3, 4, idx);
	}

	// ------------------------------------------------------------------ shared fitting

	/// <summary>
	/// Ends of the principal line through <paramref name="count"/> channels from
	/// <paramref name="first"/>: the mean plus the axis (power iteration on the covariance) out to
	/// the furthest projections.
	/// </summary>
	private static void LineEndpoints(ReadOnlySpan<byte> texels, int first, int count, Span<float> e0, Span<float> e1)
	{
		Span<float> mean = stackalloc float[4];
		Span<float> axis = stackalloc float[4];
		Span<float> next = stackalloc float[4];
		Span<float> cov = stackalloc float[16];
		for (int i = 0; i < 16; ++i)
		{
			for (int c = 0; c < count; ++c)
			{
				mean[c] += texels[(i * 4) + first + c];
			}
		}

		for (int c = 0; c < count; ++c)
		{
			mean[c] /= 16f;
		}

		for (int i = 0; i < 16; ++i)
		{
			for (int a = 0; a < count; ++a)
			{
				float da = texels[(i * 4) + first + a] - mean[a];
				for (int b = 0; b < count; ++b)
				{
					cov[(a * 4) + b] += da * (texels[(i * 4) + first + b] - mean[b]);
				}
			}
		}

		// Start from the widest channel so a single-channel block converges at once.
		int widest = 0;
		for (int c = 1; c < count; ++c)
		{
			if (cov[(c * 4) + c] > cov[(widest * 4) + widest])
			{
				widest = c;
			}
		}

		axis[widest] = 1f;
		for (int iteration = 0; iteration < 8; ++iteration)
		{
			float length = 0f;
			for (int a = 0; a < count; ++a)
			{
				next[a] = 0f;
				for (int b = 0; b < count; ++b)
				{
					next[a] += cov[(a * 4) + b] * axis[b];
				}

				length += next[a] * next[a];
			}

			if (length <= 1e-12f)
			{
				break;
			}

			float inv = 1f / MathF.Sqrt(length);
			for (int a = 0; a < count; ++a)
			{
				axis[a] = next[a] * inv;
			}
		}

		float tMin = float.MaxValue, tMax = float.MinValue;
		for (int i = 0; i < 16; ++i)
		{
			float t = 0f;
			for (int c = 0; c < count; ++c)
			{
				t += (texels[(i * 4) + first + c] - mean[c]) * axis[c];
			}

			tMin = Math.Min(tMin, t);
			tMax = Math.Max(tMax, t);
		}

		for (int c = 0; c < count; ++c)
		{
			e0[c] = Math.Clamp(mean[c] + (axis[c] * tMin), 0f, 255f);
			e1[c] = Math.Clamp(mean[c] + (axis[c] * tMax), 0f, 255f);
		}
	}

	/// <summary>Least-squares ends for fixed indices; false when every texel took one weight.</summary>
	private static bool LeastSquares(
		ReadOnlySpan<byte> texels, int first, int count, ReadOnlySpan<int> idx, int[] weights, Span<float> e0, Span<float> e1)
	{
		float aa = 0f, ab = 0f, bb = 0f;
		Span<float> ax = stackalloc float[4];
		Span<float> bx = stackalloc float[4];
		for (int i = 0; i < 16; ++i)
		{
			float w = weights[idx[i]] / 64f;
			float a = 1f - w;
			aa += a * a;
			ab += a * w;
			bb += w * w;
			for (int c = 0; c < count; ++c)
			{
				float x = texels[(i * 4) + first + c];
				ax[c] += a * x;
				bx[c] += w * x;
			}
		}

		float det = (aa * bb) - (ab * ab);
		if (MathF.Abs(det) < 1e-6f)
		{
			return false;
		}

		float inv = 1f / det;
		for (int c = 0; c < count; ++c)
		{
			e0[c] = Math.Clamp(((bb * ax[c]) - (ab * bx[c])) * inv, 0f, 255f);
			e1[c] = Math.Clamp(((aa * bx[c]) - (ab * ax[c])) * inv, 0f, 255f);
		}

		return true;
	}

	private static int Expand7(int q) => (q << 1) | (q >> 6);

	private static int Interpolate(int a, int b, int weight) => (((64 - weight) * a) + (weight * b) + 32) >> 6;

	// ------------------------------------------------------------------ decoding (modes 5 and 6)

	/// <summary>Decodes a mode 5 or mode 6 block to 16 RGBA texels; false for any other mode.</summary>
	internal static bool TryDecodeBlock(ReadOnlySpan<byte> block, Span<byte> texels)
	{
		var bits = new BitReader(block);
		int mode = 0;
		while (mode < 8 && bits.Read(1) == 0)
		{
			++mode;
		}

		if (mode == 6)
		{
			Span<int> e = stackalloc int[8];
			for (int c = 0; c < 4; ++c)
			{
				e[c] = bits.Read(7);
				e[4 + c] = bits.Read(7);
			}

			int p0 = bits.Read(1);
			int p1 = bits.Read(1);
			for (int i = 0; i < 16; ++i)
			{
				int k = bits.Read(i == 0 ? 3 : 4);
				for (int c = 0; c < 4; ++c)
				{
					texels[(i * 4) + c] = (byte)Interpolate((e[c] << 1) | p0, (e[4 + c] << 1) | p1, Weights4[k]);
				}
			}

			return true;
		}

		if (mode == 5)
		{
			int rotation = bits.Read(2);
			Span<int> e = stackalloc int[6];
			for (int c = 0; c < 3; ++c)
			{
				e[c] = Expand7(bits.Read(7));
				e[3 + c] = Expand7(bits.Read(7));
			}

			int a0 = bits.Read(8);
			int a1 = bits.Read(8);
			for (int i = 0; i < 16; ++i)
			{
				int k = bits.Read(i == 0 ? 1 : 2);
				for (int c = 0; c < 3; ++c)
				{
					texels[(i * 4) + c] = (byte)Interpolate(e[c], e[3 + c], Weights2[k]);
				}
			}

			for (int i = 0; i < 16; ++i)
			{
				int k = bits.Read(i == 0 ? 1 : 2);
				texels[(i * 4) + 3] = (byte)Interpolate(a0, a1, Weights2[k]);
			}

			if (rotation != 0)
			{
				int other = rotation - 1;
				for (int i = 0; i < 16; ++i)
				{
					(texels[(i * 4) + other], texels[(i * 4) + 3]) = (texels[(i * 4) + 3], texels[(i * 4) + other]);
				}
			}

			return true;
		}

		return false;
	}

	private ref struct BitWriter
	{
		private ulong _lo;
		private ulong _hi;
		private int _at;

		public void Write(int value, int count)
		{
			ulong bits = (ulong)value & ((1UL << count) - 1);
			if (_at >= 64)
			{
				_hi |= bits << (_at - 64);
			}
			else
			{
				_lo |= bits << _at;
				if (_at + count > 64)
				{
					_hi |= bits >> (64 - _at);
				}
			}

			_at += count;
		}

		public readonly void CopyTo(Span<byte> block)
		{
			System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(block, _lo);
			System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(block[8..], _hi);
		}
	}

	private ref struct BitReader
	{
		private readonly ulong _lo;
		private readonly ulong _hi;
		private int _at;

		public BitReader(ReadOnlySpan<byte> block)
		{
			_lo = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(block);
			_hi = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(block[8..]);
			_at = 0;
		}

		public int Read(int count)
		{
			int value = 0;
			for (int i = 0; i < count; ++i, ++_at)
			{
				ulong word = _at < 64 ? _lo >> _at : _hi >> (_at - 64);
				value |= (int)(word & 1) << i;
			}

			return value;
		}
	}
}
