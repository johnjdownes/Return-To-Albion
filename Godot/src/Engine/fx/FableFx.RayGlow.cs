using System.Collections.Generic;
using Godot;

namespace Refii.Fx;

/// <summary>What of an effect ray tracing sees: its quads (<see cref="Engine_RayGlow"/>) and, off camera, its lights.</summary>
public partial class FableFx
{
	/// <summary>Seconds between an effect's steps while only rays see its light. Nobody sees how smoothly it moves.</summary>
	private const double UnseenStepSeconds = 0.1;

	private readonly List<Engine_RayGlow.Quad> _glow = new();
	private bool _lightsForRays;
	private double _unseenSeconds;

	/// <summary>The quads of the last emit, in this effect's space.</summary>
	internal List<Engine_RayGlow.Quad> Glow => _glow;

	/// <summary>Where the effect is, as <see cref="Glow"/> takes it.</summary>
	internal Transform3D WorldTransform => CachedGlobalTransform;

	/// <summary><see cref="WorldTransform"/>'s position.</summary>
	internal Vector3 WorldPosition => CachedGlobalTransform.Origin;

	/// <summary>The texture <paramref name="name"/> if an effect has loaded it, else no RID.</summary>
	internal static Rid TextureRid(string name) =>
		SharedTextures.TryGetValue(name, out Texture2D? texture) && IsInstanceValid(texture) ? texture.GetRid() : default;

	/// <summary>After an emit: takes over its quads while something traces reflections.</summary>
	private void GatherGlow()
	{
		if (!Engine_RayGlow.Wanted || OnUiStage)
		{
			ClearGlow();
			return;
		}

		bool had = _glow.Count != 0;
		_glow.Clear();
		_system.GatherGlow(_glow, Engine_FxAdditiveLayer.Present);
		if (had || _glow.Count != 0)
		{
			Engine_RayGlow.Dirty = true;
		}
	}

	private void ClearGlow()
	{
		if (_glow.Count != 0)
		{
			_glow.Clear();
			Engine_RayGlow.Dirty = true;
		}
	}

	/// <summary>Whether this effect goes on off camera because rays see what its lights shine on.</summary>
	private bool RaysSeeLights(Vector3? eye) =>
		_lights.Count != 0 && !SuppressLights && eye is { } from && Lighting.Engine_RayLights.SeenOffCamera &&
		Engine_FxLightLimit.Limit <= 0 &&
		(Lighting.Engine_RayLights.Near(WorldPosition.DistanceTo(from)) ||
			(Core.Engine_Views.Split && Lighting.Engine_RayLights.Near(WorldPosition.DistanceTo(Core.Engine_Views.Second!.GlobalPosition))));

	/// <summary>Moves the lights to where only rays see them, or back.</summary>
	private void SetLightsForRays(bool only)
	{
		if (only == _lightsForRays)
		{
			return;
		}

		_lightsForRays = only;
		for (int i = 0; i < _lights.Count; i++)
		{
			if (!IsInstanceValid(_lights[i]))
			{
				continue;
			}

			Lighting.Engine_RayLights.KeepForRays(_lights[i], only);
			FxLightCache cache = _lightCache[i];
			cache.Applied = false;
			if (!only && _renderHidden)
			{
				// Too far off now for rays to matter, and still not seen.
				Engine_FxLightLimit.SetShown(_lights[i], false);
				cache.Applied = true;
				cache.Visible = false;
			}

			_lightCache[i] = cache;
		}
	}
}
