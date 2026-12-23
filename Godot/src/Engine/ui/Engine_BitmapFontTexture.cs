using System;
using System.Collections.Generic;
using Godot;
using Refii.Textures;

using Refii.Core;

using Refii.Text;

namespace Refii.Ui;

/// <summary>
/// Godot-side bridge for <see cref="Engine_BitmapFont"/>. The reader itself stays engine-free
/// so it can be unit tested; this is the only piece that needs <c>Godot</c>.
/// </summary>
public static class Engine_BitmapFontTexture
{
	private static readonly object CacheLock = new();
	private static readonly Dictionary<string, (ImageTexture Texture, long Bytes)> CachedAtlases = new(StringComparer.Ordinal);

	/// <summary>Number of deduplicated two-channel (coverage + distance field) font atlas textures currently resident.</summary>
	public static int CachedFontCount
	{
		get
		{
			lock (CacheLock)
			{
				return CachedAtlases.Count;
			}
		}
	}

	/// <summary>Estimated bytes held by the cached two-channel font atlas textures, mips included.</summary>
	public static long CachedFontBytes
	{
		get
		{
			lock (CacheLock)
			{
				long total = 0;
				foreach ((_, long bytes) in CachedAtlases.Values)
				{
					total += bytes;
				}
				return total;
			}
		}
	}
	/// <summary>
	/// The atlas as BC4 blocks a desktop GPU can read: byte-swapped, then untiled.
	///
	/// Three things have to be right together, and each one alone still produces
	/// something that renders:
	///
	/// <list type="bullet">
	/// <item><b>Format is BC4</b>, one channel of coverage — not BC1. Both are 4bpp with
	///   8-byte blocks, so the payload size cannot tell them apart, and BC4 read as BC1
	///   gives correct glyph SHAPES with nonsense colour. The embedded header's pixel
	///   format field is 100, which is none of the values we have identified elsewhere;
	///   BC4 was established by decoding the atlas both ways and looking at it.</item>
	/// <item><b>Each 16-bit word is byte-swapped</b> for the 360's big-endian bus. The
	///   32-bit convention transposes a block's two endpoints instead.</item>
	/// <item><b>The surface is TILED</b> — the header carries <c>flags = 2</c>, the raw
	///   path, so the payload is exactly what the GPU was handed. Untiled it is noise,
	///   with none of the structure that would suggest the layout is the problem.</item>
	/// </list>
	/// </summary>
	public static byte[] DecodeAtlasBlocks(Engine_BitmapFont font)
	{
		byte[] payload = font.AtlasBlocks.ToArray();
		Engine_Xbox360Tiling.SwapWords16(payload);

		return Engine_Xbox360Tiling.Untile(payload,
			widthBlocks: (font.AtlasWidth + 3) / 4,
			heightBlocks: (font.AtlasHeight + 3) / 4,
			blockBytes: 8);
	}

	/// <summary>Wraps a font's atlas as a compressed single-channel Godot texture.</summary>
	public static ImageTexture CreateAtlasTexture(Engine_BitmapFont font)
	{
		Image image = Image.CreateFromData(
			font.AtlasWidth, font.AtlasHeight,
			useMipmaps: false,
			Image.Format.RgtcR,
			DecodeAtlasBlocks(font));

		return image.IsEmpty() ? null! : Engine_TextureUpload.CreateTexture(image);
	}

	private static StringName? _supersampleMeta;

	/// <summary>Meta on the atlas texture: texture pixels per shipped atlas texel.</summary>
	public static StringName SupersampleMeta => _supersampleMeta ??= "supersample";

	/// <summary>Texture pixels per shipped atlas texel for an atlas built here; 1 otherwise.</summary>
	public static float SupersampleOf(Texture2D? atlas) =>
		atlas is not null && atlas.HasMeta(SupersampleMeta)
			? (float)atlas.GetMeta(SupersampleMeta).AsDouble()
			: 1f;

	private static StringName? _hasDistanceFieldMeta;

	/// <summary>Meta on a packed RG8 font atlas indicating that `.g` carries its signed distance field.</summary>
	public static StringName HasDistanceFieldMeta => _hasDistanceFieldMeta ??= "has_distance_field";

	/// <summary>True when <paramref name="atlas"/> packs its signed distance field in the green channel (`.g`).</summary>
	public static bool HasDistanceField(Texture2D? atlas) =>
		atlas is not null && atlas.HasMeta(HasDistanceFieldMeta) && atlas.GetMeta(HasDistanceFieldMeta).AsBool();

	private static StringName? _coverageInRedMeta;

	/// <summary>
	/// Meta (on the image and on its texture) saying the atlas is the two-channel RG8 layout: coverage in
	/// `.r`, signed distance in `.g`. A reader that finds it must take coverage from red, not alpha.
	/// </summary>
	public static StringName CoverageInRedMeta => _coverageInRedMeta ??= "coverage_in_red";

	/// <summary>True when <paramref name="atlas"/> carries its coverage in red (the RG8 layout built here).</summary>
	public static bool CoverageInRed(Texture2D? atlas) =>
		atlas is not null && atlas.HasMeta(CoverageInRedMeta) && atlas.GetMeta(CoverageInRedMeta).AsBool();

	/// <summary>
	/// The longest supersampled output side, in texture pixels: an atlas is supersampled 2x only when its 2x
	/// size fits, so shipped atlases up to 1024 on the long side. This is the rule the RGBA8 atlas used, kept
	/// so the layout change is a pure memory saving: RG8 halves every atlas (a 1024 atlas at 2x is 2048 x 2048
	/// x 2 bytes, about 8 MB, plus a third for mips, against about 16 MB before). Taking 2048 atlases to
	/// factor 2 is a separate decision: 4096 x 4096 x 2 bytes is about 32 MB (about 43 MB with mips), twice
	/// what a 2048 atlas costs unsupersampled today, so it is not done here.
	/// </summary>
	private const int MaxSupersampledSide = 2048;

	/// <summary>Texture pixels per shipped texel for an atlas of this size: 2 up to <see cref="MaxSupersampledSide"/>, else 1.</summary>
	public static int SupersampleFactorFor(int width, int height) =>
		Mathf.Max(width, height) * 2 <= MaxSupersampledSide ? 2 : 1;

	public static ImageTexture CreateAtlasTextureDecompressed(Engine_BitmapFont font) =>
		CreateAtlasTexture(font, CreateAtlasImage(font, out int factor), factor);

	/// <summary>
	/// The atlas as an image, before it becomes a texture: CPU work only, so a worker may build
	/// one font's while another builds the next (<see cref="Engine_UiFontLibrary"/>).
	/// Packs shipped coverage into `.r` and precomputed signed distance into `.g` of a single RG8
	/// texture with mipmaps, so UI text binds one sampler per material and font VRAM is half of
	/// what the same pair in RGBA8 cost. `.g` is 0 (and <see cref="HasDistanceFieldMeta"/> false)
	/// when no field could be packed.
	/// </summary>
	public static Image CreateAtlasImage(Engine_BitmapFont font, out int factor)
	{
		int width = font.AtlasWidth;
		int height = font.AtlasHeight;
		factor = SupersampleFactorFor(width, height);

		using Image image = Image.CreateFromData(
			width, height,
			useMipmaps: false,
			Image.Format.RgtcR,
			DecodeAtlasBlocks(font));
		image.Decompress();
		if (image.GetFormat() != Image.Format.R8)
		{
			image.Convert(Image.Format.R8);
		}

		// SUPERSAMPLED, WITH MIPS. The shipped atlas is a 720p font; the UI's own art is
		// enhanced x4 and the text was the one thing still magnified raw — 2x at 1440p, 3x at
		// 2160p. A cubic upsample gives the coverage smooth contours for `ui_text.gdshader`
		// to re-sharpen at the display's own pixel size; the mips are what its
		// `filter_linear_mipmap` samples when a label draws smaller than authored.
		// Resized as a single channel: the cubic filter works per channel, so red comes out
		// exactly as the alpha of the old RGBA mask did, for a quarter of the transient memory.
		if (factor > 1)
		{
			image.Resize(width * factor, height * factor, Image.Interpolation.Cubic);
		}

		int packedWidth = image.GetWidth();
		int packedHeight = image.GetHeight();
		byte[] coverage = image.GetData();
		byte[]? field = BuildDistanceField(font, coverage, packedWidth, packedHeight, factor);

		Image packed = PackCoverageAndField(coverage, field, packedWidth, packedHeight);
		packed.GenerateMipmaps();
		packed.SetMeta(HasDistanceFieldMeta, field is not null);
		packed.SetMeta(CoverageInRedMeta, true);
		return packed;
	}

	/// <summary>An RG8 image (no mips): <paramref name="coverage"/> in red, <paramref name="field"/> in green (0 when null).</summary>
	private static Image PackCoverageAndField(byte[] coverage, byte[]? field, int width, int height)
	{
		int count = width * height;
		var rg = new byte[count * 2];
		for (int i = 0; i < count; i++)
		{
			int dst = i * 2;
			rg[dst] = coverage[i];
			rg[dst + 1] = field is null ? (byte)0 : field[i];
		}

		return Image.CreateFromData(width, height, false, Image.Format.Rg8, rg);
	}

	/// <summary>The texture for an atlas <see cref="CreateAtlasImage"/> built; null when it came out empty.</summary>
	public static ImageTexture CreateAtlasTexture(Engine_BitmapFont font, Image mask, int factor)
	{
		if (mask.IsEmpty())
		{
			return null!;
		}

		string cacheKey = FontDigestKey(font, factor);
		lock (CacheLock)
		{
			if (CachedAtlases.TryGetValue(cacheKey, out (ImageTexture Texture, long Bytes) existing) &&
				GodotObject.IsInstanceValid(existing.Texture))
			{
				return existing.Texture;
			}
		}

		bool hasField = mask.HasMeta(HasDistanceFieldMeta) && mask.GetMeta(HasDistanceFieldMeta).AsBool();
		Image upload = mask;
		Image? ownedUpload = null;
		if (!mask.HasMeta(HasDistanceFieldMeta))
		{
			// A mask nobody packed: coverage in red when it is already RG8 (or the single red channel),
			// in alpha otherwise (the plain white-RGB mask); the field is built here from it.
			ownedUpload = (Image)mask.Duplicate();
			if (ownedUpload.HasMipmaps())
			{
				ownedUpload.ClearMipmaps();
			}

			int maskWidth = ownedUpload.GetWidth();
			int maskHeight = ownedUpload.GetHeight();
			int maskCount = maskWidth * maskHeight;
			Image.Format maskFormat = ownedUpload.GetFormat();
			bool red = maskFormat == Image.Format.Rg8 || maskFormat == Image.Format.R8;
			if (!red && maskFormat != Image.Format.Rgba8)
			{
				ownedUpload.Convert(Image.Format.Rgba8);
			}

			byte[] source = ownedUpload.GetData();
			int stride = red ? (maskFormat == Image.Format.Rg8 ? 2 : 1) : 4;
			int channel = red ? 0 : 3;
			var coverage = new byte[maskCount];
			for (int i = 0; i < maskCount; i++)
			{
				coverage[i] = source[(i * stride) + channel];
			}

			byte[]? field = BuildDistanceField(font, coverage, maskWidth, maskHeight, factor);
			hasField = field is not null;
			ownedUpload.Dispose();
			ownedUpload = PackCoverageAndField(coverage, field, maskWidth, maskHeight);
			ownedUpload.GenerateMipmaps();
			upload = ownedUpload;
		}

		ImageTexture texture = Engine_TextureUpload.CreateTexture(upload);
		long atlasBytes = upload.GetDataSize();
		bool isRg8 = upload.GetFormat() == Image.Format.Rg8;
		Engine_TextureUpload.RetireTransientImage(ownedUpload);

		texture.SetMeta(SupersampleMeta, factor);
		if (isRg8)
		{
			texture.SetMeta(CoverageInRedMeta, true);
		}

		if (hasField)
		{
			texture.SetMeta(HasDistanceFieldMeta, true);
		}

		lock (CacheLock)
		{
			CachedAtlases[cacheKey] = (texture, atlasBytes);
		}

		return texture;
	}

	private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Texture2D, Texture2D> PlainAtlases = new();

	/// <summary>
	/// The atlas for a plain 2D draw (<see cref="Engine_UiCanvasText"/>): <c>DrawTextureRectRegion</c>
	/// multiplies the texel's RGB by the text colour, and a packed atlas's RGB is (1, field, 1), which
	/// drew every canvas string magenta (and the RG8 layout has no alpha at all). A packed atlas gets a copy
	/// with white RGB and its coverage (red, or alpha for an RGBA8 one) in alpha, with the same mips, built
	/// once per font on its first canvas draw; the 3D text keeps the packed one.
	/// </summary>
	public static Texture2D PlainAtlasOf(Texture2D atlas)
	{
		if (!HasDistanceField(atlas) && !CoverageInRed(atlas))
		{
			return atlas;
		}

		lock (PlainAtlases)
		{
			if (PlainAtlases.TryGetValue(atlas, out Texture2D? plain))
			{
				return plain;
			}
		}

		Image? image = atlas.GetImage();
		if (image is null || image.IsEmpty())
		{
			return atlas;
		}

		// The two-channel layout carries coverage in red; an older packed RGBA8 carried it in alpha.
		byte[] rgba;
		if (image.GetFormat() == Image.Format.Rg8)
		{
			// Mips included: the data is one pixel after another across the whole chain.
			byte[] rg = image.GetData();
			rgba = new byte[rg.Length * 2];
			for (int i = 0, o = 0; i + 1 < rg.Length; i += 2, o += 4)
			{
				rgba[o] = 255;
				rgba[o + 1] = 255;
				rgba[o + 2] = 255;
				rgba[o + 3] = rg[i];
			}
		}
		else
		{
			if (image.GetFormat() != Image.Format.Rgba8)
			{
				image.Convert(Image.Format.Rgba8);
			}

			rgba = image.GetData();
			for (int i = 0; i + 3 < rgba.Length; i += 4)
			{
				rgba[i] = 255;
				rgba[i + 1] = 255;
				rgba[i + 2] = 255;
			}
		}

		Image white = Image.CreateFromData(image.GetWidth(), image.GetHeight(), image.HasMipmaps(), Image.Format.Rgba8, rgba);
		image.Dispose();
		ImageTexture texture = Engine_TextureUpload.CreateTexture(white);
		Engine_TextureUpload.RetireTransientImage(white);
		texture.SetMeta(SupersampleMeta, SupersampleOf(atlas));

		lock (PlainAtlases)
		{
			PlainAtlases.AddOrUpdate(atlas, texture);
		}

		return texture;
	}

	/// <summary>
	/// Bump when the field's encoding changes, or how the engine decodes the atlas it is made from, so cached fields are
	/// rebuilt. 2: Godot 4.9 decodes BC4 more exactly than 4.7.
	/// </summary>
	private const int DistanceFieldVersion = 2;

	/// <summary>
	/// The signed distance field of <paramref name="coverage"/> (one byte a texel, supersampled by
	/// <paramref name="factor"/>), encoded <c>0.5 - s / (2 * spread)</c> with <c>spread = 2 * factor</c>;
	/// read from the on-disk cache when one of the right size exists. Null when there is nothing to build from.
	/// </summary>
	private static byte[]? BuildDistanceField(Engine_BitmapFont font, byte[] coverage, int width, int height, int factor)
	{
		int count = width * height;
		if (coverage.Length < count)
		{
			return null;
		}

		string path = DistanceFieldCachePath(font, factor);
		byte[]? field = null;
		try
		{
			if (System.IO.File.Exists(path))
			{
				using Image cached = Image.LoadFromFile(path);
				if (cached.GetWidth() == width && cached.GetHeight() == height)
				{
					if (cached.GetFormat() != Image.Format.L8 && cached.GetFormat() != Image.Format.R8)
					{
						cached.Convert(Image.Format.R8);
					}
					field = cached.GetData();
				}
			}
		}
		catch (Exception)
		{
			field = null;
		}

		if (field is null || field.Length != count)
		{
			var floats = new float[count];
			for (int i = 0; i < count; ++i)
			{
				floats[i] = coverage[i] / 255f;
			}

			field = Engine_SdfField.FromCoverage(floats, width, height,
				spread: 2f * factor, edgeWidth: factor);
			try
			{
				using Image toSave = Image.CreateFromData(width, height, false, Image.Format.L8, field);
				System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
				toSave.SavePng(path);
			}
			catch (Exception exception)
			{
				GD.PushWarning($"[ui-font] distance field not cached at {path}: {exception.Message}");
			}
		}

		return field;
	}

	private static string FontDigestKey(Engine_BitmapFont font, int factor)
	{
		byte[] digest = Engine_Hash.Sha1(font.AtlasBlocks.Span);
		string key = Convert.ToHexString(digest, 0, 8).ToLowerInvariant();
		return $"sdf-v{DistanceFieldVersion}-{key}-x{factor}";
	}

	private static string DistanceFieldCachePath(Engine_BitmapFont font, int factor)
	{
		return System.IO.Path.Combine(Engine_Title.Active.CacheDirectory, "fonts",
			$"{FontDigestKey(font, factor)}.png");
	}

	/// <summary>
	/// The atlas rectangle for a glyph, in shipped atlas texels: one texel per pixel of the
	/// quad the engine draws, <see cref="BitmapGlyph.DrawWidth"/> wide and
	/// <see cref="Engine_BitmapFont.LineHeight"/> + 1 tall.
	/// </summary>
	/// <remarks>
	/// The stored UVs are <c>pixel / (size - 1)</c>, not <c>pixel / size</c>, so converting
	/// back to pixels multiplies by <c>size - 1</c>, and U1/V1 name the cell's LAST texel, not
	/// the edge past it. In every shipped GUI font the cell's first column and row carry ink
	/// and its last column and row are blank. Sampling the raw UVs instead starts each glyph
	/// up to a whole texel late, so the letters on the right of the atlas lose their left
	/// stroke (n, h, b, u, p, E), and squeezes the rest into the quad. A Fable 3 font
	/// (<see cref="Engine_BitmapFont.TexelUvs"/> false) keeps its raw UVs.
	/// </remarks>
	public static Rect2 GetGlyphRect(Engine_BitmapFont font, in BitmapGlyph glyph)
	{
		if (!font.TexelUvs)
		{
			return new Rect2(glyph.U0 * font.AtlasWidth, glyph.V0 * font.AtlasHeight,
				(glyph.U1 - glyph.U0) * font.AtlasWidth, (glyph.V1 - glyph.V0) * font.AtlasHeight);
		}

		return new Rect2(Mathf.Round(glyph.U0 * (font.AtlasWidth - 1)), Mathf.Round(glyph.V0 * (font.AtlasHeight - 1)),
			glyph.DrawWidth, font.LineHeight + 1);
	}

	/// <summary><see cref="GetGlyphRect"/> as texture coordinates.</summary>
	public static Rect2 GetGlyphUvRect(Engine_BitmapFont font, in BitmapGlyph glyph)
	{
		Rect2 texels = GetGlyphRect(font, glyph);
		var size = new Vector2(font.AtlasWidth, font.AtlasHeight);
		return new Rect2(texels.Position / size, texels.Size / size);
	}

	/// <summary>
	/// Advances the pen across a single line, invoking <paramref name="drawGlyph"/> with each
	/// glyph's destination rectangle. Mirrors the engine's arithmetic, including the quirk
	/// that a quad is drawn <see cref="Engine_BitmapFont.LineHeight"/> + 1 tall regardless of the
	/// glyph's stored cell height.
	/// </summary>
	public static void LayoutLine(Engine_BitmapFont font, ReadOnlySpan<char> text, Vector2 origin,
		float scale, Action<BitmapGlyph, Rect2> drawGlyph)
	{
		float penX = origin.X;
		float quadHeight = (font.LineHeight + 1) * scale;

		foreach (char c in text)
		{
			BitmapGlyph g = font.GetGlyph(c);
			float left = penX + g.LeftBearing * scale;
			var dest = new Rect2(left, origin.Y, g.DrawWidth * scale, quadHeight);
			drawGlyph(g, dest);
			penX = left + g.PostAdvance * scale;
		}
	}

	private static void SwapUInt16InPlace(byte[] data)
	{
		for (int i = 0; i + 1 < data.Length; i += 2)
			(data[i], data[i + 1]) = (data[i + 1], data[i]);
	}
}
