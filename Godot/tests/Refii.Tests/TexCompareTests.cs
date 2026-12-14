using GdUnit4;
using Refii.Game;
using Refii.Textures;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>
/// The "Compare Enhanced Textures" key: the pure decision of whether a press acts and which way it
/// goes, its keybinding and setting metadata, and its words in every culture.
/// </summary>
[TestSuite]
public sealed class TexCompareTests
{
	/// <summary>Every spelling the backend factory reads as off, plus "none", is no model.</summary>
	[TestCase]
	public void NoModelSpellingsAreNone()
	{
		foreach (string spelling in new[] { "", " ", "0", "off", "OFF", "false", "no", "none", " None ", null! })
		{
			AssertThat(Engine_TexCompare.ModelIsNone(spelling)).OverrideFailureMessage($"'{spelling}'").IsTrue();
		}

		foreach (string spelling in new[] { "resample", "realesrgan", "1" })
		{
			AssertThat(Engine_TexCompare.ModelIsNone(spelling)).OverrideFailureMessage($"'{spelling}'").IsFalse();
		}
	}

	/// <summary>The comparison needs the setting on, a real model, a backend, and no editor.</summary>
	[TestCase]
	public void AvailableOnlyWithEnhancementOnAndAModel()
	{
		AssertThat(Engine_TexCompare.IsAvailable(false, true, "realesrgan", true)).IsTrue();
		AssertThat(Engine_TexCompare.IsAvailable(true, true, "realesrgan", true)).IsFalse();
		AssertThat(Engine_TexCompare.IsAvailable(false, false, "realesrgan", true)).IsFalse();
		AssertThat(Engine_TexCompare.IsAvailable(false, true, "none", true)).IsFalse();
		AssertThat(Engine_TexCompare.IsAvailable(false, true, "realesrgan", false)).IsFalse();
	}

	/// <summary>Press once for the originals, again for the enhanced; unavailable never flips.</summary>
	[TestCase]
	public void TheToggleAlternatesAndNeverFlipsWhenUnavailable()
	{
		AssertThat(Engine_TexCompare.Next(true, true)).IsEqual(Engine_TexCompare.Outcome.ShowOriginals);
		AssertThat(Engine_TexCompare.Next(true, false)).IsEqual(Engine_TexCompare.Outcome.ShowEnhanced);
		AssertThat(Engine_TexCompare.Next(false, true)).IsEqual(Engine_TexCompare.Outcome.Unavailable);
		AssertThat(Engine_TexCompare.Next(false, false)).IsEqual(Engine_TexCompare.Outcome.Unavailable);

		bool enhanced = true;
		for (int press = 0; press < 6; ++press)
		{
			Engine_TexCompare.Outcome outcome = Engine_TexCompare.Next(true, enhanced);
			AssertThat(outcome).IsEqual(enhanced ? Engine_TexCompare.Outcome.ShowOriginals : Engine_TexCompare.Outcome.ShowEnhanced);
			enhanced = outcome == Engine_TexCompare.Outcome.ShowEnhanced;
		}
	}

	/// <summary>The action is in Fable 2's table, unbound by default, and its setting and row exist.</summary>
	[TestCase]
	[RequireGodotRuntime]
	public void TheKeyIsUnboundByDefaultAndListedAsASetting()
	{
		AssertThat(GameInput.TexCompareAction.Name).IsEqual("compare_enhanced_textures");
		AssertThat(GameInput.TexCompareAction.Defaults).IsEqual(string.Empty);
		AssertThat(GameInput.TexCompareAction.Press).IsEqual(GameInput.KeyPress.None);
		AssertThat(System.Array.Exists(GameInput.DefaultKeyActions, a => a.Name == "compare_enhanced_textures")).IsTrue();
		AssertThat(Refii.Launcher.Core.RuntimeCVarSet.TryGet("key_compare_enhanced_textures", out var key)).IsTrue();
		AssertThat(key!.DefaultValue).IsEqual(string.Empty);
		AssertThat(key.Description).Contains("Unbound by default").NotContains("Default: .");
		var shown = Refii.Launcher.Core.SettingMetadata.Classify(key);
		AssertThat(shown.Tab).IsEqual(Refii.Launcher.Core.SettingsTab.Keybindings);
		AssertThat(shown.Label).IsEqual("Compare Enhanced Textures");
	}

	/// <summary>A draining flip pumps at a larger budget than normal play, and play returns to the normal cap.</summary>
	[TestCase]
	public void TheFlipPumpsAtARaisedBudgetOnlyWhileDraining()
	{
		Refii.Textures.Engine_TexLibrary.PumpLimits normal = Refii.Textures.Engine_TexLibrary.LimitsFor(false);
		Refii.Textures.Engine_TexLibrary.PumpLimits flip = Refii.Textures.Engine_TexLibrary.LimitsFor(true);
		AssertThat(normal.MaxMilliseconds).IsEqual(1.5);
		AssertThat(normal.MinApplies).IsEqual(0);
		AssertThat(flip.MaxMilliseconds > normal.MaxMilliseconds).IsTrue();
		AssertThat(flip.ByteCap > normal.ByteCap).IsTrue();
		AssertThat(flip.MinApplies > 8).IsTrue();
	}

	/// <summary>Direct3D 12 blocks the comparison with its own outcome; other blockers stay plain "unavailable".</summary>
	[TestCase]
	public void Direct3D12NeedsVulkan()
	{
		AssertThat(Engine_TexCompare.IsAvailable(false, true, "realesrgan", true, d3d12: true)).IsFalse();
		bool blocked = Engine_TexCompare.BlockedByD3D12(false, true, "realesrgan", true, true);
		AssertThat(blocked).IsTrue();
		AssertThat(Engine_TexCompare.Next(false, true, blocked)).IsEqual(Engine_TexCompare.Outcome.NeedsVulkan);
		AssertThat(Engine_TexCompare.BlockedByD3D12(false, false, "realesrgan", true, true)).IsFalse();
		AssertThat(Engine_TexCompare.BlockedByD3D12(false, true, "none", true, true)).IsFalse();
		AssertThat(Engine_TexCompare.BlockedByD3D12(false, true, "realesrgan", true, false)).IsFalse();
	}

	/// <summary>A result of an older mode is dropped; an enhance finding enhancement off leaves the entry None.</summary>
	[TestCase]
	public void StaleAndSwitchedOffJobsLeaveTheEntryAlone()
	{
		Engine_TexLibrary.JobOutcome drop = Engine_TexLibrary.JobOutcome.Drop;
		// Enhance finishing after a revert started (stale), with or without an image.
		AssertThat(Engine_TexLibrary.Settle(true, true, true, false) == drop).IsTrue();
		AssertThat(Engine_TexLibrary.Settle(true, true, false, false) == drop).IsTrue();
		AssertThat(Engine_TexLibrary.Settle(true, false, true, true) == drop).IsTrue();
		// Current-mode enhance with nothing made while off: not declined.
		AssertThat(Engine_TexLibrary.Settle(false, true, false, false) == drop).IsTrue();
		AssertThat(Engine_TexLibrary.Settle(false, true, true, false) == drop).IsTrue();
		// Normal paths.
		AssertThat(Engine_TexLibrary.Settle(false, true, true, true) == Engine_TexLibrary.JobOutcome.Apply).IsTrue();
		AssertThat(Engine_TexLibrary.Settle(false, false, true, false) == Engine_TexLibrary.JobOutcome.Apply).IsTrue();
		AssertThat(Engine_TexLibrary.Settle(false, true, false, true) == Engine_TexLibrary.JobOutcome.Decline).IsTrue();
		AssertThat(Engine_TexLibrary.Settle(false, false, false, false) == drop).IsTrue();
	}

	/// <summary>A queued job coalesces only when it is the same kind under the current mode; otherwise the new request replaces it.</summary>
	[TestCase]
	public void CoalescingNeedsTheSameKindAndTheCurrentMode()
	{
		var enhance = Engine_TexLibrary.JobKind.Enhance;
		var revert = Engine_TexLibrary.JobKind.Revert;
		AssertThat(Engine_TexLibrary.ShouldCoalesce(3, enhance, enhance, 3)).IsTrue();
		AssertThat(Engine_TexLibrary.ShouldCoalesce(3, revert, enhance, 3)).IsFalse();
		// Toggled twice mid-flip: the first enhance (gen 1) and the revert (gen 2) are both stale for gen 3.
		AssertThat(Engine_TexLibrary.ShouldCoalesce(1, enhance, enhance, 3)).IsFalse();
		AssertThat(Engine_TexLibrary.ShouldCoalesce(2, revert, enhance, 3)).IsFalse();
		AssertThat(Engine_TexLibrary.IsCurrentGeneration(1, 3)).IsFalse();
		AssertThat(Engine_TexLibrary.IsCurrentGeneration(3, 3)).IsTrue();
		// And a stale enhance finishing under the new mode is dropped, whatever it made.
		AssertThat(Engine_TexLibrary.Settle(!Engine_TexLibrary.IsCurrentGeneration(1, 3), true, true, true)
			== Engine_TexLibrary.JobOutcome.Drop).IsTrue();
	}

	/// <summary>A flip back queues reverts only for enhanced, non-UI textures, and enhances only for untouched ones.</summary>
	[TestCase]
	public void OnlyWorldTexturesAreRevertedAndOnlyUntouchedOnesReEnhanced()
	{
		var enhanced = Engine_TexLibrary.EnhancementState.Enhanced;
		var none = Engine_TexLibrary.EnhancementState.None;
		var declined = Engine_TexLibrary.EnhancementState.Declined;
		AssertThat(Engine_TexLibrary.ShouldRevert(enhanced, TexSemantic.Albedo)).IsTrue();
		AssertThat(Engine_TexLibrary.ShouldRevert(enhanced, TexSemantic.Ui)).IsFalse();
		AssertThat(Engine_TexLibrary.ShouldRevert(none, TexSemantic.Albedo)).IsFalse();
		AssertThat(Engine_TexLibrary.ShouldRevert(declined, TexSemantic.Albedo)).IsFalse();
		AssertThat(Engine_TexLibrary.ShouldReEnhance(none)).IsTrue();
		AssertThat(Engine_TexLibrary.ShouldReEnhance(enhanced)).IsFalse();
		AssertThat(Engine_TexLibrary.ShouldReEnhance(declined)).IsFalse();
	}

	/// <summary>A tier that cannot enlarge any size queues nothing; one that can enlarge some still does.</summary>
	[TestCase]
	public void OnlyATierThatCanEnlargeSomethingQueuesEnhancement()
	{
		TexMemoryTier saved = Engine_TexSemantic.WorldTier;
		try
		{
			foreach (TexSemantic semantic in new[] { TexSemantic.Albedo, TexSemantic.Normal, TexSemantic.Orm, TexSemantic.Specular })
			{
				Engine_TexSemantic.WorldTier = TexMemoryTier.Full;
				AssertThat(Engine_TexLibrary.CanEnlargeAny(Engine_TexSemantic.For(semantic))).IsTrue();
				Engine_TexSemantic.WorldTier = TexMemoryTier.Tight;
				AssertThat(Engine_TexLibrary.CanEnlargeAny(Engine_TexSemantic.For(semantic))).IsTrue();
				Engine_TexSemantic.WorldTier = TexMemoryTier.Source;
				AssertThat(Engine_TexLibrary.CanEnlargeAny(Engine_TexSemantic.For(semantic))).IsFalse();
			}
		}
		finally
		{
			Engine_TexSemantic.WorldTier = saved;
		}
	}

	/// <summary>The cached-shortcut never marks Enhanced while enhancement is off; a skipped live revert stays Enhanced.</summary>
	[TestCase]
	public void TheCacheShortcutAndSkippedRevertsTellTheTruth()
	{
		AssertThat(Engine_TexLibrary.CacheShortcutAllowed(false, true, TexSemantic.Albedo)).IsFalse();
		AssertThat(Engine_TexLibrary.CacheShortcutAllowed(false, false, TexSemantic.Ui)).IsFalse();
		AssertThat(Engine_TexLibrary.CacheShortcutAllowed(true, true, TexSemantic.Albedo)).IsTrue();
		AssertThat(Engine_TexLibrary.CacheShortcutAllowed(true, false, TexSemantic.Ui)).IsTrue();
		AssertThat(Engine_TexLibrary.CacheShortcutAllowed(true, false, TexSemantic.Albedo)).IsFalse();

		var enhanced = Engine_TexLibrary.EnhancementState.Enhanced;
		var none = Engine_TexLibrary.EnhancementState.None;
		AssertThat(Engine_TexLibrary.StateAfterSkippedLive(Engine_TexLibrary.JobKind.Revert, enhanced) == enhanced).IsTrue();
		AssertThat(Engine_TexLibrary.StateAfterSkippedLive(Engine_TexLibrary.JobKind.Enhance, none) == enhanced).IsTrue();
	}

	/// <summary>The flip count never zeroes on a deadline, and an older flip's jobs cannot drain a newer flip's count.</summary>
	[TestCase]
	public void TheFlipCountOnlyFallsForTheLatestFlipsJobs()
	{
		AssertThat(Engine_TexLibrary.FlipCountAfterDone(5, true, 7, 7)).IsEqual(4);
		AssertThat(Engine_TexLibrary.FlipCountAfterDone(5, true, 6, 7)).IsEqual(5);
		AssertThat(Engine_TexLibrary.FlipCountAfterDone(5, false, 7, 7)).IsEqual(5);
		AssertThat(Engine_TexLibrary.FlipCountAfterDone(0, true, 7, 7)).IsEqual(0);
		// Expiry only stops the raised budget; the count is left as it stands.
		AssertThat(Engine_TexLibrary.IsFlipping(5, 300, 200)).IsFalse();
		AssertThat(Engine_TexLibrary.FlipCountAfterDone(5, false, 7, 7)).IsEqual(5);
	}

	/// <summary>The raised budget lasts only for a flip's own outstanding jobs and its time limit.</summary>
	[TestCase]
	public void FlippingNeedsOutstandingJobsAndTime()
	{
		AssertThat(Engine_TexLibrary.IsFlipping(5, 100, 200)).IsTrue();
		AssertThat(Engine_TexLibrary.IsFlipping(0, 100, 200)).IsFalse();
		AssertThat(Engine_TexLibrary.IsFlipping(5, 200, 200)).IsFalse();
		AssertThat(Engine_TexLibrary.IsFlipping(5, 300, 200)).IsFalse();
	}

	/// <summary>A notice replaces the same id waiting or standing instead of queueing behind it.</summary>
	[TestCase]
	public void ANoticeOfTheSameIdReplacesTheLast()
	{
		Refii.Ui.Engine_UiNotices.Clear();
		Refii.Ui.Engine_UiNotices.Replace(77u, 0, "t", "one", 4f);
		AssertThat(Refii.Ui.Engine_UiNotices.TakeNext()).IsNotNull();
		Refii.Ui.Engine_UiNotices.Replace(77u, 0, "t", "two", 4f);
		AssertThat(Refii.Ui.Engine_UiNotices.Current).IsNull();
		AssertThat(Refii.Ui.Engine_UiNotices.Queued).IsEqual(1);
		Refii.Ui.Engine_UiNotices.Replace(77u, 0, "t", "three", 4f);
		AssertThat(Refii.Ui.Engine_UiNotices.Queued).IsEqual(1);
		// A different id survives a Replace.
		Refii.Ui.Engine_UiNotices.Post(5u, 0, "t", "other", 4f);
		Refii.Ui.Engine_UiNotices.Replace(77u, 0, "t", "four", 4f);
		AssertThat(Refii.Ui.Engine_UiNotices.Queued).IsEqual(2);
		Refii.Ui.Engine_UiNotices.Clear();
	}

	/// <summary>Replacing the standing notice finishes it as shown (0) and names its box for the presenter, once.</summary>
	[TestCase]
	public void ReplacingTheStandingNoticeSignalsItsBox()
	{
		Refii.Ui.Engine_UiNotices.Clear();
		Refii.Ui.Engine_UiNotices.TakeSupersededBox();
		int outcome = int.MinValue;
		Refii.Ui.Engine_UiNotices.Post(88u, 0, "t", "one", 4f, Refii.Ui.Engine_UiNotices.ModBoxName, o => outcome = o);
		Refii.Ui.Engine_UiNotices.TakeNext();
		Refii.Ui.Engine_UiNotices.Replace(88u, 0, "t", "two", 4f);
		AssertThat(outcome).IsEqual(0);
		AssertThat(Refii.Ui.Engine_UiNotices.TakeSupersededBox()).IsEqual(Refii.Ui.Engine_UiNotices.ModBoxName);
		AssertThat(Refii.Ui.Engine_UiNotices.TakeSupersededBox()).IsNull();
		AssertThat(Refii.Ui.Engine_UiNotices.IsHostId(Refii.Ui.Engine_UiNotices.HostIdBase | 1u)).IsTrue();
		AssertThat(Refii.Ui.Engine_UiNotices.IsHostId(1234u)).IsFalse();
		Refii.Ui.Engine_UiNotices.Clear();
	}

	/// <summary>Every word the key and its notices use is in all 13 cultures.</summary>
	[TestCase]
	public void EveryWordIsInEveryCulture()
	{
		string[] keys =
		{
			"REFII_CONTROLS_KEY_COMPARE_ENHANCED_TEXTURES", "REFII_TEXCOMPARE", "REFII_TEXCOMPARE_ORIGINAL",
			"REFII_TEXCOMPARE_ENHANCED", "REFII_TEXCOMPARE_UNAVAILABLE", "REFII_TEXCOMPARE_NEEDS_VULKAN",
		};
		foreach (string key in keys)
		{
			foreach (string culture in Refii.Text.Engine_OwnWords.Cultures)
			{
				string? word = Refii.Text.Engine_OwnWords.Find(key, culture);
				AssertThat(word).OverrideFailureMessage($"{key} in {culture}").IsNotNull();
				AssertThat(word!.Length > 0 && word.Length <= 220).OverrideFailureMessage($"{key} in {culture} length").IsTrue();
			}
		}
	}
}
