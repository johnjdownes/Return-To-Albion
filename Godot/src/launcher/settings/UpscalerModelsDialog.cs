using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Refii.Launcher.Core;
using Refii.Launcher.Native;
using Refii.Textures;

namespace Refii.Launcher;

/// <summary>
/// The texture upscaler's model manager: which Real-ESRGAN models are installed, which one is in
/// use, downloading a catalog model, adding models from a folder, removing downloaded ones, and
/// switching back to the classical filter. Built in code like <see cref="HdrSettingsDialog"/>.
/// </summary>
/// <remarks>
/// LAUNCHER ONLY, so English only. The file work is <see cref="Engine_UpscalerModels"/> and the
/// settings edits are <see cref="UpscalerModelChoice"/>, both shared with the game's own lookup so
/// the "In use" line and what the game loads follow one rule.
///
/// A download runs on a worker (<see cref="UpscalerModelDownloader"/>), which never touches a Godot
/// object: it writes progress into fields this control polls in <see cref="_Process"/>, and the
/// result is picked up there too. Done or Escape cancels it; a click on the backdrop while it
/// runs is ignored with a note, so a stray click never stops a download silently.
/// </remarks>
[Tool]
public partial class UpscalerModelsDialog : Control
{
	private const int PopupWidth = 620;

	/// <summary>Shown when the backdrop is clicked while a download runs.</summary>
	internal const string DownloadRunningNote = "A download is running - press Cancel to stop it.";

	private readonly RuntimeSettingsModel _model;
	private readonly SmartStyle _style;
	private readonly Font? _font;
	private readonly int _fontSize;
	private readonly Action _onSave;

	private VBoxContainer _statusCol = null!;
	private VBoxContainer _installedCol = null!;
	private VBoxContainer _availableCol = null!;
	private Label _messageLabel = null!;

	private CancellationTokenSource? _download;
	private string _downloadingName = string.Empty;
	private Label? _downloadProgress;
	private long _downloadDone;
	private long _downloadTotal;
	private volatile bool _downloadFinished;
	private volatile string _downloadResult = string.Empty;

	/// <summary>The folder downloads and imports go to, and the only one Remove deletes from.</summary>
	/// <remarks>A seam for tests (an empty temporary folder); the launcher keeps the default.</remarks>
	internal string ModelsDirectory { get; set; } = Engine_UpscalerModels.ModelsDirectory;

	/// <summary>The folders listed as installed, in the game's search order.</summary>
	/// <remarks>A seam for tests, as <see cref="ModelsDirectory"/> is; the default is the game's own list.</remarks>
	internal IReadOnlyList<string> SearchDirectories { get; set; } = Engine_UpscalerModels.SearchDirectories;

	/// <summary>Creates the dialog; nothing is built until it enters the tree.</summary>
	/// <param name="model">The launcher's settings, saved after every change made here.</param>
	/// <param name="style">The launcher's colours.</param>
	/// <param name="font">The launcher's font, or null for the theme's.</param>
	/// <param name="fontSize">The base font size.</param>
	/// <param name="onSave">Called after a change is saved, so the settings page can refresh.</param>
	public UpscalerModelsDialog(
		RuntimeSettingsModel model,
		SmartStyle style,
		Font? font,
		int fontSize,
		Action onSave)
	{
		_model = model;
		_style = style;
		_font = font;
		_fontSize = fontSize;
		_onSave = onSave;
	}

	/// <inheritdoc/>
	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Stop;

		var dim = new ColorRect { Color = LauncherTokens.InkGlass };
		dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		dim.GuiInput += @event =>
		{
			if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
			{
				if (_download is not null)
				{
					// A click beside the dialog is too easy to make by accident to cancel a download on.
					Say(DownloadRunningNote, good: false);
					return;
				}

				Dismiss();
			}
		};
		AddChild(dim);

		var centre = new CenterContainer();
		centre.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		centre.MouseFilter = MouseFilterEnum.Ignore;
		AddChild(centre);

		var frame = new PanelContainer
		{
			CustomMinimumSize = new Vector2(PopupWidth, 0),
			MouseFilter = MouseFilterEnum.Stop,
		};
		var frameBox = new StyleBoxFlat
		{
			BgColor = _style.PopupBg,
			BorderColor = _style.Border,
			CornerRadiusBottomLeft = LauncherTokens.RadiusMd,
			CornerRadiusBottomRight = LauncherTokens.RadiusMd,
			CornerRadiusTopLeft = LauncherTokens.RadiusMd,
			CornerRadiusTopRight = LauncherTokens.RadiusMd,
			ShadowColor = new Color(0, 0, 0, 0.4f),
			ShadowSize = 12,
			ShadowOffset = new Vector2(0, 4),
			ContentMarginLeft = LauncherTokens.Sp4,
			ContentMarginRight = LauncherTokens.Sp4,
			ContentMarginTop = LauncherTokens.Sp3,
			ContentMarginBottom = LauncherTokens.Sp4,
		};
		frameBox.SetBorderWidthAll(1);
		frame.AddThemeStyleboxOverride("panel", frameBox);
		centre.AddChild(frame);

		var rootCol = new VBoxContainer();
		rootCol.AddThemeConstantOverride("separation", LauncherTokens.Sp3);
		frame.AddChild(rootCol);

		// 1. Title.
		var title = MakeLabel("Texture Upscaler Models");
		title.AddThemeColorOverride("font_color", _style.TabSelected);
		title.AddThemeFontSizeOverride("font_size", _fontSize + 3);
		rootCol.AddChild(title);

		// 2. Status.
		_statusCol = new VBoxContainer();
		_statusCol.AddThemeConstantOverride("separation", 2);
		rootCol.AddChild(_statusCol);
		rootCol.AddChild(new HSeparator());

		// 3. Installed.
		rootCol.AddChild(MakeHeading("Installed"));
		_installedCol = new VBoxContainer();
		_installedCol.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		rootCol.AddChild(_installedCol);
		rootCol.AddChild(new HSeparator());

		// 4. Available to download.
		rootCol.AddChild(MakeHeading("Available to download"));
		_availableCol = new VBoxContainer();
		_availableCol.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		rootCol.AddChild(_availableCol);
		rootCol.AddChild(new HSeparator());

		_messageLabel = MakeLabel(string.Empty);
		_messageLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_messageLabel.Visible = false;
		rootCol.AddChild(_messageLabel);

		// 5. Buttons.
		var footer = new HBoxContainer();
		footer.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		rootCol.AddChild(footer);

		var addBtn = MakeButton("Add from Folder...", "Copy .param and .bin model pairs from a folder into the models folder.");
		addBtn.Pressed += AddFromFolder;
		footer.AddChild(addBtn);

		var classicalBtn = MakeButton("Use Classical Filter", "Upscale textures with the classical filter instead of a neural model.");
		classicalBtn.Pressed += () =>
		{
			UpscalerModelChoice.UseClassical(_model.Values);
			SaveAndRefresh();
		};
		footer.AddChild(classicalBtn);

		var openBtn = MakeButton("Open Models Folder", "Open the folder downloaded and added models are kept in.");
		openBtn.Pressed += OpenModelsFolder;
		footer.AddChild(openBtn);

		footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		var doneBtn = new Button { Text = "Done" };
		Apply(doneBtn);
		doneBtn.AddThemeStyleboxOverride("normal", DoneBox(LauncherTokens.Emerald));
		doneBtn.AddThemeStyleboxOverride("hover", DoneBox(LauncherTokens.EmeraldLit));
		doneBtn.AddThemeStyleboxOverride("pressed", DoneBox(LauncherTokens.EmeraldLit));
		doneBtn.AddThemeColorOverride("font_color", LauncherTokens.Cream);
		doneBtn.AddThemeColorOverride("font_hover_color", Colors.White);
		doneBtn.Pressed += Dismiss;
		footer.AddChild(doneBtn);

		Refresh();
	}

	/// <summary>Picks up the worker's progress and result on the main thread.</summary>
	public override void _Process(double delta)
	{
		if (_download is null)
		{
			return;
		}

		if (_downloadFinished)
		{
			string error = _downloadResult;
			string name = _downloadingName;
			EndDownload();
			if (error.Length == 0)
			{
				Say($"Downloaded {name}. Press Use to switch to it.", good: true);
			}
			else
			{
				Say(error, good: false);
			}

			Refresh();
			return;
		}

		if (_downloadProgress is not null && IsInstanceValid(_downloadProgress))
		{
			long total = Interlocked.Read(ref _downloadTotal);
			long done = Interlocked.Read(ref _downloadDone);
			_downloadProgress.Text = total > 0 ? $"{Mb(done)} of {Mb(total)} MB" : "Connecting...";
		}
	}

	/// <inheritdoc/>
	public override void _ExitTree() => EndDownload();

	/// <inheritdoc/>
	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
		{
			Dismiss();
			GetViewport().SetInputAsHandled();
		}
	}

	/// <summary>Rebuilds the status, installed and available sections from the disk and the settings.</summary>
	private void Refresh()
	{
		Clear(_statusCol);
		Clear(_installedCol);
		Clear(_availableCol);

		// What the game will load, not just what the settings name: the game falls back to the first
		// model found when the configured one is missing, and this follows the same lookup.
		UpscalerEffectiveChoice effective = UpscalerModelChoice.Effective(_model.Values, SearchDirectories);
		bool library = Engine_UpscalerModels.LibraryPresent(Refii.Core.Engine_AppRoot.BinDirectory);
		AddLine(_statusCol, library
			? "Neural upscaler: installed"
			: "Neural upscaler: not installed in this build. Textures use the classical filter.");
		AddLine(_statusCol, effective.StatusLine);
		AddLine(_statusCol, "Changes apply the next time the game starts.", dim: true);
		if (RuntimeConfig.NormalizeBoolValue(_model.GetValueOrDefault("texture_upscaling_enabled", RuntimeCVarSet.DefaultOf("texture_upscaling_enabled"))) != "true")
		{
			AddLine(_statusCol, "Texture enhancement is off: turn on HD Enhanced Textures to use a model.", dim: true);
		}

		string modelsDirectory = ModelsDirectory;
		IReadOnlyList<Engine_UpscalerModels.UpscalerModelFiles> installed =
			Engine_UpscalerModels.List(SearchDirectories);
		var installedNames = new HashSet<string>(StringComparer.Ordinal);
		foreach (Engine_UpscalerModels.UpscalerModelFiles model in installed)
		{
			installedNames.Add(model.Name);
			_installedCol.AddChild(InstalledRow(model, modelsDirectory, effective));
		}

		if (installed.Count == 0)
		{
			AddLine(_installedCol, "No models installed.", dim: true);
		}

		foreach (UpscalerModelDownload download in UpscalerModelCatalog.Models)
		{
			if (!installedNames.Contains(download.Name))
			{
				_availableCol.AddChild(AvailableRow(download));
			}
		}

		if (_availableCol.GetChildCount() == 0)
		{
			AddLine(_availableCol, "Every model in the catalog is installed.", dim: true);
		}
	}

	private Control InstalledRow(Engine_UpscalerModels.UpscalerModelFiles model, string modelsDirectory, UpscalerEffectiveChoice effective)
	{
		bool downloaded = SamePath(model.Directory, modelsDirectory);
		// Ordinal is right on every system: both names are the file's on-disk name (List, and
		// Locate behind Effective, report that), whatever case the settings use.
		bool active = effective.Kind == UpscalerEffectiveKind.Neural && string.Equals(model.Name, effective.Model, StringComparison.Ordinal);
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", LauncherTokens.Sp2);

		var text = MakeLabel(
			$"{model.Name}   {model.Scale}x   {Mb(model.Bytes)} MB   {(downloaded ? "downloaded" : "beside the game")}" +
			(active ? "   In use" : string.Empty));
		text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		text.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		if (active)
		{
			text.AddThemeColorOverride("font_color", LauncherTokens.EmeraldLit);
		}

		row.AddChild(text);

		var use = MakeButton("Use", $"Upscale textures with {model.Name}.");

		// A model in use only as the fallback can still be pressed: Use then names it in the
		// settings, so adding the configured model later does not switch away from it.
		use.Disabled = active && effective.IsConfigured;
		use.Pressed += () => UseModel(model.Name);
		row.AddChild(use);

		if (downloaded)
		{
			var remove = MakeButton("Remove", $"Delete {model.Name} from the models folder.");
			remove.Pressed += () => ConfirmRemove(model.Name, modelsDirectory);
			row.AddChild(remove);
		}

		return row;
	}

	private Control AvailableRow(UpscalerModelDownload download)
	{
		var col = new VBoxContainer();
		col.AddThemeConstantOverride("separation", 2);

		var header = new HBoxContainer();
		header.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		var title = MakeLabel($"{download.Title}   ({download.Licence})");
		title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		header.AddChild(title);

		bool running = _download is not null && _downloadingName == download.Name;
		var progress = MakeLabel(running ? "Connecting..." : string.Empty);
		progress.AddThemeColorOverride("font_color", _style.TextDisabled);
		progress.Visible = running;
		header.AddChild(progress);

		var button = MakeButton(running ? "Cancel" : "Download", $"Download {download.Title} into the models folder.");
		if (!download.IsPublished)
		{
			button.Disabled = true;
			button.TooltipText = "This model has not been published yet.";
		}
		else if (_download is not null && !running)
		{
			// One download at a time.
			button.Disabled = true;
		}

		button.Pressed += () =>
		{
			if (_download is not null && _downloadingName == download.Name)
			{
				_download.Cancel();
				return;
			}

			StartDownload(download, button, progress);
		};
		header.AddChild(button);
		col.AddChild(header);

		var about = MakeLabel(download.About);
		about.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		about.AddThemeColorOverride("font_color", _style.TextDisabled);
		col.AddChild(about);

		if (!download.IsPublished)
		{
			var note = MakeLabel("Not published yet. You can add the files with Add from Folder.");
			note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			note.AddThemeColorOverride("font_color", _style.TextDisabled);
			col.AddChild(note);
		}

		if (running)
		{
			_downloadProgress = progress;
		}

		return col;
	}

	private void StartDownload(UpscalerModelDownload download, Button button, Label progress)
	{
		var cancel = new CancellationTokenSource();
		_download = cancel;
		_downloadingName = download.Name;
		_downloadProgress = progress;
		_downloadFinished = false;
		_downloadResult = string.Empty;
		Interlocked.Exchange(ref _downloadDone, 0);
		Interlocked.Exchange(ref _downloadTotal, 0);
		button.Text = "Cancel";
		progress.Text = "Connecting...";
		progress.Visible = true;
		_messageLabel.Visible = false;

		string modelsDirectory = ModelsDirectory;
		CancellationToken token = cancel.Token;

		// Off the main thread: the worker only writes these fields; _Process reads them.
		_ = Task.Run(async () =>
		{
			string result;
			try
			{
				result = await UpscalerModelDownloader.DownloadAsync(
					download,
					modelsDirectory,
					(done, total) =>
					{
						Interlocked.Exchange(ref _downloadDone, done);
						Interlocked.Exchange(ref _downloadTotal, total);
					},
					token).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				result = "The download failed: " + exception.Message;
			}

			_downloadResult = result;
			_downloadFinished = true;
		});
	}

	/// <summary>Cancels and disposes a running download; its worker finishes on its own and deletes its temporaries.</summary>
	private void EndDownload()
	{
		CancellationTokenSource? running = _download;
		_download = null;
		_downloadingName = string.Empty;
		_downloadProgress = null;
		if (running is null)
		{
			return;
		}

		try
		{
			running.Cancel();
		}
		catch (ObjectDisposedException)
		{
			// Already gone.
		}

		running.Dispose();
	}

	private void UseModel(string name)
	{
		try
		{
			UpscalerModelChoice.Use(_model.Values, name);
		}
		catch (ArgumentException)
		{
			Say($"'{name}' cannot be used: model names may only use letters, digits, '.', '_' and '-'.", good: false);
			return;
		}

		SaveAndRefresh();
	}

	private void ConfirmRemove(string name, string modelsDirectory)
	{
		var dialog = new ConfirmationDialog
		{
			Title = "Remove Model",
			DialogText = $"Delete {name} from the models folder? You can download or add it again later.",
			OkButtonText = "Remove",
			CancelButtonText = "Cancel",
			DialogAutowrap = true,
			MinSize = new Vector2I(LauncherScale.Px(480), 0),
		};
		dialog.Confirmed += () =>
		{
			try
			{
				Say(Engine_UpscalerModels.Remove(name, modelsDirectory) ? $"Removed {name}." : $"{name} was not in the models folder.", good: true);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				Say($"Could not remove {name}: {exception.Message}", good: false);
			}

			Refresh();
		};
		dialog.VisibilityChanged += () =>
		{
			if (!dialog.Visible)
			{
				dialog.QueueFree();
			}
		};
		AddChild(dialog);
		dialog.PopupCentered();
	}

	private void AddFromFolder()
	{
		NativeFilePicker.OpenDirectory("Add upscaler models from...", null, "upscaler_models_import", directory =>
		{
			if (!IsInstanceValid(this))
			{
				return;
			}

			UpscalerImportResult result = Engine_UpscalerModels.Import(directory, ModelsDirectory);
			if (result.AlreadyModelsFolder)
			{
				Say("That is already the models folder.", good: false);
			}
			else if (result.Imported.Count > 0)
			{
				Say("Added: " + string.Join(", ", result.Imported), good: true);
			}
			else if (result.Skipped.Count > 0)
			{
				var reasons = new List<string>();
				foreach (UpscalerImportSkip skip in result.Skipped)
				{
					reasons.Add($"{skip.Name} ({skip.Reason})");
				}

				Say("Nothing added: " + string.Join("; ", reasons), good: false);
			}
			else
			{
				Say("No .param/.bin pairs found in that folder.", good: false);
			}

			Refresh();
		});
	}

	private void OpenModelsFolder()
	{
		string directory = ModelsDirectory;
		try
		{
			Directory.CreateDirectory(directory);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			Say($"Could not create {directory}: {exception.Message}", good: false);
			return;
		}

		OS.ShellOpen(directory);
	}

	private void SaveAndRefresh()
	{
		_model.Save();
		_onSave();
		Refresh();
	}

	private void Dismiss()
	{
		EndDownload();
		QueueFree();
	}

	private void Say(string text, bool good)
	{
		_messageLabel.Text = text;
		_messageLabel.AddThemeColorOverride("font_color", good ? LauncherTokens.EmeraldLit : new Color("#ff6b6b"));
		_messageLabel.Visible = true;
	}

	private static string Mb(long bytes) => (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture);

	private static bool SamePath(string a, string b)
	{
		try
		{
			return string.Equals(
				Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
				Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
				OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static void Clear(Node node)
	{
		foreach (Node child in node.GetChildren())
		{
			node.RemoveChild(child);
			child.QueueFree();
		}
	}

	private void AddLine(VBoxContainer col, string text, bool dim = false)
	{
		Label label = MakeLabel(text);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		if (dim)
		{
			label.AddThemeColorOverride("font_color", _style.TextDisabled);
		}

		col.AddChild(label);
	}

	private Label MakeHeading(string text)
	{
		Label label = MakeLabel(text);
		label.AddThemeColorOverride("font_color", _style.TabSelected);
		return label;
	}

	private Button MakeButton(string text, string tooltip)
	{
		var button = new Button { Text = text, TooltipText = tooltip };
		Apply(button);
		return button;
	}

	private static StyleBoxFlat DoneBox(Color colour) => new()
	{
		BgColor = colour,
		CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
		CornerRadiusBottomRight = LauncherTokens.RadiusSm,
		CornerRadiusTopLeft = LauncherTokens.RadiusSm,
		CornerRadiusTopRight = LauncherTokens.RadiusSm,
		ContentMarginLeft = LauncherTokens.Sp4,
		ContentMarginRight = LauncherTokens.Sp4,
		ContentMarginTop = 4,
		ContentMarginBottom = 4,
	};

	private void Apply(Control control)
	{
		if (_font is not null)
		{
			control.AddThemeFontOverride("font", _font);
		}

		control.AddThemeFontSizeOverride("font_size", _fontSize);
		if (control is Button)
		{
			control.MouseDefaultCursorShape = CursorShape.PointingHand;
		}
	}

	private Label MakeLabel(string text)
	{
		var label = new Label { Text = text };
		Apply(label);
		label.AddThemeColorOverride("font_color", _style.Text);
		return label;
	}
}
