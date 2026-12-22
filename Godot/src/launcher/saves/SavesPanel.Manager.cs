using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Refii.Core;
using Refii.Launcher.Core;
using Refii.Launcher.Native;
using Refii.Save;

namespace Refii.Launcher;

/// <summary>
/// THE SAVE AND PROFILE MANAGER (9B-5a AAA-35): the profile switcher (<see cref="Engine_SaveProfiles"/>),
/// export and import of the active profile as one zip (<see cref="Engine_SaveArchive"/>, the same
/// format Android writes), the pre-patch backups (<see cref="Engine_SaveBackups.BeforePatch"/>), and a
/// card per saved game (<see cref="Engine_SaveSlots"/>) with Rename, Clone, Delete and its rolling
/// backups. Launcher text, English.
/// </summary>
/// <remarks>
/// Everything that changes a save is refused while the game runs (it holds the save folder). Nothing
/// is erased by a click: Delete and Restore move the save they replace to the title's
/// <c>Backups/Deleted</c>, and an import exports the profile it replaces to <c>saves/Backups</c> first.
/// </remarks>
public partial class SavesPanel
{
	private OptionButton _profiles = null!;
	private LineEdit _newProfile = null!;
	private Button _switchProfile = null!;
	private Button _createProfile = null!;
	private Button _export = null!;
	private Button _import = null!;
	private OptionButton _prePatch = null!;
	private Button _restorePrePatch = null!;
	private readonly List<string> _profileIds = new();
	private readonly List<string> _prePatchFiles = new();
	private bool _working;

	private void BuildManager()
	{
		var profileRow = new HBoxContainer();
		profileRow.AddThemeConstantOverride("separation", 8);
		profileRow.AddChild(Styled(new Label { Text = "Profile:" }));
		_profiles = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		profileRow.AddChild(_profiles);
		_switchProfile = Styled(new Button { Text = "Play As This Profile" });
		_switchProfile.Pressed += SwitchProfile;
		profileRow.AddChild(_switchProfile);
		_newProfile = Styled(new LineEdit { PlaceholderText = "New profile name", CustomMinimumSize = new Vector2(LauncherScale.Px(180), 0) });
		profileRow.AddChild(_newProfile);
		_createProfile = Styled(new Button { Text = "New Profile" });
		_createProfile.Pressed += CreateProfile;
		profileRow.AddChild(_createProfile);
		AddChild(profileRow);

		var archiveRow = new HBoxContainer();
		archiveRow.AddThemeConstantOverride("separation", 8);
		_export = Styled(new Button { Text = "Export Saves (.zip)" });
		_export.Pressed += ExportSaves;
		archiveRow.AddChild(_export);
		_import = Styled(new Button { Text = "Import Saves (.zip)" });
		_import.Pressed += ImportSaves;
		archiveRow.AddChild(_import);
		archiveRow.AddChild(Styled(new Label { Text = "Pre-patch backup:" }));
		_prePatch = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		archiveRow.AddChild(_prePatch);
		_restorePrePatch = Styled(new Button { Text = "Restore" });
		_restorePrePatch.Pressed += RestorePrePatch;
		archiveRow.AddChild(_restorePrePatch);
		AddChild(archiveRow);
	}

	private void RefreshManager(bool gameRunning)
	{
		string root = Engine_AppRoot.SavesDirectory;
		Engine_SaveProfiles profiles = Engine_SaveProfiles.Load(root);
		_profiles.Clear();
		_profileIds.Clear();
		foreach (Engine_SaveProfiles.Profile profile in profiles.Profiles)
		{
			bool active = profile.Id == profiles.Active?.Id;
			_profiles.AddItem(active ? profile.Folder + " (playing)" : profile.Folder);
			_profileIds.Add(profile.Id);
			if (active)
			{
				_profiles.Select(_profiles.ItemCount - 1);
			}
		}

		_prePatch.Clear();
		_prePatchFiles.Clear();
		foreach (string zip in Engine_SaveBackups.ListPrePatch(root))
		{
			_prePatch.AddItem(Path.GetFileNameWithoutExtension(zip));
			_prePatchFiles.Add(zip);
		}

		if (_prePatchFiles.Count == 0)
		{
			_prePatch.AddItem("none yet");
		}

		bool locked = gameRunning || _working;
		_switchProfile.Disabled = locked || _profileIds.Count < 2;
		_createProfile.Disabled = locked;
		_export.Disabled = _working;
		_import.Disabled = locked;
		_prePatch.Disabled = _prePatchFiles.Count == 0;
		_restorePrePatch.Disabled = locked || _prePatchFiles.Count == 0;
		Styled(_profiles);
		Styled(_prePatch);
	}

	private void Say(string text)
	{
		_status.Text = text;
		GD.Print("[saves] " + text);
	}

	private void SwitchProfile()
	{
		int index = _profiles.Selected;
		if (_gameRunning || _working || index < 0 || index >= _profileIds.Count)
		{
			return;
		}

		Engine_SaveProfiles profiles = Engine_SaveProfiles.Load(Engine_AppRoot.SavesDirectory);
		profiles.ActiveId = _profileIds[index];
		profiles.Save();
		Engine_AppRoot.ForgetProfile();
		Say($"The games now play as profile \"{profiles.Active?.Folder}\".");
		Refresh(_gameRunning);
	}

	private void CreateProfile()
	{
		if (_gameRunning || _working)
		{
			return;
		}

		string name = _newProfile.Text.Trim();
		if (name.Length == 0)
		{
			Say("Type a name for the new profile first.");
			return;
		}

		Engine_SaveProfiles profiles = Engine_SaveProfiles.Load(Engine_AppRoot.SavesDirectory);
		Engine_SaveProfiles.Profile created = profiles.Create(name, provisional: false);
		profiles.Save();
		Engine_AppRoot.ForgetProfile();
		_newProfile.Text = string.Empty;
		Say($"Profile \"{created.Folder}\" created; the games now play as it. It starts with no saves.");
		Refresh(_gameRunning);
	}

	/// <summary>A name for a zip from the profile and the time, safe on every file system.</summary>
	private static string ExportName(string profileDirectory) =>
		$"Refii saves - {Path.GetFileName(profileDirectory)} - {DateTime.Now:yyyy-MM-dd HH-mm}.zip";

	private void ExportSaves()
	{
		// Exporting while the game runs stays allowed; beside another save job it does not.
		if (_working)
		{
			return;
		}

		string profile = Engine_AppRoot.SaveDirectory;
		if (!Engine_SaveArchive.HasSaveFiles(profile))
		{
			Say("This profile has no saves to export yet.");
			return;
		}

		NativeFilePicker.OpenDirectory("Export saves to...", null, "saves_export", directory =>
		{
			if (_working)
			{
				return;
			}

			RunWork($"Exporting to {directory}...", () =>
			{
				string zip = Path.Combine(directory, ExportName(profile));
				Engine_SaveArchive.Inspection what = Engine_SaveArchive.Export(profile, zip);
				return $"Exported {what.Heroes} saved game(s), {what.Files} files, to {zip}.";
			});
		});
	}

	private void ImportSaves()
	{
		if (_gameRunning || _working)
		{
			return;
		}

		NativeFilePicker.OpenFile("Import saves from...", new[] { "*.zip ; Save export" }, null, "saves_import", zip =>
		{
			if (_gameRunning || _working)
			{
				return;
			}

			RunWork($"Importing {Path.GetFileName(zip)}...", () => ImportInto(zip));
		});
	}

	private void RestorePrePatch()
	{
		int index = _prePatch.Selected;
		if (_gameRunning || _working || index < 0 || index >= _prePatchFiles.Count)
		{
			return;
		}

		string zip = _prePatchFiles[index];
		RunWork($"Restoring {Path.GetFileName(zip)}...", () => ImportInto(zip));
	}

	/// <summary>Replaces the active profile with a zip's saves, the profile as it was exported to saves/Backups first.</summary>
	private static string ImportInto(string zip)
	{
		string root = Engine_AppRoot.SavesDirectory;
		string profile = Engine_AppRoot.SaveDirectory;
		Engine_SaveArchive.Result result = Engine_SaveArchive.Import(zip, profile, () =>
		{
			string backup = Path.Combine(Engine_SaveBackups.PrePatchFolder(root),
				$"{DateTime.Now:yyyy-MM-dd HH-mm-ss} before import - {Path.GetFileName(profile)}.zip");
			Engine_SaveArchive.Export(profile, backup);
			return backup;
		});
		return $"Imported {result.Imported.Heroes} saved game(s)." +
			(result.Backup is { } kept ? $" The saves it replaced are kept in {kept}." : string.Empty);
	}

	/// <summary>Runs a slow save job off the launcher's thread, the buttons locked, and says how it went.</summary>
	private void RunWork(string starting, Func<string> work)
	{
		if (_working)
		{
			return;
		}

		_working = true;
		Say(starting);
		Refresh(_gameRunning);
		Task.Run(() =>
		{
			string said = string.Empty;
			try
			{
				said = work();
			}
			catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
			{
				said = "Not done: " + exception.Message;
			}
			catch (Exception exception)
			{
				GD.PushWarning($"[saves] background work failed: {exception}");
				said = "Not done: " + exception.Message;
			}
			finally
			{
				Callable.From(() =>
				{
					if (!IsInstanceValid(this))
					{
						return;
					}

					_working = false;
					Say(said);
					Refresh(_gameRunning);
				}).CallDeferred();
			}
		});
	}

	// ---- hero cards ----

	private void AddHeroCards(string profile, Engine_Title title, bool gameRunning)
	{
		List<Engine_SaveSlots.Slot> slots = Engine_SaveSlots.List(profile, title.TitleId);
		_rows.AddChild(Styled(new Label { Text = $"Saved games ({slots.Count} of {title.SaveSlots} slots):" }));
		if (slots.Count == 0)
		{
			_rows.AddChild(Styled(new Label { Text = "No saved games in this profile yet." }));
		}

		foreach (Engine_SaveSlots.Slot slot in slots)
		{
			_rows.AddChild(HeroCard(profile, title, slot, slots.Count, gameRunning));
		}
	}

	private Control HeroCard(string profile, Engine_Title title, Engine_SaveSlots.Slot slot, int used, bool gameRunning)
	{
		bool locked = gameRunning || _working;
		var card = new VBoxContainer();
		var top = new HBoxContainer();
		top.AddThemeConstantOverride("separation", 8);
		top.AddChild(Styled(new Label
		{
			Text = $"{slot.DisplayName} · {slot.Name} · {slot.Modified.ToLocalTime():yyyy-MM-dd HH:mm}",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			ClipText = true,
		}));
		var name = Styled(new LineEdit { Text = slot.DisplayName, CustomMinimumSize = new Vector2(LauncherScale.Px(160), 0), Editable = !locked });
		top.AddChild(name);
		var rename = Styled(new Button { Text = "Rename", Disabled = locked || slot.Header is null });
		rename.Pressed += () =>
		{
			if (_gameRunning || _working)
			{
				return;
			}

			Say(Engine_SaveSlots.Rename(slot, name.Text, out string error) ? $"{slot.Name} is now named \"{name.Text.Trim()}\"." : "Not renamed: " + error);
			Refresh(_gameRunning);
		};
		top.AddChild(rename);
		var clone = Styled(new Button { Text = "Clone", Disabled = locked || used >= title.SaveSlots });
		clone.Pressed += () =>
		{
			if (_gameRunning || _working)
			{
				return;
			}

			Engine_SaveSlots.Slot? copy = Engine_SaveSlots.Clone(profile, title.TitleId, slot, slot.DisplayName + " (copy)", title.SaveSlots, out string error);
			Say(copy is null ? "Not cloned: " + error : $"{slot.Name} cloned as {copy.Name}.");
			Refresh(_gameRunning);
		};
		top.AddChild(clone);
		var delete = Styled(new Button { Text = "Delete", Disabled = locked });
		delete.Pressed += () =>
		{
			if (_gameRunning || _working)
			{
				return;
			}

			string? moved = Engine_SaveSlots.Delete(profile, title.TitleId, slot, DateTime.Now, out string error);
			Say(moved is null ? "Not deleted: " + error : $"{slot.Name} is out of the game's list; it is kept in {moved} if you want it back.");
			Refresh(_gameRunning);
		};
		top.AddChild(delete);
		card.AddChild(top);

		List<Engine_SaveBackups.Backup> backups = Engine_SaveBackups.List(slot.Directory);
		if (backups.Count > 0)
		{
			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 8);
			row.AddChild(Styled(new Label { Text = "    Backups:" }));
			var choice = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, Disabled = locked };
			foreach (Engine_SaveBackups.Backup backup in backups)
			{
				choice.AddItem(Path.GetFileName(backup.Directory));
			}

			row.AddChild(Styled(choice));
			var restore = Styled(new Button { Text = "Restore", Disabled = locked });
			restore.Pressed += () =>
			{
				if (_gameRunning || _working)
				{
					return;
				}

				int index = Math.Clamp(choice.Selected, 0, backups.Count - 1);
				bool done = Engine_SaveBackups.Restore(profile, title.TitleId, backups[index], DateTime.Now, out string error);
				Say(done ? $"{slot.Name} is back as it was at {choice.GetItemText(index)}; the save it replaced is in Backups/Deleted."
					: "Not restored: " + error);
				Refresh(_gameRunning);
			};
			row.AddChild(restore);
			card.AddChild(row);
		}

		return card;
	}
}
