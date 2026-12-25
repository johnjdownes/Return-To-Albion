using System;
using System.Collections.Generic;
using Godot;
using Refii.Core;

namespace Refii.Lighting;

/// <summary>
/// WHAT RAYS NEED TO KNOW OF THE LIGHTS that a drawn picture does not: that fires, torches and spells may cast a traced
/// shadow, how big a flame is, and which lights shine behind the camera. Does nothing on an engine or card without
/// ray tracing.
/// </summary>
/// <remarks>
/// A traced shadow needs no shadow map, so every light that could have one may ask for it
/// (<see cref="SetShadow"/>), and the engine gives its eight places (four on Low) to those that matter most on screen.
/// That is why neither <c>placed_shadow_limit</c> nor a budget of our own applies to them.
///
/// Off camera our lights are switched off, since they light nothing on screen. Bounced light and reflections do see
/// what they light, so a near one stays on for rays alone (<see cref="KeepForRays"/>): on no render layer it is never
/// drawn with, and rays look for walls in its way, so it cannot shine through them.
/// </remarks>
public static class Engine_RayLights
{
	/// <summary>Metres from the eye within which a light off camera stays on for rays.</summary>
	public const float KeepMetres = 25f;

	/// <summary>The radius in metres of a flame or spell as its shadows see it: they are sharp at your feet and soft farther off.</summary>
	public const float FlameSize = 0.15f;

	/// <summary>
	/// Metres from a flame within which scenery casts no shadow of it: the bowl, bracket or lantern it burns in would
	/// darken half its pool. People and creatures always do.
	/// </summary>
	public const float FlameClearRadius = 0.75f;

	/// <summary>The same for a placed lamp.</summary>
	public const float LampSize = 0.08f;

	// By the number of arguments: an older build of our engine has the method without the clear radius.
	private static readonly Lazy<bool> Supported = new(() =>
		!Engine_AppRoot.IsTestHost && RenderingServer.Singleton.HasMethod(Names.SetRayTracedShadow) &&
		ClassDB.ClassGetMethodArgumentCount(Names.Server, Names.SetRayTracedShadow) == 5);

	/// <summary>Whether the engine is a build that takes flames, smoke and lamps the way this game sends them.</summary>
	internal static bool EngineTakesThem => Supported.Value;

	private static readonly List<Light3D> Flames = new();
	private static int _prunedAt = 64;
	private static bool _hooked;

	/// <summary>Whether lamps, fires and spells get their shadows from rays now, without a shadow map.</summary>
	public static bool ShadowsTraced => Engine_Rtx.LampShadowsTraced && Supported.Value;

	/// <summary>Whether rays see what lights off camera shine on.</summary>
	public static bool SeenOffCamera => Engine_Rtx.OffCameraLightTraced && Supported.Value;

	/// <summary>Whether a light this far from the eye stays on for rays while it is off camera. Pure.</summary>
	public static bool Near(float distance) => distance <= KeepMetres;

	/// <summary>Lets <paramref name="light"/> compete for a traced shadow, or not. <paramref name="size"/> is the radius of what shines.</summary>
	public static void SetShadow(Light3D light, bool enabled, float size)
	{
		if (Supported.Value)
		{
			RenderingServer.Singleton.Call(Names.SetRayTracedShadow, light.GetBase(), enabled, size);
		}
	}

	/// <summary>The same for a flame: scenery nearer to it than <see cref="FlameClearRadius"/> does not count.</summary>
	private static void SetFlameShadow(Light3D flame, bool enabled) =>
		RenderingServer.Singleton.Call(
			Names.SetRayTracedShadow, flame.GetBase(), enabled, FlameSize, FlameClearRadius, Engine_LevelLights.CasterMaskOf(includeStaticWorld: false));

	/// <summary>Takes <paramref name="light"/> off camera, where only rays see what it lights, or back.</summary>
	public static void KeepForRays(Light3D light, bool only) => light.Layers = only ? 0u : 1u;

	/// <summary>A light that an effect has just made: a fire's, a torch's or a spell's. Main thread.</summary>
	public static void TrackFlame(Light3D light)
	{
		if (!Engine_Rtx.RayTracingBuilt || !Supported.Value)
		{
			return;
		}

		if (!_hooked)
		{
			_hooked = true;
			Engine_Rtx.TracedChanged += ApplyToAll;
		}

		if (Flames.Count >= _prunedAt * 2)
		{
			Flames.RemoveAll(static flame => !GodotObject.IsInstanceValid(flame));
			_prunedAt = Math.Max(64, Flames.Count);
		}

		Flames.Add(light);
		if (ShadowsTraced)
		{
			Apply(light, true);
		}
	}

	private static void ApplyToAll()
	{
		Flames.RemoveAll(static flame => !GodotObject.IsInstanceValid(flame));
		bool traced = ShadowsTraced;
		foreach (Light3D flame in Flames)
		{
			Apply(flame, traced);
		}
	}

	private static void Apply(Light3D flame, bool traced)
	{
		if (traced)
		{
			// Walls, furniture, people and creatures.
			flame.ShadowCasterMask = Engine_LevelLights.CasterMaskOf();
		}

		SetFlameShadow(flame, traced);
	}

	/// <summary>The engine's method; apart, so that the test host makes no <see cref="StringName"/>.</summary>
	private static class Names
	{
		public static readonly StringName Server = "RenderingServer";
		public static readonly StringName SetRayTracedShadow = "light_set_ray_traced_shadow";
	}
}
