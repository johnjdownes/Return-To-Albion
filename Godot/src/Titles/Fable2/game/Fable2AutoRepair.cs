using System;
using System.Collections.Generic;
using Godot;
using Refii.Core;
using Refii.Game;
using Refii.Host;

namespace Refii.Titles.Fable2;

/// <summary>
/// AUTO-REPAIR (9B-6a AAA-39, auto_repair_properties, off by default): every few seconds in play, reads each
/// local player's buildings and, when <see cref="Fable2AutoRepairRule"/> says so, runs the world map's own
/// Repair All for them — the same repair, bill and notice as the row on the map's property page.
/// </summary>
public sealed partial class Fable2AutoRepair : Node
{
	private const double PollSeconds = 5.0;

	private readonly Fable2AutoRepairRule[] _rules = { new(), new() };
	private bool _enabled;
	private double _clock;
	private Action<string, string>? _onConfigChanged;

	public override void _Ready()
	{
		_enabled = Engine_RefiiConfig.Bool(Engine_RefiiConfig.Read(out _), Fable2AutoRepairRule.Key, false);
		_onConfigChanged = (name, value) =>
		{
			if (name == Fable2AutoRepairRule.Key)
			{
				_enabled = Engine_RefiiConfig.Bool(new Dictionary<string, string> { [name] = value }, name, false);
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
	}

	public override void _Process(double delta)
	{
		_clock -= delta;
		if (!_enabled || _clock > 0)
		{
			return;
		}

		_clock = PollSeconds;
		bool inPlay = GameInput.Playing && HostBridge.IsInGame;
		double now = Time.GetTicksMsec() / 1000.0;
		for (int player = 1; player <= (CoopSession.LocalCoop ? 2 : 1); player++)
		{
			List<HostBridge.Property> properties = inPlay ? Fable2Bridge.GetProperties(player == 1 ? 0 : 2) : new();
			if (_rules[player - 1].Due(properties, now, _enabled, inPlay, CoopSession.IsClient))
			{
				GD.Print($"[auto-repair] player {player}: worn buildings, running Repair All");
				HostBridge.PostFrontEndAction($"Property:repairall:{player}");
			}
		}
	}
}
