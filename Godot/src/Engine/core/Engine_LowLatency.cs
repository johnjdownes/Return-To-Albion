using System.Collections.Generic;

namespace Refii.Core;

/// <summary>
/// `low_latency_mode`: how much the drawn world may trail the simulation, and whether the renderer
/// runs on its own thread. Standard is the shipped balance; Low and Ultra trade smoothness under
/// late simulation ticks for a picture closer to the input.
/// </summary>
/// <remarks>
/// <para>THE WORLD IS DRAWN BY THE SHARED PLAYHEAD (<see cref="Engine_TickClock.Pair"/>), between the
/// guest's last two stated ticks, less a margin that grows to the measured lateness of arriving
/// ticks (<see cref="Engine_PairPlayhead.MarginTicks"/>). The margin only exists while ticks arrive
/// late, so lowering its cap costs nothing when they are on time. When they are late, a lower cap
/// does not absorb the late tick: the playhead carries (Engine_PairPlayhead's carry, used by the
/// shared Pair) and draws past the newest pair along its last motion, up to
/// Engine_PairPlayhead.Ceiling (half a tick, 33 ms), and holds only past that. Standard caps the
/// margin at 0.40 of a tick (26.7 ms), Low at 0.20 (13.3 ms), Ultra at 0.10 (6.7 ms).</para>
/// <para>ULTRA ALSO DRAWS ON THE MAIN THREAD from the next launch. Godot's separate render thread
/// draws frame N while the game prepares N+1, which buys throughput for up to one frame of latency.
/// Worth it only where the main thread has headroom.</para>
/// <para>LOW AND ULTRA ALSO TURN NVIDIA REFLEX ON (<see cref="ReflexMode"/>) where our engine has NVIDIA's files and a
/// card that can: it holds the next frame back until the graphics card is nearly ready for it, so input is read later.
/// It gains most where the card, not the processor, is the limit. Frame generation turns it on by itself.</para>
/// <para>`draw_latency_ticks` above 0 overrides the mode's cap, in ticks (at most 0.40).</para>
/// </remarks>
public static class Engine_LowLatency
{
	public const string Key = "low_latency_mode";

	public const string Standard = "standard";

	public const string Low = "low";

	public const string Ultra = "ultra";

	/// <summary>The stored value as one of the three modes; anything else is <see cref="Standard"/>.</summary>
	public static string Normalize(string? value) => (value ?? string.Empty).Trim().Trim('"').ToLowerInvariant() switch
	{
		Low => Low,
		Ultra => Ultra,
		_ => Standard,
	};

	/// <summary>
	/// The stored value as a mode <paramref name="mobileOs"/> offers (<see cref="ModesFor"/>): a phone
	/// has no Ultra, so a saved <c>ultra</c> there reads as <see cref="Low"/>, the nearest it offers.
	/// A platform rule, the same for every title.
	/// </summary>
	public static string Normalize(string? value, bool mobileOs)
	{
		string mode = Normalize(value);
		return mobileOs && mode == Ultra ? Low : mode;
	}

	/// <summary>The shared playhead's margin cap for <paramref name="mode"/>, or <paramref name="drawLatencyTicks"/> when that is set.</summary>
	public static double MarginCapTicks(string? mode, double drawLatencyTicks)
	{
		if (drawLatencyTicks > 0.0 && double.IsFinite(drawLatencyTicks))
		{
			return System.Math.Min(drawLatencyTicks, Engine_PairPlayhead.MaxMarginTicks);
		}

		return Normalize(mode) switch
		{
			Low => 0.20,
			Ultra => 0.10,
			_ => Engine_PairPlayhead.MaxMarginTicks,
		};
	}

	/// <summary>What the engine's Reflex is asked for: 0 off, 1 on, 2 on with the card kept at a high clock (boost). Pure.</summary>
	public static int ReflexMode(string? mode) => Normalize(mode) switch
	{
		Low => 1,
		Ultra => 2,
		_ => 0,
	};

	/// <summary>Whether a change from <paramref name="before"/> to <paramref name="after"/> enters or leaves Ultra, and so the render thread.</summary>
	public static bool ChangesRenderThread(string? before, string? after) =>
		(Normalize(before) == Ultra) != (Normalize(after) == Ultra);

	/// <summary>
	/// The modes a player may pick: Ultra's main-thread drawing is a desktop launch (the Android
	/// renderer's thread is its own setting, android_render_thread), so a phone offers Standard and Low.
	/// </summary>
	public static string[] ModesFor(bool mobileOs) => mobileOs ? new[] { Standard, Low } : new[] { Standard, Low, Ultra };

	/// <summary>Whether the game process should run Godot's renderer on its own thread: `render_thread`, unless Ultra.</summary>
	public static bool SeparateRenderThread(IReadOnlyDictionary<string, string> config) =>
		Engine_RefiiConfig.Bool(config, "render_thread", true) &&
		Normalize(Engine_RefiiConfig.String(config, Key, Standard), Engine_Platform.IsMobileOs) != Ultra;
}
