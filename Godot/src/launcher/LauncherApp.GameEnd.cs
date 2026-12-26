using System;
using System.Collections.Generic;
using Godot;
using Refii.Core;
using Refii.Launcher.Core;

namespace Refii.Launcher;

/// <summary>What the launcher does when the game ends: keeps the play time, and says so when it did not end by itself.</summary>
public partial class LauncherApp
{
	private PlayTime? _playTime;
	private ProcessHandle? _startedGame;
	private Engine_Title? _startedTitle;
	private DateTime _startedUtc;

	private PlayTime PlayTimes => _playTime ??= new PlayTime(Engine_AppRoot.Path);

	/// <summary>How long <paramref name="title"/> has been played, for its card.</summary>
	private string PlayedText(Engine_Title title) => PlayTime.Describe(PlayTimes.Of(title).Seconds);

	private void NoteGameStarted(ProcessHandle handle, Engine_Title title)
	{
		_startedGame = handle;
		_startedTitle = title;
		_startedUtc = DateTime.UtcNow;
	}

	private void NoteGameEnded()
	{
		if (_startedTitle is not { } title)
		{
			Log("The game closed; the launcher is back.");
			return;
		}

		int? code = _startedGame?.ExitCode;
		DateTime started = _startedUtc;
		_startedGame = null;
		_startedTitle = null;
		GameEndCause cause = GameEnding.CauseOf(code, code is null or 0 ? string.Empty : GameEnding.LogTail(title.GodotLogPath, started), OperatingSystem.IsWindows());
		bool kept = PlayTimes.Add(title, started, DateTime.UtcNow, cause);
		Log(cause == GameEndCause.Normal
			? "The game closed; the launcher is back."
			: $"{title.Name} ended with an error ({cause}, code {GameEnding.CodeText(code!.Value)}); the launcher is back.");
		if (!kept)
		{
			Log("The play time could not be written down.");
		}

		if (cause != GameEndCause.Normal && !Unattended)
		{
			SayGameStopped(title, cause, code!.Value);
		}
	}

	/// <summary>Says what is known of a crash and offers what can be done about it.</summary>
	private void SayGameStopped(Engine_Title title, GameEndCause cause, int code)
	{
		string text = cause switch
		{
			GameEndCause.GraphicsDriver => LauncherText.Get("launcher.stopped.driver"),
			GameEndCause.OutOfMemory => LauncherText.Get("launcher.stopped.memory"),
			_ => LauncherText.Get("launcher.stopped.error"),
		};
		var choices = new List<ChoiceDialog.Choice>();
		IReadOnlyDictionary<string, string> off = _settingsPanel.ExperimentalGraphicsOff();
		if (off.Count != 0)
		{
			text += "\n\n" + LauncherText.Get("launcher.stopped.experimental");
			choices.Add(new ChoiceDialog.Choice(LauncherText.Get("launcher.stopped.turn_off"), () =>
			{
				_settingsPanel.ApplyChanges(off);
				Log("Ray tracing, DLSS, FSR 4, Frame Generation and NVIDIA Reflex are off now. Settings, Actions, Undo turns them back on.");
			}));
		}

		text += "\n\n" + LauncherText.Format("launcher.stopped.code", GameEnding.CodeText(code));
		choices.Add(new ChoiceDialog.Choice(LauncherText.Get("launcher.menu.save_test_report"), SaveTestReport));
		choices.Add(new ChoiceDialog.Choice(LauncherText.Get("launcher.menu.open_logs_folder"), () => OS.ShellOpen(title.LogsDirectory)));
		ShowChoice(new ChoiceDialog(null, LauncherScale.Font(LauncherTokens.BodySize), _baseStyle,
			LauncherText.Format("launcher.stopped.title", title.Name), text, choices)
		{
			CancelLabel = LauncherText.Get("launcher.menu.close"),
		});
	}
}
