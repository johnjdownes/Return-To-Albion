namespace Refii.Tests.Photo;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Core;

/// <summary>
/// Photo Mode's sums (9B-5b AAA-18): how big a supersampled photo is rendered, the focus
/// distance's steps, the rows that cycle, and which photos the gallery lists and in what order.
/// No Godot type is built; the gallery's folder is a synthetic one under the temp root.
/// </summary>
[TestSuite]
public class PhotoModeTests
{
	[TestCase]
	public void ASupersampledPhotoIsTheScreenTimesTheFactorWithinTheCap()
	{
		AssertThat(Engine_PhotoMode.CaptureSize(1920, 1080, 1, Engine_PhotoMode.DesktopMaxSide)).IsEqual((1920, 1080));
		AssertThat(Engine_PhotoMode.CaptureSize(1920, 1080, 2, Engine_PhotoMode.DesktopMaxSide)).IsEqual((3840, 2160));
		AssertThat(Engine_PhotoMode.CaptureSize(1920, 1080, 4, Engine_PhotoMode.DesktopMaxSide)).IsEqual((7680, 4320));

		// A 4K screen at 4x would be 15360 wide: shrunk as a whole to the 8K cap, the aspect kept.
		(int width, int height) = Engine_PhotoMode.CaptureSize(3840, 2160, 4, Engine_PhotoMode.DesktopMaxSide);
		AssertThat(width).IsEqual(8192);
		AssertThat(height).IsEqual(4608);

		// A phone in portrait, capped at 4K on its longer side.
		(width, height) = Engine_PhotoMode.CaptureSize(1080, 2400, 2, Engine_PhotoMode.MobileMaxSide);
		AssertThat(height).IsEqual(4096);
		AssertThat(width).IsEqual(1843);

		// A factor the setting does not offer is 1x, never 3x.
		AssertThat(Engine_PhotoMode.CaptureSize(1280, 720, 3, Engine_PhotoMode.DesktopMaxSide)).IsEqual((1280, 720));
		AssertThat(Engine_PhotoMode.CaptureSize(0, 0, 2, Engine_PhotoMode.DesktopMaxSide)).IsEqual((2, 2));
	}

	[TestCase]
	public void TheSupersampleSettingIsOneTwoOrFour()
	{
		AssertThat(Engine_PhotoMode.SupersampleOf(new Dictionary<string, string>())).IsEqual(1);
		AssertThat(Engine_PhotoMode.SupersampleOf(new Dictionary<string, string> { [Engine_PhotoMode.SupersampleKey] = "4" })).IsEqual(4);
		AssertThat(Engine_PhotoMode.SupersampleOf(new Dictionary<string, string> { [Engine_PhotoMode.SupersampleKey] = "8" })).IsEqual(1);
		AssertThat(Engine_PhotoMode.SupersampleOf(new Dictionary<string, string> { [Engine_PhotoMode.SupersampleKey] = "two" })).IsEqual(1);

		var settings = new Engine_PhotoMode();
		settings.SetSupersample(2);
		AssertThat(settings.Supersample).IsEqual(2);
		settings.Adjust(Engine_PhotoMode.SupersampleRow, 1);
		AssertThat(settings.Supersample).IsEqual(4);
		settings.Adjust(Engine_PhotoMode.SupersampleRow, 1);
		AssertThat(settings.Supersample).IsEqual(4);

		// Reset puts the shot back, not how the player likes to work.
		settings.Reset(60);
		AssertThat(settings.Supersample).IsEqual(4);
	}

	[TestCase]
	public void TheFocusDistanceStepsFinelyUpCloseAndCoarselyFarAway()
	{
		AssertThat(Engine_PhotoMode.NextFocus(0, 1)).IsEqual(0.5f);
		AssertThat(Engine_PhotoMode.NextFocus(0.5f, 1)).IsEqual(0.75f);
		AssertThat(Engine_PhotoMode.NextFocus(0.5f, -1)).IsEqual(0f);
		AssertThat(Engine_PhotoMode.NextFocus(0, -1)).IsEqual(0f);
		AssertThat(Engine_PhotoMode.NextFocus(100, 1)).IsEqual(110f);
		AssertThat(Engine_PhotoMode.NextFocus(200, 1)).IsEqual(Engine_PhotoMode.MaxFocus);

		// Up and back down always gets somewhere, and from the far end back to off.
		float focus = 0;
		int presses = 0;
		while (focus < Engine_PhotoMode.MaxFocus && presses++ < 200)
			focus = Engine_PhotoMode.NextFocus(focus, 1);
		AssertThat(focus).IsEqual(Engine_PhotoMode.MaxFocus);
		AssertThat(presses).IsLess(80);
		presses = 0;
		while (focus > 0 && presses++ < 200)
			focus = Engine_PhotoMode.NextFocus(focus, -1);
		AssertThat(focus).IsEqual(0f);

		var settings = new Engine_PhotoMode();
		AssertThat(settings.DepthOfField).IsFalse();
		settings.Adjust(Engine_PhotoMode.FocusRow, 1);
		AssertThat(settings.DepthOfField).IsTrue();
	}

	[TestCase]
	public void AFloatReadBackHoldsLinearLight()
	{
		AssertThat(Refii.Game.GameScreenshot.HoldsLinearLight(Godot.Image.Format.Rgbah)).IsTrue();
		AssertThat(Refii.Game.GameScreenshot.HoldsLinearLight(Godot.Image.Format.Rgbaf)).IsTrue();
		AssertThat(Refii.Game.GameScreenshot.HoldsLinearLight(Godot.Image.Format.Rgba8)).IsFalse();
		AssertThat(Refii.Game.GameScreenshot.HoldsLinearLight(Godot.Image.Format.Rgb8)).IsFalse();
	}

	[TestCase]
	public void SteppedRowsLandExactlyWithoutFloatDrift()
	{
		var settings = new Engine_PhotoMode();
		settings.Adjust(Engine_PhotoMode.FocusRow, 1);
		for (int i = 0; i < 10; i++)
			settings.Adjust(Engine_PhotoMode.BlurRow, -1);
		AssertThat(settings.Blur == 0f).IsTrue();
		AssertThat(settings.DepthOfField).IsFalse();

		// Up and back down from there: the drift left a blur above zero that the clamp did not catch.
		settings.Reset(60);
		settings.Adjust(Engine_PhotoMode.FocusRow, 1);
		foreach ((int presses, int direction) in new[] { (10, -1), (3, 1), (3, -1) })
			for (int i = 0; i < presses; i++)
				settings.Adjust(Engine_PhotoMode.BlurRow, direction);
		AssertThat(settings.Blur == 0f).IsTrue();
		AssertThat(settings.DepthOfField).IsFalse();

		settings.Adjust(Engine_PhotoMode.ExposureRow, 1);
		settings.Adjust(Engine_PhotoMode.ExposureRow, -1);
		AssertThat(settings[Engine_PhotoMode.ExposureRow] == 0f).IsTrue();
		for (int i = 0; i < 30; i++)
			settings.Adjust(Engine_PhotoMode.ExposureRow, 1);
		AssertThat(settings[Engine_PhotoMode.ExposureRow] == 3f).IsTrue();

		// The field of view starts at the camera's own angle, off any step's grid, and keeps it.
		settings.Reset(70);
		settings.Adjust(Engine_PhotoMode.FovRow, 1);
		AssertThat(settings[Engine_PhotoMode.FovRow] == 72f).IsTrue();
		settings.Adjust(Engine_PhotoMode.SpeedRow, 1);
		AssertThat(settings[Engine_PhotoMode.SpeedRow] == 3.25f).IsTrue();
	}

	[TestCase]
	public void TheGuidesCycleBothWays()
	{
		var settings = new Engine_PhotoMode();
		AssertThat(settings.Guide).IsEqual(0);
		settings.Adjust(Engine_PhotoMode.GuidesRow, -1);
		AssertThat(settings.Guide).IsEqual(Engine_PhotoMode.Guides.Length - 1);
		AssertThat(settings.ThirdsShown && settings.LetterboxShown).IsTrue();
		settings.Adjust(Engine_PhotoMode.GuidesRow, 1);
		AssertThat(settings.Guide).IsEqual(0);
		settings.Adjust(Engine_PhotoMode.GuidesRow, 1);
		AssertThat(settings.ThirdsShown).IsTrue();
		AssertThat(settings.LetterboxShown).IsFalse();

		// Every row has a name to show.
		AssertThat(Engine_PhotoMode.Settings.Length).IsEqual(Engine_PhotoMode.CameraRow + 1);
	}

	[TestCase]
	public void TheOrbitCameraTurnsAboutTheHeroAndLooksAtIt()
	{
		var pivot = new Godot.Vector3(10, 2, -5);
		var from = new Godot.Vector3(13, 4, -1);
		(float yaw, float pitch) = Engine_FreeCamera.AnglesFacing(from, pivot);
		float distance = from.DistanceTo(pivot);

		// No input: the camera stays where it was, looking at the pivot.
		Godot.Transform3D still = Engine_FreeCamera.Orbit(pivot, ref yaw, ref pitch, ref distance,
			Godot.Vector2.Zero, Godot.Vector2.Zero, 0, 0.016f, 3);
		AssertThat(still.Origin.DistanceTo(from)).IsLess(1e-3f);
		AssertThat((-still.Basis.Z).Dot((pivot - from).Normalized())).IsGreater(0.9999f);

		// Turning keeps the distance and the gaze; zooming changes only the distance, within limits.
		Godot.Transform3D turned = Engine_FreeCamera.Orbit(pivot, ref yaw, ref pitch, ref distance,
			new Godot.Vector2(1, 0.5f), Godot.Vector2.Zero, 0, 0.05f, 3);
		AssertThat(Math.Abs(turned.Origin.DistanceTo(pivot) - from.DistanceTo(pivot))).IsLess(1e-3f);
		AssertThat((-turned.Basis.Z).Dot((pivot - turned.Origin).Normalized())).IsGreater(0.9999f);
		for (int i = 0; i < 1000; i++)
			Engine_FreeCamera.Orbit(pivot, ref yaw, ref pitch, ref distance, Godot.Vector2.Zero, Godot.Vector2.Zero, -1, 0.05f, 20);
		AssertThat(distance).IsEqual(Engine_FreeCamera.MinOrbit);

		var settings = new Engine_PhotoMode();
		AssertThat(settings.Orbit).IsFalse();
		settings.Adjust(Engine_PhotoMode.CameraRow, 1);
		AssertThat(settings.Orbit).IsTrue();
		settings.Adjust(Engine_PhotoMode.CameraRow, 1);
		AssertThat(settings.Orbit).IsFalse();
	}

	[TestCase]
	public void TheGalleryListsThisTitlesPhotosNewestFirst()
	{
		string folder = Path.Combine(Refii.Tests.TestTemp.Root, "refii-photo-gallery-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(folder);
		try
		{
			string older = Engine_PhotoMode.PhotoName("Fable2", new DateTime(2026, 3, 1, 9, 0, 0), "aaaaaa");
			string newer = Engine_PhotoMode.PhotoName("Fable2", new DateTime(2026, 11, 20, 18, 30, 5), "bbbbbb");
			string other = Engine_PhotoMode.PhotoName("Fable3", new DateTime(2026, 12, 1, 0, 0, 0), "cccccc");
			foreach (string name in new[] { older, newer, other, "Fable2_notes.txt", "holiday.png" })
				File.WriteAllBytes(Path.Combine(folder, name), new byte[] { 1 });
			// The file times disagree with the names: the name's own time wins.
			File.SetLastWriteTimeUtc(Path.Combine(folder, older), DateTime.UtcNow);
			File.SetLastWriteTimeUtc(Path.Combine(folder, newer), DateTime.UtcNow.AddDays(-30));

			IReadOnlyList<string> gallery = Engine_PhotoMode.Gallery(folder, "Fable2");
			AssertThat(gallery.Select(Path.GetFileName).ToArray()).IsEqual(new[] { newer, older });
			AssertThat(Engine_PhotoMode.Gallery(folder, "Fable3").Count).IsEqual(1);
			AssertThat(Engine_PhotoMode.Gallery(Path.Combine(folder, "missing"), "Fable2").Count).IsEqual(0);
			AssertThat(newer).StartsWith("Fable2_2026-11-20_18-30-05-000_");
		}
		finally
		{
			Directory.Delete(folder, true);
		}
	}
}
