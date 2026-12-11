using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace Refii.Launcher.Core;

/// <summary>
/// The launcher's own words, in one lookup. Every fixed line the launcher shows (the menus, the drawer
/// tabs, the dialogs, the settings panel's chrome, a setting's name and summary) is asked for here by a
/// lower-case dotted key, so a language later adds a table and no call site changes.
/// </summary>
/// <remarks>
/// <para>
/// Only English exists today (<see cref="English"/>). A lookup tries the table in use first and English
/// second, so a language may be partial. A key that is nowhere comes back as itself (a slip shows on
/// screen as <c>launcher.menu.fle</c>, never as a crash).
/// </para>
/// <para>
/// A setting's English name and summary stay beside its definition in <see cref="SettingMetadata"/>;
/// <see cref="SettingLabel"/> and <see cref="SettingSummary"/> hand back that English unless the table in
/// use has the key, and <see cref="English"/> lists them all (built once from the definitions) so a
/// translator can dump every key from one place. This class touches no Godot type: it runs in the test host.
/// </para>
/// </remarks>
public static partial class LauncherText
{
    /// <summary>The table in use ahead of English: null while the launcher speaks English.</summary>
    private static volatile IReadOnlyDictionary<string, string>? _active;

    private static readonly Lazy<Dictionary<string, string>> SettingEntries = new(BuildSettingEntries, LazyThreadSafetyMode.PublicationOnly);
    private static readonly Lazy<Dictionary<string, string>> AllEnglish = new(BuildAllEnglish, LazyThreadSafetyMode.PublicationOnly);

#if DEBUG
    private static readonly HashSet<string> Reported = new(StringComparer.Ordinal);
#endif

    /// <summary>
    /// Every English entry: the chrome, the tab and section names, and each setting's name and summary.
    /// The setting entries are built on first use from <see cref="RuntimeCVarSet.All"/>.
    /// </summary>
    internal static IReadOnlyDictionary<string, string> English => AllEnglish.Value;

    /// <summary>The words for <paramref name="key"/>: the table in use, then English, then the key itself.</summary>
    public static string Get(string key)
    {
        if (key is null)
        {
            return string.Empty;
        }

        if (Lookup(key, out string value))
        {
            return value;
        }

        ReportMissing(key);
        return key;
    }

    /// <summary>
    /// The words for <paramref name="key"/> with <paramref name="args"/> filled in (invariant culture). A table's
    /// text that does not fit the arguments (a stray <c>{1}</c>) falls back to the English entry, so this never throws
    /// for a key whose English is a valid format.
    /// </summary>
    public static string Format(string key, params object[] args)
    {
        string text = Get(key);
        try
        {
            return string.Format(CultureInfo.InvariantCulture, text, args);
        }
        catch (FormatException)
        {
            if (Chrome.TryGetValue(key, out string? english))
            {
                try
                {
                    return string.Format(CultureInfo.InvariantCulture, english, args);
                }
                catch (FormatException)
                {
                }
            }

            return text;
        }
    }

    /// <summary>The short title a settings tab shows on the tab bar.</summary>
    public static string Tab(SettingsTab tab) =>
        Lookup("tab." + tab, out string value) ? value : tab.ToString();

    /// <summary>The full name of a settings tab, for headers, tooltips and search.</summary>
    public static string TabFull(SettingsTab tab) =>
        Lookup("tab." + tab + ".full", out string value) ? value : tab.ToString();

    /// <summary>
    /// What a section is called on screen. Sections are English grouping keys in the setting
    /// presentations; one with no entry (a mod's own name, say) is shown as it is.
    /// </summary>
    public static string Section(string section) =>
        section is not null && Lookup("section." + section, out string value) ? value : section ?? string.Empty;

    /// <summary>
    /// A setting's name: the table in use's <c>setting.&lt;key&gt;.label</c>, else <paramref name="english"/>
    /// (the English kept beside the definition).
    /// </summary>
    public static string SettingLabel(string key, string english) =>
        _active is { } table && table.TryGetValue("setting." + key + ".label", out string? value) ? value : english;

    /// <summary>
    /// A setting's name where the touch layout words it differently: the table in use's
    /// <c>setting.&lt;key&gt;.plain_label</c>, else <paramref name="english"/>.
    /// </summary>
    internal static string SettingPlainLabel(string key, string english) =>
        _active is { } table && table.TryGetValue("setting." + key + ".plain_label", out string? value) ? value : english;

    /// <summary>A setting's summary: the table in use's <c>setting.&lt;key&gt;.summary</c>, else <paramref name="english"/>.</summary>
    public static string? SettingSummary(string key, string? english) =>
        _active is { } table && table.TryGetValue("setting." + key + ".summary", out string? value) ? value : english;

    /// <summary>A setting's plain-language explanation: the table in use's <c>setting.&lt;key&gt;.about</c>, else <paramref name="english"/>.</summary>
    internal static string? SettingAbout(string key, string? english) =>
        _active is { } table && table.TryGetValue("setting." + key + ".about", out string? value) ? value : english;

    /// <summary>
    /// Puts <paramref name="table"/> ahead of English until the returned handle is disposed, so a test can
    /// show a language overlays English and a partial one falls back to it.
    /// </summary>
    internal static IDisposable UseTableForTests(IReadOnlyDictionary<string, string> table)
    {
        IReadOnlyDictionary<string, string>? previous = _active;
        _active = table;
        return new Restore(previous);
    }

    private static bool Lookup(string key, out string value)
    {
        if (_active is { } table && table.TryGetValue(key, out string? mine))
        {
            value = mine;
            return true;
        }

        if (Chrome.TryGetValue(key, out string? english))
        {
            value = english;
            return true;
        }

        if (key.StartsWith("setting.", StringComparison.Ordinal) && SettingEntries.Value.TryGetValue(key, out english))
        {
            value = english;
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static Dictionary<string, string> BuildAllEnglish()
    {
        var all = new Dictionary<string, string>(Chrome, StringComparer.Ordinal);
        foreach ((string key, string value) in SettingEntries.Value)
        {
            all.TryAdd(key, value);
        }

        return all;
    }

    /// <summary>
    /// Every setting's English name and summary, taken from the raw English beside the definitions
    /// (never through the lookup, which would loop back here).
    /// </summary>
    private static Dictionary<string, string> BuildSettingEntries()
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (RuntimeCVarDefinition definition in RuntimeCVarSet.All)
        {
            (string label, string? summary) = SettingMetadata.EnglishText(definition);
            entries["setting." + definition.Name + ".label"] = label;
            if (!string.IsNullOrWhiteSpace(summary))
            {
                entries["setting." + definition.Name + ".summary"] = summary!;
            }
        }

        foreach ((string key, string plain) in SettingMetadata.EnglishPlainLabelEntries())
        {
            entries["setting." + key + ".plain_label"] = plain;
        }

        foreach ((string key, string about) in SettingMetadata.EnglishAboutEntries())
        {
            entries["setting." + key + ".about"] = about;
        }

        return entries;
    }

    /// <summary>In a debug build, says once per key that a lookup found nothing; a release build stays quiet.</summary>
    [System.Diagnostics.Conditional("DEBUG")]
    private static void ReportMissing(string key)
    {
#if DEBUG
        bool first;
        lock (Reported)
        {
            first = Reported.Add(key);
        }

        if (first)
        {
            System.Diagnostics.Debug.WriteLine("[launcher text] no entry for \"" + key + "\"");
        }
#endif
    }

    private sealed class Restore : IDisposable
    {
        private readonly IReadOnlyDictionary<string, string>? _previous;

        public Restore(IReadOnlyDictionary<string, string>? previous) => _previous = previous;

        public void Dispose() => _active = _previous;
    }
}
