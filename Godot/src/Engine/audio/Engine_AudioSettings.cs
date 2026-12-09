using System;
using System.Collections.Generic;
using Refii.Core;

namespace Refii.Audio;

/// <summary>
/// THE AUDIO OPTIONS (9B-3 AAA-31, AAA-17): the output device, mute, mute while the window is in the
/// background, mono, the master volume and the dynamic range. Read once and again on each live change;
/// <see cref="Engine_AudioMixer"/> applies them to Godot's Master bus, which every sound reaches (the
/// game's own mix, its separate voices, movies and the start-up music). Every title and platform.
/// The pure parts (<see cref="From"/>, <see cref="VolumeDb"/>, <see cref="Silent"/>,
/// <see cref="CompressionFor"/>, <see cref="ResolveDevice"/>) carry the rules.
/// </summary>
public static class Engine_AudioSettings
{
	public const string DeviceKey = "audio_output_device";
	public const string MuteKey = "audio_mute";
	public const string MuteUnfocusedKey = "mute_unfocused";
	public const string MonoKey = "audio_mono";
	public const string MasterVolumeKey = "master_volume";
	public const string DynamicRangeKey = "audio_dynamic_range";

	/// <summary>The device Godot calls the system's own choice.</summary>
	public const string DefaultDevice = "Default";

	/// <summary>Every key read here, for the live listener.</summary>
	public static readonly string[] Keys =
	{
		DeviceKey, MuteKey, MuteUnfocusedKey, MonoKey, MasterVolumeKey, DynamicRangeKey,
	};

	/// <summary>How much of the game's loud-to-quiet range is kept.</summary>
	public enum DynamicRange
	{
		/// <summary>All of it, as the game mixes it: speakers in a quiet room.</summary>
		HomeTheater,

		/// <summary>Gently narrowed: loud moments a little quieter, quiet speech a little louder.</summary>
		Headphones,

		/// <summary>Strongly narrowed: explosions held down and speech lifted, for playing quietly.</summary>
		Night,
	}

	/// <summary>Every audio option as read, each held to its range.</summary>
	public readonly record struct Settings(
		string Device,
		bool Mute,
		bool MuteUnfocused,
		bool Mono,
		int MasterVolume,
		DynamicRange Range)
	{
		public static readonly Settings Default = new(DefaultDevice, false, false, false, 100, DynamicRange.HomeTheater);
	}

	/// <summary>A compressor and limiter's settings, in Godot's units; <see cref="Enabled"/> false leaves the bus as it was.</summary>
	public readonly record struct Compression(
		bool Enabled,
		float ThresholdDb,
		float Ratio,
		float AttackUs,
		float ReleaseMs,
		float GainDb,
		float CeilingDb);

	static Engine_AudioSettings()
	{
		Engine_RefiiConfig.OnConfigChanged += (name, _) =>
		{
			foreach (string key in Keys)
			{
				if (name.Equals(key, StringComparison.OrdinalIgnoreCase))
				{
					Current = Read();
					++Generation;
					return;
				}
			}
		};
	}

	/// <summary>The options as last read: at start-up, then on each live change.</summary>
	public static Settings Current { get; private set; } = Read();

	/// <summary>Moves on each live change, so the mixer can tell.</summary>
	public static int Generation { get; private set; }

	/// <summary>Test seam: replaces <see cref="Current"/> (null reads the config again).</summary>
	internal static void Override(Settings? settings)
	{
		Current = settings ?? Read();
		++Generation;
	}

	/// <summary>The options from a config's values. Pure.</summary>
	public static Settings From(IReadOnlyDictionary<string, string> values)
	{
		string device = Engine_RefiiConfig.String(values, DeviceKey, DefaultDevice).Trim().Trim('"');
		return new Settings(
			device.Length == 0 ? DefaultDevice : device,
			Engine_RefiiConfig.Bool(values, MuteKey, false),
			Engine_RefiiConfig.Bool(values, MuteUnfocusedKey, false),
			Engine_RefiiConfig.Bool(values, MonoKey, false),
			Math.Clamp(Engine_RefiiConfig.Int(values, MasterVolumeKey, 100), 0, 100),
			RangeOf(Engine_RefiiConfig.String(values, DynamicRangeKey, "home_theater")));
	}

	/// <summary>The dynamic range a stored word names; anything else is the full range. Pure.</summary>
	public static DynamicRange RangeOf(string? stored) => (stored ?? string.Empty).Trim().Trim('"').ToLowerInvariant() switch
	{
		"headphones" => DynamicRange.Headphones,
		"night" => DynamicRange.Night,
		_ => DynamicRange.HomeTheater,
	};

	private static Settings Read()
	{
		try
		{
			return From(Engine_RefiiConfig.Read(out _));
		}
		catch (Exception)
		{
			return Settings.Default;
		}
	}

	/// <summary>The Master bus's gain for a volume in percent: 100 is 0 dB, 50 is about -6 dB, 0 is silence (-80 dB). Pure.</summary>
	public static float VolumeDb(int percent)
	{
		int clamped = Math.Clamp(percent, 0, 100);
		return clamped == 0 ? -80f : 20f * MathF.Log10(clamped / 100f);
	}

	/// <summary>Whether nothing should be heard: muted, the volume at 0, or in the background with that option on. Pure.</summary>
	public static bool Silent(Settings settings, bool focused) =>
		settings.Mute || settings.MasterVolume <= 0 || (settings.MuteUnfocused && !focused);

	/// <summary>
	/// The compressor and limiter for <paramref name="range"/>. Home theatre adds nothing, so the game sounds as
	/// it always has; Headphones narrows gently (2:1 above -18 dB, 3 dB back); Night narrows hard (6:1 above
	/// -30 dB, 9 dB back) so speech carries and explosions do not. Both hold the peak under -1 dB. Pure.
	/// </summary>
	public static Compression CompressionFor(DynamicRange range) => range switch
	{
		DynamicRange.Headphones => new Compression(true, -18f, 2f, 10000f, 200f, 3f, -1f),
		DynamicRange.Night => new Compression(true, -30f, 6f, 5000f, 300f, 9f, -1f),
		_ => new Compression(false, 0f, 1f, 20f, 250f, 0f, 0f),
	};

	/// <summary>
	/// The device to play through: <paramref name="wanted"/> when the system lists it now, else the system's own
	/// choice, so an unplugged headset falls back to the speakers and comes back when it returns. Pure.
	/// </summary>
	public static string ResolveDevice(string wanted, IReadOnlyList<string> available)
	{
		foreach (string device in available)
		{
			if (string.Equals(device, wanted, StringComparison.Ordinal))
			{
				return device;
			}
		}

		return DefaultDevice;
	}
}
