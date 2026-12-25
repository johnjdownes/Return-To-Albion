using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Refii.Launcher.Core;
using Refii.Text;

namespace Refii.Ui;

/// <summary>
/// AN IN-GAME SETTINGS PAGE DRIVEN BY SETTING KEYS (9B-1a S-1): the launcher's own settings, read
/// and written by the launcher's own model (<see cref="RuntimeSettingsModel"/>, which saves both
/// titles' config files), drawn by the options template like every host page. A page is a list of
/// <see cref="RowSpec"/>; each row's choices come from its setting's definition — a Bool's off and
/// on, its <c>AllowedValues</c>, or its metadata's <see cref="NumericRange"/> — unless the row
/// states its own. The Display page (<see cref="Engine_UiDisplayOptions"/>) and the Graphics page
/// (<see cref="Engine_UiGraphicsOptions"/>) are two of these; later pages are added the same way.
/// </summary>
/// <remarks>
/// <para>WHICH ROWS SHOW: a row whose setting is defined, applies to the running title
/// (<see cref="RuntimeCVarDefinition.AppliesTo"/>), is supported by the active capabilities
/// (<see cref="RuntimeCVarDefinition.IsSupportedBy"/>), and applies live or at the next level load.
/// A next-launch setting is not offered in game, except through the graphics preset row, which
/// says when part of the preset waits for a restart. The rows are a fact of the platform and the
/// title, not of the files, so <see cref="Engine_UiHostOptionsPage.Count"/> is known before any read.</para>
/// <para>WORDS: every label, explanation and caption is ours, in all 13 languages
/// (<see cref="Engine_OwnWords"/>): <c>REFII_SET_&lt;KEY&gt;</c>, <c>REFII_SET_&lt;KEY&gt;_DESC</c>, a
/// value's <c>REFII_SET_&lt;KEY&gt;_&lt;VALUE&gt;</c> or the shared <c>REFII_SET_VALUE_&lt;VALUE&gt;</c>.
/// A launcher label with no word in it to translate ("4x", "FXAA", "FSR 2.2", "16:9") is shown as it
/// is (<see cref="IsNeutral"/>).</para>
/// <para>A COMMIT writes the rows that changed into the model — the preset row first, so a row
/// changed with it wins — re-reads the preset (a changed member makes it Custom), saves, and tells the
/// running game (<see cref="Refii.Core.Engine_RefiiConfig.NotifySaved"/>). A change to a row marked
/// <see cref="RowSpec.Revertable"/> asks "Keep these changes?" for 15 s
/// (<see cref="Engine_KeepChangesPrompt"/>) and puts the old values back on B or on time out.</para>
/// </remarks>
public class Engine_UiSettingsPage : Engine_UiHostOptionsPage
{
	/// <summary>One choice: the value stored and the caption shown.</summary>
	public readonly record struct Choice(string Value, string Caption);

	/// <summary>
	/// One row: the setting it stores (<paramref name="Key"/>), its label's and explanation's words.
	/// </summary>
	public sealed record RowSpec(string Key, string LabelKey, string DescriptionKey)
	{
		/// <summary>The definition the filters read, when it is not <see cref="Key"/> (a composite row's).</summary>
		public string? DefinitionKey { get; init; }

		/// <summary>The row's own choices, from the stored values and the rows' pending values; null for the definition's.</summary>
		public Func<Context, IReadOnlyList<Choice>>? Choices { get; init; }

		/// <summary>The row's stored value from the launcher's values; null for <see cref="Key"/>'s value or its default.</summary>
		public Func<IReadOnlyDictionary<string, string>, string>? Stored { get; init; }

		/// <summary>Writes a chosen value; null writes it to <see cref="Key"/>.</summary>
		public Action<string, IDictionary<string, string>>? Write { get; init; }

		/// <summary>A change to this row asks "Keep these changes?" and reverts on B or time out.</summary>
		public bool Revertable { get; init; }

		/// <summary>A numeric row's step, when the launcher's is too fine for left and right.</summary>
		public double? Step { get; init; }

		/// <summary>Extra keys the row's write may change, for the keep-changes snapshot.</summary>
		public IReadOnlyList<string> Writes { get; init; } = Array.Empty<string>();

		public string Definition => DefinitionKey ?? Key;
	}

	/// <summary>What a row's choices may depend on: the stored values, and the page's pending values by key.</summary>
	public sealed record Context(IReadOnlyDictionary<string, string> Values, IReadOnlyDictionary<string, string> Pending);

	/// <summary>A row built: its spec, its choices and the stored value's index.</summary>
	public sealed record Row(RowSpec Spec, IReadOnlyList<Choice> Choices, int Index, SettingApplyTiming Timing);

	private readonly string _name;
	private readonly string _titleKey;
	private readonly IReadOnlyList<RowSpec> _specs;
	private readonly List<Row> _rows = new();
	private int[] _pending = Array.Empty<int>();
	private RuntimeSettingsModel? _model;
	private IReadOnlyDictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);

	public Engine_UiSettingsPage(string name, string titleKey, IReadOnlyList<RowSpec> specs)
	{
		_name = name;
		_titleKey = titleKey;
		_specs = specs;
	}

	public override string Name => _name;

	public override string Title => Engine_OwnWords.Say(_titleKey);

	/// <summary>Every row the page can have, before the filters.</summary>
	public IReadOnlyList<RowSpec> Specs => _specs;

	/// <summary>The rows a clash may name: this page's, and those of sister pages opened from the same menu.</summary>
	protected virtual IReadOnlyList<RowSpec> ReachableSpecs => _specs;

	/// <summary>The rows the running title and platform show (<see cref="Visible"/>).</summary>
	public IReadOnlyList<RowSpec> VisibleSpecs() =>
		VisibleSpecs(_specs, SettingMetadata.ActiveCapabilities, Refii.Core.Engine_Title.Active);

	public static IReadOnlyList<RowSpec> VisibleSpecs(IReadOnlyList<RowSpec> specs, SettingCapabilities capabilities, Refii.Core.Engine_Title title) =>
		specs.Where(spec => Visible(spec, capabilities, title)).ToList();

	/// <summary>Whether <paramref name="spec"/> shows for <paramref name="title"/> on <paramref name="capabilities"/>.</summary>
	public static bool Visible(RowSpec spec, SettingCapabilities capabilities, Refii.Core.Engine_Title title) =>
		RuntimeCVarSet.TryGet(spec.Definition, out RuntimeCVarDefinition? definition) &&
		definition.AppliesTo(title) &&
		definition.IsSupportedBy(capabilities) &&
		(definition.ApplyTiming != SettingApplyTiming.NextLaunch || spec.Key == GraphicsPresets.Key);

	// ---------------------------------------------------------------------------------------
	// PURE: rows from values, choices from definitions, values from indices.
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// The rows of <paramref name="specs"/> at <paramref name="values"/>. A stored value no list offers
	/// is kept as the last choice, so a hand-edited file is shown and not rewritten.
	/// </summary>
	public static List<Row> Build(IReadOnlyList<RowSpec> specs, IReadOnlyDictionary<string, string> values,
		IReadOnlyDictionary<string, string>? pending = null)
	{
		var context = new Context(values, pending ?? new Dictionary<string, string>(StringComparer.Ordinal));
		var rows = new List<Row>(specs.Count);
		foreach (RowSpec spec in specs)
		{
			RuntimeCVarSet.TryGet(spec.Definition, out RuntimeCVarDefinition? definition);
			string stored = StoredValue(spec, definition, values);
			var choices = new List<Choice>(spec.Choices?.Invoke(context) ?? DefaultChoices(spec, definition));
			int index = choices.FindIndex(choice => RuntimeConfig.SameValue(choice.Value, stored));
			if (index < 0)
			{
				choices.Add(new Choice(stored, stored));
				index = choices.Count - 1;
			}

			rows.Add(new Row(spec, choices, index, definition?.ApplyTiming ?? SettingApplyTiming.Live));
		}

		return rows;
	}

	/// <summary>A row's stored value: its own reader's, else the key's value, else the definition's default.</summary>
	public static string StoredValue(RowSpec spec, RuntimeCVarDefinition? definition, IReadOnlyDictionary<string, string> values)
	{
		if (spec.Stored is { } stored)
		{
			return stored(values);
		}

		return values.TryGetValue(spec.Key, out string? value) && value.Trim().Trim('"').Length != 0
			? value.Trim().Trim('"')
			: definition?.DefaultValue ?? string.Empty;
	}

	/// <summary>A setting's choices from its definition: Bool off/on, its allowed values, or its numeric range.</summary>
	public static List<Choice> DefaultChoices(RowSpec spec, RuntimeCVarDefinition? definition)
	{
		var choices = new List<Choice>();
		if (definition is null)
		{
			return choices;
		}

		if (definition.Type == RuntimeCVarType.Bool)
		{
			choices.Add(new Choice("false", CaptionFor(spec.Key, "false", "Off")));
			choices.Add(new Choice("true", CaptionFor(spec.Key, "true", "On")));
			return choices;
		}

		List<RuntimeCVarOption> options = RuntimeSettingsModel.ParseAllowedValues(definition.AllowedValues);
		if (options.Count != 0)
		{
			foreach (RuntimeCVarOption option in options)
			{
				if (!SettingMetadata.OffersOption(definition.Name, option.Value))
				{
					continue;
				}

				choices.Add(new Choice(option.Value, CaptionFor(spec.Key, option.Value, option.Label)));
			}

			return choices;
		}

		if (SettingMetadata.Classify(definition).Range is { } range)
		{
			double step = spec.Step ?? range.Step;
			if (step <= 0.0)
			{
				return choices;
			}

			bool whole = definition.Type == RuntimeCVarType.Int;
			int steps = (int)Math.Round((range.Max - range.Min) / step);
			for (int i = 0; i <= steps; ++i)
			{
				double value = range.Min + i * step;
				string stored = whole
					? ((long)Math.Round(value)).ToString(CultureInfo.InvariantCulture)
					: Math.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture);
				string suffix = IsNeutral(range.Suffix) ? range.Suffix : string.Empty;
				choices.Add(new Choice(stored, value == 0.0 && range.ZeroLabel is { Length: > 0 } zero
					? CaptionFor(spec.Key, "0", zero)
					: stored + suffix));
			}
		}

		return choices;
	}

	/// <summary>
	/// A value's caption: the row's own word for it (<c>REFII_SET_&lt;KEY&gt;_&lt;VALUE&gt;</c>), else the
	/// shared word (<c>REFII_SET_VALUE_&lt;VALUE&gt;</c>), else the launcher's label when it has no word
	/// to translate. A label with words and no entry shows the shared key, so a missing word is seen.
	/// </summary>
	public static string CaptionFor(string key, string value, string launcherLabel)
	{
		if (Engine_OwnWords.Find(ValueWord(key, value)) is { } own)
		{
			return own;
		}

		if (Engine_OwnWords.Find(SharedValueWord(value)) is { } shared)
		{
			return shared;
		}

		// The launcher's label as the shared word ("Off" for MSAA's 0, a Bool's false).
		if (Engine_OwnWords.Find(SharedValueWord(launcherLabel)) is { } labelled)
		{
			return labelled;
		}

		return IsNeutral(launcherLabel) ? launcherLabel : SharedValueWord(launcherLabel);
	}

	/// <summary>The row's own word for a value.</summary>
	public static string ValueWord(string key, string value) => "REFII_SET_" + Token(key) + "_" + Token(value);

	/// <summary>The shared word for a value.</summary>
	public static string SharedValueWord(string value) => "REFII_SET_VALUE_" + Token(value);

	/// <summary>A key or value as a word key's part: upper case, every other character an underscore.</summary>
	public static string Token(string text)
	{
		var chars = new char[text.Length];
		for (int i = 0; i < text.Length; ++i)
		{
			char c = text[i];
			chars[i] = char.IsAsciiLetterOrDigit(c) ? char.ToUpperInvariant(c) : '_';
		}

		return new string(chars);
	}

	/// <summary>
	/// Whether a label has no word to translate: no run of two lower-case letters ("4x", "FXAA",
	/// "FSR 2.2", "16:9", "%"). "Off" and "Bilinear" are words.
	/// </summary>
	public static bool IsNeutral(string label)
	{
		for (int i = 1; i < label.Length; ++i)
		{
			if (char.IsLower(label[i]) && char.IsLower(label[i - 1]))
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>The rows' chosen <paramref name="index"/> into <paramref name="values"/> (a composite row through its writer).</summary>
	public static void Store(IReadOnlyList<Row> rows, Func<int, int> index, IDictionary<string, string> values)
	{
		for (int row = 0; row < rows.Count; row++)
		{
			IReadOnlyList<Choice> choices = rows[row].Choices;
			if (choices.Count == 0)
			{
				continue;
			}

			string chosen = choices[Math.Clamp(index(row), 0, choices.Count - 1)].Value;
			if (rows[row].Spec.Write is { } write)
			{
				write(chosen, values);
			}
			else
			{
				values[rows[row].Spec.Key] = chosen;
			}
		}
	}

	/// <summary>
	/// The rows that changed, written over <paramref name="values"/> in the order a commit takes them:
	/// the graphics and ray tracing presets first (their members follow them), then every other changed row, so a row
	/// changed with the preset wins; then the preset is re-read, so a changed member makes it Custom.
	/// Answers the keys whose values changed.
	/// </summary>
	public static Dictionary<string, string> Apply(IReadOnlyList<Row> rows, Func<int, int> index, IDictionary<string, string> values)
	{
		var before = new Dictionary<string, string>(values, StringComparer.Ordinal);
		var changedRows = new List<int>();
		for (int row = 0; row < rows.Count; row++)
		{
			if (index(row) != rows[row].Index)
			{
				changedRows.Add(row);
			}
		}

		foreach (int row in changedRows.OrderBy(r => rows[r].Spec.Key is GraphicsPresets.Key or Refii.Core.Engine_Rtx.PresetKey ? 0 : 1))
		{
			Row one = rows[row];
			string chosen = one.Choices[Math.Clamp(index(row), 0, one.Choices.Count - 1)].Value;
			if (one.Spec.Key == GraphicsPresets.Key)
			{
				if (!GraphicsPresets.Apply(chosen, values))
				{
					values[GraphicsPresets.Key] = chosen;
				}

				continue;
			}

			if (one.Spec.Key == Refii.Core.Engine_Rtx.PresetKey)
			{
				RayTracingPresets.Apply(chosen, values);
			}
			else if (one.Spec.Write is { } write)
			{
				write(chosen, values);
			}
			else
			{
				values[one.Spec.Key] = chosen;
			}
		}

		if (changedRows.Exists(row => RayTracingPresets.IsMember(rows[row].Spec.Key)))
		{
			values[Refii.Core.Engine_Rtx.PresetKey] = RayTracingPresets.Current(new Dictionary<string, string>(values, StringComparer.Ordinal));
		}

		if (changedRows.Count != 0)
		{
			values[GraphicsPresets.Key] = GraphicsPresets.Current(new Dictionary<string, string>(values, StringComparer.Ordinal));
		}

		var changed = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach ((string key, string value) in values)
		{
			if (!before.TryGetValue(key, out string? was) || !RuntimeConfig.SameValue(was, value))
			{
				changed[key] = value;
			}
		}

		return changed;
	}

	/// <summary>The explanation's note for a row's timing: next level load, or the restart a pending value needs.</summary>
	public static string NoteKey(Row row, string stored, string pending, IReadOnlyDictionary<string, string> values)
	{
		if (row.Spec.Key == GraphicsPresets.Key)
		{
			return pending != stored && pending != GraphicsPresets.Custom && SettingMetadata.PresetNeedsRestart(values, pending)
				? "REFII_SET_NOTE_RESTART"
				: string.Empty;
		}

		if (SettingMetadata.NeedsRestartAt(row.Spec.Key, pending) && !RuntimeConfig.SameValue(stored, pending))
		{
			return "REFII_SET_NOTE_RESTART";
		}

		return row.Timing == SettingApplyTiming.NextLevelLoad ? "REFII_SET_NOTE_NEXT_LEVEL" : string.Empty;
	}

	// ---------------------------------------------------------------------------------------
	// THE PAGE.
	// ---------------------------------------------------------------------------------------

	public override int Count => VisibleSpecs().Count;

	/// <summary>The rows as last read (empty before the first <see cref="Read"/>).</summary>
	public IReadOnlyList<Row> Rows => _rows;

	public override string RowTitle(int row)
	{
		EnsureRows();
		return row >= 0 && row < _rows.Count ? Engine_OwnWords.Say(_rows[row].Spec.LabelKey) : string.Empty;
	}

	public override int Choices(int row)
	{
		EnsureRows();
		return row >= 0 && row < _rows.Count ? Math.Max(1, _rows[row].Choices.Count) : 1;
	}

	public override string Caption(int row, int index)
	{
		EnsureRows();
		if (row < 0 || row >= _rows.Count || _rows[row].Choices.Count == 0)
		{
			return string.Empty;
		}

		IReadOnlyList<Choice> choices = _rows[row].Choices;
		return choices[Math.Clamp(index, 0, choices.Count - 1)].Caption;
	}

	public override string Description(int row)
	{
		EnsureRows();
		if (row < 0 || row >= _rows.Count)
		{
			return string.Empty;
		}

		Row one = _rows[row];
		string text = Engine_OwnWords.Find(one.Spec.DescriptionKey) ?? string.Empty;
		string stored = one.Choices.Count == 0 ? string.Empty : one.Choices[one.Index].Value;
		string pending = PendingValue(row) ?? stored;
		string note = NoteKey(one, stored, pending, _values);
		string clash = _clashes.TryGetValue(one.Spec.Key, out string? found) ? found : string.Empty;
		var lines = new List<string>(4);
		if (clash.Length != 0)
		{
			lines.Add(clash);
		}

		string first = note.Length == 0 ? text : (text.Length == 0 ? Engine_OwnWords.Say(note) : text + " " + Engine_OwnWords.Say(note));
		if (first.Length != 0)
		{
			lines.Add(first);
		}

		// The clash takes the cost's line, so the text stays as long as it was.
		if (clash.Length == 0 && CostWords(SettingMetadata.CostOf(one.Spec.Key) ?? SettingMetadata.CostOf(one.Spec.Definition)) is { Length: > 0 } cost)
		{
			lines.Add(cost);
		}

		if (_vramLine.Length != 0)
		{
			lines.Add(_vramLine);
		}

		return string.Join("\n", lines);
	}

	/// <summary>Shows the video memory line (the estimate of the pending settings against the GPU's) under each row's explanation.</summary>
	protected virtual bool ShowsVram => false;

	/// <summary>A row's cost in our words ("Cost: processor low, graphics card high, video memory medium."); empty for an unrated or free setting.</summary>
	public static string CostWords(SettingCost? cost) =>
		cost is { Any: true } rated
			? Engine_OwnWords.Say("REFII_SET_COST", CostWord(rated.Cpu), CostWord(rated.Gpu), CostWord(rated.Vram))
			: string.Empty;

	private static string CostWord(CostLevel level) => Engine_OwnWords.Say("REFII_SET_COST_" + level.ToString().ToUpperInvariant());

	/// <summary>The video memory line in our words for <paramref name="reading"/>.</summary>
	public static string VramWords(VramReading reading)
	{
		string estimate = VramEstimate.Gigabytes(reading.EstimateBytes);
		if (reading.Fit == VramFit.Unknown)
		{
			return Engine_OwnWords.Say("REFII_SET_VRAM_ESTIMATE", estimate);
		}

		string line = Engine_OwnWords.Say("REFII_SET_VRAM", estimate, VramEstimate.Gigabytes(reading.BudgetBytes));
		return reading.Fit switch
		{
			VramFit.Over => line + " " + Engine_OwnWords.Say("REFII_SET_VRAM_OVER"),
			VramFit.Tight => line + " " + Engine_OwnWords.Say("REFII_SET_VRAM_TIGHT"),
			_ => line,
		};
	}

	/// <summary>
	/// In our words, the first clash that <paramref name="key"/> has at <paramref name="values"/>, by the launcher's own
	/// rules (<see cref="SettingConflictRules"/>); empty when it has none. Another setting that <paramref name="shown"/>
	/// does not hold can only be changed in the launcher, which is in English, so it is named as it is there. Pure.
	/// </summary>
	public static string ClashWords(
		string key, IReadOnlyDictionary<string, string> values, IReadOnlyList<RowSpec> shown, bool isWindows, bool isMobileRenderer)
	{
		IReadOnlyDictionary<string, string>? members = key == Refii.Core.Engine_Rtx.PresetKey && values.TryGetValue(key, out string? preset)
			? RayTracingPresets.Values(preset)
			: null;
		SettingConflict? clash = (members is null
			? SettingConflictRules.Standing(values, key, isWindows, isMobileRenderer)
			: SettingConflictRules.DetectBatchConflicts(values, members, isWindows, isMobileRenderer)).FirstOrDefault();
		if (clash is null)
		{
			return string.Empty;
		}

		SettingAdjustment other = clash.ConflictingSettings.FirstOrDefault(one => members?.ContainsKey(one.Key) != true);
		if (other.Key is null)
		{
			return string.Empty;
		}

		return shown.FirstOrDefault(spec => spec.Key == other.Key) is { } row
			? Engine_OwnWords.Say("REFII_SET_CLASH", Engine_OwnWords.Say(row.LabelKey),
				CaptionFor(other.Key, other.CurrentValue, other.CurrentDisplay), CaptionFor(other.Key, other.SuggestedValue, other.SuggestedDisplay))
			: Engine_OwnWords.Say("REFII_SET_CLASH_LAUNCHER", other.SettingLabel, other.CurrentDisplay, other.SuggestedDisplay);
	}

	/// <summary>Each clashing row's line, by key: worked out when the page is read and when a row changes, not per frame.</summary>
	private readonly Dictionary<string, string> _clashes = new(StringComparer.Ordinal);

	private void RefreshClashes()
	{
		_clashes.Clear();
		// As a commit would leave them, so a preset that is still pending counts with what it sets.
		var values = new Dictionary<string, string>(_values, StringComparer.Ordinal);
		Apply(_rows, row => row < _pending.Length ? _pending[row] : _rows[row].Index, values);
		IReadOnlyList<RowSpec> shown = VisibleSpecs(ReachableSpecs, SettingMetadata.ActiveCapabilities, Refii.Core.Engine_Title.Active);
		foreach (Row row in _rows)
		{
			if (ClashWords(row.Spec.Key, values, shown, OperatingSystem.IsWindows(), SettingMetadata.IsMobileRenderer) is { Length: > 0 } words)
			{
				_clashes[row.Spec.Key] = words;
			}
		}
	}

	private string _vramLine = string.Empty;

	/// <summary>Re-estimates the pending settings at the window's size against the GPU (at most a fresh query every few seconds).</summary>
	private void RefreshVram()
	{
		if (!ShowsVram)
		{
			return;
		}

		var values = new Dictionary<string, string>(_values, StringComparer.Ordinal);
		foreach ((string key, string value) in PendingValues())
		{
			values[key] = value;
		}

		Godot.Vector2I window = Godot.DisplayServer.WindowGetSize();
		VramBreakdown estimate = VramEstimate.EstimateAtChosenSize(values, Math.Max(1, window.X), Math.Max(1, window.Y));
		_vramLine = VramWords(VramEstimate.Read(estimate, Refii.Core.Engine_GpuMemory.Refresh()));
	}

	/// <summary>Reads the launcher's settings afresh (its model, both titles' files) and answers each row's stored index.</summary>
	public override int[] Read()
	{
		_model = new RuntimeSettingsModel();
		_model.Initialize();
		_values = new Dictionary<string, string>(_model.Values, StringComparer.Ordinal);
		Rebuild(null);
		_pending = _rows.Select(row => row.Index).ToArray();
		RefreshClashes();
		RefreshVram();
		return (int[])_pending.Clone();
	}

	/// <summary>A row moved: kept as pending, and rows whose choices follow it (the resolution after the aspect) are rebuilt.</summary>
	public override void Changed(int row, int index)
	{
		EnsureRows();
		if (row < 0 || row >= _rows.Count)
		{
			return;
		}

		if (_pending.Length != _rows.Count)
		{
			_pending = _rows.Select(r => r.Index).ToArray();
		}

		string?[] previousValues = new string?[_rows.Count];
		int[] previousCounts = new int[_rows.Count];
		for (int i = 0; i < _rows.Count; i++)
		{
			previousValues[i] = PendingValue(i);
			previousCounts[i] = _rows[i].Choices.Count;
		}

		string changedKey = _rows[row].Spec.Key;
		_pending[row] = _rows[row].Choices.Count > 0 && index >= 0
			? Math.Clamp(index, 0, _rows[row].Choices.Count - 1)
			: index;
		if (_specs.Any(spec => spec.Choices is not null))
		{
			Rebuild(PendingValues());
			if (_pending.Length != _rows.Count)
			{
				_pending = _rows.Select(r => r.Index).ToArray();
			}

			for (int i = 0; i < _rows.Count; i++)
			{
				if (i == row || _rows[i].Choices.Count == 0)
				{
					continue;
				}

				int count = _rows[i].Choices.Count;
				string? prev = i < previousValues.Length ? previousValues[i] : null;
				bool changedChoices = i >= previousCounts.Length || count != previousCounts[i] ||
					_pending[i] < 0 || _pending[i] >= count ||
					(prev is not null && !RuntimeConfig.SameValue(_rows[i].Choices[_pending[i]].Value, prev));
				if (changedChoices)
				{
					int match = prev is not null ? FindChoiceIndex(_rows[i].Choices, prev) : -1;
					_pending[i] = match >= 0 ? match : Math.Clamp(_pending[i], 0, count - 1);
				}
			}
		}

		int syncedRow = _rows.FindIndex(one => one.Spec.Key == changedKey);
		SyncRayTracingPending(_rows, _pending, syncedRow, _values);
		RefreshClashes();
		RefreshVram();
	}

	/// <summary>
	/// Keeps the ray tracing preset row and its eight effect rows in step while editing pending indices:
	/// moving the preset sets its shown members; moving a member re-evaluates the preset. Pure.
	/// </summary>
	internal static void SyncRayTracingPending(
		IReadOnlyList<Row> rows, int[] pending, int changedRow, IReadOnlyDictionary<string, string> stored)
	{
		if (changedRow < 0 || changedRow >= rows.Count || changedRow >= pending.Length || rows[changedRow].Choices.Count == 0)
		{
			return;
		}

		string changedKey = rows[changedRow].Spec.Key;
		if (changedKey == Refii.Core.Engine_Rtx.PresetKey)
		{
			string chosen = rows[changedRow].Choices[Math.Clamp(pending[changedRow], 0, rows[changedRow].Choices.Count - 1)].Value;
			if (RayTracingPresets.Values(chosen) is not { } members)
			{
				return;
			}

			for (int i = 0; i < rows.Count && i < pending.Length; i++)
			{
				if (members.TryGetValue(rows[i].Spec.Key, out string? memberValue) &&
					FindChoiceIndex(rows[i].Choices, memberValue) is >= 0 and int match)
				{
					pending[i] = match;
				}
			}

			return;
		}

		if (!RayTracingPresets.IsMember(changedKey))
		{
			return;
		}

		int presetRow = -1;
		for (int i = 0; i < rows.Count; i++)
		{
			if (rows[i].Spec.Key == Refii.Core.Engine_Rtx.PresetKey)
			{
				presetRow = i;
				break;
			}
		}

		if (presetRow < 0 || presetRow >= pending.Length)
		{
			return;
		}

		var merged = new Dictionary<string, string>(stored, StringComparer.Ordinal);
		for (int i = 0; i < rows.Count && i < pending.Length; i++)
		{
			if (rows[i].Choices.Count != 0 && RayTracingPresets.IsMember(rows[i].Spec.Key))
			{
				merged[rows[i].Spec.Key] = rows[i].Choices[Math.Clamp(pending[i], 0, rows[i].Choices.Count - 1)].Value;
			}
		}

		string preset = RayTracingPresets.Current(merged);
		if (FindChoiceIndex(rows[presetRow].Choices, preset) is >= 0 and int presetMatch)
		{
			pending[presetRow] = presetMatch;
		}
	}

	public override int ReconcileIndex(int row, int current)
	{
		EnsureRows();
		if (current < 0)
		{
			return current;
		}

		if (row >= 0 && row < _pending.Length && row < _rows.Count && _rows[row].Choices.Count > 0)
		{
			return Math.Clamp(_pending[row], 0, _rows[row].Choices.Count - 1);
		}

		return base.ReconcileIndex(row, current);
	}

	private static int FindChoiceIndex(IReadOnlyList<Choice> choices, string value)
	{
		for (int i = 0; i < choices.Count; i++)
		{
			if (RuntimeConfig.SameValue(choices[i].Value, value))
			{
				return i;
			}
		}

		return -1;
	}

	/// <summary>A: the changed rows into the launcher's model and saved by it, then the running game is told.</summary>
	public override bool Commit(Func<int, int> index)
	{
		if (_model is null)
		{
			Read();
		}

		if (_model is null)
		{
			return true;
		}

		Dictionary<string, string> before = new(_model.Values, StringComparer.Ordinal);
		Dictionary<string, string> changed = Apply(_rows, index, _model.Values);
		if (changed.Count == 0)
		{
			return true;
		}

		// The launcher's lighting composite follows its members, as the launcher's own preset apply keeps it.
		string lighting = _model.CurrentLightingPreset();
		if (!_model.Values.TryGetValue("lighting_preset", out string? lightingWas) || !RuntimeConfig.SameValue(lightingWas, lighting))
		{
			_model.Values["lighting_preset"] = lighting;
			changed["lighting_preset"] = lighting;
		}

		_model.Save();
		Godot.GD.Print($"[settings-page] {Name}: {_model.StatusMessage}: {string.Join(", ", changed)}");
		Refii.Core.Engine_RefiiConfig.NotifySaved(changed);
		AfterSave(changed);

		var revertable = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (Row row in _rows.Where(row => row.Spec.Revertable))
		{
			foreach (string key in row.Spec.Writes.Append(row.Spec.Key))
			{
				if (changed.ContainsKey(key))
				{
					foreach (string all in changed.Keys)
					{
						revertable[all] = before.TryGetValue(all, out string? was) ? was : RuntimeCVarSet.DefaultOf(all);
					}
				}
			}
		}

		if (revertable.Count != 0)
		{
			Engine_KeepChangesPrompt.Begin(revertable, Revert);
		}

		Read();
		return true;
	}

	/// <summary>After a save (or a revert): what the page's settings need beyond the config listeners.</summary>
	protected virtual void AfterSave(IReadOnlyDictionary<string, string> saved)
	{
	}

	/// <summary>Puts <paramref name="before"/> back, as a commit would have written it.</summary>
	private void Revert(IReadOnlyDictionary<string, string> before)
	{
		var model = new RuntimeSettingsModel();
		model.Initialize();
		foreach ((string key, string value) in before)
		{
			model.Values[key] = value;
		}

		model.Values[GraphicsPresets.Key] = model.CurrentGraphicsPreset();
		model.Values["lighting_preset"] = model.CurrentLightingPreset();
		model.Values[Refii.Core.Engine_Rtx.PresetKey] = RayTracingPresets.Current(model.Values);
		model.Save();
		Godot.GD.Print($"[settings-page] {Name}: reverted: {string.Join(", ", before)}");
		Refii.Core.Engine_RefiiConfig.NotifySaved(before);
		AfterSave(before);
		if (_model is not null)
		{
			Read();
		}
	}

	private void EnsureRows()
	{
		if (_rows.Count == 0)
		{
			Read();
		}
	}

	private void Rebuild(IReadOnlyDictionary<string, string>? pending)
	{
		_rows.Clear();
		_rows.AddRange(Build(VisibleSpecs(), _values, pending));
	}

	/// <summary>The pending value of the row that stores <paramref name="key"/>, or null when no such row is shown.</summary>
	protected string? PendingOf(string key)
	{
		EnsureRows();
		int row = _rows.FindIndex(one => one.Spec.Key == key);
		return row < 0 ? null : PendingValue(row);
	}

	private string? PendingValue(int row) =>
		row < _pending.Length && row < _rows.Count && _rows[row].Choices.Count != 0
			? _rows[row].Choices[Math.Clamp(_pending[row], 0, _rows[row].Choices.Count - 1)].Value
			: null;

	private Dictionary<string, string> PendingValues()
	{
		var pending = new Dictionary<string, string>(StringComparer.Ordinal);
		for (int row = 0; row < _rows.Count; ++row)
		{
			if (PendingValue(row) is { } value)
			{
				pending[_rows[row].Spec.Key] = value;
			}
		}

		return pending;
	}
}
