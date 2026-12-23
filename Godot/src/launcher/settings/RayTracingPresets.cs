using System;
using System.Collections.Generic;
using Refii.Core;

namespace Refii.Launcher.Core;

/// <summary>
/// ONE SETTING FOR ALL RAY TRACING (<see cref="Engine_Rtx.PresetKey"/>): Off, Low, Medium or High, each of which sets the
/// eight effects of <see cref="Engine_Rtx.RayTracingKeys"/>, or Custom for any other mix of them. The graphics presets
/// leave ray tracing alone, so this is the only setting that moves several of its effects at once.
/// </summary>
/// <remarks>
/// LOW is the shadows and shade that change the most for the fewest rays. MEDIUM adds reflections, water, leaves and lamp
/// shafts. HIGH adds bounced light, the dearest, and traces the most rays for everything. What each costs on a real card
/// has not been measured (23 Dec 2026).
/// </remarks>
public static class RayTracingPresets
{
	/// <summary>No ray tracing.</summary>
	public const string Off = "off";

	/// <summary>Any mix of the effects that no named preset makes.</summary>
	public const string Custom = "custom";

	private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> All = new(StringComparer.Ordinal)
	{
		[Off] = Make("off", "false", "off", "false", "off", "off", "off", "false"),
		["low"] = Make("low", "false", "low", "false", "low", "off", "off", "false"),
		["medium"] = Make("medium", "true", "medium", "true", "medium", "off", "medium", "true"),
		["high"] = Make("high", "true", "high", "true", "high", "high", "high", "true"),
	};

	/// <summary>Whether <paramref name="key"/> is one of the effects a preset sets.</summary>
	public static bool IsMember(string key) => Array.IndexOf(Engine_Rtx.RayTracingKeys, key) >= 0;

	/// <summary>The effects' settings under <paramref name="preset"/>; null for <see cref="Custom"/> and anything unknown.</summary>
	public static IReadOnlyDictionary<string, string>? Values(string? preset) =>
		All.GetValueOrDefault((preset ?? string.Empty).Trim().Trim('"').ToLowerInvariant());

	/// <summary>The preset <paramref name="values"/> add up to, or <see cref="Custom"/>.</summary>
	public static string Current(IReadOnlyDictionary<string, string> values)
	{
		foreach ((string preset, IReadOnlyDictionary<string, string> members) in All)
		{
			bool same = true;
			foreach ((string key, string wanted) in members)
			{
				string now = values.TryGetValue(key, out string? stored) && stored.Length != 0 ? stored : RuntimeCVarSet.DefaultOf(key);
				same &= GraphicsPresets.SameValue(now, wanted);
			}

			if (same)
			{
				return preset;
			}
		}

		return Custom;
	}

	/// <summary>Writes <paramref name="preset"/> and its effects into <paramref name="values"/>; false, and nothing written, for Custom.</summary>
	public static bool Apply(string? preset, IDictionary<string, string> values)
	{
		if (Values(preset) is not { } members)
		{
			return false;
		}

		foreach ((string key, string value) in members)
		{
			values[key] = value;
		}

		values[Engine_Rtx.PresetKey] = preset!.Trim().Trim('"').ToLowerInvariant();
		return true;
	}

	/// <summary>A preset's values in the order of <see cref="Engine_Rtx.RayTracingKeys"/>.</summary>
	private static Dictionary<string, string> Make(params string[] values)
	{
		var made = new Dictionary<string, string>(StringComparer.Ordinal);
		for (int i = 0; i < values.Length; ++i)
		{
			made[Engine_Rtx.RayTracingKeys[i]] = values[i];
		}

		return made;
	}
}
