using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Refii.Host;
using Refii.Save;
using Refii.Ui;

namespace Refii.Mods;

/// <summary>
/// Mod filtering on the save system: every save is stamped with the mod set it was written under and
/// its mods' records are held out of the game's files into the sidecar (a save holds no mod record), an
/// enabled mod's put back when the save is loaded, a missing mod's kept held until it is enabled again.
/// </summary>
/// <remarks>
/// THE SEAMS, all the guest's own statements:
/// - THE STAMP: after the guest closes a save package (`rex_lhSaveManager_WritePackage` /
///   `WriteHeroPackage`, r4 the package name, r5 the player), the player-state hooks post
///   `REFII_MOD_HOST_SAVE_KIND` with the name and player; <see cref="OnSaveWritten"/> writes the
///   sidecar (<see cref="SaveSidecar"/>) beside it: the `refii` layer and the `mods` layer with the
///   running set (<see cref="ModSaveStamp.Current"/>), then every running mod's records are held out of
///   the files the guest just wrote (<see cref="HoldOnSave"/>; the running game keeps the items). Every
///   save path — manual, autosave, checkpoint, co-op, player two's own package — goes through those two
///   writers.
/// - THE GATE: the front end's own start call (`rex_lhFrontEnd_SetStartGameTarget`, event 99
///   `start_game`, r4 the save name) runs this class's verdict on the guest thread. A save
///   stamped with mods of its own is REFUSED once (the event's cancel) and the player is told
///   on the host page book (<see cref="Engine_UiHostBoxes.AskPage"/>) which mods it was made
///   with and which are not enabled now; on Continue held records of mods enabled again are
///   put back, the save is filtered when any are missing, and the event's own `commit` — the
///   pump action the start ran under: `LoadSave:N` from the fan, or "Load Game" when the one
///   save commits directly — is posted again and let through once, by (save, commit). Back
///   leaves the front end where it was — the fan — and the save's files untouched.
/// - THE FILTER (<see cref="ModSaveFilter"/>) rewrites `mainsave.bin` in the save's folder with
///   the missing mods' records out, the player store without their keys, and keeps everything it
///   removed under `mods.held` in the sidecar; the unfiltered main save is kept beside it
///   (<see cref="UnfilteredName"/>) until the next save replaces both. A mod enabled again gets
///   its held records put back on the next load, before the guest reads the file.
/// - RefiiModSave keys of a missing mod are dropped in the game VM once the save's Lua table is
///   loaded (`save_loaded`, event 4), through the host's `run_lua` command.
///
/// Player two's hero from a picked save is read host-side (<c>CoopHeroKit</c>) and filtered with
/// the same record sets by the title; online, a joiner's own save loads through
/// this gate on the joiner's machine.
///
/// What the guest does with a record it cannot resolve was read in the binary: it tolerates
/// one (see <see cref="ModSaveStamp.NoticeText"/>), so the filter is what keeps dead entries out
/// of a save, not what keeps the game up; it is not optional either way.
/// </remarks>
public static class ModSaveGate
{
	/// <summary>REFII_MOD_HOST_SAVE_KIND: a written package, `player=N,name='X'`.</summary>
	public const int SaveWrittenKind = 1004;

	/// <summary>The front end's start (`start_game`), where the verdict runs.</summary>
	public const int StartGameKind = 99;

	/// <summary>A save's Lua table loaded (`save_loaded`), where RefiiModSave keys are dropped.</summary>
	public const int SaveLoadedKind = 4;

	/// <summary>The unfiltered `mainsave.bin` kept beside a filtered one until the next save.</summary>
	public const string UnfilteredName = "refii_mainsave_unfiltered.bin";

	/// <summary>The active save profile (the guest's user_data_root), by convention; the title's folder is below it.</summary>
	public static string UserDataRoot { get; set; } =
		Refii.Core.Engine_AppRoot.SaveDirectory;

	private static readonly object Lock = new();

	// What the verdict refused and the box is asking about.
	private sealed record Pending(
		string Save, string Directory, ModSaveStamp.Diff Diff, string Commit,
		Engine_ExternalModManager.Diff? External, ModFingerprint Current);

	private static Pending? _pending;

	// The one start let through after Continue: the re-posted commit for that save. A statement
	// of the same save under another commit (the guest's own tick carries "") does not consume it.
	private static (string Save, string Commit)? _allowedOnce;
	private static string _luaClear = string.Empty;

	/// <summary>Whether the host wants `save_loaded` posted: a filtered load is waiting to drop keys.</summary>
	public static bool WantsSaveLoaded
	{
		get
		{
			lock (Lock)
			{
				return _luaClear.Length != 0;
			}
		}
	}

	// ---------------------------------------------------------------- the gate

	/// <summary>
	/// The verdict on <c>start_game</c>, on the guest thread: true to refuse the start. A save
	/// stamped with mods of its own is refused once and the player told; one with held records
	/// for mods enabled again has them restored here, before the guest reads the file.
	/// </summary>
	public static bool Verdict(int kind, IReadOnlyList<KeyValuePair<string, object>> fields)
	{
		if (kind != StartGameKind)
		{
			return false;
		}

		string save = Field(fields, "save");
		if (save.Length == 0)
		{
			return false;
		}

		string commit = CommitOf(fields);
		lock (Lock)
		{
			if (_allowedOnce is { } allowed && string.Equals(allowed.Save, save, StringComparison.Ordinal) &&
				string.Equals(allowed.Commit, commit, StringComparison.Ordinal))
			{
				_allowedOnce = null;
				return false;
			}
		}

		string? directory = Engine_SaveDirectory.Find(UserDataRoot, save);
		if (directory is null)
		{
			return false;
		}

		// What an earlier build of the title left in the game's own files is converted before they are read.
		Refii.Core.Engine_TitleGame.Active.PrepareSaveForLoad(directory);

		SaveSidecar sidecar = SaveSidecar.Read(directory);
		if (!sidecar.Modded)
		{
			return false;
		}

		// A save made under Archon's Toolbox alone has no mods layer; the page still names its mods.
		SaveSidecar.ModsLayer stamp = sidecar.Mods ?? new SaveSidecar.ModsLayer();
		ModFingerprint current;
		try
		{
			current = ModFingerprint.Current();
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			GD.PushWarning($"[mod-save] the enabled set could not be read ({e.Message}); '{save}' loads unfiltered");
			return false;
		}

		ModSaveStamp.Diff diff = ModSaveStamp.Compare(stamp, current);

		// A SAVE WITH NO MODS OF ITS OWN loads as it is: a session mod is the host's, not the
		// save's, and says nothing about what the save holds.
		int own = 0;
		foreach (SaveSidecar.ModEntry mod in stamp.Set)
		{
			if (!mod.Session)
			{
				++own;
			}
		}

		// AN EXTERNAL MANAGER'S MODS are the save's own too (the title's sidecar layer — Fable 2's
		// Archon's Toolbox): compared with the install now, never filtered.
		Engine_ExternalModManager? external = Refii.Core.Engine_TitleGame.Active.ExternalMods;
		string? externalLayer = external is not null && sidecar.Layers.TryGetValue(external.Layer, out string? layer)
			? layer
			: null;
		Engine_ExternalModManager.Diff? externalDiff = externalLayer is null ? null : external!.Compare(externalLayer);
		int externalOwn = externalLayer is null ? 0 : external!.ModCount(externalLayer);
		if (own == 0 && externalOwn == 0)
		{
			// Nothing to ask, so held records of mods enabled again go back here, inside the
			// start call, before the guest reads the file. A save that is asked about has them
			// put back on Continue instead (never before the answer).
			RestoreHeldQuietly(save, directory, sidecar, current);
			return false;
		}

		if (diff.Added.Count != 0 || diff.Changed.Count != 0)
		{
			GD.Print($"[mod-save] '{save}': {diff.Added.Count} mod(s) new since it was saved, {diff.Changed.Count} changed — loads as it is, re-stamped on the next save");
		}

		// A TITLE THAT CANNOT ASK (no host page book) loads it as Continue would: held records of mods
		// enabled again back, the missing mods' values held out of the save, and the start let through.
		if (!Refii.Core.Engine_TitleGame.Active.AsksHostQuestions)
		{
			RestoreHeldQuietly(save, directory, sidecar, current);
			bool missing = diff.Missing.Count != 0;
			if (missing)
			{
				try
				{
					FilterSave(directory, diff);
				}
				catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
				{
					GD.PushError($"[mod-save] '{save}' could not be filtered: {e.Message} — loads as it is");
				}

				lock (Lock)
				{
					_luaClear = ModSaveFilter.LuaClearKeys(diff.MissingKeys());
				}
			}

			GD.Print($"[mod-save] '{save}' was saved under {own} mod(s), {diff.Missing.Count} not enabled now — " +
				(missing ? "their values held out" : "loads as it is") + " (this title asks no question)");
			return false;
		}

		// EVERY STAMPED SAVE IS TOLD ABOUT: the player sees which mods it was made with before it
		// loads, and which of them are not enabled now. Refused once, asked on the page book, and
		// let through on Continue.
		var pending = new Pending(save, directory, diff, commit, externalDiff, current);
		lock (Lock)
		{
			// THE FRONT END STATES THE SAME START TWICE: once under the pump's action, with the
			// commit to post again, and once more on its own tick with none. Taking the second as
			// the pending load replaced `LoadSave:N` with "", so Yes on the box had nothing to
			// post and the player was told to choose once more instead of loading (2026-10-26).
			// The refusal stands; the box already up is the one answered.
			if (_pending is { } asked && string.Equals(asked.Save, save, StringComparison.Ordinal) &&
				pending.Commit.Length == 0 && asked.Commit.Length != 0)
			{
				GD.Print($"[mod-save] '{save}' stated again with no commit while its box is up — keeping '{asked.Commit}'");
				return true;
			}
			_pending = pending;
		}

		GD.Print($"[mod-save] '{save}' was saved under {own} mod(s), {diff.Missing.Count} not enabled now" +
			(externalOwn == 0 ? string.Empty : $"; {externalOwn} {external!.Name} mod(s), {externalDiff!.Missing} not running now{(externalDiff.Present ? string.Empty : $" ({external.Name} not applied)")}") +
			$" — refused, asking (commit '{pending.Commit}')");
		Callable.From(() => ShowNotice(stamp)).CallDeferred();
		return true;
	}

	/// <summary>
	/// The action posted again once the box is answered: the event's `commit`, the guest-tick
	/// pump's name for the action the start ran under (`LoadSave:N` from the fan, "Load Game"
	/// when the one save commits directly). "" for a start the pump did not run — nothing is
	/// posted then, and the player is told to choose once more; a commit remembered host-side
	/// could be a previous load's, so it is never read from anywhere else.
	/// </summary>
	public static string CommitOf(IReadOnlyList<KeyValuePair<string, object>> fields) => Field(fields, "commit");

	private static string Field(IReadOnlyList<KeyValuePair<string, object>> fields, string name)
	{
		string found = string.Empty;
		foreach ((string key, object value) in fields)
		{
			if (key == name && value is string s)
			{
				found = s;
			}
		}

		return found;
	}

	private static void ShowNotice(SaveSidecar.ModsLayer stamp)
	{
		Pending? pending;
		lock (Lock)
		{
			pending = _pending;
		}

		if (pending is null)
		{
			return;
		}

		Engine_UiHostBoxes.AskPage(ModSaveStamp.NoticeTitle, ModSaveStamp.NoticeText(stamp, pending.Diff, pending.External),
			onYes: () => Continue(pending), onNo: () => Cancel(pending), key: "mod-save");
	}

	private static void Cancel(Pending pending)
	{
		lock (Lock)
		{
			if (ReferenceEquals(_pending, pending))
			{
				_pending = null;
			}
		}

		GD.Print($"[mod-save] '{pending.Save}' not loaded — the player cancelled");
	}

	private static void Continue(Pending pending)
	{
		lock (Lock)
		{
			if (ReferenceEquals(_pending, pending))
			{
				_pending = null;
			}
		}

		// The answer is in: first held records of mods enabled again go back, then the save is
		// filtered of the missing ones; a save whose mods are all enabled loads as it is.
		RestoreHeldQuietly(pending.Save, pending.Directory, SaveSidecar.Read(pending.Directory), pending.Current);
		bool filter = pending.Diff.Missing.Count != 0;
		if (filter)
		{
			try
			{
				FilterSave(pending.Directory, pending.Diff);
			}
			catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
			{
				GD.PushError($"[mod-save] '{pending.Save}' could not be filtered: {e.Message} — not loaded");
				Engine_UiHostBoxes.Tell("The save could not be filtered:\n" + e.Message);
				return;
			}
		}

		if (pending.Commit.Length == 0)
		{
			GD.PushWarning($"[mod-save] '{pending.Save}' filtered, but no commit to post again — choose it once more");
			return;
		}

		lock (Lock)
		{
			_allowedOnce = (pending.Save, pending.Commit);
			_luaClear = filter ? ModSaveFilter.LuaClearKeys(pending.Diff.MissingKeys()) : string.Empty;
		}

		HostBridge.PostFrontEndAction(pending.Commit);
		GD.Print($"[mod-save] '{pending.Save}' {(filter ? "filtered" : "unchanged")} — '{pending.Commit}' posted again");
	}

	// ---------------------------------------------------------------- the files

	/// <summary>
	/// Filters the save in <paramref name="directory"/> of the missing mods' records: the main
	/// save rewritten (the unfiltered one kept beside it), the player store without their keys,
	/// everything removed held in the sidecar for restore.
	/// </summary>
	public static void FilterSave(string directory, ModSaveStamp.Diff diff)
	{
		// A LOAD IS NOT A SAVE: the slot keeps its times, so it keeps its place in the load list.
		Engine_SaveSlotTimes? times = Engine_SaveSlotTimes.Capture(directory);
		try
		{
			FilterSaveFiles(directory, diff);
		}
		finally
		{
			times?.Restore();
		}
	}

	private static void FilterSaveFiles(string directory, ModSaveStamp.Diff diff)
	{
		List<string> keys = diff.MissingKeys();
		SaveSidecar sidecar = SaveSidecar.Read(directory);
		sidecar.Mods ??= new SaveSidecar.ModsLayer();
		// PHASE 1, in memory: parse and filter every file, compute the sidecar and the new store text. A
		// parse error throws here with nothing on disk changed.
		PendingHold pending = Refii.Core.Engine_TitleGame.Active.FiltersSaveRecords
			? HoldRecords(directory, sidecar, diff.Missing, keepUnfiltered: true, keep: EnabledNowRecords(diff))
			: new PendingHold();
		SaveSidecar.HeldRecords held = pending.Held;

		string store = Path.Combine(directory, SaveSidecar.PlayerStateFiles[0]);
		Dictionary<string, string> storeHeld = new();
		string? newStoreText = null;
		if (keys.Count != 0 && File.Exists(store))
		{
			(string text, storeHeld) = ModSaveFilter.FilterPlayerStore(File.ReadAllText(store), keys);
			if (storeHeld.Count != 0)
			{
				newStoreText = text;
			}
		}

		// A key is held under the mod whose prefix it carries.
		foreach (SaveSidecar.ModEntry mod in diff.Missing)
		{
			var values = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach ((string key, string value) in storeHeld)
			{
				foreach (string prefix in mod.Keys.Count != 0 ? mod.Keys : ModSaveStamp.KeyPrefixes(mod.Name))
				{
					if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
					{
						values[key] = value;
					}
				}
			}

			if (values.Count == 0)
			{
				continue;
			}

			if (!sidecar.Mods.Held.TryGetValue(mod.Name, out SaveSidecar.HeldRecords? own))
			{
				sidecar.Mods.Held[mod.Name] = own = new SaveSidecar.HeldRecords { Title = mod.Title, Version = mod.Version };
			}

			if (!own.Player.TryGetValue("1", out Dictionary<string, string>? mine))
			{
				own.Player["1"] = mine = new Dictionary<string, string>(StringComparer.Ordinal);
			}

			foreach ((string key, string value) in values) mine[key] = value;
		}

		// PHASE 2, the writes: the sidecar FIRST, so the hold is durable before any game file loses a record.
		// If a game-file write then fails, the save still carries the records and the sidecar holds them
		// too, so nothing is lost. Guaranteed against doubling: a later hold does not merge an earlier hold's
		// file part that the file still carries (see HoldRecords), and the put-back skips a part whose items
		// the file already has (see PutHeldBackFiles). It is not guaranteed for a file changed by hand in between.
		sidecar.Write(directory);
		pending.Commit();
		if (newStoreText is not null)
		{
			Refii.Launcher.Core.AtomicFile.WriteAllText(store, newStoreText, new System.Text.UTF8Encoding(false));
		}

		GD.Print($"[mod-save] filtered '{Path.GetFileName(directory)}': {held.Inventory.Count} item(s), {held.Worn.Count} worn, " +
			$"{(held.Melee != 0 ? 1 : 0) + (held.Ranged != 0 ? 1 : 0)} weapon id(s), {storeHeld.Count} store key(s) held for {diff.Missing.Count} mod(s)");
	}

	/// <summary>
	/// The records the mods enabled now add: an item a missing mod shares with an enabled mod stays in the
	/// save, the enabled mod still provides its record. RecordsByMod is set at mount from the live GDB composite.
	/// </summary>
	private static HashSet<uint> EnabledNowRecords(ModSaveStamp.Diff diff)
	{
		var missing = new HashSet<string>(diff.Missing.Select(m => m.Name), StringComparer.OrdinalIgnoreCase);
		var keep = new HashSet<uint>();
		foreach ((string name, IReadOnlyCollection<uint> records) in ModSaveStamp.RecordsByMod)
		{
			if (!missing.Contains(name)) keep.UnionWith(records);
		}

		return keep;
	}

	/// <summary>The game's files that carry the world's entities, so the records a mod added.</summary>
	private static readonly string[] EntityFiles = { "mainsave.bin", "failquestsave.bin" };

	/// <summary>
	/// What <see cref="HoldRecords"/> computed in memory: the records held, and the game-file writes that
	/// take them out of the files. Nothing is on disk until <see cref="Commit"/>.
	/// </summary>
	private sealed class PendingHold
	{
		public SaveSidecar.HeldRecords Held { get; set; } = new();

		/// <summary>The file and the bytes it will have after <see cref="Commit"/>, in write order.</summary>
		public List<(string Path, byte[] Bytes)> Writes { get; } = new();

		/// <summary>A copy to make (source, target) before the first write; the unfiltered main save.</summary>
		public (string Source, string Target)? Copy { get; set; }

		/// <summary>The bytes <paramref name="path"/> will hold after <see cref="Commit"/>, or null when it is not rewritten.</summary>
		// Find returns a default tuple (null Bytes) when the path is not in Writes, which is the "not rewritten" answer.
		public byte[]? BytesFor(string path) =>
			Writes.Find(w => string.Equals(w.Path, path, StringComparison.Ordinal)).Bytes;

		public void Commit()
		{
			if (Copy is { } copy && !File.Exists(copy.Target))
			{
				File.Copy(copy.Source, copy.Target);
			}

			foreach ((string path, byte[] bytes) in Writes)
			{
				Refii.Launcher.Core.AtomicFile.WriteAllBytes(path, bytes);
			}
		}
	}

	/// <summary>
	/// Holds every record of <paramref name="mods"/> out of the game's files in <paramref name="directory"/>
	/// (<see cref="ModSaveFilter.Filter"/>: inventory items, the worn modifiers on them, weapon ids — the
	/// hero's, and every other entity's by UniqueID), each mod's share into <paramref name="sidecar"/>'s held
	/// set, an earlier hold of the same mod kept. A record two mods add is held once, under the one first in
	/// load order. <paramref name="keep"/> names records that are never held (an enabled mod still provides
	/// them). TWO PHASES: this is the first, all in memory (a file that fails to parse throws here, with
	/// nothing on disk changed); the caller writes the sidecar, and only
	/// then <see cref="PendingHold.Commit"/>s the game files, so a held record is never only in memory.
	/// </summary>
	private static PendingHold HoldRecords(string directory, SaveSidecar sidecar,
		IReadOnlyList<SaveSidecar.ModEntry> mods, bool keepUnfiltered, ISet<uint>? keep)
	{
		var pending = new PendingHold();
		var all = new SaveSidecar.HeldRecords();
		var records = new HashSet<uint>();
		foreach (SaveSidecar.ModEntry mod in mods) records.UnionWith(mod.Records);
		if (keep is { Count: > 0 })
		{
			records.ExceptWith(keep);
		}

		// A record two mods add has ONE owner: the mod first in load order (Order ascending, ties in list
		// order). It is held once under that mod, and comes back once.
		var ownedBy = new Dictionary<SaveSidecar.ModEntry, HashSet<uint>>();
		var claimed = new HashSet<uint>();
		foreach (SaveSidecar.ModEntry mod in mods.Select((m, i) => (m, i)).OrderBy(t => t.m.Order).ThenBy(t => t.i).Select(t => t.m))
		{
			var owned = new HashSet<uint>();
			foreach (uint record in mod.Records)
			{
				if (records.Contains(record) && claimed.Add(record)) owned.Add(record);
			}

			ownedBy[mod] = owned;
		}

		if (records.Count == 0)
		{
			return pending;
		}

		// What each file carried as read from disk, before this pass filtered it: a hold made earlier whose
		// items are still in the file never had its game-file commit, so it must not be merged again.
		HashSet<uint>? mainSnapshot = null;
		HashSet<uint>? failQuestSnapshot = null;
		foreach (string file in EntityFiles)
		{
			string path = Path.Combine(directory, file);
			if (!File.Exists(path))
			{
				continue;
			}

			SaveStream stream = SaveStream.ReadFile(path);
			HashSet<uint> carried = ModSaveFilter.RecordsIn(stream);
			if (file == EntityFiles[0]) mainSnapshot = carried;
			else failQuestSnapshot = carried;
			if (!carried.Overlaps(records))
			{
				continue;
			}

			SaveSidecar.HeldRecords taken = ModSaveFilter.Filter(stream, records);
			string unfiltered = Path.Combine(directory, UnfilteredName);
			if (keepUnfiltered && file == EntityFiles[0] && !File.Exists(unfiltered))
			{
				pending.Copy = (path, unfiltered);
			}

			pending.Writes.Add((path, stream.ToFileBytes()));
			if (file == EntityFiles[0]) all = taken;
			else all.FailQuest = taken;
		}

		sidecar.Mods ??= new SaveSidecar.ModsLayer();
		foreach (SaveSidecar.ModEntry mod in mods)
		{
			SaveSidecar.HeldRecords own = ModSaveFilter.Part(all, ownedBy[mod]);
			if (own.IsEmpty)
			{
				continue;
			}

			own.Title = mod.Title;
			own.Version = mod.Version;
			if (sidecar.Mods.Held.TryGetValue(mod.Name, out SaveSidecar.HeldRecords? before))
			{
				// An earlier hold whose items the file still carries was written to the sidecar but never
				// committed to the file: the fresh part already has them, so only its other parts are kept.
				bool mainUncommitted = AllItemsIn(before, mainSnapshot);
				bool failQuestUncommitted = before.FailQuest is { } bf && AllItemsIn(bf, failQuestSnapshot);
				if (mainUncommitted || failQuestUncommitted)
				{
					before = new SaveSidecar.HeldRecords
					{
						Title = before.Title,
						Version = before.Version,
						Inventory = mainUncommitted ? new() : before.Inventory,
						Worn = mainUncommitted ? new() : before.Worn,
						Melee = mainUncommitted ? 0u : before.Melee,
						Ranged = mainUncommitted ? 0u : before.Ranged,
						Entities = mainUncommitted ? new() : before.Entities,
						Player = before.Player,
						FailQuest = failQuestUncommitted ? null : before.FailQuest,
					};
				}

				ModSaveFilter.Merge(own, before);
			}

			sidecar.Mods.Held[mod.Name] = own;
		}

		pending.Held = all;
		return pending;
	}

	/// <summary>
	/// THE SAVE HOLDS NO MOD RECORD. After the guest wrote the save in <paramref name="directory"/>, every
	/// running mod's records are held out of its files into the sidecar exactly as a missing mod's are at a
	/// load (<see cref="HoldRecords"/>): the running game keeps the items, the next load of the save puts an
	/// enabled mod's back before the guest reads it (<see cref="RestoreHeld"/>), and a stock game loads a
	/// save without them. <paramref name="previous"/> is the mods layer before this save's stamp (which drops
	/// an enabled mod's hold: the game wrote its items again): the game writes <c>failquestsave.bin</c> only
	/// at a quest's start, so while that file is as the last hold left it, its part of the hold is kept.
	/// Returns what was held now.
	/// </summary>
	public static SaveSidecar.HeldRecords HoldOnSave(string directory, IReadOnlyList<SaveSidecar.ModEntry> running,
		SaveSidecar.ModsLayer? previous)
	{
		Engine_SaveSlotTimes? times = Engine_SaveSlotTimes.Capture(directory);
		try
		{
			SaveSidecar sidecar = SaveSidecar.Read(directory);
			string failQuest = Path.Combine(directory, EntityFiles[1]);
			bool failQuestAsLeft = previous is { FailQuestDigest.Length: > 0 } && File.Exists(failQuest) &&
				Digest(failQuest) == previous.FailQuestDigest;
			PendingHold pending = HoldRecords(directory, sidecar, running, keepUnfiltered: false, keep: null);
			SaveSidecar.HeldRecords held = pending.Held;
			sidecar.Mods ??= new SaveSidecar.ModsLayer();
			if (failQuestAsLeft)
			{
				foreach (SaveSidecar.ModEntry mod in running)
				{
					if (previous!.Held.TryGetValue(mod.Name, out SaveSidecar.HeldRecords? before) && before.FailQuest is { IsEmpty: false } kept)
					{
						if (!sidecar.Mods.Held.TryGetValue(mod.Name, out SaveSidecar.HeldRecords? own))
						{
							sidecar.Mods.Held[mod.Name] = own = new SaveSidecar.HeldRecords { Title = mod.Title, Version = mod.Version };
						}

						if (own.FailQuest is null) own.FailQuest = kept;
						else ModSaveFilter.Merge(own.FailQuest, kept);
					}
				}
			}

			// The digest is of the file AS IT WILL BE after the commit: the bytes about to be written, or the
			// file itself when it is not rewritten. That lets the sidecar be written first.
			byte[]? failQuestBytes = pending.BytesFor(failQuest);
			sidecar.Mods.FailQuestDigest = failQuestBytes is not null
				? Convert.ToHexString(Refii.Core.Engine_Hash.Sha256(failQuestBytes))
				: File.Exists(failQuest) ? Digest(failQuest) : string.Empty;
			sidecar.Write(directory);
			pending.Commit();
			return held;
		}
		finally
		{
			times?.Restore();
		}
	}

	private static string Digest(string path) =>
		Convert.ToHexString(Refii.Core.Engine_Hash.Sha256(File.ReadAllBytes(path)));

	/// <summary><see cref="RestoreHeld"/> with a file failure reported, not thrown.</summary>
	private static void RestoreHeldQuietly(string save, string directory, SaveSidecar sidecar, ModFingerprint current)
	{
		try
		{
			RestoreHeld(directory, sidecar, current);
		}
		catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
		{
			GD.PushWarning($"[mod-save] held records of '{save}' could not be restored: {e.Message}");
		}
	}

	/// <summary>
	/// Puts back the held records of every mod in <paramref name="current"/>, into the main save, the
	/// fail-quest save and the player store, and drops the hold.
	/// </summary>
	private static void RestoreHeld(string directory, SaveSidecar sidecar, ModFingerprint current)
	{
		if (sidecar.Mods is not { } mods || mods.Held.Count == 0)
		{
			return;
		}

		var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (ModFingerprint.Mod mod in current.Mods)
		{
			enabled.Add(mod.Name);
		}

		// A LOAD IS NOT A SAVE: the slot keeps its times, so it keeps its place in the load list.
		Engine_SaveSlotTimes? times = Engine_SaveSlotTimes.Capture(directory);
		try
		{
			PutHeldBack(directory, sidecar, mods, enabled);
		}
		finally
		{
			times?.Restore();
		}
	}

	private static void PutHeldBack(string directory, SaveSidecar sidecar, SaveSidecar.ModsLayer mods, HashSet<string> enabled)
	{
		// The records the enabled mods add (the mount's live set): a missing mod's hold gives those back.
		var providedNow = new HashSet<uint>();
		foreach ((string name, IReadOnlyCollection<uint> records) in ModSaveStamp.RecordsByMod)
		{
			if (enabled.Contains(name)) providedNow.UnionWith(records);
		}

		List<string> restored = PutHeldBackFiles(directory, sidecar, mods, enabled, out List<string> heroless, providedNow);
		foreach (string name in heroless)
		{
			GD.PushWarning($"[mod-save] '{Path.GetFileName(directory)}' has no hero to give {name}'s held records back to");
		}

		if (restored.Count != 0)
		{
			GD.Print($"[mod-save] '{Path.GetFileName(directory)}': held records of {string.Join(", ", restored)} put back");
		}
	}

	/// <summary>
	/// True when <paramref name="carried"/> (the item records a file had) holds EVERY item record of
	/// <paramref name="held"/>'s file part (the hero's and other entities' inventory; not its fail-quest
	/// part) and there is at least one.
	/// </summary>
	private static bool AllItemsIn(SaveSidecar.HeldRecords held, HashSet<uint>? carried)
	{
		if (carried is null)
		{
			return false;
		}

		var wanted = new HashSet<uint>();
		AddItemRecords(wanted, held);
		foreach (SaveSidecar.HeldEntity other in held.Entities)
		{
			AddItemRecords(wanted, other.Held);
		}

		return wanted.Count != 0 && wanted.IsSubsetOf(carried);
	}

	private static void AddItemRecords(HashSet<uint> into, SaveSidecar.HeldRecords held)
	{
		foreach (SaveNode item in held.Inventory)
		{
			if (item.Child("RecordID")?.Text is uint r && r != 0u)
			{
				into.Add(r);
			}
		}
	}

	/// <summary>
	/// <see cref="RestoreHeld"/>'s files: every held record of a mod in <paramref name="enabled"/> back where it
	/// was taken from, the hold dropped and the sidecar written. Returns the mods put back; a mod whose
	/// main save has no hero stays held (<paramref name="heroless"/>). A mod NOT enabled gives back only the
	/// items whose records an enabled mod still provides (<paramref name="providedNow"/>: a record two mods
	/// add is held under one of them, so it comes back when either is enabled); the rest stays held.
	/// </summary>
	public static List<string> PutHeldBackFiles(string directory, SaveSidecar sidecar, SaveSidecar.ModsLayer mods,
		ISet<string> enabled, out List<string> heroless, ISet<uint>? providedNow = null)
	{
		var restored = new List<string>();
		heroless = new List<string>();
		SaveStream? stream = null;
		SaveStream? failQuestStream = null;
		// What each file carried as read, before any put-back of this pass. ALL mods' put-backs for a file
		// are written in one write, so after a crash before the sidecar write either all of them are in the
		// file or none: a hold's part is "already restored" only when all its items are in this snapshot.
		// (A snapshot, not the live stream: mod A's freshly restored items must not hide mod B's, and two
		// mods may share a record.)
		HashSet<uint>? mainSnapshot = null;
		HashSet<uint>? failQuestSnapshot = null;
		string main = Path.Combine(directory, EntityFiles[0]);
		string failQuestFile = Path.Combine(directory, EntityFiles[1]);
		string store = Path.Combine(directory, SaveSidecar.PlayerStateFiles[0]);
		string storeText = File.Exists(store) ? File.ReadAllText(store) : string.Empty;
		bool storeChanged = false;
		var kept = new Dictionary<string, SaveSidecar.HeldRecords>(StringComparer.Ordinal);
		// Records this pass gives back: every enabled hold's, then each missing mod's given-back part. A sidecar
		// written before a shared record had one owner holds it under BOTH mods; it must come back once.
		var givenBack = new HashSet<uint>();
		foreach ((string name, SaveSidecar.HeldRecords held) in mods.Held)
		{
			if (enabled.Contains(name)) givenBack.UnionWith(HeldRecordIds(held));
		}

		foreach ((string name, SaveSidecar.HeldRecords held) in mods.Held)
		{
			if (!enabled.Contains(name))
			{
				// The part another, enabled mod still provides comes back (once); the rest of the hold stays.
				if (providedNow is not { Count: > 0 })
				{
					continue;
				}

				var ids = new HashSet<uint>(HeldRecordIds(held));
				var provided = new HashSet<uint>(ids);
				provided.IntersectWith(providedNow);
				if (provided.Count == 0)
				{
					continue;
				}

				var give = new HashSet<uint>(provided);
				give.ExceptWith(givenBack);
				if (give.Count != 0 && !PutFilesBack(ModSaveFilter.Part(held, give)))
				{
					heroless.Add(name);
					continue;
				}

				givenBack.UnionWith(give);
				ids.ExceptWith(providedNow);
				SaveSidecar.HeldRecords left = ModSaveFilter.Part(held, ids);
				left.Title = held.Title;
				left.Version = held.Version;
				left.Player = held.Player;
				kept[name] = left;
				continue;
			}

			if (!PutFilesBack(held))
			{
				heroless.Add(name);
				continue;
			}

			if (held.Player.TryGetValue("1", out Dictionary<string, string>? values) && values.Count != 0)
			{
				storeText = ModSaveFilter.RestorePlayerStore(storeText, values);
				storeChanged = true;
			}

			restored.Add(name);
		}

		if (restored.Count == 0 && kept.Count == 0)
		{
			return restored;
		}

		stream?.WriteFile(main);
		failQuestStream?.WriteFile(failQuestFile);

		if (storeChanged)
		{
			Refii.Launcher.Core.AtomicFile.WriteAllText(store, storeText, new System.Text.UTF8Encoding(false));
		}

		foreach (string name in restored)
		{
			mods.Held.Remove(name);
		}

		foreach ((string name, SaveSidecar.HeldRecords left) in kept)
		{
			if (left.IsEmpty) mods.Held.Remove(name);
			else mods.Held[name] = left;
		}

		sidecar.Write(directory);
		return restored;

		// A hold's records back into the entity files (not the player store); false when the main save has no hero.
		bool PutFilesBack(SaveSidecar.HeldRecords held)
		{
			if ((held.Inventory.Count != 0 || held.Worn.Count != 0 || held.Melee != 0 || held.Ranged != 0 || held.Entities.Count != 0) &&
				File.Exists(main) && Refii.Core.Engine_TitleGame.Active.FiltersSaveRecords)
			{
				if (stream is null)
				{
					stream = SaveStream.ReadFile(main);
					mainSnapshot = ModSaveFilter.RecordsIn(stream);
				}

				// IDEMPOTENT: after a successful hold the save never carries a held mod's records (every save
				// strips them), so a file that already has all of this hold's items was put back before and the
				// sidecar write that drops the hold did not happen (a crash, or a failed write). Restoring again
				// would duplicate the items: count the mod as restored and drop its hold.
				if (!AllItemsIn(held, mainSnapshot) && !ModSaveFilter.Restore(stream, held))
				{
					return false;
				}
			}

			if (held.FailQuest is { IsEmpty: false } failQuest && File.Exists(failQuestFile) &&
				Refii.Core.Engine_TitleGame.Active.FiltersSaveRecords)
			{
				if (failQuestStream is null)
				{
					failQuestStream = SaveStream.ReadFile(failQuestFile);
					failQuestSnapshot = ModSaveFilter.RecordsIn(failQuestStream);
				}

				if (!AllItemsIn(failQuest, failQuestSnapshot))
				{
					ModSaveFilter.Restore(failQuestStream, failQuest);
				}
			}

			return true;
		}
	}

	/// <summary>Every record id a hold carries: its items, worn modifiers, weapon ids, other entities' and its fail-quest part.</summary>
	private static IEnumerable<uint> HeldRecordIds(SaveSidecar.HeldRecords held)
	{
		var ids = new HashSet<uint>();
		AddItemRecords(ids, held);
		foreach ((uint record, _) in held.Worn) ids.Add(record);
		if (held.Melee != 0) ids.Add(held.Melee);
		if (held.Ranged != 0) ids.Add(held.Ranged);
		foreach (SaveSidecar.HeldEntity other in held.Entities) ids.UnionWith(HeldRecordIds(other.Held));
		if (held.FailQuest is { } failQuest) ids.UnionWith(HeldRecordIds(failQuest));
		return ids;
	}

	// ---------------------------------------------------------------- the stamp

	/// <summary>
	/// A written package (`player=N,name='X'`, `,partner=1` for the couch partner's): the sidecar beside it
	/// re-stamped with the running set and the hero it now holds (player N's).
	/// </summary>
	public static void OnSaveWritten(string fields)
	{
		string name = string.Empty;
		int player = 0;
		bool partner = false;
		foreach ((string key, object value) in RefiiHost.ParseFieldsPlain(fields))
		{
			if (key == "name" && value is string s) name = s;
			if (key == "player" && value is double d) player = (int)d;
			if (key == "player" && value is long l) player = (int)l;
			if (key == "partner" && value is long p) partner = p != 0;
			if (key == "partner" && value is double q) partner = q != 0;
		}

		if (name.Length == 0)
		{
			return;
		}

		// A hero package alone (player two's new save in Fable 3 holds no world) is still the hero's save.
		string? directory = Engine_SaveDirectory.Find(UserDataRoot, name) ?? Engine_SaveDirectory.FindPackage(UserDataRoot, name);
		if (directory is null)
		{
			GD.PushWarning($"[mod-save] save '{name}' (player {player}) written but no folder found under {UserDataRoot}; not stamped");
			return;
		}

		try
		{
			SaveSidecar.ModsLayer? previous = SaveSidecar.Read(directory).Mods;
			SaveSidecar stamped = Stamp(directory, player, name, partner);
			GD.Print($"[mod-save] '{name}' (player {player}) stamped{(stamped.Refii?.PartnerSave == true ? " as the couch partner's save" : string.Empty)}");
			if (stamped.Mods is { Set.Count: > 0 } running && Refii.Core.Engine_TitleGame.Active.FiltersSaveRecords)
			{
				SaveSidecar.HeldRecords held = HoldOnSave(directory, running.Set, previous);
				if (!held.IsEmpty)
				{
					GD.Print($"[mod-save] '{name}': mod records held beside the save ({held.Inventory.Count} item(s), {held.Worn.Count} worn, " +
						$"{held.Entities.Count} other holder(s){(held.FailQuest is { IsEmpty: false } ? ", the fail-quest save's too" : string.Empty)})");
				}
			}
		}
		catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
		{
			GD.PushWarning($"[mod-save] '{name}' could not be stamped: {e.Message}");
		}
	}

	/// <summary>
	/// Writes the sidecar for the save in <paramref name="directory"/> under the running set; with a
	/// player, the save now holds that player's hero (its character and unlocks,
	/// <see cref="Refii.Achievements.Engine_Achievements.StampSave"/>) and is the couch partner's save
	/// exactly when <paramref name="partner"/> says so; without one its mark is kept.
	/// </summary>
	public static SaveSidecar Stamp(string directory, int player = 0, string save = "", bool partner = false)
	{
		SaveSidecar sidecar = SaveSidecar.Read(directory);
		SaveSidecar.CharacterLayer? held = sidecar.Refii?.Character;
		bool partnerSave = player is 1 or 2 ? partner : sidecar.Refii?.PartnerSave ?? false;
		sidecar.Refii = new SaveSidecar.RefiiLayer
		{
			Build = ModApi.Version.ToString(System.Globalization.CultureInfo.InvariantCulture),
			Written = SaveSidecar.Now(),
			Character = held,
			PartnerSave = partnerSave,
		};
		if (player is 1 or 2)
		{
			Refii.Achievements.Engine_Achievements.StampSave(sidecar, player,
				save.Length != 0 ? save : Path.GetFileName(directory));
		}
		SaveSidecar.ModsLayer current = ModSaveStamp.Restamp(sidecar.Mods, ModSaveStamp.Current());
		sidecar.Mods = current.Set.Count != 0 || current.Held.Count != 0 ? current : null;
		// The title's external mod manager, as applied to the install now: present or not,
		// re-stamped every save.
		if (Refii.Core.Engine_TitleGame.Active.ExternalMods is { } external)
		{
			if (external.StampNow() is { } stamped)
			{
				sidecar.Layers[external.Layer] = stamped;
			}
			else
			{
				sidecar.Layers.Remove(external.Layer);
			}
		}
		sidecar.Write(directory);

		// The guest wrote a new main save: the unfiltered copy of the old one is stale.
		string unfiltered = Path.Combine(directory, UnfilteredName);
		if (File.Exists(unfiltered))
		{
			File.Delete(unfiltered);
		}

		return sidecar;
	}

	// ---------------------------------------------------------------- after the load

	/// <summary>`save_loaded`: a filtered load drops the missing mods' RefiiModSave keys in the game VM.</summary>
	public static void OnSaveLoaded()
	{
		string chunk;
		lock (Lock)
		{
			chunk = _luaClear;
			_luaClear = string.Empty;
		}

		if (chunk.Length != 0)
		{
			HostBridge.PostModCommand("run_lua " + chunk);
		}
	}
}
