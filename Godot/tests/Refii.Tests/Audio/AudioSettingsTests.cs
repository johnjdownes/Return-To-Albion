namespace Refii.Tests.Audio;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Refii.Audio;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// THE AUDIO OPTIONS (9B-3 AAA-31, AAA-17): their reading, the volume curve, when the game is silent, each
/// dynamic range's compressor, the device fallback and choices, and the mixer on Godot's Master bus.
/// </summary>
[TestSuite]
public class AudioSettingsTests
{
	[TestCase]
	public void TheOptionsReadTheirWordsAndHoldTheirRanges()
	{
		Engine_AudioSettings.Settings read = Engine_AudioSettings.From(new Dictionary<string, string>
		{
			[Engine_AudioSettings.DeviceKey] = "\"Headset (USB)\"",
			[Engine_AudioSettings.MuteKey] = "true",
			[Engine_AudioSettings.MuteUnfocusedKey] = "true",
			[Engine_AudioSettings.MonoKey] = "true",
			[Engine_AudioSettings.MasterVolumeKey] = "250",
			[Engine_AudioSettings.DynamicRangeKey] = "Night",
		});
		AssertThat(read).IsEqual(new Engine_AudioSettings.Settings("Headset (USB)", true, true, true, 100,
			Engine_AudioSettings.DynamicRange.Night));
		AssertThat(Engine_AudioSettings.From(new Dictionary<string, string>())).IsEqual(Engine_AudioSettings.Settings.Default);
		AssertThat(Engine_AudioSettings.From(new Dictionary<string, string> { [Engine_AudioSettings.DeviceKey] = "  " }).Device)
			.IsEqual(Engine_AudioSettings.DefaultDevice);
		AssertThat(Engine_AudioSettings.RangeOf("headphones")).IsEqual(Engine_AudioSettings.DynamicRange.Headphones);
		AssertThat(Engine_AudioSettings.RangeOf("loud")).IsEqual(Engine_AudioSettings.DynamicRange.HomeTheater);
	}

	[TestCase]
	public void TheVolumeFollowsTheEarAndZeroIsSilence()
	{
		AssertThat(Engine_AudioSettings.VolumeDb(100)).IsEqualApprox(0f, 1e-5f);
		AssertThat(Engine_AudioSettings.VolumeDb(50)).IsEqualApprox(-6.0206f, 1e-3f);
		AssertThat(Engine_AudioSettings.VolumeDb(0)).IsEqual(-80f);
		AssertThat(Engine_AudioSettings.VolumeDb(-10)).IsEqual(-80f);
		AssertThat(Engine_AudioSettings.VolumeDb(400)).IsEqualApprox(0f, 1e-5f);
	}

	[TestCase]
	public void TheGameIsSilentWhenMutedAtZeroOrInTheBackgroundWithThatOn()
	{
		var plain = Engine_AudioSettings.Settings.Default;
		AssertThat(Engine_AudioSettings.Silent(plain, true)).IsFalse();
		AssertThat(Engine_AudioSettings.Silent(plain, false)).IsFalse();
		AssertThat(Engine_AudioSettings.Silent(plain with { Mute = true }, true)).IsTrue();
		AssertThat(Engine_AudioSettings.Silent(plain with { MasterVolume = 0 }, true)).IsTrue();
		AssertThat(Engine_AudioSettings.Silent(plain with { MuteUnfocused = true }, true)).IsFalse();
		AssertThat(Engine_AudioSettings.Silent(plain with { MuteUnfocused = true }, false)).IsTrue();
	}

	[TestCase]
	public void HomeTheatreLeavesTheMixAloneAndNightNarrowsItMost()
	{
		var home = Engine_AudioSettings.CompressionFor(Engine_AudioSettings.DynamicRange.HomeTheater);
		var phones = Engine_AudioSettings.CompressionFor(Engine_AudioSettings.DynamicRange.Headphones);
		var night = Engine_AudioSettings.CompressionFor(Engine_AudioSettings.DynamicRange.Night);
		AssertThat(home.Enabled).IsFalse();
		AssertThat(phones.Enabled && night.Enabled).IsTrue();
		AssertThat(night.Ratio > phones.Ratio).IsTrue();
		AssertThat(night.ThresholdDb < phones.ThresholdDb).IsTrue();
		AssertThat(night.GainDb > phones.GainDb).IsTrue();
		AssertThat(phones.CeilingDb < 0f && night.CeilingDb < 0f).IsTrue();
	}

	[TestCase]
	public void AnUnpluggedDeviceFallsBackToTheDefaultAndKeepsItsPlaceInTheList()
	{
		string[] devices = { "Default", "Speakers", "Headset (USB)" };
		AssertThat(Engine_AudioSettings.ResolveDevice("Headset (USB)", devices)).IsEqual("Headset (USB)");
		AssertThat(Engine_AudioSettings.ResolveDevice("Headset (Bluetooth)", devices)).IsEqual("Default");
		AssertThat(Engine_AudioSettings.ResolveDevice("headset (usb)", devices)).IsEqual("Default");

		List<RuntimeCVarOption> options = RuntimeSettingsModel.AudioDeviceOptions(devices, "Headset (Bluetooth)");
		AssertThat(options.Select(o => o.Value).ToList())
			.ContainsExactly("Default", "Speakers", "Headset (USB)", "Headset (Bluetooth)");
		AssertThat(options.Last().Label).Contains("not connected");
		AssertThat(RuntimeSettingsModel.AudioDeviceOptions(devices, "Speakers").Count).IsEqual(3);
		AssertThat(RuntimeSettingsModel.AudioDeviceOptions(System.Array.Empty<string>(), null).Single().Value).IsEqual("Default");

		var inGame = Refii.Ui.Engine_UiAudioOptions.DeviceChoices(devices, null);
		AssertThat(inGame[0].Value).IsEqual("Default");
		AssertThat(inGame[0].Caption).IsNotEqual("REFII_SET_AUDIO_OUTPUT_DEVICE_DEFAULT");
		AssertThat(inGame[1].Caption).IsEqual("Speakers");
	}

	[TestCase, RequireGodotRuntime]
	public async Task TheMixerSetsTheMasterBusAndTakesItsEffectsAway()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		int before = AudioServer.GetBusEffectCount(0);
		float volumeBefore = AudioServer.GetBusVolumeDb(0);
		bool muteBefore = AudioServer.IsBusMute(0);
		var mixer = new Engine_AudioMixer();
		try
		{
			Engine_AudioSettings.Override(Engine_AudioSettings.Settings.Default with
			{
				MasterVolume = 50,
				Range = Engine_AudioSettings.DynamicRange.Night,
			});
			tree.Root.AddChild(mixer);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(AudioServer.GetBusEffectCount(0)).IsEqual(before + 3);
			AssertThat(AudioServer.GetBusVolumeDb(0)).IsEqualApprox(-6.0206f, 1e-3f);
			AssertThat(AudioServer.IsBusMute(0)).IsFalse();
			var compressor = (AudioEffectCompressor)AudioServer.GetBusEffect(0, before + 1);
			AssertThat(AudioServer.IsBusEffectEnabled(0, before + 1)).IsTrue();
			AssertThat(compressor.Ratio).IsEqualApprox(6f, 1e-5f);

			Engine_AudioSettings.Override(Engine_AudioSettings.Settings.Default with { MuteUnfocused = true });
			Engine_AudioMixer.SetFocused(false);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(AudioServer.IsBusMute(0)).IsTrue();
			AssertThat(AudioServer.IsBusEffectEnabled(0, before + 1)).IsFalse();

			// A stray unmute elsewhere lasts one frame.
			AudioServer.SetBusMute(0, false);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(AudioServer.IsBusMute(0)).IsTrue();

			Engine_AudioMixer.SetFocused(true);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(AudioServer.IsBusMute(0)).IsFalse();
		}
		finally
		{
			Engine_AudioMixer.SetFocused(true);
			mixer.QueueFree();
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			Engine_AudioSettings.Override(null);
			AudioServer.SetBusVolumeDb(0, volumeBefore);
			AudioServer.SetBusMute(0, muteBefore);
		}

		AssertThat(AudioServer.GetBusEffectCount(0)).IsEqual(before);
	}
}
