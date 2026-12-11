using System;
using Godot;

namespace Refii.Audio;

/// <summary>
/// THE AUDIO OPTIONS ON THE MASTER BUS (9B-3 AAA-31, AAA-17): applies <see cref="Engine_AudioSettings"/> where
/// every sound meets: the master volume and mute as the bus's gain and mute; mono as a stereo-enhance effect
/// with no side signal (on a stereo device: on surround each speaker already carries its own sound); the
/// dynamic range as a compressor and a hard limiter; the output device by name, checked every two seconds so a
/// headset that is unplugged and plugged back comes back. The window's focus comes from the window's own
/// handler (<see cref="SetFocused"/>). The mixer holds the bus to its settings every frame, so a stray
/// unmute elsewhere (the start-up music) cannot outlast one frame. Every title and platform.
/// </summary>
public partial class Engine_AudioMixer : Node
{
	private const double DeviceCheckSeconds = 2.0;

	private static Engine_AudioMixer? _instance;
	private static bool _focused = true;

	private AudioEffectStereoEnhance? _mono;
	private AudioEffectCompressor? _compressor;
	private AudioEffectHardLimiter? _limiter;
	private int _appliedGeneration = -1;
	private bool _appliedFocus = true;
	private double _deviceClock;

	/// <summary>Adds the mixer under the scene root once.</summary>
	public static void Ensure()
	{
		if (_instance is not null && IsInstanceValid(_instance))
		{
			return;
		}

		if (Engine.GetMainLoop() is not SceneTree tree || tree.Root is null)
		{
			return;
		}

		_instance = new Engine_AudioMixer { Name = "AudioMixer" };
		tree.Root.CallDeferred(Node.MethodName.AddChild, _instance);
	}

	/// <summary>Whether the game's window has focus, from the window's own focus handler.</summary>
	public static void SetFocused(bool focused) => _focused = focused;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		_mono = new AudioEffectStereoEnhance { PanPullout = 0f, TimePulloutMs = 0f, Surround = 0f };
		_compressor = new AudioEffectCompressor();
		_limiter = new AudioEffectHardLimiter();
		AudioServer.AddBusEffect(0, _mono);
		AudioServer.AddBusEffect(0, _compressor);
		AudioServer.AddBusEffect(0, _limiter);
		Apply(Engine_AudioSettings.Current, _focused);
		ApplyDevice(Engine_AudioSettings.Current.Device);
	}

	public override void _ExitTree()
	{
		for (int i = AudioServer.GetBusEffectCount(0) - 1; i >= 0; --i)
		{
			AudioEffect effect = AudioServer.GetBusEffect(0, i);
			if (effect == _mono || effect == _compressor || effect == _limiter)
			{
				AudioServer.RemoveBusEffect(0, i);
			}
		}

		if (_instance == this)
		{
			_instance = null;
		}
	}

	public override void _Process(double delta)
	{
		Engine_AudioSettings.Settings settings = Engine_AudioSettings.Current;
		if (_appliedGeneration != Engine_AudioSettings.Generation || _appliedFocus != _focused)
		{
			Apply(settings, _focused);
			ApplyDevice(settings.Device);
		}
		else if (AudioServer.IsBusMute(0) != Engine_AudioSettings.Silent(settings, _focused))
		{
			AudioServer.SetBusMute(0, Engine_AudioSettings.Silent(settings, _focused));
		}

		_deviceClock += delta;
		if (_deviceClock >= DeviceCheckSeconds)
		{
			_deviceClock = 0.0;
			ApplyDevice(settings.Device);
		}
	}

	private void Apply(Engine_AudioSettings.Settings settings, bool focused)
	{
		_appliedGeneration = Engine_AudioSettings.Generation;
		_appliedFocus = focused;
		AudioServer.SetBusVolumeDb(0, Engine_AudioSettings.VolumeDb(settings.MasterVolume));
		AudioServer.SetBusMute(0, Engine_AudioSettings.Silent(settings, focused));

		Engine_AudioSettings.Compression compression = Engine_AudioSettings.CompressionFor(settings.Range);
		if (_compressor is not null && _limiter is not null)
		{
			_compressor.Threshold = compression.ThresholdDb;
			_compressor.Ratio = compression.Ratio;
			_compressor.AttackUs = compression.AttackUs;
			_compressor.ReleaseMs = compression.ReleaseMs;
			_compressor.Gain = compression.GainDb;
			_limiter.CeilingDb = compression.CeilingDb;
		}

		SetEnabled(_mono, settings.Mono && AudioServer.GetBusChannels(0) == 1);
		SetEnabled(_compressor, compression.Enabled);
		SetEnabled(_limiter, compression.Enabled);
	}

	private static void SetEnabled(AudioEffect? effect, bool enabled)
	{
		if (effect is null)
		{
			return;
		}

		for (int i = 0; i < AudioServer.GetBusEffectCount(0); ++i)
		{
			if (AudioServer.GetBusEffect(0, i) == effect)
			{
				AudioServer.SetBusEffectEnabled(0, i, enabled);
				return;
			}
		}
	}

	private static void ApplyDevice(string wanted)
	{
		try
		{
			string device = Engine_AudioSettings.ResolveDevice(wanted, AudioServer.GetOutputDeviceList());
			if (!string.Equals(AudioServer.OutputDevice, device, StringComparison.Ordinal))
			{
				AudioServer.OutputDevice = device;
			}
		}
		catch (Exception)
		{
		}
	}
}
