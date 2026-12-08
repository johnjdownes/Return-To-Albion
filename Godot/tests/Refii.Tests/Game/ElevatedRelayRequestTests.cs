using System.Text;
using GdUnit4;
using Refii.Game;
using static GdUnit4.Assertions;

namespace Refii.Tests.Game;

/// <summary>
/// The elevated relay's request file lives in the user's own data folder, written before the
/// permission prompt and read after it. The relay's command line carries the file's SHA-256, fixed
/// once Windows elevates it, and a file that does not match — one swapped in while the prompt was up
/// — is refused.
/// </summary>
[TestSuite]
public class ElevatedRelayRequestTests
{
	private static readonly byte[] Written =
		Encoding.UTF8.GetBytes("{\"WorkingDirectory\":\"C:\\\\Games\",\"Arguments\":[],\"Environment\":{}}");

	[TestCase]
	public void TheRelayArgumentsCarryTheFileAndItsHash()
	{
		(string? file, string? hash) = GameElevatedLaunch.ParseRelayArguments(
			new[] { "--headless", "--refii-elevated-relay", "/tmp/req.json", "abc123" });
		AssertThat(file).IsEqual("/tmp/req.json");
		AssertThat(hash).IsEqual("abc123");

		(file, hash) = GameElevatedLaunch.ParseRelayArguments(new[] { "--refii-elevated-relay", "/tmp/req.json" });
		AssertThat(file).IsEqual("/tmp/req.json");
		AssertThat(hash).IsNull();

		(file, hash) = GameElevatedLaunch.ParseRelayArguments(new[] { "--headless" });
		AssertThat(file).IsNull();
		AssertThat(hash).IsNull();
	}

	[TestCase]
	public void TheFileTheLauncherWroteIsAccepted()
	{
		string hash = GameElevatedLaunch.HashOf(Written);
		AssertThat(hash.Length).IsEqual(64);
		AssertThat(GameElevatedLaunch.RequestMatches(Written, hash)).IsTrue();
		AssertThat(GameElevatedLaunch.RequestMatches(Written, hash.ToUpperInvariant())).IsTrue();
	}

	[TestCase]
	public void AFileSwappedWhileThePromptWasUpIsRefused()
	{
		string hash = GameElevatedLaunch.HashOf(Written);
		byte[] swapped = Encoding.UTF8.GetBytes(
			"{\"WorkingDirectory\":\"C:\\\\Users\\\\x\",\"Arguments\":[\"--evil\"],\"Environment\":{}}");

		AssertThat(GameElevatedLaunch.RequestMatches(swapped, hash)).IsFalse();
	}

	[TestCase]
	public void ARelayStartedWithoutAHashRefusesEveryFile()
	{
		AssertThat(GameElevatedLaunch.RequestMatches(Written, null)).IsFalse();
		AssertThat(GameElevatedLaunch.RequestMatches(Written, string.Empty)).IsFalse();
	}
}
