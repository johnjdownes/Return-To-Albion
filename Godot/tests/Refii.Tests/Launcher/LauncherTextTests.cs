namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GdUnit4;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// The launcher's words in one lookup (<see cref="LauncherText"/>): every key the code asks for is in the
/// English table, the tabs and sections have their entries, the settings' English reaches the screen
/// unchanged, a missing key shows as itself, and another table overlays English.
/// </summary>
[TestSuite]
public sealed class LauncherTextTests
{
	[AfterTest]
	public void RestorePlatform() => SettingMetadata.CapabilitiesOverride = null;

	private static IEnumerable<string> LauncherSources()
	{
		string root = Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src", "launcher");
		return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
			.Where(path => !Path.GetFileName(path).StartsWith("LauncherText", StringComparison.Ordinal));
	}

	/// <summary>The keys the code names: <c>LauncherText.Get("key")</c> and any other key-shaped literal (a key handed to a Format helper).</summary>
	private static readonly Regex GetLiteral = new(@"LauncherText\.Get\(\s*""([^""]+)""\s*\)", RegexOptions.Compiled);
	private static readonly Regex KeyShaped = new(@"""((?:launcher|settings)\.[a-z0-9_.]+)""", RegexOptions.Compiled);
	private static readonly Regex GetAny = new(@"LauncherText\.Get\(\s*(?!"")([^)]*)\)", RegexOptions.Compiled);

	[TestCase]
	public void EveryKeyTheCodeNamesIsInTheEnglishTable()
	{
		var named = new HashSet<string>(StringComparer.Ordinal);
		foreach (string path in LauncherSources())
		{
			string source = File.ReadAllText(path);
			foreach (Match match in GetLiteral.Matches(source))
			{
				named.Add(match.Groups[1].Value);
			}

			foreach (Match match in KeyShaped.Matches(source))
			{
				named.Add(match.Groups[1].Value);
			}
		}

		AssertThat(named.Count).OverrideFailureMessage("the key scan found " + named.Count).IsGreater(40);
		string[] missing = named.Where(key => !LauncherText.English.ContainsKey(key)).OrderBy(key => key).ToArray();
		AssertThat(missing.Length).OverrideFailureMessage("keys with no English entry: " + string.Join(", ", missing)).IsEqual(0);
	}

	private static readonly Regex FormatCall = new(@"LauncherText\.Format\(", RegexOptions.Compiled);
	private static readonly Regex FormatKeys = new(
		@"^\s*(?:""(?<k>[^""]+)""|[^,""]*\?\s*""(?<a>[^""]+)""\s*:\s*""(?<b>[^""]+)"")\s*(?:,|$)", RegexOptions.Compiled);

	/// <summary>
	/// A key is always a literal (or a choice between two literals). The one place that passes a variable on is
	/// <c>LauncherText.Format</c> itself, which hands its own <c>key</c> to <c>Get</c>.
	/// </summary>
	[TestCase]
	public void EveryGetAndFormatTakesALiteralKey()
	{
		var offenders = new List<string>();
		foreach (string path in LauncherSources())
		{
			string source = File.ReadAllText(path);
			foreach (Match match in GetAny.Matches(source))
			{
				offenders.Add(Path.GetFileName(path) + ": LauncherText.Get(" + match.Groups[1].Value.Trim() + ")");
			}

			foreach (Match call in FormatCall.Matches(source))
			{
				string argument = ArgumentsOf(source, call.Index + call.Length).First();
				if (!FormatKeys.IsMatch(argument + ","))
				{
					offenders.Add(Path.GetFileName(path) + ": LauncherText.Format(" + argument.Trim() + ")");
				}
			}
		}

		AssertThat(offenders.Count).OverrideFailureMessage("non-literal keys: " + string.Join("; ", offenders)).IsEqual(0);

		string own = File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src", "launcher", "core", "LauncherText.cs"));
		AssertThat(Regex.Matches(own, @"\bGet\(key\)").Count).OverrideFailureMessage("only Format passes a variable key").IsEqual(1);
		AssertThat(own.IndexOf("Get(key)", StringComparison.Ordinal)).IsGreater(own.IndexOf("public static string Format(", StringComparison.Ordinal));
	}

	/// <summary>The top-level arguments of the call whose argument list starts at <paramref name="start"/>.</summary>
	private static List<string> ArgumentsOf(string source, int start)
	{
		var arguments = new List<string>();
		int depth = 0;
		int from = start;
		bool inString = false;
		for (int i = start; i < source.Length; i++)
		{
			char c = source[i];
			if (inString)
			{
				if (c == '\\')
				{
					i++;
				}
				else if (c == '"')
				{
					inString = false;
				}

				continue;
			}

			switch (c)
			{
				case '"':
					inString = true;
					break;
				case '(':
				case '[':
				case '{':
					depth++;
					break;
				case ')':
				case ']':
				case '}':
					if (depth == 0)
					{
						arguments.Add(source[from..i]);
						return arguments;
					}

					depth--;
					break;
				case ',' when depth == 0:
					arguments.Add(source[from..i]);
					from = i + 1;
					break;
			}
		}

		arguments.Add(source[from..]);
		return arguments;
	}

	[TestCase]
	public void EveryFormatCallFillsInAsManyArgumentsAsItsEnglishTakes()
	{
		int checkedCalls = 0;
		foreach (string path in LauncherSources())
		{
			string source = File.ReadAllText(path);
			foreach (Match call in FormatCall.Matches(source))
			{
				List<string> arguments = ArgumentsOf(source, call.Index + call.Length);
				Match keys = FormatKeys.Match(arguments[0] + ",");
				foreach (string key in new[] { "k", "a", "b" }.Select(name => keys.Groups[name].Value).Where(v => v.Length != 0))
				{
					int needed = Regex.Matches(LauncherText.English[key], @"\{(\d+)").Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(-1).Max() + 1;
					AssertThat(arguments.Count - 1)
						.OverrideFailureMessage($"{Path.GetFileName(path)}: {key} takes {needed} arguments, the call gives {arguments.Count - 1}")
						.IsEqual(needed);
					checkedCalls++;
				}
			}
		}

		AssertThat(checkedCalls).OverrideFailureMessage("calls checked: " + checkedCalls).IsGreater(25);
	}

	[TestCase]
	public void ATableEntryThatDoesNotFitFallsBackToEnglish()
	{
		using (LauncherText.UseTableForTests(new Dictionary<string, string> { ["launcher.update.available_title"] = "{0} / {1}" }))
		{
			AssertThat(LauncherText.Format("launcher.update.available_title", "Build 7")).IsEqual("Build 7 is available");
		}

		using (LauncherText.UseTableForTests(new Dictionary<string, string> { ["launcher.update.available_title"] = "{0}!" }))
		{
			AssertThat(LauncherText.Format("launcher.update.available_title", "Build 7")).IsEqual("Build 7!");
		}

		AssertThat(LauncherText.Format("launcher.update.available_title", "Build 7")).IsEqual("Build 7 is available");
		AssertThat(LauncherText.Format("launcher.no.such.key", "x")).IsEqual("launcher.no.such.key");
	}

	[TestCase]
	public void TheLookTooltipConstMatchesItsEnglish()
	{
		AssertThat(LauncherText.Get("settings.look.classic_tip")).IsEqual(Refii.Launcher.SettingsPanel.ClassicLookExperimentalTooltip);
		AssertThat(LauncherText.Get("settings.note.restart")).IsEqual(SettingMetadata.RestartSettingNote);
	}

	[TestCase]
	public void EveryTabHasAShortAndAFullName()
	{
		foreach (SettingsTab tab in Enum.GetValues<SettingsTab>())
		{
			AssertThat(LauncherText.English.ContainsKey("tab." + tab)).OverrideFailureMessage("tab." + tab).IsTrue();
			AssertThat(LauncherText.English.ContainsKey("tab." + tab + ".full")).OverrideFailureMessage("tab." + tab + ".full").IsTrue();
		}
	}

	[TestCase]
	public void TheTabsReadAsTheyAlwaysDid()
	{
		var title = new Dictionary<SettingsTab, string>
		{
			[SettingsTab.Display] = "Display", [SettingsTab.Graphics] = "Graphics", [SettingsTab.Audio] = "Audio",
			[SettingsTab.Gameplay] = "Gameplay", [SettingsTab.Controls] = "Controls", [SettingsTab.Keybindings] = "Keys",
			[SettingsTab.Accessibility] = "Accessibility", [SettingsTab.Developer] = "Debug",
		};
		var full = new Dictionary<SettingsTab, string>
		{
			[SettingsTab.Display] = "Display", [SettingsTab.Graphics] = "Graphics", [SettingsTab.Audio] = "Audio",
			[SettingsTab.Gameplay] = "Gameplay", [SettingsTab.Controls] = "Controls", [SettingsTab.Keybindings] = "Keybindings",
			[SettingsTab.Accessibility] = "Accessibility", [SettingsTab.Developer] = "Debug & Profiling",
		};
		AssertThat(title.Count).IsEqual(Enum.GetValues<SettingsTab>().Length);
		foreach (SettingsTab tab in Enum.GetValues<SettingsTab>())
		{
			AssertThat(SettingMetadata.TabTitle(tab)).IsEqual(title[tab]);
			AssertThat(SettingMetadata.TabFullName(tab)).IsEqual(full[tab]);
		}
	}

	/// <summary>A section a mod or a mod title names is made at run time; every other one has its entry.</summary>
	private static bool IsMadeAtRunTime(string section) =>
		section.StartsWith("Mod: ", StringComparison.Ordinal) || section.EndsWith(" (Controller)", StringComparison.Ordinal);

	[TestCase]
	public void EverySectionAnyDefinitionUsesHasAnEntry()
	{
		// Every section constant SettingMetadata declares, found by name, so a new one cannot be forgotten.
		var sections = typeof(SettingMetadata)
			.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
			.Where(field => field.IsLiteral && field.FieldType == typeof(string) && field.Name.EndsWith("Section", StringComparison.Ordinal))
			.Select(field => (string)field.GetRawConstantValue()!)
			.ToHashSet(StringComparer.Ordinal);
		AssertThat(sections.Count).OverrideFailureMessage("section constants found: " + sections.Count).IsGreaterEqual(8);
		foreach (SettingCapabilities? capabilities in new SettingCapabilities?[] { SettingMetadata.DesktopForwardPlus, SettingMetadata.MobilePhone })
		{
			SettingMetadata.CapabilitiesOverride = capabilities;
			foreach (RuntimeCVarDefinition definition in RuntimeCVarSet.All)
			{
				sections.Add(SettingMetadata.Classify(definition).Section);
			}
		}

		string[] missing = sections
			.Where(section => !IsMadeAtRunTime(section) && !LauncherText.English.ContainsKey("section." + section))
			.OrderBy(section => section).ToArray();
		AssertThat(missing.Length).OverrideFailureMessage("sections with no entry: " + string.Join(", ", missing)).IsEqual(0);
		AssertThat(LauncherText.Section("Window & Monitor")).IsEqual("Window & Monitor");
		AssertThat(LauncherText.Section("Mod: Some Mod")).IsEqual("Mod: Some Mod");
	}

	[TestCase]
	public void EverySettingsLabelReachesTheScreenAsItWasWritten()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		AssertThat(SettingMetadata.Label(RuntimeCVarSet.All.First(d => d.Name == "hud_scale"))).IsEqual("HUD Size");
		AssertThat(SettingMetadata.Label(RuntimeCVarSet.All.First(d => d.Name == "hud_safe_zone"))).IsEqual("HUD Safe Zone");
		AssertThat(SettingMetadata.Label(RuntimeCVarSet.All.First(d => d.Name == "camera_fov_offset"))).IsEqual("Field of View");
		AssertThat(SettingMetadata.Label(RuntimeCVarSet.All.First(d => d.Name == LauncherScale.UserScaleKey))).IsEqual("Launcher Size");
		AssertThat(SettingMetadata.Label(RuntimeCVarSet.All.First(d => d.Name == "video_skip_after"))).IsEqual("Movie Skip Safety Delay");

		foreach (RuntimeCVarDefinition definition in RuntimeCVarSet.All)
		{
			SettingPresentation meta = SettingMetadata.Classify(definition);
			AssertThat(string.IsNullOrWhiteSpace(meta.Label)).OverrideFailureMessage(definition.Name + " has no label").IsFalse();
			(string label, string? summary) = SettingMetadata.EnglishText(definition);
			AssertThat(meta.Label).OverrideFailureMessage(definition.Name).IsEqual(label);
			AssertThat(meta.Summary ?? string.Empty).OverrideFailureMessage(definition.Name).IsEqual(summary ?? string.Empty);
			AssertThat(LauncherText.English["setting." + definition.Name + ".label"]).IsEqual(label);
		}
	}

	[TestCase]
	public void NoEnglishEntryIsEmptyAndNoKeyHasSpacesAtItsEnds()
	{
		foreach ((string key, string value) in LauncherText.English)
		{
			AssertThat(string.IsNullOrWhiteSpace(value)).OverrideFailureMessage(key + " is empty").IsFalse();
			AssertThat(key == key.Trim()).OverrideFailureMessage("'" + key + "' has spaces at its ends").IsTrue();
		}
	}

	[TestCase]
	public void AMissingKeyComesBackAsItselfAndDoesNotThrow()
	{
		AssertThat(LauncherText.Get("launcher.menu.fle")).IsEqual("launcher.menu.fle");
		AssertThat(LauncherText.Get("launcher.menu.fle")).IsEqual("launcher.menu.fle");
		AssertThat(LauncherText.Get(string.Empty)).IsEqual(string.Empty);
		AssertThat(LauncherText.Get("launcher.menu.file")).IsEqual("File");
	}

	private static string PlainKeyForTest => SettingMetadata.EnglishPlainLabelEntries().First().Key;
	private static string AboutKeyForTest => SettingMetadata.EnglishAboutEntries().First().Key;

	[TestCase]
	public void ASecondTableOverridesAndFallsBackToEnglish()
	{
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;
		RuntimeCVarDefinition hud = RuntimeCVarSet.All.First(d => d.Name == "hud_scale");
		using (LauncherText.UseTableForTests(new Dictionary<string, string>
		{
			["tab.Graphics"] = "GRAFIK",
			["setting.hud_scale.label"] = "X",
			["section.Interface"] = "SCHNITTSTELLE",
			["setting.hud_scale.summary"] = "S",
			["setting." + PlainKeyForTest + ".plain_label"] = "P",
			["setting." + AboutKeyForTest + ".about"] = "A",
		}))
		{
			AssertThat(SettingMetadata.TabTitle(SettingsTab.Graphics)).IsEqual("GRAFIK");
			AssertThat(SettingMetadata.Label(hud)).IsEqual("X");
			AssertThat(SettingMetadata.Classify(hud).Label).IsEqual("X");
			AssertThat(SettingMetadata.Label("hud_scale")).IsEqual("X");
			AssertThat(LauncherText.Section("Interface")).IsEqual("SCHNITTSTELLE");

			// The summary, the touch layout's own name and its explanation overlay the same way.
			AssertThat(SettingMetadata.Classify(hud).Summary).IsEqual("S");
			(string plainKey, _) = SettingMetadata.EnglishPlainLabelEntries().First();
			(string aboutKey, _) = SettingMetadata.EnglishAboutEntries().First();
			SettingMetadata.CapabilitiesOverride = SettingMetadata.MobilePhone;
			AssertThat(SettingMetadata.Label(plainKey)).IsEqual("P");
			AssertThat(SettingMetadata.Classify(RuntimeCVarSet.All.First(d => d.Name == plainKey)).Label).IsEqual("P");
			AssertThat(SettingMetadata.About(aboutKey)).IsEqual("A");
			AssertThat(LauncherText.English.ContainsKey("setting." + plainKey + ".plain_label")).IsTrue();
			SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus;

			// What the table lacks is English.
			AssertThat(SettingMetadata.TabTitle(SettingsTab.Audio)).IsEqual("Audio");
			AssertThat(LauncherText.Get("launcher.menu.file")).IsEqual("File");
			AssertThat(SettingMetadata.Label(RuntimeCVarSet.All.First(d => d.Name == "hud_safe_zone"))).IsEqual("HUD Safe Zone");
		}

		AssertThat(SettingMetadata.TabTitle(SettingsTab.Graphics)).IsEqual("Graphics");
		AssertThat(SettingMetadata.Label(hud)).IsEqual("HUD Size");
		AssertThat(LauncherText.Section("Interface")).IsEqual("Interface");
	}

	[TestCase]
	public void EveryFormatEntryIsFilledInWithStringFormatWhereItIsUsed()
	{
		string[] formats = LauncherText.English.Where(pair => pair.Value.Contains("{0}", StringComparison.Ordinal))
			.Select(pair => pair.Key).Where(key => !key.StartsWith("setting.", StringComparison.Ordinal)).ToArray();
		AssertThat(formats.Length).OverrideFailureMessage("format entries: " + formats.Length).IsGreater(10);
		string all = string.Join("\n", LauncherSources().Select(File.ReadAllText));
		foreach (string key in formats)
		{
			string literal = "\"" + key + "\"";
			bool used = all.Contains(literal, StringComparison.Ordinal);
			if (!used)
			{
				continue; // a format kept for a later page, not used yet
			}

			bool formatted = Regex.IsMatch(all, @"\bFormat\([^;]*?" + Regex.Escape(literal), RegexOptions.Singleline) ||
				Regex.IsMatch(all, @"string\.Format\([^;]*?" + Regex.Escape(literal), RegexOptions.Singleline);
			AssertThat(formatted).OverrideFailureMessage(key + " has {0} but is not run through string.Format").IsTrue();
			AssertThat(Regex.IsMatch(all, @"LauncherText\.Get\(\s*" + Regex.Escape(literal) + @"\s*\)")).OverrideFailureMessage(key + " is read raw").IsFalse();
		}
	}

	/// <summary>
	/// Every shared menu entry, drawer tab and Fable 2 info tab reaches the lookup. The English of a fallback is the
	/// same text, so the table in use marks every word it supplies and a fallback shows as unmarked. The phone's own
	/// File menu entries (Install from ISO, Export logs...) are deliberately passed through and are not listed here.
	/// </summary>
	[TestCase, RequireGodotRuntime]
	public void EveryMenuEntryAndTabNameIsMappedToAKey()
	{
		var marked = LauncherText.English.ToDictionary(pair => pair.Key, pair => "~" + pair.Value, StringComparer.Ordinal);
		using (LauncherText.UseTableForTests(marked))
		{
			foreach (string item in Refii.Launcher.LauncherApp.FileMenuItems.Where(item => item.Length != 0))
			{
				AssertThat(Refii.Launcher.LauncherApp.MenuLabel(item)).OverrideFailureMessage("menu entry " + item).StartsWith("~");
			}

			foreach (string tab in Refii.Launcher.LauncherApp.DebugTabs)
			{
				AssertThat(Refii.Launcher.LauncherApp.DrawerTabLabel(tab)).OverrideFailureMessage("drawer tab " + tab).StartsWith("~");
			}

			foreach (string name in new[] { "Updates" }.Concat(LauncherTitleScreen.For(Refii.Core.Engine_Title.Fable2).InfoTabs.Select(t => t.Name)))
			{
				string label = name == "Updates" ? Refii.Launcher.LauncherApp.DrawerTabLabel(name) : Refii.Launcher.LauncherApp.InfoTabLabel(name);
				AssertThat(label).OverrideFailureMessage("tab " + name).StartsWith("~");
			}
		}

		AssertThat(Refii.Launcher.LauncherApp.MenuLabel("Install from ISO")).IsEqual("Install from ISO");
	}
}
