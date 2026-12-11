namespace Refii.Titles.Fable2;

using Godot;
using Refii.Core;

/// <summary>
/// FABLE 2'S BENCHMARK ROUTE (9B-4 AAA-15): 45 seconds around and above the hero, then out to the horizon
/// and back down, in metres relative to where the player's camera stood when the run began
/// (<see cref="Engine_BenchmarkRoute"/>: x right, y up, z backwards along its facing). Fable 2's third-person
/// camera sits about 4 m behind and a little above the hero, so the hero is near (0, -1.5, -4).
/// </summary>
/// <remarks>
/// <para>WHAT IT LOADS, in order: the hero, nearby NPCs and props at close range from every side (skinning,
/// cloth, shadows, the near cascades); then a climb to 20–30 m looking out over the region (far scenery,
/// foliage, water, fog, the sky and the far cascades); then a pan along the horizon (streaming and Hi-Z
/// culling as the view turns); then back down behind the hero. Every Fable 2 outdoor region has all of
/// these, so the same route compares machines in Bowerstone, Oakfield or Westcliff alike.</para>
/// <para>RUN IT OUTDOORS. Indoors the climb passes through ceilings; the frame times stay valid but the
/// view is not what the figures describe. The report names the route; the place is up to the player.</para>
/// </remarks>
public static class Fable2BenchmarkRoute
{
	/// <summary>The route's name in the report.</summary>
	public const string Name = "fable2-orbit-and-horizon";

	/// <summary>The route.</summary>
	public static Engine_BenchmarkRoute Route { get; } = new(Name, new Engine_BenchmarkRoute.Key[]
	{
		new(0.0, new Vector3(0f, 0f, 0f), new Vector3(0f, -1.5f, -10f)),
		new(6.0, new Vector3(6f, 3f, -3f), new Vector3(0f, -1f, -4f)),
		new(12.0, new Vector3(1f, 5f, -12f), new Vector3(0f, -1f, -4f)),
		new(18.0, new Vector3(-8f, 6f, -5f), new Vector3(0f, -1f, -4f)),
		new(25.0, new Vector3(-2f, 20f, 6f), new Vector3(0f, 0f, -80f)),
		new(32.0, new Vector3(20f, 26f, -10f), new Vector3(-60f, 0f, -80f)),
		new(39.0, new Vector3(0f, 28f, -30f), new Vector3(-80f, 0f, 20f)),
		new(45.0, new Vector3(0f, 1f, 2f), new Vector3(0f, -1.5f, -10f)),
	});
}
