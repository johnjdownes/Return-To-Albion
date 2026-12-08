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
/// shows the late tick as a brief hold instead of absorbing it: Standard caps it at 0.40 of a tick
/// (26.7 ms), Low at 0.20 (13.3 ms), Ultra at 0.10 (6.7 ms).</para>
/// <para>ULTRA ALSO DRAWS ON THE MAIN THREAD from the next launch. Godot's separate render thread
/// draws frame N while the game prepares N+1, which buys throughput for up to one frame of latency.
/// Worth it only where the main thread has headroom.</para>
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

	/// <summary>Whether the game process should run Godot's renderer on its own thread: `render_thread`, unless Ultra.</summary>
	public static bool SeparateRenderThread(IReadOnlyDictionary<string, string> config) =>
		Engine_RefiiConfig.Bool(config, "render_thread", true) &&
		Normalize(Engine_RefiiConfig.String(config, Key, Standard)) != Ultra;
}
