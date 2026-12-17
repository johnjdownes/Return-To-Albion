namespace Refii.Tests.Ui;

using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Ui;

/// <summary>
/// The front-end menu view's still rows on the keyboard and mouse (Fable 2 PC): the effective-mode
/// rule and the span the scroll bar takes in each layout. Pure rules; no Godot object is built.
/// </summary>
[TestSuite]
public class StillRowsOnKeyboardMouseTests
{
	[TestCase]
	public void AViewOffsetBecomesACanvasOffsetByTheRowsScaleAndIsUnchangedAtOne()
	{
		AssertThat(Engine_FrontEndMenuView.CanvasOffset(58f, 1f)).IsEqual(58f);
		AssertThat(Engine_FrontEndMenuView.CanvasOffset(-100f, 0.5f)).IsEqual(-50f);
		AssertThat(Engine_FrontEndMenuView.CanvasOffset(0f, 0.8f)).IsEqual(0f);
	}

	[TestCase]
	public void StillRowsAlwaysStandStill()
	{
		AssertThat(Engine_FrontEndMenuView.StillLayoutFor(true, false, false)).IsTrue();
		AssertThat(Engine_FrontEndMenuView.StillLayoutFor(true, false, true)).IsTrue();
	}

	[TestCase]
	public void TheKeyboardAndMouseOptInStandsStillOnKeycapsOnly()
	{
		AssertThat(Engine_FrontEndMenuView.StillLayoutFor(false, true, true)).IsTrue();
		AssertThat(Engine_FrontEndMenuView.StillLayoutFor(false, true, false)).IsFalse();
		AssertThat(Engine_FrontEndMenuView.StillLayoutFor(false, false, true)).IsFalse();
	}

	[TestCase]
	public void TheCarouselBarSpansTheDrawnSlotsLessFadedEnds()
	{
		AssertThat(Engine_FrontEndMenuView.BarSlots(false, false, false, 12, 2, 10)).IsEqual((2, 11));
		AssertThat(Engine_FrontEndMenuView.BarSlots(false, true, true, 12, 2, 10)).IsEqual((3, 10));
	}

	[TestCase]
	public void TheStillBarSpansTheWindowsOwnSlots()
	{
		AssertThat(Engine_FrontEndMenuView.BarSlots(true, true, true, 12, 2, 10)).IsEqual((2, 11));
		AssertThat(Engine_FrontEndMenuView.BarSlots(true, false, false, 12, 3, 6)).IsEqual((3, 8));
		AssertThat(Engine_FrontEndMenuView.BarSlots(true, false, false, 12, 10, 9)).IsEqual((10, 12));
	}

	[TestCase]
	public void TheCursorMarksTheRowInTheStillLayoutOnEveryDevice()
	{
		AssertThat(Engine_FrontEndMenuView.CursorDrawnOn(false || true, keycaps: true)).IsTrue();
		AssertThat(Engine_FrontEndMenuView.CursorDrawnOn(false, keycaps: true)).IsFalse();
		AssertThat(Engine_FrontEndMenuView.CursorDrawnOn(false, keycaps: false)).IsTrue();
	}

	[TestCase]
	public void AnOptInStillLabelKeepsTheSlotStylesWidth()
	{
		AssertThat(Engine_FrontEndMenuView.StillLabelFit(false, 305f, -300f, 1f, null)).IsEqual(305f);
		AssertThat(Engine_FrontEndMenuView.StillLabelFit(true, 305f, -300f, 1f, null)).IsEqual(600f);
	}

	[TestCase]
	public void TheStillPitchIsEvenAndTheStatedOneWins()
	{
		AssertThat(Engine_FrontEndMenuView.PitchBetween(200f, 140f)).IsEqual(60f);
		AssertThat(Engine_FrontEndMenuView.PitchFor(null, false, 60f).HasValue).IsFalse();
		AssertThat(Engine_FrontEndMenuView.PitchFor(null, true, 60f)!.Value).IsEqual(60f);
		AssertThat(Engine_FrontEndMenuView.PitchFor(30f, true, 60f)!.Value).IsEqual(30f);
	}

	[TestCase]
	public void AFadedEndSlotIsLeftOutOfABandlessStillWindow()
	{
		AssertThat(Engine_FrontEndMenuView.StillSlotsNoBand(false, false, 12)).IsEqual((2, 10));
		AssertThat(Engine_FrontEndMenuView.StillSlotsNoBand(true, false, 12)).IsEqual((3, 9));
		AssertThat(Engine_FrontEndMenuView.StillSlotsNoBand(true, true, 12)).IsEqual((3, 8));
	}

	[TestCase]
	public void AOneSlotStillWindowHasNoBar()
	{
		AssertThat(Engine_FrontEndMenuView.BarHasTrack(true, 1)).IsFalse();
		AssertThat(Engine_FrontEndMenuView.BarHasTrack(true, 2)).IsTrue();
		AssertThat(Engine_FrontEndMenuView.BarHasTrack(false, 1)).IsTrue();
	}
}
