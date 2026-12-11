using System;
using Godot;
using Refii.Core;
using Refii.Game;
using Refii.Mods;
using Refii.Save;
using Refii.Text;

namespace Refii.Titles.Fable2;

/// <summary>
/// FABLE II'S QUICKSAVE AND QUICKLOAD (AAA-35): F9 and F8 (<see cref="GameInput.QuickSaveAction"/>,
/// <see cref="GameInput.QuickLoadAction"/>), each through the game's own save and in-game reload as
/// the mod host offers them (<see cref="RefiiHost"/>: <c>can_save</c>, <c>save_game</c>,
/// <c>save_snapshot</c>, <c>load_snapshot</c>). The rules are <see cref="Engine_QuickSave"/>'s.
/// </summary>
/// <remarks>
/// While the bundled quicksave mod is enabled this stands down: the mod binds the same two keys the
/// other way round (F8 save, F9 load), and both answering one press would save and load at once.
/// The mod's snapshot is the one this keeps, so its quicksaves carry over.
/// </remarks>
public sealed partial class Fable2QuickSave : Node, IQuickSaveHost
{
	/// <summary>The bundled mod this stands down for.</summary>
	public const string BundledModName = "quicksave";

	private Engine_QuickSave? _machine;
	private RefiiHost? _host;
	private long _askId;
	private bool _saveWas;
	private bool _loadWas;
	private bool _standsDown;

	public override void _Ready()
	{
		_machine = new Engine_QuickSave(this);
		_standsDown = BundledModEnabled();
		if (_standsDown)
		{
			GD.Print("[quicksave] the bundled quicksave mod is enabled: its F8/F9 keys answer, not these");
		}
	}

	public override void _ExitTree() => Bind(null);

	public override void _Process(double delta)
	{
		if (_machine is null || _standsDown)
		{
			return;
		}

		Bind(ModGodot.Host);
		double now = Time.GetTicksMsec() / 1000.0;
		_machine.Tick(now);

		// A key typed into the dev menu, a rebind row or a text entry is not a quicksave.
		bool typing = GameDevMenu.KeyboardCaptured || Refii.Ui.Engine_UiInputCapture.Blocking || Refii.Ui.Engine_UiTextEntry.AnyOpen;
		bool save = !typing && GameInput.KeyActionHeld(GameInput.QuickSaveAction.Name);
		bool load = !typing && GameInput.KeyActionHeld(GameInput.QuickLoadAction.Name);
		if (_host is not null && save && !_saveWas)
		{
			_machine.PressSave(now);
		}
		else if (_host is not null && load && !_loadWas)
		{
			_machine.PressLoad();
		}

		_saveWas = save;
		_loadWas = load;
	}

	/// <summary>Follows the host: it comes up with the guest and may be replaced on a restart.</summary>
	private void Bind(RefiiHost? host)
	{
		if (ReferenceEquals(host, _host))
		{
			return;
		}

		if (_host is not null && GodotObject.IsInstanceValid(_host))
		{
			_host.reply -= OnReply;
			_host.save_written -= OnSaveWritten;
			_host.level_loaded -= OnLevelLoaded;
		}

		_host = host;
		if (_host is not null)
		{
			_host.reply += OnReply;
			_host.save_written += OnSaveWritten;
			_host.level_loaded += OnLevelLoaded;
		}
	}

	private void OnReply(long id, Godot.Collections.Dictionary result)
	{
		if (id == 0 || id != _askId)
		{
			return;
		}

		_askId = 0;
		bool able = result.TryGetValue("able", out Variant value) && value.AsBool();
		_machine?.Answered(able, Time.GetTicksMsec() / 1000.0);
	}

	private void OnSaveWritten(Godot.Collections.Dictionary e) =>
		_machine?.Written(e.TryGetValue("player", out Variant player) ? player.AsInt32() : 0,
			!e.TryGetValue("ok", out Variant ok) || ok.AsBool());

	private void OnLevelLoaded(Godot.Collections.Dictionary e)
	{
		_askId = 0;
		_machine?.LevelLoaded(Engine_QuickSave.Clock);
	}

	private static bool BundledModEnabled()
	{
		try
		{
			string root = Refii.Assets.Engine_GameAssets.ModsRoot;
			if (string.IsNullOrEmpty(root) || !System.IO.Directory.Exists(root))
			{
				return false;
			}

			foreach (string name in ModSession.Resolve(root).Order.Enabled)
			{
				if (string.Equals(name, BundledModName, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}
		catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or FormatException)
		{
			GD.PushWarning($"[quicksave] could not read the mod order: {ex.Message}");
		}

		return false;
	}

	// ---- IQuickSaveHost: the mod host's surface ----

	bool IQuickSaveHost.InPlay => _host is not null && _host.in_play(1);

	bool IQuickSaveHost.InCoop => _host is not null && _host.coop_mode() != 0;

	bool IQuickSaveHost.InCutscene => _host is not null && _host.in_cutscene(1);

	long IQuickSaveHost.SnapshotTime(string key) => _host?.snapshot_time(key) ?? 0;

	bool IQuickSaveHost.AskCanSave()
	{
		_askId = _host?.query("can_save", new Godot.Collections.Array { 1 }) ?? 0;
		return _askId != 0;
	}

	void IQuickSaveHost.SaveGame() => _host?.save_game(1);

	bool IQuickSaveHost.TakeSnapshot(string key) => _host is not null && _host.save_snapshot(key);

	bool IQuickSaveHost.LoadSnapshot(string key) => _host is not null && _host.load_snapshot(key);

	void IQuickSaveHost.Notice(string wordKey, string? argument)
	{
		string text = argument is null ? Engine_OwnWords.Say(wordKey) : Engine_OwnWords.Say(wordKey, argument);
		GD.Print($"[quicksave] {wordKey}");
		_host?.notice(Engine_OwnWords.Say("REFII_QUICKSAVE_TITLE"), text, 3.0, 1);
	}
}
