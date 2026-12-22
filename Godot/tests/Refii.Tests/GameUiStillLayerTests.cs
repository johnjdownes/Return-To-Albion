namespace Refii.Tests;

using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Titles.Fable2;

/// <summary>The UI layer is hidden for the loading still and shown again only by the code that hid it.</summary>
[TestSuite]
public class GameUiStillLayerTests
{
	[TestCase]
	public void TheLayerIsOnlyWrittenWhenAStillStartsOrEnds()
	{
		bool hidden = false;

		// No still: a layer someone else hid (Photo Mode, the screenshot key) is left alone.
		AssertThat(GameUi.UiLayerVisibilityFor(false, false, ref hidden) is null).IsTrue();
		AssertThat(hidden).IsFalse();

		AssertThat(GameUi.UiLayerVisibilityFor(true, true, ref hidden) == false).IsTrue();
		AssertThat(hidden).IsTrue();
		AssertThat(GameUi.UiLayerVisibilityFor(true, false, ref hidden) is null).IsTrue();

		AssertThat(GameUi.UiLayerVisibilityFor(false, false, ref hidden) == true).IsTrue();
		AssertThat(hidden).IsFalse();
	}

	[TestCase]
	public void ALayerAlreadyHiddenAsTheStillStartsIsNotClaimed()
	{
		bool hidden = false;

		AssertThat(GameUi.UiLayerVisibilityFor(true, false, ref hidden) is null).IsTrue();
		AssertThat(hidden).IsFalse();
		AssertThat(GameUi.UiLayerVisibilityFor(false, false, ref hidden) is null).IsTrue();
	}
}
