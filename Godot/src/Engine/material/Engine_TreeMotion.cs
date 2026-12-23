using System;
using Godot;

namespace Refii.Models;

/// <summary>
/// Motion vectors for the title's tree wind under temporal AA (TAA or FSR 2).
/// </summary>
/// <remarks>
/// WHY. Godot draws a mesh's previous-frame position by running its vertex function a second time
/// with the previous frame's TIME and transforms. The tree sway runs on a global clock
/// (fable_tree_clock, Engine_SceneWind), not TIME, so a lamp's shadow map holding a tree is not
/// redrawn every frame. A global has one value for both runs, so a swaying tree reports no motion
/// and temporal AA smears its leaves.
///
/// While temporal AA is on, in every title (Step 8 item 1, opened to every title in 9B-1a), trees take <see cref="Engine_ShaderFamily.StandardTreeMotionPath"/>. That build reads TIME and
/// winds the clock back by <c>fable_tree_clock_rate</c> times TIME's distance from this frame's TIME,
/// which gives each run its own frame's sway. The renderer's TIME is not readable from C#, so this
/// class mirrors it: Godot adds the frame's scaled step to TIME once per drawn frame, and
/// <see cref="Commit"/> does the same on <c>frame_pre_draw</c>. The shader ignores a mirror more than
/// half a second out, so a bad mirror only falls back to no motion.
///
/// A proxy that casts a tree's shadow keeps the static build (Engine_ShadowProxy), so lamps keep
/// their cached maps. The choice is made when a tree's material is built, so a change of AA
/// reaches trees at the next level load.
/// </remarks>
public static class Engine_TreeMotion
{
	private static readonly StringName RateName = "fable_tree_clock_rate";

	private static bool _hooked;
	private static double _mirror;
	private static double _pending;
	private static double _step;
	private static float _rollover = 3600f;
	private static Vector2 _lastClock;
	private static Vector2 _pendingRate;
	private static ulong _lastClockFrame;
	private static bool _haveClock;
	private static bool _publishedActive;

	/// <summary>Whether the world is drawn with motion vectors: TAA, FSR 2, DLSS or frame generation. Set where the root's 3D quality is applied. Main thread.</summary>
	public static bool Temporal { get; set; }

	/// <summary>Whether trees built now take the motion-vector build.</summary>
	public static bool Enabled =>
		Temporal &&
		!Refii.Core.Engine_Platform.IsMobileRenderer;

	/// <summary>Hooks the frame signals once. Main thread, once the scene tree exists.</summary>
	public static void Hook()
	{
		if (_hooked || Engine.GetMainLoop() is not SceneTree tree)
		{
			return;
		}

		_hooked = true;
		_rollover = (float)Math.Max(1.0, ProjectSettings.GetSetting("rendering/limits/time/time_rollover_secs", 3600.0).AsDouble());
		tree.ProcessFrame += () => BeginFrame(tree.Root.GetProcessDeltaTime());
		RenderingServer.FramePreDraw += Commit;
	}

	/// <summary>The renderer's TIME after a frame of <paramref name="step"/> seconds. Pure.</summary>
	public static double Advance(double time, double step, double rollover) =>
		rollover > 0.0 ? (time + step) % rollover : time + step;

	/// <summary>
	/// How fast a clock ran over the last frame, per second; zero across a gap, a reset or a jump
	/// no frame could make (the phase runs at the wind speed, at most 10). Pure.
	/// </summary>
	public static float Rate(float previous, float current, double step, bool consecutive)
	{
		if (!consecutive || step <= 1e-6)
		{
			return 0f;
		}

		float delta = current - previous;
		return float.IsFinite(delta) && Math.Abs(delta) <= 12.0 * step + 0.25
			? (float)(delta / step)
			: 0f;
	}

	/// <summary>
	/// Start of a frame: the TIME this frame will draw with, reset to a still rate so a frame in which
	/// <see cref="Engine_SceneWind"/> does not run (a pause, a load) shows no motion.
	/// </summary>
	private static void BeginFrame(double step)
	{
		_step = step;
		_pending = Advance(_mirror, step, _rollover);
		_pendingRate = Vector2.Zero;
	}

	/// <summary>A frame is being drawn: publish the resolved clock rate once if temporal tree motion is active, then advance the TIME mirror.</summary>
	private static void Commit()
	{
		if (Enabled)
		{
			Publish(_pendingRate);
			_publishedActive = true;
		}
		else if (_publishedActive)
		{
			RenderingServer.GlobalShaderParameterSet(RateName, Vector4.Zero);
			_publishedActive = false;
		}

		_mirror = _pending;
	}

	/// <summary>The frame's tree clock (Engine_SceneWind.Pump). Main thread, once a frame.</summary>
	internal static void NoteClock(float clock, float phase)
	{
		ulong frame = Engine.GetProcessFrames();
		bool consecutive = _haveClock && frame == _lastClockFrame + 1;
		var current = new Vector2(clock, phase);
		var rate = new Vector2(
			Rate(_lastClock.X, current.X, _step, consecutive),
			Rate(_lastClock.Y, current.Y, _step, consecutive));
		_lastClock = current;
		_lastClockFrame = frame;
		_haveClock = true;
		_pendingRate = rate;
	}

	private static void Publish(Vector2 rate) =>
		RenderingServer.GlobalShaderParameterSet(RateName, new Vector4(rate.X, rate.Y, (float)_pending, _rollover));
}
