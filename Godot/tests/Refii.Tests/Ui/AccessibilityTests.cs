namespace Refii.Tests.Ui;

using System;
using System.Collections.Generic;
using System.IO;
using GdUnit4;
using Godot;
using Refii.Core;
using Refii.Ui;
using static GdUnit4.Assertions;
using static Refii.Core.Engine_Accessibility;

/// <summary>
/// ACCESSIBILITY (9B-2a S-8, AAA-33, AAA-17): the settings as read, the HUD's safe zone, the
/// colour-blind correction (identity when off; colours a deficiency confuses pushed apart), and the
/// subtitle sizes and backgrounds. Pure.
/// </summary>
[TestSuite]
public class AccessibilityTests
{
	[TestCase]
	public void TheSettingsAreReadAndHeldToTheirRanges()
	{
		AssertThat(From(new Dictionary<string, string>())).IsEqual(Settings.Default);

		Settings read = From(new Dictionary<string, string>
		{
			[HudScaleKey] = "300",
			[HudSafeZoneKey] = "50",
			[ColorblindModeKey] = "Deuteranopia",
			[ColorblindStrengthKey] = "60",
			[ReduceFlashesKey] = "true",
			[HoldToggleLockOnKey] = "true",
			[HoldToggleWheelsKey] = "true",
			[SubtitleSizeKey] = "larger",
			[SubtitleBackdropKey] = "solid",
		});
		AssertThat(read.HudScale).IsEqualApprox(MaxHudScale / 100f, 1e-6f);
		AssertThat(read.SafeZone).IsEqualApprox(MinSafeZone / 100f, 1e-6f);
		AssertThat(read.ColorblindMode).IsEqual(Colorblind.Deuteranopia);
		AssertThat(read.ColorblindStrength).IsEqualApprox(0.6f, 1e-6f);
		AssertThat(read.ReduceFlashes).IsTrue();
		AssertThat(read.Toggles).IsEqual(Toggle.LockOn | Toggle.Wheels);
		AssertThat(read.Subtitles).IsEqual(SubtitleSize.Larger);
		AssertThat(read.Backdrop).IsEqual(SubtitleBackdrop.Solid);

		// An unknown word reads as the default rather than failing.
		Settings odd = From(new Dictionary<string, string> { [ColorblindModeKey] = "sepia", [SubtitleBackdropKey] = "?" });
		AssertThat(odd.ColorblindMode).IsEqual(Colorblind.Off);
		AssertThat(odd.Backdrop).IsEqual(SubtitleBackdrop.Light);
	}

	[TestCase]
	public void TheSafeZonePullsAnchorsTowardTheCentre()
	{
		AssertThat(SafeAnchor(0f, 1f)).IsEqual(0f);
		AssertThat(SafeAnchor(1f, 1f)).IsEqual(1f);
		AssertThat(SafeAnchor(0f, 0.9f)).IsEqualApprox(0.05f, 1e-6f);
		AssertThat(SafeAnchor(1f, 0.9f)).IsEqualApprox(0.95f, 1e-6f);
		AssertThat(SafeAnchor(0.5f, 0.8f)).IsEqual(0.5f);
		AssertThat(SafeAnchor(0f, 0f)).IsEqualApprox(0.25f, 1e-6f);
	}

	[TestCase]
	public void TheSubtitleAndCornerBlocksKeepInsideTheSafeZone()
	{
		var view = new Vector2(1920f, 1080f);
		var size = new Vector2(300f, 56f);
		Vector2 whole = Engine_HudTextBlock.Place(Engine_HudTextBlock.Subtitle, view, size, 1f);
		Vector2 inset = Engine_HudTextBlock.Place(Engine_HudTextBlock.Subtitle, view, size, 0.9f);
		AssertThat(inset.X).IsEqual(whole.X);
		AssertThat(inset.Y - whole.Y).IsEqualApprox(0.05f * view.Y, 1e-3f);

		Vector2 corner = Engine_HudTextBlock.Place(Engine_HudTextBlock.Corner, view, size, 1f);
		Vector2 cornerInset = Engine_HudTextBlock.Place(Engine_HudTextBlock.Corner, view, size, 0.9f);
		AssertThat(corner.X - cornerInset.X).IsEqualApprox(0.05f * view.X, 1e-3f);
	}

	[TestCase]
	public void OffOrNoStrengthLeavesEveryColourAlone()
	{
		AssertThat(ColorblindMatrix(Colorblind.Off, 1f)).IsEqual(Basis.Identity);
		AssertThat(ColorblindMatrix(Colorblind.Protanopia, 0f)).IsEqual(Basis.Identity);
		AssertThat(ColorblindMatrix(Colorblind.Tritanopia, float.NaN)).IsEqual(Basis.Identity);
		AssertThat(ColorblindMatrix(Colorblind.Deuteranopia, 1f).IsEqualApprox(Basis.Identity)).IsFalse();
	}

	[TestCase]
	public void TheCorrectionPushesConfusedColoursApart()
	{
		var cases = new (Colorblind Mode, Vector3 A, Vector3 B)[]
		{
			(Colorblind.Protanopia, new(0.6f, 0.2f, 0.1f), new(0.2f, 0.3f, 0.1f)),
			(Colorblind.Deuteranopia, new(0.6f, 0.2f, 0.1f), new(0.2f, 0.3f, 0.1f)),
			(Colorblind.Tritanopia, new(0.1f, 0.3f, 0.6f), new(0.1f, 0.4f, 0.2f)),
		};
		foreach ((Colorblind mode, Vector3 a, Vector3 b) in cases)
		{
			float before = Simulate(mode, a).DistanceTo(Simulate(mode, b));
			Basis full = ColorblindMatrix(mode, 1f);
			float after = Simulate(mode, Correct(full, a)).DistanceTo(Simulate(mode, Correct(full, b)));
			AssertThat(after > before * 3f).OverrideFailureMessage($"{mode}: {before} -> {after}").IsTrue();

			// Half strength lands between.
			Basis half = ColorblindMatrix(mode, 0.5f);
			float between = Simulate(mode, Correct(half, a)).DistanceTo(Simulate(mode, Correct(half, b)));
			AssertThat(between > before && between < after).OverrideFailureMessage($"{mode} half: {between}").IsTrue();
		}

		// A grey stays grey: the correction only moves what a deficiency loses.
		Vector3 grey = new(0.4f, 0.4f, 0.4f);
		AssertThat(Correct(ColorblindMatrix(Colorblind.Deuteranopia, 1f), grey).DistanceTo(grey) < 0.02f).IsTrue();
	}

	[TestCase]
	public void TheTritanCorrectionSeparatesHudColoursForATritanViewer()
	{
		Vector3 blue = Linear(0.25f, 0.45f, 0.95f);
		Vector3 green = Linear(0.25f, 0.70f, 0.25f);
		Vector3 yellow = Linear(0.95f, 0.80f, 0.15f);
		float lightness = (0.2126f * yellow.X) + (0.7152f * yellow.Y) + (0.0722f * yellow.Z);
		Vector3 grey = new(lightness, lightness, lightness);
		float blueLightness = (0.2126f * blue.X) + (0.7152f * blue.Y) + (0.0722f * blue.Z);
		Vector3 blueGrey = new(blueLightness, blueLightness, blueLightness);
		Basis matrix = ColorblindMatrix(Colorblind.Tritanopia, 1f);

		Vector3 Seen(Vector3 c) => Lab(Clip(Simulate(Colorblind.Tritanopia, c)));
		Vector3 Shown(Vector3 c) => Clip(Correct(matrix, c));
		foreach ((string pair, Vector3 a, Vector3 b) in new[] { ("blue/green", blue, green), ("yellow/grey", yellow, grey), ("blue/grey", blue, blueGrey) })
		{
			float before = Seen(a).DistanceTo(Seen(b));
			float after = Seen(Shown(a)).DistanceTo(Seen(Shown(b)));
			AssertThat(after > before).OverrideFailureMessage($"{pair}: {before} -> {after}").IsTrue();
		}

		foreach (float level in new[] { 0.05f, 0.2f, 0.5f, 0.9f })
		{
			Vector3 lab = Lab(Shown(new Vector3(level, level, level)));
			AssertThat(new Vector2(lab.Y, lab.Z).Length() < 2f).OverrideFailureMessage($"grey {level}: {lab}").IsTrue();
		}
	}

	[TestCase]
	public void TheCorrectionNeverPushesAChannelPastPaperWhiteOrItsSource()
	{
		Basis matrix = ColorblindMatrix(Colorblind.Tritanopia, 1f);
		AssertThat(Correct(matrix, new Vector3(1f, 1f, 0f)).X).IsEqual(1f);
		var highlight = new Vector3(3f, 3f, 0f);
		AssertThat(Correct(matrix, highlight).X).IsLessEqual(3f);

		string shader = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src/Engine/ui/colorblind_filter.gdshader"));
		AssertThat(shader.Contains("corrected = min(corrected, max(c, vec3(1.0)));", StringComparison.Ordinal)).IsTrue();
	}

	private static Vector3 Clip(Vector3 c) => c.Clamp(Vector3.Zero, Vector3.One);

	private static Vector3 Linear(float r, float g, float b)
	{
		static float Channel(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
		return new Vector3(Channel(r), Channel(g), Channel(b));
	}

	/// <summary>CIELAB (L, a, b) of a linear sRGB colour, D65 white.</summary>
	private static Vector3 Lab(Vector3 c)
	{
		static float F(float t) => t > 0.008856f ? MathF.Cbrt(t) : (7.787f * t) + (16f / 116f);
		float x = F(((0.4124f * c.X) + (0.3576f * c.Y) + (0.1805f * c.Z)) / 0.95047f);
		float y = F((0.2126f * c.X) + (0.7152f * c.Y) + (0.0722f * c.Z));
		float z = F(((0.0193f * c.X) + (0.1192f * c.Y) + (0.9505f * c.Z)) / 1.08883f);
		return new Vector3((116f * y) - 16f, 500f * (x - y), 200f * (y - z));
	}

	[TestCase]
	public void SubtitleSizesAndBackgroundsAreOrdered()
	{
		AssertThat(SubtitleScale(SubtitleSize.Small) < SubtitleScale(SubtitleSize.Default)).IsTrue();
		AssertThat(SubtitleScale(SubtitleSize.Default)).IsEqual(1f);
		AssertThat(SubtitleScale(SubtitleSize.Large) < SubtitleScale(SubtitleSize.Larger)).IsTrue();
		AssertThat(BackdropFill(SubtitleBackdrop.Off)).IsNull();
		AssertThat(BackdropFill(SubtitleBackdrop.Light)!.Value.A < BackdropFill(SubtitleBackdrop.Solid)!.Value.A).IsTrue();
	}

	[TestCase]
	public void FewerFlashesDimsLightningAndStopsTheDrunkWarp()
	{
		try
		{
			Override(Settings.Default);
			AssertThat(FlashScale).IsEqual(1f);
			AssertThat(DrunkWarp).IsTrue();
			Override(Settings.Default with { ReduceFlashes = true });
			AssertThat(FlashScale).IsEqual(ReducedFlash);
			AssertThat(DrunkWarp).IsFalse();
		}
		finally
		{
			Override(null);
		}
	}
}
