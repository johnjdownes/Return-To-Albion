using System.Collections.Generic;
using System.Linq;

namespace Refii.Ui;

/// <summary>
/// THE AUDIO ROWS IN GAME (9B-3 AAA-31, AAA-17): output device, master volume, mute, mute in the background,
/// dynamic range and mono, on <see cref="Engine_UiSettingsPage"/>. Every row applies at once
/// (<see cref="Refii.Audio.Engine_AudioSettings"/>, <see cref="Refii.Audio.Engine_AudioMixer"/>). One page for
/// every title; the device names are the system's own.
/// </summary>
public sealed class Engine_UiAudioOptions : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:audio";

	/// <summary>The page's title, beside the game's own Audio page.</summary>
	public const string TitleKey = "REFII_AUDIO_OUTPUT";

	public static Engine_UiAudioOptions Page { get; } = new();

	private Engine_UiAudioOptions()
		: base("AudioOutput", TitleKey, PageRows())
	{
	}

	private static RowSpec Spec(string key) => new(key, "REFII_SET_" + Token(key), "REFII_SET_" + Token(key) + "_DESC");

	/// <summary>The device row's choices: the system's default in our words, then the devices by their own names.</summary>
	public static IReadOnlyList<Choice> DeviceChoices(IReadOnlyList<string> devices, string? stored) =>
		Refii.Launcher.Core.RuntimeSettingsModel.AudioDeviceOptions(devices, stored)
			.Select(option => option.Value == Refii.Audio.Engine_AudioSettings.DefaultDevice
				? new Choice(option.Value, Refii.Text.Engine_OwnWords.Say("REFII_SET_AUDIO_OUTPUT_DEVICE_DEFAULT"))
				: new Choice(option.Value, option.Value))
			.ToList();

	/// <summary>The page's rows, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => new[]
	{
		Spec(Refii.Audio.Engine_AudioSettings.DeviceKey) with
		{
			Choices = context => DeviceChoices(Refii.Launcher.Core.RuntimeSettingsModel.OutputDevices(),
				context.Values.TryGetValue(Refii.Audio.Engine_AudioSettings.DeviceKey, out string? device) ? device : null),
		},
		Spec(Refii.Audio.Engine_AudioSettings.MasterVolumeKey) with { Step = 5 },
		Spec(Refii.Audio.Engine_AudioSettings.MuteKey),
		Spec(Refii.Audio.Engine_AudioSettings.MuteUnfocusedKey),
		Spec(Refii.Audio.Engine_AudioSettings.DynamicRangeKey),
		Spec(Refii.Audio.Engine_AudioSettings.MonoKey),
	};
}
