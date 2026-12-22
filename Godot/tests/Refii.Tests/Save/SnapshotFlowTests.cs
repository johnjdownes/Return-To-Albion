namespace Refii.Tests.Save;

using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Save;

/// <summary>When a snapshot load runs, waits or is refused, and when the save folder is put back.</summary>
[TestSuite]
public class SnapshotFlowTests
{
	[TestCase]
	public void ALoadWaitsForARunningCopyAndNeverRunsBesideIt()
	{
		AssertThat(SnapshotFlow.ForLoad(false, true, false, copying: false, hasSnapshot: true)).IsEqual(SnapshotFlow.Load.Run);
		AssertThat(SnapshotFlow.ForLoad(false, true, false, copying: true, hasSnapshot: true)).IsEqual(SnapshotFlow.Load.Wait);
		AssertThat(SnapshotFlow.ForLoad(false, true, false, copying: true, hasSnapshot: false)).IsEqual(SnapshotFlow.Load.NoSnapshot);
		AssertThat(SnapshotFlow.ForLoad(true, true, false, false, true)).IsEqual(SnapshotFlow.Load.Refuse);
		AssertThat(SnapshotFlow.ForLoad(false, false, false, false, true)).IsEqual(SnapshotFlow.Load.Refuse);
		AssertThat(SnapshotFlow.ForLoad(false, true, true, false, true)).IsEqual(SnapshotFlow.Load.Refuse);
	}

	[TestCase]
	public void AWaitingLoadFailsOnAChangedSaveOrAReplacedHost()
	{
		AssertThat(SnapshotFlow.WaitingLoadStands(true, "a/Hero000", "a/Hero000")).IsTrue();
		AssertThat(SnapshotFlow.WaitingLoadStands(true, "a/Hero000", "a/Hero001")).IsFalse();
		AssertThat(SnapshotFlow.WaitingLoadStands(true, "a/Hero000", null)).IsFalse();
		AssertThat(SnapshotFlow.WaitingLoadStands(false, "a/Hero000", "a/Hero000")).IsFalse();
	}

	[TestCase]
	public void TheFolderIsOwedWhileACopyRunsAndOldAnswersAreDropped()
	{
		AssertThat(SnapshotFlow.ForRestore(staged: false, copying: true)).IsEqual(SnapshotFlow.Restore.None);
		AssertThat(SnapshotFlow.ForRestore(staged: true, copying: true)).IsEqual(SnapshotFlow.Restore.Owe);
		AssertThat(SnapshotFlow.ForRestore(staged: true, copying: false)).IsEqual(SnapshotFlow.Restore.Now);
		AssertThat(SnapshotFlow.AnswersVm(2, 2)).IsTrue();
		AssertThat(SnapshotFlow.AnswersVm(1, 2)).IsFalse();
	}
}
