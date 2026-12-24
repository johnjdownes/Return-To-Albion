using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Refii.Launcher.Core;

/// <summary>
/// The player's settings as one file to keep, to take to another PC or to give to somebody: <c>key = value</c> lines, as in
/// the game's own settings files.
/// </summary>
/// <remarks>
/// NOTHING PRIVATE OR TIED TO ONE PC BY RULE: a setting goes in only when its values are a switch, a number or one of a fixed
/// list, or when it is a key binding or the window size. Folders, names and devices are free text, so they stay out, and so do
/// the developer settings. A file that comes in is held to the same rule, and to each setting's own values.
/// </remarks>
public static class SettingsFile
{
	/// <summary>A larger file is no settings file.</summary>
	internal const int MaxBytes = 1 << 20;

	private const int LongestKeyBinding = 128;

	/// <summary>Numbers that mean something else on another PC: which screen the window opens on.</summary>
	private static readonly HashSet<string> OfThisPc = new(StringComparer.Ordinal) { "monitor" };

	/// <summary>Whether <paramref name="definition"/> belongs in the file.</summary>
	public static bool Holds(RuntimeCVarDefinition definition) =>
		RuntimeConfig.ShouldShowCVar(definition) &&
		!RuntimeConfig.PerTitleSharedExclusions.Contains(definition.Name) &&
		!OfThisPc.Contains(definition.Name) &&
		SettingMetadata.Classify(definition).Tab != SettingsTab.Developer &&
		(definition.Type != RuntimeCVarType.String || !string.IsNullOrEmpty(definition.AllowedValues) ||
			definition.Name == "display_resolution" || RuntimeCVarsGodot.IsKeyBinding(definition.Name));

	/// <summary>The file's text for <paramref name="values"/>.</summary>
	public static string Text(IReadOnlyDictionary<string, string> values)
	{
		var text = new StringBuilder("# Settings of Fable: Return to Albion. In the launcher: Settings, Actions, Load settings from a file.\n");
		foreach (RuntimeCVarDefinition definition in RuntimeCVarSet.All.Where(Holds).DistinctBy(d => d.Name))
		{
			string value = values.TryGetValue(definition.Name, out string? stored) ? stored : definition.DefaultValue;
			text.Append(definition.Name).Append(" = ").Append(RuntimeConfig.FormatTomlValue(definition, value)).Append('\n');
		}

		return text.ToString();
	}

	/// <summary>Writes <paramref name="values"/> into <paramref name="folder"/> under a name with the time, and returns the path.</summary>
	/// <exception cref="IOException">The file could not be written.</exception>
	public static string Write(string folder, IReadOnlyDictionary<string, string> values, DateTime now)
	{
		string path = Path.Combine(folder, "return-to-albion-settings-" + now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".toml");
		AtomicFile.WriteAllText(path, Text(values), new UTF8Encoding(false));
		return path;
	}

	/// <summary>
	/// What the file at <paramref name="path"/> sets, and how many of its settings were left out because this version does not
	/// know them, does not share them or cannot take the value.
	/// </summary>
	/// <exception cref="IOException">The file could not be read or is too large.</exception>
	public static (Dictionary<string, string> Values, int LeftOut) Read(string path)
	{
		if (new FileInfo(path).Length > MaxBytes)
		{
			throw new IOException("The file is too large to be a settings file.");
		}

		var taken = new Dictionary<string, string>(StringComparer.Ordinal);
		int leftOut = 0;
		foreach ((string key, string value) in RuntimeConfig.ReadValues(path))
		{
			if (RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? definition) && Holds(definition!) && Takes(definition!, value))
			{
				taken[key] = value;
			}
			else
			{
				leftOut++;
			}
		}

		return (taken, leftOut);
	}

	/// <summary>Whether <paramref name="value"/> is one <paramref name="definition"/> can have.</summary>
	internal static bool Takes(RuntimeCVarDefinition definition, string value)
	{
		if (RuntimeCVarsGodot.IsKeyBinding(definition.Name))
		{
			return value.Length <= LongestKeyBinding && !value.Any(char.IsControl);
		}

		if (definition.Name == "display_resolution")
		{
			string[] size = value.Split('x');
			return size.Length == 2 && size.All(s => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n is >= 320 and <= 16384);
		}

		if (definition.Type == RuntimeCVarType.Bool)
		{
			return value is "true" or "false";
		}

		if (!string.IsNullOrEmpty(definition.AllowedValues) &&
			RuntimeSettingsModel.ParseAllowedValues(definition.AllowedValues).Any(o => o.Value == value || GraphicsPresets.SameValue(o.Value, value)))
		{
			return true;
		}

		if (definition.Type == RuntimeCVarType.String ||
			!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || !double.IsFinite(number) ||
			(definition.Type == RuntimeCVarType.Int && !long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)))
		{
			return false;
		}

		return SettingMetadata.NumericRangeOf(definition) is not { } range ||
			(number >= Math.Min(range.Min, 0) && (range.AllowGreater || number <= range.Max));
	}
}
