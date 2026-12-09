namespace Refii.Tests.Ui;

using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Ui;

/// <summary>
/// "Keep these changes?" (9B-1a S-4): 15 seconds to keep a change of the window's shape or HDR,
/// reverted on B or when the time runs out; once decided it stays decided.
/// </summary>
[TestSuite]
public class EngineKeepChangesTests
{
	private static readonly Dictionary<string, string> Before = new() { ["fullscreen"] = "false", ["borderless"] = "false" };

	[TestCase]
	public void TheTimeRunsOutAndReverts()
	{
		var keep = new Engine_KeepChanges(Before);
		AssertThat(keep.Remaining).IsEqual(Engine_KeepChanges.Seconds);
		AssertThat(keep.SecondsLeft).IsEqual(15);
		AssertThat(keep.Tick(14.2)).IsFalse();
		AssertThat(keep.SecondsLeft).IsEqual(1);
		AssertThat(keep.State).IsEqual(Engine_KeepChanges.Outcome.Waiting);
		AssertThat(keep.Tick(1.0)).IsTrue();
		AssertThat(keep.State).IsEqual(Engine_KeepChanges.Outcome.Reverted);
		AssertThat(keep.Tick(1.0)).IsFalse();
		AssertThat(keep.Before["fullscreen"]).IsEqual("false");
	}

	[TestCase]
	public void KeepAndRevertDecideOnce()
	{
		var keep = new Engine_KeepChanges(Before);
		AssertThat(keep.Keep()).IsTrue();
		AssertThat(keep.State).IsEqual(Engine_KeepChanges.Outcome.Kept);
		AssertThat(keep.Revert()).IsFalse();
		AssertThat(keep.Tick(100.0)).IsFalse();
		AssertThat(keep.State).IsEqual(Engine_KeepChanges.Outcome.Kept);

		var revert = new Engine_KeepChanges(Before);
		AssertThat(revert.Revert()).IsTrue();
		AssertThat(revert.Keep()).IsFalse();
		AssertThat(revert.State).IsEqual(Engine_KeepChanges.Outcome.Reverted);
	}

	[TestCase]
	public void ABadDeltaIsNoTime()
	{
		var keep = new Engine_KeepChanges(Before, 2.0);
		AssertThat(keep.Tick(double.NaN)).IsFalse();
		AssertThat(keep.Tick(-5.0)).IsFalse();
		AssertThat(keep.Tick(double.PositiveInfinity)).IsFalse();
		AssertThat(keep.Remaining).IsEqual(2.0);
		AssertThat(keep.State).IsEqual(Engine_KeepChanges.Outcome.Waiting);
	}
}
