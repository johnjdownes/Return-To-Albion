using System;
using System.Buffers.Binary;
using System.IO;
using GdUnit4;
using Godot;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests.Ui;

/// <summary>
/// The two-channel font atlas (<see cref="Engine_BitmapFontTexture.CreateAtlasImage"/>): coverage in red and the
/// signed distance field in green, the same values the RGBA8 atlas carried in alpha and green, at half the bytes.
/// </summary>
[TestSuite]
public sealed class FontAtlasLayoutTests
{
	private const int Size = 64;

	/// <summary>A minimal .bft whose atlas holds deterministic non-blank BC4 blocks, so there is coverage and an edge to compare.</summary>
	private static Engine_BitmapFont Font(int width, int height)
	{
		int payload = width * height / 2;
		var d = new byte[25 + 22 + 4 + 2 + 88 + payload];
		int p = 0;
		void U32(uint v) { BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(p, 4), v); p += 4; }
		void F32(float v) { BinaryPrimitives.WriteSingleBigEndian(d.AsSpan(p, 4), v); p += 4; }
		void I16(short v) { BinaryPrimitives.WriteInt16BigEndian(d.AsSpan(p, 2), v); p += 2; }

		U32(1); U32(8); U32(400); p += 1; U32(7); U32(10); U32(1);
		F32(0f); F32(0f); F32(0.1f); F32(0.1f); I16(1); I16(3); I16(4);
		U32(1); I16(0);
		BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(p, 4), 0xFFFFFFFEu);
		BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(p + 0x10, 4), (uint)width);
		BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(p + 0x14, 4), (uint)height);
		p += 88;
		var random = new Random(1234);
		for (int i = 0; i < payload; i++)
		{
			d[p + i] = (byte)random.Next(256);
		}

		return Engine_BitmapFont.Parse(d);
	}

	/// <summary>
	/// The RGBA8 atlas as it was built before the two-channel layout: white RGB and coverage in alpha, cubic
	/// upsample, the field in green, mips. Kept here as the reference the new layout must match value for value.
	/// </summary>
	private static Image ReferenceRgba(Engine_BitmapFont font, int factor)
	{
		int width = font.AtlasWidth;
		int height = font.AtlasHeight;
		using Image decoded = Image.CreateFromData(width, height, false, Image.Format.RgtcR, Engine_BitmapFontTexture.DecodeAtlasBlocks(font));
		decoded.Decompress();
		if (decoded.GetFormat() != Image.Format.R8)
		{
			decoded.Convert(Image.Format.R8);
		}

		byte[] red = decoded.GetData();
		var rgba = new byte[width * height * 4];
		for (int i = 0; i < width * height; i++)
		{
			rgba[i * 4] = 255;
			rgba[(i * 4) + 1] = 255;
			rgba[(i * 4) + 2] = 255;
			rgba[(i * 4) + 3] = red[i];
		}

		Image mask = Image.CreateFromData(width, height, false, Image.Format.Rgba8, rgba);
		if (factor > 1)
		{
			mask.Resize(width * factor, height * factor, Image.Interpolation.Cubic);
		}

		byte[] data = mask.GetData();
		int count = mask.GetWidth() * mask.GetHeight();
		var coverage = new float[count];
		for (int i = 0; i < count; i++)
		{
			coverage[i] = data[(i * 4) + 3] / 255f;
		}

		byte[] field = Engine_SdfField.FromCoverage(coverage, mask.GetWidth(), mask.GetHeight(), spread: 2f * factor, edgeWidth: factor);
		for (int i = 0; i < count; i++)
		{
			data[(i * 4) + 1] = field[i];
		}

		Image packed = Image.CreateFromData(mask.GetWidth(), mask.GetHeight(), false, Image.Format.Rgba8, data);
		mask.Dispose();
		packed.GenerateMipmaps();
		return packed;
	}

	private static void AssertMatchesReference(int width, int height, int factor)
	{
		Engine_BitmapFont font = Font(width, height);
		using Image reference = ReferenceRgba(font, factor);
		using Image atlas = Engine_BitmapFontTexture.CreateAtlasImage(font, out int built);
		AssertThat(built).IsEqual(factor);
		AssertThat(atlas.GetFormat()).IsEqual(Image.Format.Rg8);
		AssertThat(atlas.HasMipmaps()).IsTrue();
		AssertThat(atlas.GetWidth()).IsEqual(width * factor);
		AssertThat(atlas.GetWidth()).IsEqual(reference.GetWidth());

		// Whole chain, mips included: red is the old alpha, green the old green, pixel for pixel.
		byte[] rg = atlas.GetData();
		byte[] rgba = reference.GetData();
		AssertThat(rg.Length * 2).IsEqual(rgba.Length);
		int differing = 0;
		for (int i = 0; i < rg.Length / 2; i++)
		{
			if (rg[i * 2] != rgba[(i * 4) + 3] || rg[(i * 2) + 1] != rgba[(i * 4) + 1])
			{
				differing++;
			}
		}

		AssertThat(differing).IsEqual(0);
	}

	[TestCase, RequireGodotRuntime]
	public void TheTwoChannelAtlasCarriesTheOldCoverageAndFieldAtFactorTwo() =>
		AssertMatchesReference(Size, Size, 2);

	[TestCase, RequireGodotRuntime]
	public void TheTwoChannelAtlasCarriesTheOldCoverageAndFieldAtFactorOne() =>
		// 2052 wide is past the 1024 limit, so this atlas is not supersampled.
		AssertMatchesReference(2052, Size, 1);

	[TestCase, RequireGodotRuntime]
	public void TheImageAndTheTextureSayTheCoverageIsInRed()
	{
		Engine_BitmapFont font = Font(Size, Size);
		using Image atlas = Engine_BitmapFontTexture.CreateAtlasImage(font, out int factor);
		AssertThat(atlas.HasMeta(Engine_BitmapFontTexture.CoverageInRedMeta)).IsTrue();
		AssertThat(atlas.GetMeta(Engine_BitmapFontTexture.HasDistanceFieldMeta).AsBool()).IsTrue();

		ImageTexture texture = Engine_BitmapFontTexture.CreateAtlasTexture(font, atlas, factor);
		AssertThat(Engine_BitmapFontTexture.CoverageInRed(texture)).IsTrue();
		AssertThat(Engine_BitmapFontTexture.HasDistanceField(texture)).IsTrue();
		AssertThat(Engine_BitmapFontTexture.SupersampleOf(texture)).IsEqual(2f);
	}

	[TestCase, RequireGodotRuntime]
	public void TheTwoChannelAtlasIsHalfTheBytesOfTheRgbaOne()
	{
		Engine_BitmapFont font = Font(Size, Size);
		using Image reference = ReferenceRgba(font, 2);
		using Image atlas = Engine_BitmapFontTexture.CreateAtlasImage(font, out _);
		AssertThat(atlas.GetDataSize() * 2).IsEqual(reference.GetDataSize());
	}

	[TestCase]
	public void TheSupersampleFactorKeepsTodaysLimit()
	{
		AssertThat(Engine_BitmapFontTexture.SupersampleFactorFor(1024, 512)).IsEqual(2);
		AssertThat(Engine_BitmapFontTexture.SupersampleFactorFor(512, 1024)).IsEqual(2);
		AssertThat(Engine_BitmapFontTexture.SupersampleFactorFor(1025, 256)).IsEqual(1);
		AssertThat(Engine_BitmapFontTexture.SupersampleFactorFor(2048, 1024)).IsEqual(1);
	}

	[TestCase, RequireGodotRuntime]
	public void ThePlainAtlasOfATwoChannelAtlasIsWhiteWithCoverageInAlpha()
	{
		Engine_BitmapFont font = Font(Size, Size);
		using Image atlas = Engine_BitmapFontTexture.CreateAtlasImage(font, out int factor);
		byte[] rg = atlas.GetData();
		ImageTexture texture = Engine_BitmapFontTexture.CreateAtlasTexture(font, atlas, factor);

		Texture2D plain = Engine_BitmapFontTexture.PlainAtlasOf(texture);
		AssertThat(plain).IsNotSame(texture);
		AssertThat(Engine_BitmapFontTexture.SupersampleOf(plain)).IsEqual(2f);
		using Image image = plain.GetImage();
		AssertThat(image.GetFormat()).IsEqual(Image.Format.Rgba8);
		AssertThat(image.HasMipmaps()).IsTrue();
		byte[] rgba = image.GetData();
		AssertThat(rgba.Length).IsEqual(rg.Length * 2);
		bool same = true;
		for (int i = 0; i < rg.Length / 2 && same; i++)
		{
			same = rgba[i * 4] == 255 && rgba[(i * 4) + 1] == 255 && rgba[(i * 4) + 2] == 255 && rgba[(i * 4) + 3] == rg[i * 2];
		}

		AssertThat(same).IsTrue();
	}

	[TestCase]
	public void EverySiteThatBindsTheFieldAlsoBindsCoverageInRed()
	{
		string root = FindUiDirectory();
		string shader = File.ReadAllText(Path.Combine(root, "ui_text.gdshader"));
		AssertThat(shader.Contains("uniform bool coverage_in_red = false;", StringComparison.Ordinal)).IsTrue();
		AssertThat(shader.Contains("texel.a = coverage_in_red ? texel.r : texel.a;", StringComparison.Ordinal)).IsTrue();

		// The red select comes after the derivatives and before the first branch on the field.
		int select = shader.IndexOf("texel.a = coverage_in_red", StringComparison.Ordinal);
		AssertThat(select).IsGreater(shader.IndexOf("dFdy(UV)", StringComparison.Ordinal));
		AssertThat(select).IsLess(shader.IndexOf("if (from_field)", StringComparison.Ordinal));

		// Every site in the source tree, Titles included.
		string source = Path.GetFullPath(Path.Combine(root, "..", ".."));
		foreach (string file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
		{
			string text = File.ReadAllText(file);
			int at = 0;
			while ((at = text.IndexOf("SetShaderParameter(\"use_distance_field\"", at, StringComparison.Ordinal)) >= 0)
			{
				int end = Math.Min(text.Length, at + 400);
				AssertThat(text.Substring(at, end - at).Contains("\"coverage_in_red\"", StringComparison.Ordinal)).IsTrue();
				at++;
			}
		}
	}

	/// <summary>The UI shaders compile: a failed compile still returns a Shader, but with no uniforms registered.</summary>
	[TestCase, RequireGodotRuntime]
	public void TheUiTextShadersCompile()
	{
		// The test host's res:// is not the game project, so the include is pasted in where it is pulled in.
		string root = FindUiDirectory();
		string include = File.ReadAllText(Path.Combine(root, "ui_text_outline.gdshaderinc"));
		foreach (string name in new[] { "ui_text.gdshader", "ui_world_marker.gdshader" })
		{
			string code = File.ReadAllText(Path.Combine(root, name))
				.Replace("#include \"res://src/Engine/ui/ui_text_outline.gdshaderinc\"", include, StringComparison.Ordinal);
			using var shader = new Shader { Code = code };
			AssertThat(shader.GetShaderUniformList().Count).IsGreater(0);
		}
	}

	private static string FindUiDirectory()
	{
		string? dir = AppContext.BaseDirectory;
		while (!string.IsNullOrEmpty(dir))
		{
			string candidate = Path.Combine(dir, "Godot", "src", "Engine", "ui");
			if (Directory.Exists(candidate))
			{
				return candidate;
			}

			candidate = Path.Combine(dir, "src", "Engine", "ui");
			if (Directory.Exists(candidate))
			{
				return candidate;
			}

			dir = Path.GetDirectoryName(dir);
		}

		throw new DirectoryNotFoundException("Could not locate src/Engine/ui from the test base directory.");
	}
}
