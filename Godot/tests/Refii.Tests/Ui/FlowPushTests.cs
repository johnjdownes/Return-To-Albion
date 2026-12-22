namespace Refii.Tests.Ui;

using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Titles.Fable2;
using Refii.Ui;

/// <summary>A block authored under a text is pushed down only when the text reaches it (the spell page's stats). Pure.</summary>
[TestSuite]
public class FlowPushTests
{
	[TestCase]
	public void ABlockStandsWhereAuthoredUntilTheTextReachesIt()
	{
		// Y up: the block's top at 0, the text ending well above it.
		AssertThat(Engine_UiOwnedBook.FlowPush(40f, 0f, 8f, 1f)).IsEqual(0f);
		AssertThat(Engine_UiOwnedBook.FlowPush(8f, 0f, 8f, 1f)).IsEqual(0f);

		// Ending below it: the block goes to the gap under the text, in the parent's units.
		AssertThat(Engine_UiOwnedBook.FlowPush(-20f, 0f, 8f, 1f)).IsEqual(-28f);
		AssertThat(Engine_UiOwnedBook.FlowPush(-20f, 0f, 8f, 2f)).IsEqual(-14f);
		AssertThat(Engine_UiOwnedBook.FlowPush(-20f, 0f, 8f, 0f)).IsEqual(0f);
	}

	[TestCase]
	public void TheSpellPageHangsItsStatsUnderTheDescription()
	{
		// Screen 14 is the abilities screen.
		Engine_UiScreenTemplate abilities = Fable2UiTemplates.AuthoredDefaults().Screens[14];
		AssertThat(abilities.FlowDownOnly).IsTrue();
		AssertThat(abilities.FlowMeasured).EndsWith(".Text.Description");
		AssertThat(abilities.FlowMoved.Count).IsEqual(1);
		AssertThat(abilities.FlowMoved[0]).IsEqual(abilities.FlowBase);
	}
}
