namespace Refii.Tests.Save;

using System.Collections.Generic;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Save;

/// <summary>
/// The quicksave and quickload rules every title's node drives (9B-5a AAA-35,
/// <see cref="Engine_QuickSave"/>): ask, save, keep; load and say when; one thing at a time; alone
/// and in play only; never a load in a cutscene; and a question or save that never ends lets the
/// keys go.
/// </summary>
[TestSuite]
public class QuickSaveTests
{
	private sealed class FakeHost : IQuickSaveHost
	{
		public bool InPlay { get; set; } = true;
		public bool InCoop { get; set; }
		public bool InCutscene { get; set; }
		public long Snapshot { get; set; }
		public bool AskPosts { get; set; } = true;
		public bool SnapshotKept { get; set; } = true;
		public bool LoadStarts { get; set; } = true;
		public int Asked, Saved, Taken, Loaded;
		public List<string> Notices { get; } = new();

		public long SnapshotTime(string key) => Snapshot;

		public bool AskCanSave()
		{
			Asked++;
			return AskPosts;
		}

		public void SaveGame() => Saved++;

		public bool TakeSnapshot(string key)
		{
			Taken++;
			if (SnapshotKept)
			{
				Snapshot = 1_700_000_000;
			}

			return SnapshotKept;
		}

		public bool LoadSnapshot(string key)
		{
			Loaded++;
			return LoadStarts;
		}

		public void Notice(string wordKey, string? argument = null) =>
			Notices.Add(argument is null ? wordKey : wordKey + ":" + argument);
	}

	[TestCase]
	public void AQuicksaveAsksSavesThenKeepsTheCopy()
	{
		var host = new FakeHost();
		var machine = new Engine_QuickSave(host);
		machine.PressSave(0);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Asking);
		machine.Answered(true, 0.1);
		AssertThat(host.Saved).IsEqual(1);
		machine.Written(2, true);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Saving);
		machine.Written(1, true);
		AssertThat(host.Taken).IsEqual(1);
		AssertThat(host.Notices).ContainsExactly("REFII_QUICKSAVE_SAVED");
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);
	}

	[TestCase]
	public void ADoubledKeyPressSavesOnce()
	{
		var host = new FakeHost();
		var machine = new Engine_QuickSave(host);
		machine.PressSave(0);
		machine.PressSave(0.05);
		machine.Answered(true, 0.1);
		machine.PressSave(0.2);
		machine.PressLoad();
		AssertThat(host.Asked).IsEqual(1);
		AssertThat(host.Saved).IsEqual(1);
		AssertThat(host.Loaded).IsEqual(0);
	}

	[TestCase]
	public void TheGameRefusingASaveSaysSo()
	{
		var host = new FakeHost();
		var machine = new Engine_QuickSave(host);
		machine.PressSave(0);
		machine.Answered(false, 0.1);
		AssertThat(host.Saved).IsEqual(0);
		AssertThat(host.Notices).ContainsExactly("REFII_QUICKSAVE_CANT_SAVE_NOW");

		host.AskPosts = false;
		machine.PressSave(1);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);
		AssertThat(host.Notices.Count).IsEqual(2);
	}

	[TestCase]
	public void AFailedWriteOrCopyIsReported()
	{
		var host = new FakeHost { SnapshotKept = false };
		var machine = new Engine_QuickSave(host);
		machine.PressSave(0);
		machine.Answered(true, 0);
		machine.Written(1, false);
		machine.PressSave(1);
		machine.Answered(true, 1);
		machine.Written(1, true);
		AssertThat(host.Notices).ContainsExactly("REFII_QUICKSAVE_GAME_NOT_SAVED", "REFII_QUICKSAVE_NOT_KEPT");
	}

	[TestCase]
	public void ACopyOrAWaitingLoadThatFailsLaterIsReported()
	{
		var host = new FakeHost { Snapshot = 5 };
		var machine = new Engine_QuickSave(host);
		machine.CopyFailed("other.key");
		machine.LoadFailed(Engine_QuickSave.SnapshotKey);
		AssertThat(host.Notices).IsEmpty();
		machine.CopyFailed(Engine_QuickSave.SnapshotKey);
		machine.PressLoad(0);
		machine.LoadFailed(Engine_QuickSave.SnapshotKey);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);
		AssertThat(host.Notices).ContainsExactly("REFII_QUICKSAVE_NOT_KEPT", "REFII_QUICKSAVE_LOAD_FAILED");
	}

	[TestCase]
	public void ALateLoadFailureIsSaidUnlessSomethingNewerStarted()
	{
		var host = new FakeHost { Snapshot = 5 };
		var machine = new Engine_QuickSave(host);
		machine.PressLoad(0);
		machine.Tick(Engine_QuickSave.LoadTimeoutSeconds + 1);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);
		machine.LoadFailed(Engine_QuickSave.SnapshotKey);
		AssertThat(host.Notices).ContainsExactly("REFII_QUICKSAVE_LOAD_FAILED");

		host.Notices.Clear();
		machine.PressLoad(100);
		machine.Tick(100 + Engine_QuickSave.LoadTimeoutSeconds + 1);
		machine.PressSave(200);
		machine.LoadFailed(Engine_QuickSave.SnapshotKey);
		AssertThat(host.Notices).IsEmpty();
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Asking);
	}

	[TestCase]
	public void OutOfPlayOrInCoopNothingHappens()
	{
		var host = new FakeHost { InPlay = false };
		var machine = new Engine_QuickSave(host);
		machine.PressSave(0);
		machine.PressLoad();
		AssertThat(host.Asked + host.Loaded).IsEqual(0);
		AssertThat(host.Notices).IsEmpty();

		host.InPlay = true;
		host.InCoop = true;
		host.Snapshot = 5;
		machine.PressSave(0);
		machine.PressLoad();
		AssertThat(host.Asked + host.Loaded).IsEqual(0);
		AssertThat(host.Notices).ContainsExactly("REFII_QUICKSAVE_SAVE_ALONE_ONLY", "REFII_QUICKSAVE_LOAD_ALONE_ONLY");
	}

	[TestCase]
	public void AQuickloadNeedsAQuicksaveAndNoCutscene()
	{
		var host = new FakeHost();
		var machine = new Engine_QuickSave(host);
		machine.PressLoad();
		host.Snapshot = 1_700_000_000;
		host.InCutscene = true;
		machine.PressLoad();
		AssertThat(host.Loaded).IsEqual(0);
		AssertThat(host.Notices).ContainsExactly("REFII_QUICKSAVE_NONE_YET", "REFII_QUICKSAVE_CANT_LOAD_NOW");
	}

	[TestCase]
	public void AQuickloadSaysWhenItsSaveWasTakenOnceTheLevelStands()
	{
		var host = new FakeHost { Snapshot = 1_700_000_000 };
		var machine = new Engine_QuickSave(host);
		machine.PressLoad();
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Loading);
		machine.LevelLoaded(unix => "at " + unix);
		AssertThat(host.Notices).ContainsExactly("REFII_QUICKSAVE_LOADED:at 1700000000");
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);

		host.LoadStarts = false;
		machine.PressLoad();
		AssertThat(host.Notices[^1]).IsEqual("REFII_QUICKSAVE_LOAD_FAILED");
	}

	[TestCase]
	public void AnUnansweredQuestionOrALostSaveLetsTheKeysGo()
	{
		var host = new FakeHost();
		var machine = new Engine_QuickSave(host);
		machine.PressSave(0);
		machine.Tick(Engine_QuickSave.AnswerTimeoutSeconds - 1);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Asking);
		machine.Tick(Engine_QuickSave.AnswerTimeoutSeconds + 1);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);

		machine.PressSave(100);
		machine.Answered(true, 100);
		machine.Tick(100 + Engine_QuickSave.SaveTimeoutSeconds + 1);
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);

		// A new level ends a save in flight too.
		machine.PressSave(200);
		machine.Answered(true, 200);
		machine.LevelLoaded(_ => "never");
		AssertThat(machine.State).IsEqual(Engine_QuickSave.Phase.Idle);
		AssertThat(host.Notices).IsEmpty();
	}

	[TestCase]
	public void BothTitlesShareTheKeysF9AndF8()
	{
		AssertThat(Refii.Game.GameInput.QuickSaveAction.Defaults).IsEqual("F9");
		AssertThat(Refii.Game.GameInput.QuickLoadAction.Defaults).IsEqual("F8");
		AssertThat(System.Array.Exists(Refii.Game.GameInput.DefaultKeyActions, a => a.Name == "quick_save")).IsTrue();
		AssertThat(System.Array.Exists(Refii.Game.GameInput.DefaultKeyActions, a => a.Name == "quick_load")).IsTrue();
		Refii.Game.GameInput.KeyAction fable3 = System.Array.Find(
			Refii.Core.Engine_TitleGame.For(Refii.Core.Engine_Title.Fable3).Input.KeyActions, a => a.Name == "quick_save");
		AssertThat(fable3.Defaults).IsEqual("F9");
		AssertThat(fable3.Press).IsEqual(Refii.Game.GameInput.KeyPress.HostAction);
		// The old bundled mod's quicksaves carry over: the same snapshot.
		AssertThat(Engine_QuickSave.SnapshotKey).IsEqual("quicksave.quick");
	}
}
