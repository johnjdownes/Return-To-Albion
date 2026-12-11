namespace Refii.Tests.Core;

using System.Collections.Generic;
using GdUnit4;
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
}
