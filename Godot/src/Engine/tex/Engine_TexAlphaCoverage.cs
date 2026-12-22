using System;
using Godot;

namespace Refii.Textures;

/// <summary>The alpha-test coverage a texture's top level has, and whether its lower levels should keep it.</summary>
/// <param name="Active">The texture is cut-out style and its coverage is neither none nor all.</param>
/// <param name="Fraction">The fraction of level 0's texels that pass the alpha test, 0..1.</param>
public readonly record struct AlphaCoverageTarget(bool Active, double Fraction);

/// <summary>
/// ALPHA COVERAGE KEPT ACROSS THE MIPS WE MAKE. A cut-out card (fur, feathers, hair, fringe, foliage)
/// is drawn by discarding texels whose alpha is under a reference. Box-filtering its alpha averages
/// the opaque texels with the clear ones around them, so at each smaller level fewer texels clear the
/// reference and a thin card thins out, then vanishes, at a distance. The standard remedy rescales each
/// level's alpha so the share of texels that pass the reference matches level 0's.
/// </summary>
/// <remarks>
/// WHICH TEXTURES: ONLY HEADER FLAG 0x20 WITHOUT 0x80. The material's reference is not known when a texture
/// is decoded, but the flags are, and they are what the materials read. Modern clips only surfaces whose
/// diffuse has 0x20 (<c>Engine_MdlMaterial</c>, the cut-out choice); 0x80 is a blended texture, drawn by a
/// soft pass plus an opaque pass at 254.5/255, where a rescale would harden its edges. Every other texture
/// keeps exactly the mips it always had: vegetation takes its cut-out from the albedo's own alpha and tests
/// at 0.25, so matching coverage at 0.5 would turn grass into solid cards; a specular map's alpha is an
/// exponent selector, not coverage; decals, effects, clouds and interface art are blended. A texture whose
/// level 0 is entirely clear or entirely passing is left alone too.
///
/// WHICH REFERENCE. The world's <c>CutoutAlpha</c> (128.5/255, so a texel passes at 129 or more), the
/// title's ALPHAREF 128 for a cut-out-only texture.
///
/// HOW. Counting passing texels at a scale s is counting texels at or above ceil(129 / s), so a
/// histogram of the level answers every scale at once: the cut-off whose count is nearest the target is
/// picked (the binary search over the scale, done exactly), and alpha is scaled by 129 / cut-off, clamped
/// at 255. The scale is held to about 4 so noise cannot be blown up. It runs at conversion time over
/// spans and a 256-entry stack histogram; nothing is allocated per texel. Levels the game ships are
/// authored and are never touched; only the levels this code synthesizes are.
/// </remarks>
public static class Engine_TexAlphaCoverage
{
	/// <summary>The title's flag on a texture that is alpha tested.</summary>
	public const int AlphaTestFlag = 0x20;

	/// <summary>The title's flag on a translucent (blended) texture.</summary>
	public const int TranslucentFlag = 0x80;

	/// <summary>The lowest 8-bit alpha that passes the world's cut-out reference of 128.5/255.</summary>
	public const int PassingAlpha = 129;

	/// <summary>The smallest cut-off, which bounds the scale applied to about four.</summary>
	private const int MinimumCutoff = 33;

	/// <summary>Whether a texture's header flags make its alpha coverage worth keeping: alpha-tested and not blended.</summary>
	public static bool Eligible(int headerFlags) =>
		(headerFlags & AlphaTestFlag) != 0 && (headerFlags & TranslucentFlag) == 0;

	/// <summary>
	/// Measures a texture's level 0. <paramref name="texels"/> holds <paramref name="count"/> texels
	/// <paramref name="stride"/> bytes apart with alpha at <paramref name="offset"/>. Inactive unless the
	/// flags make it <see cref="Eligible"/> and some, but not all, of the texels pass.
	/// </summary>
	/// <param name="headerFlags">The texture header's flags dword, or 0 when unknown (which is never eligible).</param>
	public static AlphaCoverageTarget Measure(
		ReadOnlySpan<byte> texels, int stride, int offset, int count, int headerFlags)
	{
		if (!Eligible(headerFlags) || count <= 0)
		{
			return default;
		}

		long passing = 0;
		for (int i = 0, at = offset; i < count; ++i, at += stride)
		{
			if (texels[at] >= PassingAlpha)
			{
				++passing;
			}
		}

		return passing == 0 || passing == count ? default : new AlphaCoverageTarget(true, passing / (double)count);
	}

	/// <summary>
	/// The cut-off whose passing count is nearest <paramref name="target"/>: alpha at or above it is scaled to
	/// pass. <see cref="PassingAlpha"/> means the level is already as near as a scale can get it.
	/// </summary>
	public static int CutoffFor(ReadOnlySpan<byte> texels, int stride, int offset, int count, AlphaCoverageTarget target)
	{
		if (!target.Active || count <= 0)
		{
			return PassingAlpha;
		}

		Span<int> histogram = stackalloc int[256];
		for (int i = 0, at = offset; i < count; ++i, at += stride)
		{
			++histogram[texels[at]];
		}

		long wanted = (long)Math.Round(target.Fraction * count);
		long suffix = 0;
		long atPassing = 0;
		long bestError = long.MaxValue;
		int best = PassingAlpha;
		for (int c = 255; c >= MinimumCutoff; --c)
		{
			suffix += histogram[c];
			if (c == PassingAlpha)
			{
				atPassing = suffix;
			}

			long error = Math.Abs(suffix - wanted);
			if (error < bestError)
			{
				bestError = error;
				best = c;
			}
		}

		// The unscaled level wins a tie: it changes nothing.
		return Math.Abs(atPassing - wanted) <= bestError ? PassingAlpha : best;
	}

	/// <summary>Scales alpha by 129 / <paramref name="cutoff"/>, clamped at 255, so alpha at or above the cut-off passes.</summary>
	public static void Rescale(Span<byte> texels, int stride, int offset, int count, int cutoff)
	{
		// No cut-off at or below zero scales anything: the level stays as it is.
		if (cutoff <= 0 || cutoff == PassingAlpha)
		{
			return;
		}

		for (int i = 0, at = offset; i < count; ++i, at += stride)
		{
			int scaled = ((texels[at] * PassingAlpha) + (cutoff / 2)) / cutoff;
			texels[at] = (byte)Math.Min(255, scaled);
		}
	}

	/// <summary>
	/// Rescales the alpha of one synthesized level, in place, so the share of its texels at or above
	/// <see cref="PassingAlpha"/> is as near <paramref name="target"/> as a scale can make it.
	/// </summary>
	public static void Apply(Span<byte> texels, int stride, int offset, int count, AlphaCoverageTarget target) =>
		Rescale(texels, stride, offset, count, CutoffFor(texels, stride, offset, count, target));

	/// <summary>
	/// Keeps the coverage of an RGBA8 image whose mips were just generated, for every level but the first,
	/// measuring level 0 itself. Returns at once, without reading the image, when the flags are not
	/// <see cref="Eligible"/>.
	/// </summary>
	/// <param name="image">An RGBA8 image with a mip chain.</param>
	/// <param name="headerFlags">The source texture's header flags.</param>
	/// <returns>Whether any level's alpha was changed.</returns>
	public static bool PreserveInImage(Image image, int headerFlags)
	{
		if (!Eligible(headerFlags) || !HasChain(image))
		{
			return false;
		}

		AlphaCoverageTarget target;
		using (var bytes = new Engine_ImageBytes(image))
		{
			target = Measure(bytes.Span, 4, 3, image.GetWidth() * image.GetHeight(), headerFlags);
		}

		return PreserveInImage(image, target);
	}

	/// <summary>
	/// The same with a target measured elsewhere (the enhanced path measures the original, before its upscale).
	/// The image is read in place; a pooled copy is made, and written back, only when a level will change.
	/// </summary>
	/// <returns>Whether any level's alpha was changed.</returns>
	public static bool PreserveInImage(Image image, AlphaCoverageTarget target)
	{
		if (!target.Active || !HasChain(image))
		{
			return false;
		}

		int width = image.GetWidth();
		int height = image.GetHeight();
		int levels = image.GetMipmapCount() + 1;
		byte[]? copy = null;
		try
		{
			using (var bytes = new Engine_ImageBytes(image))
			{
				ReadOnlySpan<byte> data = bytes.Span;
				Span<int> cutoffs = stackalloc int[32];
				if (levels > cutoffs.Length)
				{
					return false;
				}

				bool any = false;
				for (int level = 1; level < levels; ++level)
				{
					int offset = (int)image.GetMipmapOffset(level);
					int count = Math.Max(1, width >> level) * Math.Max(1, height >> level);
					if (offset < 0 || offset + (count * 4) > data.Length)
					{
						return false;
					}

					cutoffs[level] = CutoffFor(data.Slice(offset, count * 4), 4, 3, count, target);
					any |= cutoffs[level] != PassingAlpha;
				}

				if (!any)
				{
					return false;
				}

				copy = System.Buffers.ArrayPool<byte>.Shared.Rent(data.Length);
				data.CopyTo(copy);
				for (int level = 1; level < levels; ++level)
				{
					int offset = (int)image.GetMipmapOffset(level);
					int count = Math.Max(1, width >> level) * Math.Max(1, height >> level);
					Rescale(copy.AsSpan(offset, count * 4), 4, 3, count, cutoffs[level]);
				}

				image.SetData(width, height, true, Image.Format.Rgba8, new ReadOnlySpan<byte>(copy, 0, data.Length));
			}

			return true;
		}
		finally
		{
			if (copy is not null)
			{
				System.Buffers.ArrayPool<byte>.Shared.Return(copy);
			}
		}
	}

	private static bool HasChain(Image image) =>
		image.GetFormat() == Image.Format.Rgba8 && image.GetMipmapCount() >= 1;
}
