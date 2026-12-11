using System;
using System.Threading.Tasks;

namespace Refii.Launcher.Core;

/// <summary>
/// For fire-and-forget launcher work whose result the UI waits on. An exception from the work —
/// thrown before its first await or after — becomes a result through <c>onError</c>, so the code that
/// clears a busy state or closes a progress dialog always runs. Left to the task, the exception is
/// discarded unobserved and the panel stays "Preparing…" until the launcher restarts.
/// </summary>
public static class BackgroundWork
{
	public static async Task<T> Guarded<T>(Func<Task<T>> work, Func<Exception, T> onError)
	{
		try
		{
			return await work().ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			return onError(exception);
		}
	}
}
