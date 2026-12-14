namespace Refii.Tests.Core;

using System.Collections.Generic;
using GdUnit4;
using Refii.Game;
using static GdUnit4.Assertions;

/// <summary>
/// The debug channel's flight recorder runs its thread snapshot and file work off the main thread,
/// one write at a time; a beat that finds the last still running is skipped and counted.
/// </summary>
[TestSuite]
public class FlightRecorderTests
{
	[TestCase]
	public void ALineIsOneJsonObjectWithTheThreadsAndANewline()
	{
		var line = new Dictionary<string, object?> { ["t"] = "12:00:01", ["up"] = 7, ["boot"] = "abc", ["guest"] = true };
		string text = FlightRecorder.Assemble(line, new List<string> { "5:0000FF00:00001234" });
		AssertThat(text.EndsWith('\n')).IsTrue();
		AssertThat(text).IsEqual("{\"t\":\"12:00:01\",\"up\":7,\"boot\":\"abc\",\"guest\":true,\"threads\":[\"5:0000FF00:00001234\"]}\n");

		var bare = new Dictionary<string, object?> { ["t"] = "12:00:02", ["guest"] = false };
		AssertThat(FlightRecorder.Assemble(bare, new List<string>())).IsEqual("{\"t\":\"12:00:02\",\"guest\":false}\n");
	}

	[TestCase]
	public void ABeatIsSkippedAndCountedWhileOneIsInFlight()
	{
		var gate = new FlightBeatGate();
		AssertThat(gate.TryBegin()).IsTrue();
		AssertThat(gate.TryBegin()).IsFalse();
		AssertThat(gate.TryBegin()).IsFalse();
		AssertThat(gate.Skipped).IsEqual(2);
		gate.End();
		AssertThat(gate.TryBegin()).IsTrue();
		AssertThat(gate.Skipped).IsEqual(2);
	}
}
