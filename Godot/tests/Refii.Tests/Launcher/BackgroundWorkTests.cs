using System;
using System.Threading.Tasks;
using GdUnit4;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Launcher;

/// <summary>
/// The launcher's fire-and-forget work (the mod download, the editor install) reports back even
/// when it throws: the exception becomes a failed result, so the panel's busy state clears instead
/// of standing until the launcher restarts.
/// </summary>
[TestSuite]
public class BackgroundWorkTests
{
	private static Task<(bool Ok, string Error)> ThrowsBeforeItsFirstAwait() =>
		throw new UnauthorizedAccessException("read-only install folder");

	private static async Task<(bool Ok, string Error)> ThrowsAfterAnAwait()
	{
		await Task.Yield();
		throw new System.IO.IOException("disk full");
	}

	[TestCase]
	public async Task AThrowBeforeTheFirstAwaitBecomesAFailedResult()
	{
		(bool ok, string error) = await BackgroundWork.Guarded(
			ThrowsBeforeItsFirstAwait, exception => (false, exception.Message));
		AssertThat(ok).IsFalse();
		AssertThat(error).IsEqual("read-only install folder");
	}

	[TestCase]
	public async Task AThrowAfterAnAwaitBecomesAFailedResult()
	{
		(bool ok, string error) = await BackgroundWork.Guarded(
			ThrowsAfterAnAwait, exception => (false, exception.Message));
		AssertThat(ok).IsFalse();
		AssertThat(error).IsEqual("disk full");
	}

	[TestCase]
	public async Task WorkThatSucceedsPassesItsResultThrough()
	{
		(bool ok, string error) = await BackgroundWork.Guarded(
			() => Task.FromResult((true, string.Empty)), exception => (false, exception.Message));
		AssertThat(ok).IsTrue();
		AssertThat(error).IsEqual(string.Empty);
	}
}
