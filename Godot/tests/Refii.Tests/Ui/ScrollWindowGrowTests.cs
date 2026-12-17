using System.Collections.Generic;
using GdUnit4;
using Godot;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests.Ui;

/// <summary>
/// A scroll window grows down into free paper (the pure arithmetic and the band helper). Rects are
/// canvas space, Y up, so <c>Position.Y</c> is the bottom edge.
/// </summary>
[TestSuite]
public sealed class ScrollWindowGrowTests
{
	private const float Margin = 0.03f;

	// A window from y 200 (top) down to y 100 (bottom), x 0..100.
	private static readonly Rect2 Window = new(0f, 100f, 100f, 100f);

	// A visible canvas from y -400 up to y 400, x -500..500: height 800, margin 24.
	private static readonly Rect2 Canvas = new(-500f, -400f, 1000f, 800f);

	private static float Grow(IReadOnlyList<Rect2> others, Rect2? visible) =>
		Engine_UiOwnedBook.WindowGrow(Window, others, visible, Margin);

	// Paper straddling the window's bottom edge (y 150 down to y -1000, past the canvas bottom).
	private static readonly Rect2 DeepPaper = new(-20f, -1000f, 200f, 1150f);

	[TestCase]
	public void PaperRunningPastTheScreenGrowsToTheVisibleBottomLessTheMargin() =>
		AssertThat(Grow(new List<Rect2> { DeepPaper }, Canvas)).IsEqual(100f + 400f - 24f);

	[TestCase]
	public void AnObstacleBelowStopsTheWindowShortByTheMargin()
	{
		// Top edge at y 0.
		var obstacle = new Rect2(10f, -50f, 50f, 50f);
		AssertThat(Grow(new List<Rect2> { DeepPaper, obstacle }, Canvas)).IsEqual(100f - 24f);
	}

	[TestCase]
	public void AnObstacleOutsideTheWindowsXSpanIsIgnored()
	{
		var obstacle = new Rect2(300f, -50f, 50f, 50f);
		AssertThat(Grow(new List<Rect2> { DeepPaper, obstacle }, Canvas)).IsEqual(100f + 400f - 24f);
	}

	[TestCase]
	public void ThePapersBottomCapsTheWindow()
	{
		var paper = new Rect2(-20f, -100f, 200f, 400f);
		AssertThat(Grow(new List<Rect2> { paper }, Canvas)).IsEqual(100f + 100f - 24f);
	}

	[TestCase]
	public void PaperNarrowerThanTheMaskStillCapsIt()
	{
		var paper = new Rect2(40f, -100f, 30f, 400f);
		AssertThat(Grow(new List<Rect2> { paper }, Canvas)).IsEqual(100f + 100f - 24f);
	}

	[TestCase]
	public void AnImageBesideTheWindowThatStraddlesItsBottomStopsTheGrow()
	{
		var image = new Rect2(80f, 20f, 60f, 150f);
		AssertThat(Grow(new List<Rect2> { DeepPaper, image }, Canvas)).IsEqual(100f - 20f - 24f);
	}

	[TestCase]
	public void NoCapGivesNothing()
	{
		var obstacle = new Rect2(10f, -50f, 50f, 50f);
		AssertThat(Grow(new List<Rect2> { obstacle }, Canvas)).IsEqual(0f);
		AssertThat(Grow(new List<Rect2>(), Canvas)).IsEqual(0f);
	}

	[TestCase]
	public void AFloorAboveTheWindowsBottomGivesNothing()
	{
		var canvas = new Rect2(-500f, 150f, 1000f, 800f);
		AssertThat(Grow(new List<Rect2> { DeepPaper }, canvas)).IsEqual(0f);
	}

	[TestCase]
	public void ANullVisibleCanvasUsesTheWindowsHeightForTheMargin()
	{
		var paper = new Rect2(-20f, -100f, 200f, 400f);
		// Margin 3% of the window's 100 units.
		AssertThat(Grow(new List<Rect2> { paper }, null)).IsEqual(100f + 100f - 3f);
	}

	[TestCase]
	public void NothingKnownGivesNothing() =>
		AssertThat(Grow(new List<Rect2>(), null)).IsEqual(0f);

	[TestCase]
	public void GrowDownLowersTheBottomAndKeepsTheTop()
	{
		Rect2 grown = Engine_UiCloneBinding.GrowDown(Window, 40f);
		AssertThat(grown.Position.Y).IsEqual(60f);
		AssertThat(grown.Position.Y + grown.Size.Y).IsEqual(200f);
		AssertThat(grown.Size.X).IsEqual(100f);
	}

	[TestCase]
	public void GrowDownNeverShrinksTheWindow() =>
		AssertThat(Engine_UiCloneBinding.GrowDown(Window, -5f)).IsEqual(Window);

	/// <summary>The limit names what set the floor, so the log can say what stops a window growing.</summary>
	[TestCase]
	public void TheLimitNamesTheBoxTheCanvasOrNoPaper()
	{
		var obstacle = new Rect2(10f, -50f, 50f, 50f);
		Engine_UiOwnedBook.WindowGrow(Window, new List<Rect2> { DeepPaper, obstacle }, Canvas, Margin, out int byObstacle);
		AssertThat(byObstacle).IsEqual(1);

		Engine_UiOwnedBook.WindowGrow(Window, new List<Rect2> { DeepPaper }, Canvas, Margin, out int byCanvas);
		AssertThat(byCanvas).IsEqual(Engine_UiOwnedBook.WindowGrowCanvas);

		var paper = new Rect2(-20f, -100f, 200f, 400f);
		Engine_UiOwnedBook.WindowGrow(Window, new List<Rect2> { paper }, Canvas, Margin, out int byPaper);
		AssertThat(byPaper).IsEqual(0);

		AssertThat(Engine_UiOwnedBook.WindowGrow(Window, new List<Rect2> { obstacle }, Canvas, Margin, out int none)).IsEqual(0f);
		AssertThat(none).IsEqual(Engine_UiOwnedBook.WindowGrowNoPaper);
	}
}
