using System;
using Godot;
using Refii.Core;
using Refii.Fx;
using Refii.Level;

namespace Refii.Lighting;

/// <summary>
/// THE HAZE BETWEEN A MIRROR AND WHAT IT SHOWS. The world's shaders draw the title's atmosphere over themselves
/// (<c>fable_atmosphere.gdshaderinc</c>), by their distance from the eye. A ray goes another way, so this hands the engine
/// the same curve and colours: it takes out the haze towards the eye and puts in the one along the ray.
/// </summary>
/// <remarks>Nothing is sent while nothing traces reflections, or while the haze stays as it is.</remarks>
public static class Engine_RayHaze
{
	/// <summary>Colours from across the sun to along it.</summary>
	private const int Colours = 16;

	/// <summary>Numbers the engine takes (<c>RenderingServer.scenario_set_ray_traced_haze</c>).</summary>
	public const int Size = 16 + (Colours * 3);

	/// <summary>The title reads its table half an entry late, see <c>fable_atmosphere_terms_ex</c>.</summary>
	private const float HalfKnot = 7.8125f * 0.5f;

	private static readonly Lazy<bool> Supported = new(() =>
		!Engine_AppRoot.IsTestHost && RenderingServer.Singleton.HasMethod(Names.SetHaze));

	private static readonly float[] Numbers = new float[Size];
	private static readonly float[] Sent = new float[Size];
	private static Rid _sentTo;

	/// <summary>Once a frame, after the atmosphere was published.</summary>
	internal static void Publish(Camera3D? camera)
	{
		if (!Engine_RayGlow.Wanted || !Supported.Value || camera is null || !GodotObject.IsInstanceValid(camera) || !camera.IsInsideTree() ||
			Engine_SkyEnvironment.LastAtmosphereState is not { HasFog: true } state || Engine_LevelLighting.HazeScale <= 0f)
		{
			Clear();
			return;
		}

		Rid scenario = camera.GetWorld3D().Scenario;
		Fill(Numbers, state, Engine_SkyEnvironment.HazeSun, Engine_LevelLighting.HazeScale);
		if (scenario == _sentTo && !Differs(Numbers, Sent))
		{
			return;
		}

		if (_sentTo.IsValid && scenario != _sentTo)
		{
			Clear();
		}

		Numbers.CopyTo(Sent, 0);
		_sentTo = scenario;
		RenderingServer.Singleton.Call(Names.SetHaze, scenario, Numbers);
	}

	/// <summary>The numbers in the engine's order. Pure.</summary>
	public static void Fill(Span<float> into, AtmosphereState state, Vector3 sun, float scale)
	{
		for (int i = 0; i < 3; i++)
		{
			into[i] = (state.BetaRayleigh[i] + state.BetaMie[i]) * state.FogOpticalDepthAtFar * scale;
			into[8 + i] = state.FogCloseColour[i];
		}

		into[3] = state.ScatteringMisc[0] + HalfKnot;
		into[4] = state.FogRecipFarRange;
		into[5] = state.FogExponent;
		into[6] = Engine_SkyAtmosphere.MaxFogDistance * state.FogRecipFarRange;
		into[7] = state.ScatteringMisc[2];
		into[11] = 0f;
		into[12] = sun.X;
		into[13] = sun.Y;
		into[14] = sun.Z;
		into[15] = 0f;
		for (int i = 0; i < Colours; i++)
		{
			Engine_SkyAtmosphere.SampleInScatter(
				state, i / (float)(Colours - 1), out into[16 + (i * 3)], out into[17 + (i * 3)], out into[18 + (i * 3)]);
		}
	}

	/// <summary>Whether the haze changed by more than an eye would notice. Pure.</summary>
	public static bool Differs(ReadOnlySpan<float> now, ReadOnlySpan<float> before)
	{
		for (int i = 0; i < now.Length; i++)
		{
			if (MathF.Abs(now[i] - before[i]) > MathF.Max(MathF.Abs(before[i]) * 0.01f, 1e-4f))
			{
				return true;
			}
		}

		return false;
	}

	private static void Clear()
	{
		if (_sentTo.IsValid)
		{
			RenderingServer.Singleton.Call(Names.SetHaze, _sentTo, Array.Empty<float>());
			_sentTo = default;
		}
	}

	/// <summary>The engine's method; apart, so that the test host makes no <see cref="StringName"/>.</summary>
	private static class Names
	{
		public static readonly StringName SetHaze = "scenario_set_ray_traced_haze";
	}
}
