using System.Collections.Generic;
using GdUnit4;
using Refii.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>The game's boolean config reading agrees with the launcher's.</summary>
[TestSuite]
public sealed class Engine_RefiiConfigBoolTests
{
	/// <summary>A hand-edited file may say yes/on/no/off, which the launcher accepts; the game must read the same value.</summary>
	[TestCase]
	public void YesOnNoOffReadLikeTheLauncher()
	{
		foreach (string on in new[] { "yes", "ON", "\"Yes\"", "true", "1" })
		{
			AssertThat(Engine_RefiiConfig.Bool(new Dictionary<string, string> { ["k"] = on }, "k", false)).IsTrue();
		}

		foreach (string off in new[] { "no", "OFF", "\"No\"", "false", "0" })
		{
			AssertThat(Engine_RefiiConfig.Bool(new Dictionary<string, string> { ["k"] = off }, "k", true)).IsFalse();
		}

		AssertThat(Engine_RefiiConfig.Bool(new Dictionary<string, string> { ["k"] = "maybe" }, "k", true)).IsTrue();
	}
}
