namespace Refii.Tests.Modding;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Mods;

/// <summary>
/// GAMEPLAY MODIFIERS (9B-6a AAA-40) IS PURE LUA ON THE MOD API: each hero's damage dealt, damage taken,
/// experience and gold scales, stored per hero (player_save), on a pause-menu page of rows the Lua states.
/// Every Refii call is catalogued, every subscribed event is catalogued, every field it writes is writable,
/// the vanilla default is 100%, its page is the one its templates declare, and every language has every key.
/// </summary>
[TestSuite]
public class GameplayModifiersModTests
{
	private static string? ModFolder()
	{
		string? at = AppContext.BaseDirectory;
		for (int i = 0; i < 16 && at != null; i++)
		{
			string candidate = Path.Combine(at, "Fable2", "mods-src", "gameplay_modifiers");
			if (File.Exists(Path.Combine(candidate, "mod", "init.lua")))
			{
				return candidate;
			}

			at = Path.GetDirectoryName(at);
		}

		return null;
	}

	[TestCase]
	public void ItUsesOnlyTheCataloguedApi()
	{
		if (ModFolder() is not { } mod)
		{
			return;
		}

		string lua = File.ReadAllText(Path.Combine(mod, "mod", "init.lua"));
		string catalog = string.Join("\n", ModApi.LuaHelpers.Select(h => h.Signature));
		foreach (string name in Regex.Matches(lua, @"Refii\.([a-z_]+)\(").Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal))
		{
			AssertThat(name == "on" || catalog.Contains("Refii." + name + "(", StringComparison.Ordinal))
				.OverrideFailureMessage($"Refii.{name} is not in ModApi.LuaHelpers").IsTrue();
		}

		AssertThat(Regex.IsMatch(lua, @"Refii\._")).IsFalse();
		var written = new Dictionary<string, string> { ["hit"] = "damage", ["experience"] = "amount", ["gold"] = "delta" };
		foreach (string name in Regex.Matches(lua, @"Refii\.on\(""([a-z_]+)""").Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal))
		{
			ModApiEvent? catalogued = ModApi.Find(name);
			AssertThat(catalogued).OverrideFailureMessage($"\"{name}\" is not a catalogued event").IsNotNull();
			if (written.TryGetValue(name, out string? field))
			{
				AssertThat(catalogued!.Fields.Any(f => f.Name == field && f.Writable))
					.OverrideFailureMessage($"{name}.{field} is not writable").IsTrue();
				AssertThat(lua).Contains("e." + field + " = ");
			}
		}

		// Per hero and saved with it; 100% is the game as it is.
		AssertThat(lua).Contains("Refii.player_save(");
		AssertThat(lua).Contains("Refii.player_value(p, scale.key, 100)");
		// The co-op share and spending are left alone, so a scale is not applied twice or to a price.
		AssertThat(lua).Contains("not e.share");
		AssertThat(lua).Contains("not e.nested");
	}

	[TestCase]
	public void ItsPageAndWordsAreDeclared()
	{
		if (ModFolder() is not { } mod)
		{
			return;
		}

		using JsonDocument templates = JsonDocument.Parse(File.ReadAllText(Path.Combine(mod, "ui", "templates.json")));
		JsonElement menus = templates.RootElement.GetProperty("menus");
		AssertThat(menus.GetProperty("gameplay_modifiers.root").GetProperty("source").GetString()).IsEqual("rows");
		string lua = File.ReadAllText(Path.Combine(mod, "mod", "init.lua"));
		AssertThat(lua).Contains("Refii.set_menu_rows(\"gameplay_modifiers.root\"");
		AssertThat(lua).Contains("e.row == \"gameplay_modifiers.menu\"");

		var keys = new HashSet<string>(Regex.Matches(lua + File.ReadAllText(Path.Combine(mod, "ui", "templates.json")) +
			File.ReadAllText(Path.Combine(mod, "mod.toml")), @"\b(GAMEPLAY_MODIFIERS[A-Z_]*)\b").Select(m => m.Groups[1].Value));
		string[] cultures = Directory.GetDirectories(Path.Combine(mod, "language")).Select(Path.GetFileName).OfType<string>().ToArray();
		AssertThat(cultures.Length).IsEqual(13);
		foreach (string culture in cultures)
		{
			string table = File.ReadAllText(Path.Combine(mod, "language", culture, "text", "book.babel.csv"));
			foreach (string key in keys)
			{
				AssertThat(table.Contains("\n" + key + ",", StringComparison.Ordinal))
					.OverrideFailureMessage($"{culture} has no {key}").IsTrue();
			}
		}
	}
}
