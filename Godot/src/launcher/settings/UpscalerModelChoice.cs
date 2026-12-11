using System;
using System.Collections.Generic;
using Refii.Textures;

namespace Refii.Launcher.Core;

/// <summary>
/// Which texture upscaler the settings choose: a named Real-ESRGAN model, or the classical filter.
/// The model manager's [Use] and [Use Classical Filter] buttons and its "In use" line go through here.
/// </summary>
/// <remarks>
/// Pure: it edits and reads a settings dictionary and nothing else, so the launcher saves it with
/// the rest of the settings (atomically, as every save is) and the game reads the same two keys
/// (Engine_TexSettings: texture_upscaling_model, texture_upscaling_weights).
/// </remarks>
public static class UpscalerModelChoice
{
	/// <summary>The setting that picks the backend.</summary>
	public const string ModelKey = "texture_upscaling_model";

	/// <summary>The setting that names the weights for the neural backend.</summary>
	public const string WeightsKey = "texture_upscaling_weights";

	/// <summary>The backend value for the neural upscaler.</summary>
	public const string Neural = "realesrgan";

	/// <summary>The backend value for the classical filter.</summary>
	public const string Classical = "resample";

	/// <summary>Chooses the neural upscaler with the model <paramref name="name"/>.</summary>
	/// <returns>The keys whose values changed.</returns>
	/// <exception cref="ArgumentException">The name fails <see cref="Engine_UpscalerModels.IsValidName"/>.</exception>
	public static IReadOnlyList<string> Use(IDictionary<string, string> values, string name)
	{
		if (!Engine_UpscalerModels.IsValidName(name))
		{
			throw new ArgumentException($"'{name}' is not a model name.", nameof(name));
		}

		var changed = new List<string>(2);
		Set(values, ModelKey, Neural, changed);
		Set(values, WeightsKey, name, changed);
		return changed;
	}

	/// <summary>Chooses the classical filter. The weights name is kept, so [Use] can come back to it.</summary>
	/// <returns>The keys whose values changed.</returns>
	public static IReadOnlyList<string> UseClassical(IDictionary<string, string> values)
	{
		var changed = new List<string>(1);
		Set(values, ModelKey, Classical, changed);
		return changed;
	}

	/// <summary>
	/// The weights name when the neural upscaler is chosen, else null. Missing keys read as the
	/// definitions' defaults.
	/// </summary>
	public static string? InUse(IReadOnlyDictionary<string, string> values)
	{
		string model = Read(values, ModelKey).ToLowerInvariant();

		// The same spellings Engine_TexEnhance.Create accepts for the neural backend.
		return model is Neural or "real-esrgan" or "esrgan" ? Read(values, WeightsKey) : null;
	}

	/// <summary>
	/// What the game will actually run with these settings and these model folders: the classical
	/// filter, the neural upscaler with the model the game's lookup lands on, or the neural
	/// upscaler with no model at all (the game then uses the classical filter).
	/// </summary>
	/// <param name="values">The settings.</param>
	/// <param name="directories">The model folders in search order (the game's are Engine_UpscalerModels.SearchDirectories).</param>
	/// <remarks>
	/// THE GAME'S OWN LOOKUP. Engine_TexEnhance loads <see cref="Engine_UpscalerModels.Locate"/>,
	/// which falls back to the first model found when the configured one is missing; this calls the
	/// same method, so the dialog's "In use" can never name a model the game did not load.
	/// </remarks>
	public static UpscalerEffectiveChoice Effective(IReadOnlyDictionary<string, string> values, IEnumerable<string> directories)
	{
		string? configured = InUse(values);
		if (configured is null)
		{
			return new UpscalerEffectiveChoice(UpscalerEffectiveKind.Classical, null, null);
		}

		return Engine_UpscalerModels.Locate(configured, directories) is { } found
			? new UpscalerEffectiveChoice(UpscalerEffectiveKind.Neural, found.Name, configured)
			: new UpscalerEffectiveChoice(UpscalerEffectiveKind.NeuralWithoutModel, null, configured);
	}

	/// <summary>
	/// The value as the game reads it (Engine_RefiiConfig.String): trimmed, then unquoted, and the
	/// definition's default when that leaves nothing, so a value of <c>""</c> reads as the default.
	/// </summary>
	private static string Read(IReadOnlyDictionary<string, string> values, string key) =>
		values.TryGetValue(key, out string? raw) && raw.Trim().Trim('"').Length > 0
			? raw.Trim().Trim('"')
			: RuntimeCVarSet.DefaultOf(key).Trim().Trim('"');

	private static void Set(IDictionary<string, string> values, string key, string value, List<string> changed)
	{
		if (values.TryGetValue(key, out string? current) && string.Equals(current, value, StringComparison.Ordinal))
		{
			return;
		}

		values[key] = value;
		changed.Add(key);
	}
}

/// <summary>Which backend <see cref="UpscalerModelChoice.Effective"/> found the game will use.</summary>
public enum UpscalerEffectiveKind
{
	/// <summary>The classical filter was chosen.</summary>
	Classical,

	/// <summary>The neural upscaler was chosen and a model was found.</summary>
	Neural,

	/// <summary>The neural upscaler was chosen but no model is installed, so the game uses the classical filter.</summary>
	NeuralWithoutModel,
}

/// <summary>What the game will run: see <see cref="UpscalerModelChoice.Effective"/>.</summary>
/// <param name="Kind">Which backend.</param>
/// <param name="Model">The model the game loads; null unless <see cref="UpscalerEffectiveKind.Neural"/>.</param>
/// <param name="Configured">The model the settings name; null for <see cref="UpscalerEffectiveKind.Classical"/>.</param>
public readonly record struct UpscalerEffectiveChoice(UpscalerEffectiveKind Kind, string? Model, string? Configured)
{
	/// <summary>True when the model the game loads is the one the settings name (no fallback).</summary>
	/// <remarks>
	/// <see cref="Model"/> is the on-disk name, so on Windows (a case-insensitive file system) the
	/// settings may spell the same model in another case; elsewhere a different case is a different file.
	/// </remarks>
	public bool IsConfigured => Kind == UpscalerEffectiveKind.Neural && string.Equals(
		Model, Configured, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

	/// <summary>The model manager's "In use" line (launcher only, English).</summary>
	public string StatusLine => Kind switch
	{
		UpscalerEffectiveKind.Neural when IsConfigured => $"In use: {Model} (neural)",
		UpscalerEffectiveKind.Neural => $"In use: {Model} (neural) - {Configured} is not installed",
		UpscalerEffectiveKind.NeuralWithoutModel => "No model installed - the game uses the classical filter",
		_ => "In use: classical filter",
	};
}
