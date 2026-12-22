namespace Refii.Tests.Core;

using System.Collections.Generic;
using GdUnit4;
using Refii.Launcher.Core;
using System.Linq;
using static GdUnit4.Assertions;
using Refii.Core;

/// <summary>
/// A save in game tells the running game (9B-1a S-2, <see cref="Engine_RefiiConfig.NotifySaved"/>):
/// each saved key reaches the change listeners once, its value bare, and the switches' generation
/// moves so a reader that polls it reads again.
/// </summary>
[TestSuite]
public class EngineRefiiConfigNotifySavedTests
{
	[TestCase]
	public void EachSavedKeyReachesTheListenersOnce()
	{
		var heard = new List<(string Key, string Value)>();
		void Listen(string key, string value)
		{
			if (key.StartsWith("refii_test_notify_", System.StringComparison.Ordinal))
			{
				heard.Add((key, value));
			}
		}

		int before = Engine_Switches.Generation;
		Engine_RefiiConfig.OnConfigChanged += Listen;
		try
		{
			Engine_RefiiConfig.NotifySaved(new Dictionary<string, string>
			{
				["refii_test_notify_a"] = "\"high\"",
				["refii_test_notify_b"] = " true ",
			});
		}
		finally
		{
			Engine_RefiiConfig.OnConfigChanged -= Listen;
		}

		AssertThat(heard.Count).IsEqual(2);
		AssertThat(heard).Contains(("refii_test_notify_a", "high"), ("refii_test_notify_b", "true"));
		AssertThat(Engine_Switches.Generation).IsNotEqual(before);
	}

	/// <summary>What the listeners hear of <paramref name="names"/> (any case) for one save.</summary>
	private static List<(string Key, string Value)> Heard(
		Dictionary<string, string> saved, string[] removed, params string[] names)
	{
		var heard = new List<(string Key, string Value)>();
		void Listen(string key, string value)
		{
			if (System.Array.Exists(names, name => name.Equals(key, System.StringComparison.OrdinalIgnoreCase)))
			{
				heard.Add((key, value));
			}
		}

		Engine_RefiiConfig.OnConfigChanged += Listen;
		try
		{
			Engine_RefiiConfig.NotifySaved(saved, removed);
		}
		finally
		{
			Engine_RefiiConfig.OnConfigChanged -= Listen;
		}

		return heard;
	}

	[TestCase]
	public void AKeySavedUnderAnotherCaseIsNotAlsoToldAsRemoved()
	{
		List<(string Key, string Value)> heard = Heard(
			new Dictionary<string, string> { ["refii_test_case"] = "1" }, new[] { "REFII_TEST_CASE" }, "refii_test_case");

		AssertThat(heard.Count).IsEqual(1);
		AssertThat(heard[0]).IsEqual(("refii_test_case", "1"));
	}

	[TestCase]
	public void AKeyRemovedTwiceIsToldOnce()
	{
		List<(string Key, string Value)> heard = Heard(new Dictionary<string, string>(),
			new[] { "refii_test_twice", "refii_test_twice", "Refii_Test_Twice" }, "refii_test_twice");

		AssertThat(heard.Count).IsEqual(1);
	}

	[TestCase]
	public void ARemovedKeyFindsItsDefaultInAnyCase()
	{
		// A setting only the shared catalogue knows, so the second lookup is the one that answers.
		RuntimeCVarDefinition native = RuntimeCVarSet.All.First(def => def.DefaultValue.Length != 0 &&
			!RuntimeCVarsGodot.Definitions.Any(godot => godot.Name.Equals(def.Name, System.StringComparison.OrdinalIgnoreCase)));
		string shouted = native.Name.ToUpperInvariant();

		List<(string Key, string Value)> heard = Heard(new Dictionary<string, string>(), new[] { shouted }, shouted);

		AssertThat(heard.Count).IsEqual(1);
		AssertThat(heard[0].Value).IsEqual(native.DefaultValue);
	}
}
