using System;
using System.Threading.Tasks;

namespace Refii.Ui;

/// <summary>
/// The one model load a 3D preview has under way, off the main thread. The panel asks every frame
/// for the same model; this keeps the pending task for the model (hash and dye signature) it was
/// started for, says when it is finished, and drops a result nobody wants any more. Plain .NET:
/// no Godot objects here.
/// </summary>
/// <typeparam name="T">What the load produces.</typeparam>
internal sealed class Engine_UiPreviewLoad<T> where T : class
{
	/// <summary>Where a load stands for the model asked about.</summary>
	internal enum State
	{
		/// <summary>No load for that model: none started, or the one running is for another model.</summary>
		Idle,

		/// <summary>The load for that model is still running.</summary>
		Pending,

		/// <summary>The load for that model finished; its result is handed out once.</summary>
		Ready,

		/// <summary>The load for that model threw; the exception is handed out once.</summary>
		Failed,
	}

	/// <summary>What the panel does for a model it is asked to show.</summary>
	internal enum Step
	{
		/// <summary>A load for it is held: ask <see cref="Check"/>.</summary>
		Wait,

		/// <summary>The streamer already holds the model: show it now, start nothing.</summary>
		UseCached,

		/// <summary>Not held and not cached: load it on a worker.</summary>
		StartTask,
	}

	/// <summary>
	/// The decision for a model the panel is asked about: a held load is waited on, an already
	/// resolved model is shown at once (no blink, no task), anything else loads off-thread.
	/// </summary>
	public static Step Decide(bool loadHeld, bool cached) =>
		loadHeld ? Step.Wait : cached ? Step.UseCached : Step.StartTask;

	private Task<T>? _task;
	private uint _hash;
	private ulong _dye;

	/// <summary>True when a load is held, whatever model it is for.</summary>
	public bool Holds => _task is not null;

	/// <summary>True when a load is held and has finished, its result not yet taken.</summary>
	public bool HoldsFinished => _task is { IsCompleted: true };

	/// <summary>True when the held load is for this model, finished or not.</summary>
	public bool Matches(uint hash, ulong dye) => _task is not null && _hash == hash && _dye == dye;

	/// <summary>
	/// Holds <paramref name="task"/> as the load for this model. A load held for another model is
	/// let go: its result, when it arrives, is dropped with it.
	/// </summary>
	public void Start(uint hash, ulong dye, Task<T> task)
	{
		_task = task;
		_hash = hash;
		_dye = dye;
	}

	/// <summary>Lets the held load go (the panel was cleared or shows something else).</summary>
	public void Clear() => _task = null;

	/// <summary>
	/// Where the load for this model stands. A finished load for ANOTHER model is dropped here and
	/// answers <see cref="State.Idle"/>; a finished one for this model is handed out and cleared.
	/// </summary>
	public State Check(uint hash, ulong dye, out T? result, out Exception? error)
	{
		result = null;
		error = null;
		if (_task is null)
		{
			return State.Idle;
		}

		if (_hash != hash || _dye != dye)
		{
			if (_task.IsCompleted)
			{
				_task = null;
			}

			return State.Idle;
		}

		if (!_task.IsCompleted)
		{
			return State.Pending;
		}

		Task<T> done = _task;
		_task = null;
		if (done.IsFaulted)
		{
			error = done.Exception?.GetBaseException();
			return State.Failed;
		}

		if (done.IsCanceled)
		{
			error = new OperationCanceledException();
			return State.Failed;
		}

		result = done.Result;
		return State.Ready;
	}
}
