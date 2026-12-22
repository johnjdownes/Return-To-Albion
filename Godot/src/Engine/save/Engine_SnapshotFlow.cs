namespace Refii.Save;

/// <summary>
/// WHEN A SNAPSHOT'S COPY AND A LOAD OF THE SAVE FOLDER MAY RUN: the decisions the mod host
/// (<c>RefiiHost</c>) takes between the copies it queues on a worker and the loads and restores that rewrite
/// the folder they read. Pure, so every ordering is tested without a game.
/// </summary>
public static class SnapshotFlow
{
	/// <summary>What a load asked for does.</summary>
	public enum Load
	{
		/// <summary>Not now: co-op, no save, or a load already waiting or in flight.</summary>
		Refuse,

		/// <summary>A copy is running and this key has no snapshot to wait for.</summary>
		NoSnapshot,

		/// <summary>A copy is running: the load starts after it.</summary>
		Wait,

		/// <summary>Stage and load now.</summary>
		Run,
	}

	/// <summary>What the owed restore of the save folder does.</summary>
	public enum Restore
	{
		/// <summary>Nothing is staged.</summary>
		None,

		/// <summary>A copy may be reading the folder: it is put back later.</summary>
		Owe,

		/// <summary>Put the folder back now.</summary>
		Now,
	}

	/// <summary>A load asked for; <paramref name="hasSnapshot"/> is only read while <paramref name="copying"/>.</summary>
	public static Load ForLoad(bool coop, bool hasSave, bool loadPending, bool copying, bool hasSnapshot) =>
		coop || !hasSave || loadPending ? Load.Refuse
		: !copying ? Load.Run
		: hasSnapshot ? Load.Wait
		: Load.NoSnapshot;

	/// <summary>A load that waited still stands: the same host, and the same save as it was asked for.</summary>
	public static bool WaitingLoadStands(bool hostCurrent, string askedSave, string? currentSave) =>
		hostCurrent && string.Equals(askedSave, currentSave, System.StringComparison.Ordinal);

	/// <summary>A finished load's folder: put back, or owed while a copy runs. Never waited for.</summary>
	public static Restore ForRestore(bool staged, bool copying) =>
		!staged ? Restore.None : copying ? Restore.Owe : Restore.Now;

	/// <summary>An answer is for the game VM that asked only: a new VM numbers its asks afresh.</summary>
	public static bool AnswersVm(int askedBy, int current) => askedBy == current;
}
