using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Core;

/// <summary>
/// A BENCHMARK CAMERA ROUTE (9B-4 AAA-15): timed keyframes the camera flies through, each a position and
/// a point to look at, in metres RELATIVE TO WHERE THE PLAYER'S CAMERA STOOD when the run began
/// (x right, y up, z backwards along its facing, Godot's own axes).
/// </summary>
/// <remarks>
/// <para>RELATIVE, NOT WORLD COORDINATES, because a run starts wherever the player is: the launcher's
/// Benchmark button and the in-game row both start in the world the save is in, and a route pinned to
/// one town's coordinates would fly through rock everywhere else. A route that rises above the player,
/// circles and looks out to the horizon loads the same kinds of work (near detail, crowds, far scenery,
/// sky) in any outdoor spot; the report names where it ran.</para>
/// <para>PER-TITLE DATA. Each title states its own route (<see cref="Engine_TitleGame.BenchmarkRoute"/>)
/// from its own folder under <c>Titles/</c>; this type is only the shape and the maths. Pure: Godot's
/// vector and basis types are value maths, so the sampling is held by tests without the engine.</para>
/// <para>SMOOTH THROUGH EVERY KEY: positions and look points follow a centripetal-free (uniform)
/// Catmull-Rom curve, so the camera has no corners for the frame-time graph to mistake for hitches.</para>
/// </remarks>
public sealed class Engine_BenchmarkRoute
{
	/// <summary>One keyframe: at <paramref name="Seconds"/> the camera is at <paramref name="Position"/>, looking at <paramref name="LookAt"/>.</summary>
	public readonly record struct Key(double Seconds, Vector3 Position, Vector3 LookAt);

	private readonly Key[] _keys;

	/// <summary>A route named <paramref name="name"/> through <paramref name="keys"/> (at least two, in time order, the first at 0).</summary>
	public Engine_BenchmarkRoute(string name, IReadOnlyList<Key> keys)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			throw new ArgumentException("A route needs a name.", nameof(name));
		}

		if (keys is null || keys.Count < 2)
		{
			throw new ArgumentException("A route needs at least two keys.", nameof(keys));
		}

		if (keys[0].Seconds != 0.0)
		{
			throw new ArgumentException("A route starts at 0 s.", nameof(keys));
		}

		for (int i = 1; i < keys.Count; ++i)
		{
			if (!(keys[i].Seconds > keys[i - 1].Seconds))
			{
				throw new ArgumentException("Keys must be in strictly rising time order.", nameof(keys));
			}
		}

		Name = name;
		_keys = new Key[keys.Count];
		for (int i = 0; i < keys.Count; ++i)
		{
			_keys[i] = keys[i];
		}
	}

	/// <summary>The route's name, written into the report.</summary>
	public string Name { get; }

	/// <summary>The route's length in seconds: the last key's time.</summary>
	public double Duration => _keys[^1].Seconds;

	/// <summary>The keys, in time order.</summary>
	public IReadOnlyList<Key> Keys => _keys;

	/// <summary>Where the camera is and what it looks at <paramref name="seconds"/> into the route (clamped to it), relative to the anchor.</summary>
	public (Vector3 Position, Vector3 LookAt) Sample(double seconds)
	{
		if (!double.IsFinite(seconds) || seconds <= 0.0)
		{
			return (_keys[0].Position, _keys[0].LookAt);
		}

		if (seconds >= Duration)
		{
			return (_keys[^1].Position, _keys[^1].LookAt);
		}

		int i = 0;
		while (i < _keys.Length - 2 && _keys[i + 1].Seconds <= seconds)
		{
			++i;
		}

		Key a = _keys[Math.Max(0, i - 1)];
		Key b = _keys[i];
		Key c = _keys[i + 1];
		Key d = _keys[Math.Min(_keys.Length - 1, i + 2)];
		float t = (float)((seconds - b.Seconds) / (c.Seconds - b.Seconds));
		return (CatmullRom(a.Position, b.Position, c.Position, d.Position, t),
			CatmullRom(a.LookAt, b.LookAt, c.LookAt, d.LookAt, t));
	}

	/// <summary>
	/// The camera's world transform <paramref name="seconds"/> into the route, placed on
	/// <paramref name="anchor"/>: the anchor's position, turned by its heading only (its pitch and roll are
	/// dropped, so a run started while looking at the ground still flies level).
	/// </summary>
	public Transform3D CameraAt(Transform3D anchor, double seconds)
	{
		(Vector3 position, Vector3 lookAt) = Sample(seconds);
		Basis heading = Heading(anchor.Basis);
		Vector3 eye = anchor.Origin + heading * position;
		Vector3 target = anchor.Origin + heading * lookAt;
		Vector3 forward = target - eye;
		if (forward.LengthSquared() < 1e-6f)
		{
			return new Transform3D(heading, eye);
		}

		// Looking straight up or down has no defined roll: pick the anchor's forward as up instead.
		Vector3 up = Mathf.Abs(forward.Normalized().Dot(Vector3.Up)) > 0.999f ? -heading.Z : Vector3.Up;
		return new Transform3D(Basis.LookingAt(forward, up), eye);
	}

	/// <summary>The anchor's heading: its facing flattened onto the ground plane.</summary>
	public static Basis Heading(Basis anchor)
	{
		Vector3 back = anchor.Z;
		back.Y = 0f;
		if (back.LengthSquared() < 1e-6f)
		{
			// Looking straight down or up: use the up axis's ground direction instead.
			back = anchor.Y;
			back.Y = 0f;
		}

		if (back.LengthSquared() < 1e-6f)
		{
			return Basis.Identity;
		}

		float yaw = Mathf.Atan2(back.X, back.Z);
		return new Basis(Vector3.Up, yaw);
	}

	private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
	{
		float t2 = t * t;
		float t3 = t2 * t;
		return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
			(3f * p1 - p0 - 3f * p2 + p3) * t3);
	}
}
