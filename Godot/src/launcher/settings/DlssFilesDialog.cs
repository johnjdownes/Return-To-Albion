using System;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Refii.Launcher.Core;

namespace Refii.Launcher;

/// <summary>
/// Offers to download NVIDIA's files for DLSS and Frame Generation (<see cref="DlssFiles"/>): says what they are and
/// where they come from, then shows the download. Built in code like <see cref="UpscalerModelsDialog"/>.
/// </summary>
/// <remarks>
/// LAUNCHER ONLY, so English only. The worker touches no Godot object: it writes fields that <see cref="_Process"/>
/// reads. Cancel and Escape stop a running download; a click beside the dialog does not.
/// </remarks>
[Tool]
public partial class DlssFilesDialog : Control
{
	private const int PopupWidth = 520;

	private readonly SmartStyle _style;
	private readonly Font? _font;
	private readonly int _fontSize;
	private readonly Action _onInstalled;

	private Label _message = null!;
	private Button _install = null!;
	private Button _close = null!;

	private CancellationTokenSource? _download;
	private long _done;
	private long _total;
	private volatile string? _result;

	/// <summary>Where the files go. A seam for tests, as <see cref="Install"/> is.</summary>
	internal string Directory { get; set; } = Refii.Core.Engine_Rtx.LibraryDirectory;

	/// <summary>Fetches the files: <see cref="DlssFiles.InstallAsync(string, Action{long, long}?, CancellationToken)"/>.</summary>
	internal Func<string, Action<long, long>, CancellationToken, Task<string>> Install { get; set; } =
		static (directory, progress, cancel) => DlssFiles.InstallAsync(directory, progress, cancel);

	/// <summary>Creates the dialog; nothing is built until it enters the tree.</summary>
	/// <param name="style">The launcher's colours.</param>
	/// <param name="font">The launcher's font, or null for the theme's.</param>
	/// <param name="fontSize">The base font size.</param>
	/// <param name="onInstalled">Called on the main thread once the files are in place.</param>
	public DlssFilesDialog(SmartStyle style, Font? font, int fontSize, Action onInstalled)
	{
		_style = style;
		_font = font;
		_fontSize = fontSize;
		_onInstalled = onInstalled;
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
			if (_download is null && @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
			{
				QueueFree();
			}
		};
		AddChild(dim);

		var centre = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
		centre.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		AddChild(centre);

		var frame = new PanelContainer { CustomMinimumSize = new Vector2(PopupWidth, 0), MouseFilter = MouseFilterEnum.Stop };
		var box = new StyleBoxFlat
		{
			BgColor = _style.PopupBg,
			BorderColor = _style.Border,
			ShadowColor = new Color(0, 0, 0, 0.4f),
			ShadowSize = 12,
			ShadowOffset = new Vector2(0, 4),
			ContentMarginLeft = LauncherTokens.Sp4,
			ContentMarginRight = LauncherTokens.Sp4,
			ContentMarginTop = LauncherTokens.Sp3,
			ContentMarginBottom = LauncherTokens.Sp4,
		};
		box.SetCornerRadiusAll(LauncherTokens.RadiusMd);
		box.SetBorderWidthAll(1);
		frame.AddThemeStyleboxOverride("panel", box);
		centre.AddChild(frame);

		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", LauncherTokens.Sp3);
		frame.AddChild(column);

		Label title = AddLabel(column, "Install DLSS Files", _style.TabSelected);
		title.AddThemeFontSizeOverride("font_size", _fontSize + 3);
		AddLabel(column, "NVIDIA DLSS and Frame Generation need eight files that do not come with the game. " +
			$"This downloads them from NVIDIA's own page ({DlssFiles.DownloadMegabytes} MB) and puts them beside the game.", _style.Text);
		AddLabel(column, "You need a GeForce RTX card. The files are NVIDIA's, under NVIDIA's licence.", _style.TextDisabled);
		_message = AddLabel(column, string.Empty, _style.Text);
		_message.Visible = false;

		var footer = new HBoxContainer();
		footer.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		column.AddChild(footer);
		AddButton(footer, "Open NVIDIA's Page").Pressed += () => OS.ShellOpen(DlssFiles.PageUrl);
		footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		_close = AddButton(footer, "Cancel");
		_close.Pressed += Dismiss;
		_install = AddButton(footer, "Download and Install");
		_install.Pressed += Start;
	}

	/// <summary>Shows the worker's progress and picks up its result, on the main thread.</summary>
	public override void _Process(double delta)
	{
		if (_download is null)
		{
			return;
		}

		if (_result is not { } error)
		{
			long total = Interlocked.Read(ref _total);
			Say(total > 0 ? $"Downloading: {Interlocked.Read(ref _done) * 100 / total}%" : "Connecting...", _style.Text);
			return;
		}

		EndDownload();
		_install.Disabled = false;
		if (error.Length > 0)
		{
			_install.Text = "Try Again";
			Say(error, new Color("#ff6b6b"));
			return;
		}

		_install.Visible = false;
		_close.Text = "Done";
		Say("Installed. Choose NVIDIA DLSS as the Upscaler, or turn on Frame Generation, then start the game.", LauncherTokens.EmeraldLit);
		_onInstalled();
	}

	/// <inheritdoc/>
	public override void _ExitTree() => EndDownload();

	/// <inheritdoc/>
	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
		{
			GetViewport().SetInputAsHandled();
			Dismiss();
		}
	}

	private void Start()
	{
		var cancel = new CancellationTokenSource();
		_download = cancel;
		_result = null;
		_install.Disabled = true;
		Interlocked.Exchange(ref _done, 0);
		Interlocked.Exchange(ref _total, 0);

		string directory = Directory;
		CancellationToken token = cancel.Token;
		_ = Task.Run(async () =>
		{
			try
			{
				_result = await Install(directory, (done, total) =>
				{
					Interlocked.Exchange(ref _done, done);
					Interlocked.Exchange(ref _total, total);
				}, token).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				_result = "The download failed: " + exception.Message;
			}
		});
	}

	/// <summary>Stops a running download, whose worker then deletes what it had; otherwise closes the dialog.</summary>
	private void Dismiss()
	{
		if (_download is { IsCancellationRequested: false } running)
		{
			running.Cancel();
			return;
		}

		QueueFree();
	}

	private void EndDownload()
	{
		_download?.Cancel();
		_download?.Dispose();
		_download = null;
	}

	private void Say(string text, Color colour)
	{
		_message.Text = text;
		_message.AddThemeColorOverride("font_color", colour);
		_message.Visible = true;
	}

	private Label AddLabel(Container parent, string text, Color colour)
	{
		var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		Apply(label);
		label.AddThemeColorOverride("font_color", colour);
		parent.AddChild(label);
		return label;
	}

	private Button AddButton(Container parent, string text)
	{
		var button = new Button { Text = text, MouseDefaultCursorShape = CursorShape.PointingHand };
		Apply(button);
		parent.AddChild(button);
		return button;
	}

	private void Apply(Control control)
	{
		if (_font is not null)
		{
			control.AddThemeFontOverride("font", _font);
		}

		control.AddThemeFontSizeOverride("font_size", _fontSize);
	}
}
