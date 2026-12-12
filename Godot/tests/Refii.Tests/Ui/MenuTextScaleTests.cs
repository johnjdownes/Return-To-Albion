namespace Refii.Tests.Ui;

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using Refii.Core;
using Refii.Ui;
using static GdUnit4.Assertions;

/// <summary>
/// THE MENU TEXT SIZE (`menu_text_scale`): the setting's range, which screens take it, and that the
/// factor reaches the measured block, so a smaller size is narrower, wraps to fewer lines and stacks
/// them at the smaller height, and 100 is the authored layout unchanged.
/// </summary>
[TestSuite]
public class MenuTextScaleTests
{
	[TestCase]
	public void TheSettingIsReadAndHeldToItsRange()
	{
		AssertThat(Settings(null).MenuTextScale).IsEqual(1f);
		AssertThat(Engine_Accessibility.Settings.Default.MenuTextScale).IsEqual(1f);
		AssertThat(Settings("80").MenuTextScale).IsEqualApprox(0.8f, 1e-6f);
		AssertThat(Settings("125").MenuTextScale).IsEqualApprox(1.25f, 1e-6f);
		AssertThat(Settings("500").MenuTextScale).IsEqualApprox(Engine_Accessibility.MaxMenuTextScale / 100f, 1e-6f);
		AssertThat(Settings("10").MenuTextScale).IsEqualApprox(Engine_Accessibility.MinMenuTextScale / 100f, 1e-6f);
		AssertThat(Settings("junk").MenuTextScale).IsEqual(1f);
		AssertThat(Engine_Accessibility.Keys).Contains(Engine_Accessibility.MenuTextScaleKey);
	}

	[TestCase]
	public void OnlyTheInGameMenusTakeTheFactor()
	{
		foreach (string kept in new[] { "hud", "HUD", "hud_x", "loadingfoo", "creditsscreen", "frontendmainmenu", "frontend_anything", "menucycler" })
		{
			AssertThat(Engine_UiMenuText.AppliesTo(kept)).IsFalse();
			AssertThat(Engine_UiMenuText.For(kept, 0.8f)).IsEqual(1f);
		}

		AssertThat(Engine_UiMenuText.AppliesTo("pausemainmenu")).IsTrue();
		AssertThat(Engine_UiMenuText.For("pausemainmenu", 0.8f)).IsEqual(0.8f);
		AssertThat(Engine_UiMenuText.For("worldmap", 1.25f)).IsEqual(1.25f);
	}

	[TestCase]
	public void TheReleaseTakesTheMenuNamesAndLeavesTheRestCached()
	{
		string[] released = Engine_UiMenuText.MenuNames(
			new[] { "hud", "frontendmainmenu", "menucycler", "pausemainmenu", "worldmap", "loadingscreen" });
		AssertThat(released).ContainsExactly("pausemainmenu", "worldmap");
	}

	[TestCase]
	public void TheFactorReachesTheMeasuredWidthLinesAndHeight()
	{
		Engine_BitmapFont font = Font();
		var text = new UiText { Display = "aaaa aaaa aaaa aaaa aaaa", Size = 18, WrapMode = 1, BoxWidth = 120f };
		var contract = Engine_UiTextContract.Fable2;

		var authored = Engine_UiTextMesh.Measure(text, font, 1f, contract);
		var same = Engine_UiTextMesh.Measure(text, font, 1f * 1f, contract);
		var smaller = Engine_UiTextMesh.Measure(text, font, 0.6f, contract);
		var larger = Engine_UiTextMesh.Measure(text, font, 1.5f, contract);

		AssertThat(same).IsEqual(authored);
		AssertThat(smaller.Lines).IsLess(authored.Lines);
		AssertThat(larger.Lines).IsGreater(authored.Lines);
		AssertThat(smaller.Height / smaller.Lines).IsEqualApprox(authored.Height / authored.Lines * 0.6f, 1e-3f);
		AssertThat(smaller.Width).IsLessEqual(120f);
		AssertThat(larger.Width).IsLessEqual(120f);

		var one = new UiText { Display = "aaaa", Size = 18, WrapMode = 0 };
		AssertThat(Engine_UiTextMesh.Measure(one, font, 0.6f, contract).Width)
			.IsEqualApprox(Engine_UiTextMesh.Measure(one, font, 1f, contract).Width * 0.6f, 1e-3f);
	}

	[TestCase, RequireGodotRuntime]
	public void TheThemeMeasuresAtTheFactorAndAtOneIsUnchanged()
	{
		var library = new Engine_UiFontLibrary();
		var image = Image.CreateEmpty(8, 8, false, Image.Format.Rgba8);
		library.Adopt(UiFontBucket.Normal, new UiFont(Font(), ImageTexture.CreateFromImage(image)));
		var theme = new Engine_UiTheme { Fonts = library };
		string text = "aaaa aaaa aaaa aaaa aaaa";

		var authored = theme.Measure(text, 18, 120f, 1);
		theme.TextScale = 1f;
		AssertThat(theme.Measure(text, 18, 120f, 1)).IsEqual(authored);

		theme.TextScale = 0.6f;
		var smaller = theme.Measure(text, 18, 120f, 1);
		AssertThat(smaller.Lines).IsLess(authored.Lines);
		AssertThat(smaller.Height).IsLess(authored.Height);

		var single = theme.Measure("aaaa", 18, 0f, 0);
		theme.TextScale = 1f;
		AssertThat(single.Width).IsLess(theme.Measure("aaaa", 18, 0f, 0).Width);
	}

	private static Engine_Accessibility.Settings Settings(string? value) =>
		Engine_Accessibility.From(value is null
			? new Dictionary<string, string>()
			: new Dictionary<string, string> { [Engine_Accessibility.MenuTextScaleKey] = value });

	/// <summary>A .bft whose every character draws the same glyph (the fallback): 10 wide, a 27 line height.</summary>
	private static Engine_BitmapFont Font()
	{
		const int width = 16, height = 16, lineHeight = 27, drawWidth = 10;
		var d = new byte[25 + 22 * 127 + 4 + 2 + 88 + width * height / 2];
		int p = 0;
		void U32(uint v) { BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(p, 4), v); p += 4; }
		void F32(float v) { BinaryPrimitives.WriteSingleBigEndian(d.AsSpan(p, 4), v); p += 4; }
		void I16(short v) { BinaryPrimitives.WriteInt16BigEndian(d.AsSpan(p, 2), v); p += 2; }

		U32(1); U32(lineHeight); U32(400); p += 1; U32(lineHeight - 1); U32(10); U32(127);
		for (int i = 0; i < 127; i++)
		{
			F32(0f); F32(0f); F32(0.5f); F32(0.5f); I16(1); I16(drawWidth - 1); I16(drawWidth);
		}

		U32(1); I16(0);
		BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(p, 4), 0xFFFFFFFEu);
		BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(p + 0x10, 4), width);
		BinaryPrimitives.WriteUInt32BigEndian(d.AsSpan(p + 0x14, 4), height);
		return Engine_BitmapFont.Parse(d);
	}
}
