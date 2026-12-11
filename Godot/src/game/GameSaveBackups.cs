using System;
using System.Threading.Tasks;
using Godot;
using Refii.Core;
using Refii.Mods;
using Refii.Save;

namespace Refii.Game;

/// <summary>
/// ROLLING SAVE BACKUPS (AAA-35): each save package the game writes is copied to its backups
/// (<see cref="Engine_SaveBackups.Take"/>), the newest <c>save_backups</c> kept, on a worker thread so
/// the game never waits on the copy. Every title alike: it follows the mod host's <c>save_written</c>.
/// </summary>
public sealed partial class GameSaveBackups : Node
{
	private RefiiHost? _host;
	private int _keep = Engine_SaveBackups.DefaultKeep;
	private Action<string, string>? _onConfigChanged;

	/// <summary>The copies in flight, one after another: a second save waits for the first's copy.</summary>
	private Task _last = Task.CompletedTask;

	public override void _Ready()
	{
		_keep = Engine_SaveBackups.KeepOf(Engine_RefiiConfig.Read(out _));
		_onConfigChanged = (name, value) =>
		{
			if (name == Engine_SaveBackups.Key)
			{
				_keep = Engine_SaveBackups.KeepOf(new System.Collections.Generic.Dictionary<string, string> { [name] = value });
			}
		};
		Engine_RefiiConfig.OnConfigChanged += _onConfigChanged;
	}

	public override void _ExitTree()
	{
		if (_onConfigChanged is not null)
		{
			Engine_RefiiConfig.OnConfigChanged -= _onConfigChanged;
			_onConfigChanged = null;
		}

		Bind(null);
	}

	public override void _Process(double delta) => Bind(ModGodot.Host);

	private void Bind(RefiiHost? host)
	{
		if (ReferenceEquals(host, _host))
		{
			return;
		}

		if (_host is not null && GodotObject.IsInstanceValid(_host))
		{
			_host.save_written -= OnSaveWritten;
		}

		_host = host;
		if (_host is not null)
		{
			_host.save_written += OnSaveWritten;
		}
	}

	private void OnSaveWritten(Godot.Collections.Dictionary e)
	{
		int keep = _keep;
		bool ok = !e.TryGetValue("ok", out Variant okValue) || okValue.AsBool();
		string save = e.TryGetValue("save", out Variant saveValue) ? saveValue.AsString() : string.Empty;
		if (keep <= 0 || !ok || RefiiHost.SaveDirectoryOf(save) is not { } directory)
		{
			return;
		}

		DateTime now = DateTime.Now;
		_last = _last.ContinueWith(_ =>
		{
			try
			{
				if (Engine_SaveBackups.Take(directory, keep, now) is { } backup)
				{
					GD.Print($"[saves] backup of {save} kept: {backup}");
				}
			}
			catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException)
			{
				GD.PushWarning($"[saves] backup of {save} failed: {exception.Message}");
			}
		}, TaskScheduler.Default);
	}
}
