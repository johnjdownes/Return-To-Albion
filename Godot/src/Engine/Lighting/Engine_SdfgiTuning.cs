using Godot;

namespace Refii.Lighting;

/// <summary>
/// `sdfgi_quality`: the renderer-wide SDFGI ray count, convergence time and light update rate.
/// Pure (the enums are plain values), so it needs no running renderer.
/// </summary>
public static class Engine_SdfgiTuning
{
	/// <summary>The `sdfgi_quality` key.</summary>
	public const string Key = "sdfgi_quality";

	/// <summary>One tier's three renderer-wide values.</summary>
	public readonly record struct Tier(
		RenderingServer.EnvironmentSdfgiRayCount RayCount,
		RenderingServer.EnvironmentSdfgiFramesToConverge FramesToConverge,
		RenderingServer.EnvironmentSdfgiFramesToUpdateLight FramesToUpdateLight);

	/// <summary>
	/// The tier for <paramref name="quality"/> (case-insensitive, trimmed): low 8 rays / 30 frames / every 8,
	/// medium 16 / 20 / 4, high 32 / 15 / 2, ultra 64 / 10 / 1. Null for auto and unknown values, which leave
	/// the project's values alone.
	/// </summary>
	public static Tier? Resolve(string? quality) => quality?.Trim().ToLowerInvariant() switch
	{
		"low" => new Tier(
			RenderingServer.EnvironmentSdfgiRayCount.Count8,
			RenderingServer.EnvironmentSdfgiFramesToConverge.In30Frames,
			RenderingServer.EnvironmentSdfgiFramesToUpdateLight.In8Frames),
		"medium" => new Tier(
			RenderingServer.EnvironmentSdfgiRayCount.Count16,
			RenderingServer.EnvironmentSdfgiFramesToConverge.In20Frames,
			RenderingServer.EnvironmentSdfgiFramesToUpdateLight.In4Frames),
		"high" => new Tier(
			RenderingServer.EnvironmentSdfgiRayCount.Count32,
			RenderingServer.EnvironmentSdfgiFramesToConverge.In15Frames,
			RenderingServer.EnvironmentSdfgiFramesToUpdateLight.In2Frames),
		"ultra" => new Tier(
			RenderingServer.EnvironmentSdfgiRayCount.Count64,
			RenderingServer.EnvironmentSdfgiFramesToConverge.In10Frames,
			RenderingServer.EnvironmentSdfgiFramesToUpdateLight.In1Frame),
		_ => null,
	};

	/// <summary>What to do with the renderer this frame.</summary>
	public enum Action
	{
		/// <summary>Nothing changed, or auto and never anything else.</summary>
		None,

		/// <summary>Write the wanted tier.</summary>
		WriteTier,

		/// <summary>Auto after a tier or a restore-worthy state: write the project's values back.</summary>
		RestoreProject,
	}

	/// <summary>
	/// Decides the renderer write. <paramref name="lastApplied"/> is the tier last written (null once the
	/// project values are back or when nothing was written). Auto from the start never writes.
	/// </summary>
	public static Action Decide(Tier? want, Tier? lastApplied)
	{
		if (want is { } tier)
		{
			return lastApplied is { } last && last == tier ? Action.None : Action.WriteTier;
		}

		return lastApplied is null ? Action.None : Action.RestoreProject;
	}
}
