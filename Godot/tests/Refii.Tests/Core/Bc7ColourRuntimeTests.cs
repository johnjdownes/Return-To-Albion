namespace Refii.Tests.Core;

using System;
using Godot;
using GdUnit4;
using Refii.Textures;
using static GdUnit4.Assertions;

/// <summary>
/// Colour BC7 through <see cref="Engine_TexImage.CompressBlocks"/> on real Godot images, and Godot's
/// own BPTC decoder reading our blocks the way <see cref="Engine_Bc7Encoder.TryDecodeBlock"/> does.
/// </summary>
[TestSuite]
public class Bc7ColourRuntimeTests
{
	private static Image Gradient(bool alpha)
	{
		var image = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8);
		var random = new Random(3);
		for (int y = 0; y < 64; ++y)
		{
			for (int x = 0; x < 64; ++x)
			{
				float a = alpha ? (((x / 8) + (y / 8)) % 2 == 0 ? 1f : 0f) : 1f;
				image.SetPixel(x, y, new Color(
					(x + random.Next(0, 3)) / 70f, (y + random.Next(0, 3)) / 70f, (x + y) / 140f, a));
			}
		}

		image.GenerateMipmaps();
		return image;
	}

	/// <summary>An opaque map goes BPTC with colourBc7, DXT1 without.</summary>
	[TestCase]
	[RequireGodotRuntime]
	public void OpaqueColourMapsAreBc7OnRequest()
	{
		Image bc7 = Gradient(alpha: false);
		Image bc1 = (Image)bc7.Duplicate();
		AssertThat(Engine_TexImage.CompressBlocks(bc7, false, colourBc7: true)).IsTrue();
		AssertThat((int)bc7.GetFormat()).IsEqual((int)Image.Format.BptcRgba);
		AssertThat(Engine_TexImage.CompressBlocks(bc1, false, colourBc7: false)).IsTrue();
		AssertThat((int)bc1.GetFormat()).IsEqual((int)Image.Format.Dxt1);
	}

	/// <summary>A map with alpha goes BPTC with colourBc7, DXT5 without.</summary>
	[TestCase]
	[RequireGodotRuntime]
	public void AlphaColourMapsAreBc7OnRequest()
	{
		Image bc7 = Gradient(alpha: true);
		Image bc3 = (Image)bc7.Duplicate();
		AssertThat(Engine_TexImage.CompressBlocks(bc7, false, colourBc7: true)).IsTrue();
		AssertThat((int)bc7.GetFormat()).IsEqual((int)Image.Format.BptcRgba);
		AssertThat(Engine_TexImage.CompressBlocks(bc3, false)).IsTrue();
		AssertThat((int)bc3.GetFormat()).IsEqual((int)Image.Format.Dxt5);
	}

	/// <summary>Normal maps stay BC5 whatever colourBc7 says.</summary>
	[TestCase]
	[RequireGodotRuntime]
	public void NormalMapsStayBc5()
	{
		Image image = Gradient(alpha: false);
		AssertThat(Engine_TexImage.CompressBlocks(image, true, colourBc7: true)).IsTrue();
		AssertThat((int)image.GetFormat()).IsEqual((int)Image.Format.RgtcRg);
	}

	/// <summary>A forced format wins over colourBc7 (a texture array needs one format).</summary>
	[TestCase]
	[RequireGodotRuntime]
	public void ForcedFormatWins()
	{
		Image image = Gradient(alpha: false);
		AssertThat(Engine_TexImage.CompressBlocks(image, false, TexSurfaceFormat.Bc3, colourBc7: true)).IsTrue();
		AssertThat((int)image.GetFormat()).IsEqual((int)Image.Format.Dxt5);
	}

	/// <summary>Godot's BPTC decoder reads our blocks exactly as ours does.</summary>
	[TestCase]
	[RequireGodotRuntime]
	public void GodotDecodesOurBlocksTheSameWay()
	{
		foreach (bool alpha in new[] { false, true })
		{
			Image source = Gradient(alpha);
			Image image = (Image)source.Duplicate();
			AssertThat(Engine_TexImage.CompressBlocks(image, false, colourBc7: true)).IsTrue();
			byte[] blocks = image.GetData();
			Image decodedByGodot = (Image)image.Duplicate();
			AssertThat((int)decodedByGodot.Decompress()).IsEqual(0);
			AssertThat((int)decodedByGodot.GetFormat()).IsEqual((int)Image.Format.Rgba8);
			byte[] theirs = decodedByGodot.GetData();

			var decoded = new byte[64];
			for (int by = 0; by < 16; ++by)
			{
				for (int bx = 0; bx < 16; ++bx)
				{
					var block = new ReadOnlySpan<byte>(blocks, ((by * 16) + bx) * 16, 16);
					AssertThat(Engine_Bc7Encoder.TryDecodeBlock(block, decoded)).IsTrue();
					for (int j = 0; j < 4; ++j)
					{
						for (int i = 0; i < 4; ++i)
						{
							for (int c = 0; c < 4; ++c)
							{
								int ours = decoded[(((j * 4) + i) * 4) + c];
								int godots = theirs[((((by * 4) + j) * 64) + (bx * 4) + i) * 4 + c];
								AssertThat(godots).IsEqual(ours);
								if (!alpha && c == 3)
								{
									AssertThat(ours).IsEqual(255);
								}
							}
						}
					}
				}
			}
		}
	}
}
