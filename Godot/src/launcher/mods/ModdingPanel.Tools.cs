using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Refii.Launcher.Core;
using Refii.Mods;

namespace Refii.Launcher;

/// <summary>
/// THE MODDING TAB'S LOADOUTS, CONFLICT ORDER AND UPDATE CHECKS (9B-5a AAA-18): save the mods' on/off
/// and order under a name and put it back (<see cref="ModLoadouts"/>); see which mod wins over which
/// (<see cref="ModConflictOrder"/>); and check each mod's own update source (<see cref="ModUpdates"/>),
/// the player confirming each download, the saves backed up before it is installed. Launcher text,
/// English.
/// </summary>
public partial class ModdingPanel
{
	private OptionButton? _loadouts;
	private LineEdit? _loadoutName;
	private bool _checking;

	private void BuildToolsRow()
	{
		var tools = new HBoxContainer();
		tools.AddThemeConstantOverride("separation", 6);
		AddChild(tools);

		tools.AddChild(MakeLabel("Loadout:"));
		_loadouts = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = "A saved set of which mods are on and in what order." };
		Apply(_loadouts);
		tools.AddChild(_loadouts);
		var use = new Button { Text = "Use" };
		Apply(use);
		use.TooltipText = "Turn mods on and off and order them as the chosen loadout says.";
		use.Pressed += ApplyLoadout;
		tools.AddChild(use);
		var forget = new Button { Text = "Forget" };
		Apply(forget);
		forget.Pressed += DeleteLoadout;
		tools.AddChild(forget);
		_loadoutName = new LineEdit { PlaceholderText = "Loadout name", CustomMinimumSize = new Vector2(140, 0) };
		Apply(_loadoutName);
		tools.AddChild(_loadoutName);
		var save = new Button { Text = "Save Loadout" };
		Apply(save);
		save.TooltipText = "Keep the mods' on/off and order as they are now, under this name.";
		save.Pressed += SaveLoadout;
		tools.AddChild(save);

		var conflicts = new Button { Text = "Conflict Order…" };
		Apply(conflicts);
		conflicts.TooltipText = "Which enabled mod wins over which, and on how many files.";
		conflicts.Pressed += ShowConflictOrder;
		tools.AddChild(conflicts);

		var updates = new Button { Text = "Check for Updates" };
		Apply(updates);
		updates.TooltipText = "Ask each mod's own update source for a newer version. Nothing downloads without your OK.";
		updates.Pressed += () => CheckForUpdates(requested: true);
		tools.AddChild(updates);
		RefreshLoadouts();
	}

	private void RefreshLoadouts()
	{
		if (_loadouts is null)
		{
			return;
		}

		_loadouts.Clear();
		foreach (ModLoadouts.Loadout loadout in ModLoadouts.Read(_modsRoot))
		{
			_loadouts.AddItem(loadout.Name);
		}

		_loadouts.Disabled = _loadouts.ItemCount == 0;
		if (_loadouts.ItemCount == 0)
		{
			_loadouts.AddItem("none saved");
		}
	}

	private void SaveLoadout()
	{
		string name = _loadoutName?.Text.Trim() ?? string.Empty;
		if (name.Length == 0)
		{
			_statusMessage = "Type a name for the loadout first.";
			Rebuild();
			return;
		}

		ModLoadouts.Save(_modsRoot, name, _order);
		_loadoutName!.Text = string.Empty;
		_statusMessage = $"Loadout '{name}' saved: {_order.Enabled.Count} mod(s) on.";
		RefreshLoadouts();
		Rebuild();
	}

	private ModLoadouts.Loadout? ChosenLoadout()
	{
		if (_loadouts is null || _loadouts.Disabled || _loadouts.Selected < 0)
		{
			return null;
		}

		string name = _loadouts.GetItemText(_loadouts.Selected);
		return ModLoadouts.Read(_modsRoot).FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
	}

	private void ApplyLoadout()
	{
		if (ChosenLoadout() is not { } loadout)
		{
			return;
		}

		_order = ModLoadouts.Apply(loadout, _mods.Select(m => m.Name).ToList(), out List<string> missing);
		WriteOrder($"Loadout '{loadout.Name}' in use: {_order.Enabled.Count} mod(s) on." +
			(missing.Count == 0 ? string.Empty : " Not installed, so left out: " + string.Join(", ", missing) + "."));
	}

	private void DeleteLoadout()
	{
		if (ChosenLoadout() is not { } loadout)
		{
			return;
		}

		ModLoadouts.Delete(_modsRoot, loadout.Name);
		_statusMessage = $"Loadout '{loadout.Name}' forgotten.";
		RefreshLoadouts();
		Rebuild();
	}

	private void ShowConflictOrder()
	{
		List<ModConflictOrder.Pair> pairs = ModConflictOrder.Pairs(ModIndex.Predict(_order, _mods));
		string text = pairs.Count == 0
			? "No two enabled mods change the same file."
			: "The mod on the left is higher in the list, so its files are used:\n\n" + string.Join("\n", ModConflictOrder.Lines(pairs)) +
				"\n\nMove a mod up the list to let it win.";
		var dialog = new AcceptDialog { Title = "Conflict order", DialogText = text, DialogAutowrap = true, MinSize = new Vector2I(560, 0) };
		dialog.VisibilityChanged += () =>
		{
			if (!dialog.Visible)
			{
				dialog.QueueFree();
			}
		};
		DialogHost().AddChild(dialog);
		dialog.PopupCentered();
	}

	/// <summary>The once-a-day check, run when the tab opens: it only says what it found.</summary>
	private void MaybeCheckForUpdatesDaily() => CheckForUpdates(requested: false);

	private void CheckForUpdates(bool requested)
	{
		List<(string Mod, string Version, ModUpdateSource Source)> sources = ModUpdates.Sources(_mods);
		if (_checking || sources.Count == 0 || !ModUpdates.ShouldCheck(ModUpdates.LastCheck(_modsRoot), DateTime.UtcNow, requested))
		{
			if (requested && sources.Count == 0)
			{
				_statusMessage = "None of the installed mods names an update source.";
				Rebuild();
			}

			return;
		}

		_checking = true;
		if (requested)
		{
			_statusMessage = $"Checking {sources.Count} mod(s) for updates…";
			Rebuild();
		}

		string root = _modsRoot;
		_ = Task.Run(async () =>
		{
			var offers = new List<ModUpdateOffer>();
			var problems = new List<string>();
			foreach ((string mod, string version, ModUpdateSource source) in sources)
			{
				if (!ModUpdates.Validate(source, out string invalid))
				{
					problems.Add($"{mod}: {invalid}");
					continue;
				}

				string? answer = await GitHubApi.HttpGetAsync(ModUpdates.CheckAddress(source));
				if (answer is null)
				{
					problems.Add($"{mod}: its update source did not answer");
					continue;
				}

				if (ModUpdates.Read(source, mod, version, answer, out string reason) is { } offer)
				{
					offers.Add(offer);
				}
				else if (reason.Length != 0)
				{
					problems.Add($"{mod}: {reason}");
				}
			}

			try
			{
				ModUpdates.RecordCheck(root, DateTime.UtcNow);
			}
			catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException)
			{
				problems.Add("the check time could not be kept: " + exception.Message);
			}

			Callable.From(() => UpdatesChecked(offers, problems, requested)).CallDeferred();
		});
	}

	private void UpdatesChecked(List<ModUpdateOffer> offers, List<string> problems, bool requested)
	{
		if (!IsInstanceValid(this))
		{
			return;
		}

		_checking = false;
		foreach (string problem in problems)
		{
			GD.PushWarning("[mods] update check: " + problem);
		}

		if (offers.Count == 0)
		{
			if (requested)
			{
				_statusMessage = "Every mod with an update source is up to date." +
					(problems.Count == 0 ? string.Empty : " Some could not be checked: " + string.Join("; ", problems));
				Rebuild();
			}

			return;
		}

		_statusMessage = $"{offers.Count} mod update(s) available: " +
			string.Join(", ", offers.Select(o => $"{o.Mod} {o.Installed} → {o.Version}")) + ".";
		Rebuild();
		if (requested)
		{
			OfferUpdate(offers, 0);
		}
	}

	/// <summary>Asks about one offer at a time; each Yes downloads, checks the hash, backs up the saves and installs.</summary>
	private void OfferUpdate(List<ModUpdateOffer> offers, int index)
	{
		if (index >= offers.Count)
		{
			return;
		}

		ModUpdateOffer offer = offers[index];
		var dialog = new ConfirmationDialog
		{
			Title = "Mod update",
			DialogText = $"{offer.Mod} {offer.Version} is available (you have {(offer.Installed.Length == 0 ? "no version" : offer.Installed)}).\n\n" +
				$"Download it from {new Uri(offer.Download).Host}? It is checked against the SHA-256 its author gives, " +
				"and your saves are backed up before it is installed.",
			OkButtonText = "Download and install",
			CancelButtonText = "Not now",
			DialogAutowrap = true,
			MinSize = new Vector2I(560, 0),
		};
		bool answered = false;
		dialog.Confirmed += () =>
		{
			answered = true;
			DownloadUpdate(offer, () => OfferUpdate(offers, index + 1));
		};
		dialog.VisibilityChanged += () =>
		{
			if (!dialog.Visible)
			{
				dialog.QueueFree();
				if (!answered)
				{
					OfferUpdate(offers, index + 1);
				}
			}
		};
		DialogHost().AddChild(dialog);
		dialog.PopupCentered();
	}

	private void DownloadUpdate(ModUpdateOffer offer, Action next)
	{
		_statusMessage = $"Downloading {offer.Mod} {offer.Version}…";
		Rebuild();
		string root = _modsRoot;
		string ext = _selectedTitle.ModExtension;
		_ = Task.Run(async () =>
		{
			ModInstallResult result = await Refii.Launcher.Core.BackgroundWork.Guarded(
				() => ModInstaller.DownloadAsync(offer.Download, null, CancellationToken.None, root, ext),
				exception => ModInstallResult.Failed(exception.Message));
			string? refusal = null;
			if (result.Ok && !ModUpdates.Matches(result.Path, offer.Sha256))
			{
				refusal = "its SHA-256 does not match the one its author gives, so it was not installed";
			}

			if (result.Ok && refusal is null)
			{
				try
				{
					Refii.Save.Engine_SaveBackups.BeforePatch(Refii.Core.Engine_AppRoot.SavesDirectory, $"mod update {offer.Mod}", DateTime.Now);
				}
				catch (Exception exception) when (exception is System.IO.IOException or System.IO.InvalidDataException
					or UnauthorizedAccessException)
				{
					refusal = "the saves could not be backed up first (" + exception.Message + "), so it was not installed";
				}
			}

			Callable.From(() =>
			{
				if (!IsInstanceValid(this))
				{
					return;
				}

				if (!result.Ok || refusal is not null)
				{
					if (result.Ok)
					{
						ModInstaller.DiscardDownload(result.Path, root);
					}

					_statusMessage = $"{offer.Mod} {offer.Version}: " + (refusal ?? "the download failed: " + result.Error);
					Rebuild();
				}
				else
				{
					Install(result.Path, downloaded: true);
				}

				next();
			}).CallDeferred();
		});
	}
}
