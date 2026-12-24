using System;
using System.Collections.Generic;
using System.Linq;

namespace Refii.Launcher.Core;

/// <summary>Taking changes back, setting several values at once, and finding what the player changed.</summary>
public sealed partial class RuntimeSettingsModel
{
    /// <summary>How many changes can be taken back.</summary>
    internal const int MostUndos = 50;

    /// <summary>Saves this close together are one change to the player: a setting with the ones it clashed with.</summary>
    internal const long OneChangeMs = 100;

    /// <summary>Settings that only say what others add up to: they never make a change of their own.</summary>
    private static readonly HashSet<string> Summaries = new(StringComparer.Ordinal)
    {
        GraphicsPresets.Key, GraphicsPresets.BaseKey, "lighting_preset", Refii.Core.Engine_Rtx.PresetKey,
    };

    private readonly List<Dictionary<string, string>> _undo = new();
    private long _lastSaveMs = long.MinValue / 2;
    private bool _undoing;

    /// <summary>The time in milliseconds; tests put their own in.</summary>
    internal Func<long> Clock { get; set; } = () => Environment.TickCount64;

    /// <summary>What <see cref="Undo"/> would change back, setting by setting; empty when there is nothing.</summary>
    public IReadOnlyCollection<string> UndoKeys => _undo.Count == 0
        ? Array.Empty<string>()
        : _undo[^1].Keys.Where(key => !Summaries.Contains(key)).DefaultIfEmpty(_undo[^1].Keys.First()).ToList();

    /// <summary>
    /// Takes the last change back and saves: a single setting, or everything a reset, a preset or a loaded file changed.
    /// Returns the settings changed and their values now; empty when there was nothing to take back.
    /// </summary>
    public IReadOnlyDictionary<string, string> Undo()
    {
        if (_undo.Count == 0)
        {
            return new Dictionary<string, string>();
        }

        Dictionary<string, string> before = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        foreach ((string key, string value) in before)
        {
            Values[key] = value;
        }

        _undoing = true;
        try
        {
            Save();
        }
        finally
        {
            _undoing = false;
        }

        return before;
    }

    /// <summary>Sets <paramref name="changes"/> together, works out the presets they add up to, and saves.</summary>
    public void Apply(IReadOnlyDictionary<string, string> changes)
    {
        foreach ((string key, string value) in changes)
        {
            Values[key] = value;
        }

        Values["lighting_preset"] = CurrentLightingPreset();
        Values[Refii.Core.Engine_Rtx.PresetKey] = RayTracingPresets.Current(Values);
        NoteGraphicsPreset(CurrentGraphicsPreset());
        Save();
    }

    /// <summary>The settings that are not at the value a reset gives them, by tab and section, in the panel's order.</summary>
    public List<(SettingsTab Tab, string Section, List<RuntimeCVarDefinition> Rows)> ChangedByPlayer(bool includeDeveloper)
    {
        string preset = BaseGraphicsPreset();
        return RuntimeCVarSet.All
            .Where(definition => RuntimeConfig.ShouldShowCVar(definition) && !Summaries.Contains(definition.Name) &&
                !IsPerTitleIsolatedRoot(definition.Name) && Values.TryGetValue(definition.Name, out string? value) &&
                !GraphicsPresets.SameValue(value, SettingMetadata.Baseline(definition.Name, preset) ?? definition.DefaultValue))
            .Select(definition => (Definition: definition, Meta: SettingMetadata.Classify(definition)))
            .Where(row => includeDeveloper || row.Meta.Tab != SettingsTab.Developer)
            .GroupBy(row => (row.Meta.Tab, row.Meta.Section))
            .OrderBy(group => (int)group.Key.Tab)
            .Select(group => (group.Key.Tab, group.Key.Section, group.OrderBy(row => row.Meta.Order).Select(row => row.Definition).ToList()))
            .ToList();
    }

    private void ForgetUndo() => _undo.Clear();

    /// <summary>
    /// Keeps the values <paramref name="keys"/> had in <paramref name="before"/>. A save that only carries on the last change
    /// joins it: a slider still moving, the presets worked out after a change, and the settings changed along with a clash.
    /// </summary>
    private void RememberForUndo(IReadOnlyDictionary<string, string> before, IEnumerable<string> keys)
    {
        long now = Clock();
        bool sameMoment = now - _lastSaveMs < OneChangeMs;
        _lastSaveMs = now;
        if (_undoing)
        {
            _lastSaveMs = long.MinValue / 2;
            return;
        }

        var entry = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string key in keys)
        {
            entry[key] = before.TryGetValue(key, out string? value) ? value : RuntimeCVarSet.DefaultOf(key);
        }

        List<string> own = entry.Keys.Where(key => !Summaries.Contains(key)).ToList();
        if (_undo.Count != 0 && (sameMoment || own.Count == 0 ||
            (own.Count == 1 && _undo[^1].Keys.Where(key => !Summaries.Contains(key)).SequenceEqual(own))))
        {
            Dictionary<string, string> last = _undo[^1];
            foreach ((string key, string value) in entry)
            {
                last.TryAdd(key, value);
            }

            // Back where it was: nothing left to take back.
            if (last.All(pair => Values.TryGetValue(pair.Key, out string? value) && value == pair.Value))
            {
                _undo.RemoveAt(_undo.Count - 1);
            }

            return;
        }

        _undo.Add(entry);
        if (_undo.Count > MostUndos)
        {
            _undo.RemoveAt(0);
        }
    }
}
