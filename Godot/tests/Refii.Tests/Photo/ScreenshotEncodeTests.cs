namespace Refii.Tests.Photo;

using GdUnit4;
using static GdUnit4.Assertions;
using Godot;
using Refii.Game;

/// <summary>How a viewport read-back becomes a PNG's eight-bit sRGB (F12, Photo Mode, the debug channel's shot).</summary>
[TestSuite]
public class ScreenshotEncodeTests
{
	[TestCase]
	[RequireGodotRuntime]
	public void ALinearFloatImageIsConvertedBeforeItIsEncoded()
	{
		using Image image = Image.CreateEmpty(2, 2, false, Image.Format.Rgbah);
		image.Fill(new Color(0.2f, 0.2f, 0.2f));

		GameScreenshot.ToSrgb8(image, true);

		AssertThat(image.GetFormat()).IsEqual(Image.Format.Rgba8);
		AssertThat(Mathf.RoundToInt(image.GetPixel(0, 0).R * 255)).IsBetween(122, 126);
	}

	[TestCase]
	public void AReadBackWithNoPictureIsAnError() =>
		AssertThrown(() => GameScreenshot.ReadBack(null)).IsInstanceOf<System.IO.IOException>();
}
