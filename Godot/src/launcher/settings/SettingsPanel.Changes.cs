using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Refii.Launcher.Core;
using Refii.Launcher.Native;

namespace Refii.Launcher;

/// <summary>The settings panel's Actions menu: undo, only what was changed, and settings as a file.</summary>
public partial class SettingsPanel
{
	/// <summary>Sets <paramref name="changes"/> together and shows them. The player can take them back with Undo.</summary>
	public void ApplyChanges(IReadOnlyDictionary<string, string> changes)
	{
		Build();
		string scaleBefore = _model.GetValueOrDefault(LauncherScale.UserScaleKey, string.Empty);
		_model.Apply(changes);
		Announce(changes, scaleBefore);
	}

	/// <summary>Whether any of ray tracing, DLSS, FSR 4 and Frame Generation is on, and what to change to turn them off.</summary>
	public IReadOnlyDictionary<string, string> ExperimentalGraphicsOff()
	{
		Build();
		return ExperimentalGraphics.WaysOff(_model.Values);
	}

	private void UndoLastChange()
	{
		IReadOnlyCollection<string> keys = _model.UndoKeys;
		if (keys.Count == 0)
		{
			return;
		}

		string scaleBefore = _model.GetValueOrDefault(LauncherScale.UserScaleKey, string.Empty);
		IReadOnlyDictionary<string, string> changed = _model.Undo();
		Announce(changed, scaleBefore);
		UpdateStatusText(keys.Count == 1
			? LauncherText.Format("settings.status.undone_one", SettingConflictRules.LabelOf(keys.First()))
			: LauncherText.Format("settings.status.undone_many", keys.Count));
	}

	private void Announce(IReadOnlyDictionary<string, string> changed, string scaleBefore)
	{
		Rebuild();
		foreach ((string key, string value) in changed)
		{
			if (key != LauncherScale.UserScaleKey)
			{
				NotifyCommitted(key, value);
			}
		}

		NotifyLauncherScale(scaleBefore);
	}

	private void BuildChangedByPlayer()
	{
		List<(SettingsTab Tab, string Section, List<RuntimeCVarDefinition> Rows)> changed =
			_model.ChangedByPlayer(_model.ShowDeveloperSettings);
		int count = changed.Sum(group => group.Rows.Count);
		_searchBannerLabel.Text = count switch
		{
			0 => LauncherText.Get("settings.changed.none"),
			1 => LauncherText.Get("settings.changed.one"),
			_ => LauncherText.Format("settings.changed.many", count),
		};
		BuildResultCards(changed);
	}

	private void SaveToFile() =>
		NativeFilePicker.OpenDirectory(LauncherText.Get("settings.file.save_title"), null, "settings_file", folder =>
		{
			try
			{
				UpdateStatusText(LauncherText.Format("settings.status.file_saved", SettingsFile.Write(folder, _model.Values, DateTime.Now)));
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				UpdateStatusText(LauncherText.Format("settings.status.file_failed", exception.Message));
			}
		});

	private void LoadFromFile() =>
		NativeFilePicker.OpenFile(LauncherText.Get("settings.file.load_title"), new[] { "*.toml ; Settings" }, null, "settings_file", path =>
		{
			Dictionary<string, string> values;
			int leftOut;
			try
			{
				(values, leftOut) = SettingsFile.Read(path);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				UpdateStatusText(LauncherText.Format("settings.status.file_failed", exception.Message));
				return;
			}

			Dictionary<string, string> changes = values
				.Where(pair => !GraphicsPresets.SameValue(_model.GetValueOrDefault(pair.Key, RuntimeCVarSet.DefaultOf(pair.Key)), pair.Value))
				.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
			if (changes.Count != 0)
			{
				ApplyChanges(changes);
			}

			string said = LauncherText.Format("settings.status.file_loaded", Path.GetFileName(path), changes.Count);
			UpdateStatusText(leftOut == 0 ? said : said + " " + LauncherText.Format("settings.status.file_left_out", leftOut));
		});
}
