using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Lighting;

/// <summary>
/// Has Godot's GI take in static geometry that STREAMED IN around the camera.
/// </summary>
/// <remarks>
/// SDFGI voxelises a cascade when it is created and, after that, only the slab the camera
/// scrolls into (gi.cpp, `GI::SDFGI::update`). Nothing marks a cascade dirty because a mesh was
/// added inside it. This world arrives over many frames and a save loads INTO a room, so the
/// cascades round the player were built empty and stayed empty — no bounce, no fill, a character
/// lit by one fixture and nothing else, while the same scene built up front lights correctly.
///
/// Our engine is told instead (tools/godot-engine, `RenderingServer.ViewportRefreshSdfgi`): the
/// cascades an arrival can show in voxelise again, one a frame, and keep the light they have until
/// it settles. On a stock engine the only way was to switch SDFGI off and on, which lost all of it.
/// A cascade still costs a re-voxelise, so it is spent only where it shows: arrivals NEAR the camera,
/// after they have gone quiet, and no more often than <see cref="MinSecondsBetween"/>. The far
/// streaming frontier lands in coarse cascades and is picked up as they scroll.
///
/// PER VIEW. SDFGI is per viewport, centred on that viewport's camera: on split screen each view
/// is told of the arrivals near its own eye.
/// </remarks>
public static class Engine_GiRefresh
{
	/// <summary>An arrival whose bounds come this close to the camera is worth a rebuild: cascades 0 and 1.</summary>
	private const float NearMetres = 50.0f;

	/// <summary>How long arrivals must stay quiet, so a load-in is one rebuild and not one per prop.</summary>
	private const double SettleSeconds = 0.6;

	/// <summary>A room that never stops streaming still gets its GI after this long.</summary>
	private const double MaxWaitSeconds = 5.0;

	private const double MinSecondsBetween = 2.5;

	/// <summary>
	/// Frames drawn after <see cref="HoldForWorldLoad"/> releases before SDFGI is enabled, so the
	/// main scene's opaque/shadow MultiUmaBuffers and D3D12 staging buffer fences settle first.
	/// </summary>
	public const int PostHoldSettleFrameCount = 2;

	/// <summary>Debug lever: true holds the GI off, so its cost can be read as a difference.</summary>
	public static bool ForcedOff;

	private static bool _holdForWorldLoad;
	private static int _postHoldSettleFrames;

	/// <summary>
	/// True while a world load is still streaming props/entities/uploads behind the cover,
	/// deferring SDFGI allocation until settle frames.
	/// </summary>
	public static bool HoldForWorldLoad
	{
		get => _holdForWorldLoad;
		set
		{
			if (_holdForWorldLoad && !value)
			{
				_postHoldSettleFrames = PostHoldSettleFrameCount;
			}
			else if (value)
			{
				_postHoldSettleFrames = PostHoldSettleFrameCount;
			}

			_holdForWorldLoad = value;
		}
	}

	/// <summary>True during the post-hold settle window before SDFGI activates.</summary>
	public static bool SettlingAfterWorldLoad => _postHoldSettleFrames > 0;

	/// <summary>Resets the world-load hold and post-hold settle state for isolated unit tests.</summary>
	internal static void ResetWorldLoadGateForTest()
	{
		_holdForWorldLoad = false;
		_postHoldSettleFrames = 0;
	}

	/// <summary>
	/// Advances the world-load hold and post-hold settle state machine by one frame and returns
	/// whether SDFGI is permitted to be enabled on this frame.
	/// </summary>
	public static bool AdvanceWorldLoadGate()
	{
		if (ForcedOff || HoldForWorldLoad)
		{
			if (HoldForWorldLoad)
			{
				lock (_arrived)
				{
					_arrived.Clear();
				}

				_near.Clear();
				_pending = false;
				_quiet = 0;
				_waiting = 0;
			}

			return false;
		}

		if (_postHoldSettleFrames > 0)
		{
			lock (_arrived)
			{
				_arrived.Clear();
			}

			_near.Clear();
			_pending = false;
			_quiet = 0;
			_waiting = 0;
			--_postHoldSettleFrames;
			return false;
		}

		return true;
	}

	/// <summary>Times the GI was told of arrivals, since boot.</summary>
	public static int Rebuilds;

	/// <summary>The most arrivals kept between two refreshes; more are merged into the last.</summary>
	internal const int MostArrivals = 512;

	private static readonly List<Aabb> _arrived = new();

	/// <summary>The arrivals near a view that the engine has not been told of yet. Main thread.</summary>
	private static readonly List<Aabb> _near = new();
	private static bool _pending;
	private static double _quiet;
	private static double _waiting;
	private static double _sinceRebuild = double.MaxValue;

	/// <summary>A static instance has landed in the tree. Any thread.</summary>
	public static void StaticGeometryArrived(VisualInstance3D instance)
	{
		if (!GodotObject.IsInstanceValid(instance) || !instance.IsInsideTree())
		{
			return;
		}

		Aabb local = instance switch
		{
			MultiMeshInstance3D { Multimesh: { } mm } =>
				mm.CustomAabb.Size != Vector3.Zero ? mm.CustomAabb : (mm.Mesh?.GetAabb() ?? default),
			MeshInstance3D mi =>
				mi.CustomAabb.Size != Vector3.Zero ? mi.CustomAabb : (mi.Mesh?.GetAabb() ?? default),
			GeometryInstance3D gi => gi.CustomAabb,
			_ => default,
		};
		Aabb bounds = instance.GlobalTransform * local;
		lock (_arrived)
		{
			AddArrival(_arrived, bounds);
		}
	}

	/// <summary>
	/// Once per frame from the environment's owner. Main thread. <paramref name="camera"/> is the
	/// window's; the split view's second camera is added through <see cref="Refii.Core.Engine_Views"/>.
	/// </summary>
	public static void Tick(Godot.Environment? environment, Camera3D? camera, double delta)
	{
		if (environment is null)
		{
			return;
		}

		// Respect the configured `sdfgi_enabled` setting (e.g. false on Low/Balanced presets):
		// never turn SDFGI back on when the user or preset disabled it.
		if (!Engine_LevelLighting.SdfgiEnabled || !Engine_LightingFrame.ModernModel)
		{
			_near.Clear();
			_pending = false;
			_waiting = 0;
			_quiet = 0;
			if (environment.SdfgiEnabled)
			{
				environment.SdfgiEnabled = false;
			}
			lock (_arrived)
			{
				if (_arrived.Count != 0)
				{
					_arrived.Clear();
				}
			}
			return;
		}

		if (!AdvanceWorldLoadGate())
		{
			if (environment.SdfgiEnabled)
			{
				environment.SdfgiEnabled = false;
			}
			return;
		}

		if (!environment.SdfgiEnabled)
		{
			environment.SdfgiEnabled = true;
			_sinceRebuild = 0;
		}

		_sinceRebuild += delta;
		bool near = false;
		lock (_arrived)
		{
			if (_arrived.Count != 0)
			{
				Span<Vector3> eyes = stackalloc Vector3[4];
				int views = 0;
				foreach (Camera3D view in Refii.Core.Engine_Views.Cameras(camera))
				{
					if (views < eyes.Length)
					{
						eyes[views++] = view.GlobalPosition;
					}
				}

				foreach (Aabb bounds in _arrived)
				{
					if (!NearAny(bounds, eyes[..views]))
					{
						continue;
					}

					near = true;
					AddArrival(_near, bounds);
				}

				_arrived.Clear();
			}
		}

		if (near)
		{
			_pending = true;
			_quiet = 0;
		}
		else
		{
			_quiet += delta;
		}

		if (!_pending)
		{
			return;
		}

		_waiting += delta;
		if (!environment.SdfgiEnabled || _sinceRebuild < MinSecondsBetween ||
			(_quiet < SettleSeconds && _waiting < MaxWaitSeconds))
		{
			return;
		}

		_pending = false;
		_waiting = 0;
		_sinceRebuild = 0;
		foreach (Camera3D view in Refii.Core.Engine_Views.Cameras(camera))
		{
			Vector3 eye = view.GlobalPosition;
			Rid viewport = view.GetViewport().GetViewportRid();
			foreach (Aabb bounds in _near)
			{
				if (Near(bounds, eye))
				{
					RenderingServer.ViewportRefreshSdfgi(viewport, bounds);
				}
			}
		}

		Rebuilds++;
		GD.Print($"[gi] refreshed for {_near.Count} arrivals near the camera (refresh {Rebuilds})");
		_near.Clear();
	}

	/// <summary>Adds an arrival, or widens the last one by it when the list is full.</summary>
	internal static void AddArrival(List<Aabb> arrivals, Aabb bounds)
	{
		if (arrivals.Count < MostArrivals)
		{
			arrivals.Add(bounds);
		}
		else
		{
			arrivals[^1] = arrivals[^1].Merge(bounds);
		}
	}

	private static bool NearAny(Aabb bounds, ReadOnlySpan<Vector3> eyes)
	{
		foreach (Vector3 eye in eyes)
		{
			if (Near(bounds, eye))
			{
				return true;
			}
		}

		return false;
	}

	private static bool Near(Aabb bounds, Vector3 eye) =>
		eye.Clamp(bounds.Position, bounds.End).DistanceSquaredTo(eye) <= NearMetres * NearMetres;
}
