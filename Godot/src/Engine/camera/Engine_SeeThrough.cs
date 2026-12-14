using System;
using Godot;

namespace Refii.Camera;

/// <summary>
/// `camera_see_through_trees`: the tree shaders thin out leaves in a screen disc around the hero, so
/// a canopy between the camera and the hero never hides them. This sets the shader global
/// <c>fable_see_through</c> (xyz: the hero's chest in world space, w: the disc's radius in metres at
/// the hero's depth; w of 0 is off).
/// </summary>
/// <remarks>
/// Trees only (the FABLE_TREE_WIND shaders); shadows are untouched. Off while the camera is first
/// person, in a cutscene or in photo mode, and with no hero. The global is written only when it moves
/// by more than a centimetre or switches on or off.
/// </remarks>
public static class Engine_SeeThrough
{
	public const string Key = "camera_see_through_trees";

	/// <summary>The disc's radius in metres at the hero's depth.</summary>
	public const float Radius = 1.6f;

	/// <summary>How far above the hero's origin the disc is centred, metres (chest height).</summary>
	public const float FocusHeight = 1.0f;

	/// <summary>The most the global may drift before it is written again, metres.</summary>
	public const float MoveTolerance = 0.01f;

	private static readonly Lazy<StringName> Global = new(() => new StringName("fable_see_through"));
	private static readonly Lazy<StringName> EyeGlobal = new(() => new StringName("fable_see_through_eye"));

	private static Vector4 _last = Vector4.Zero;
	private static Vector3 _lastEye = Vector3.Zero;
	private static bool _enabled = true;
	private static bool _hooked;

	/// <summary>The global's value: (hero + up, radius), or zero when off or there is no hero. Pure.</summary>
	public static Vector4 Compute(Vector3? heroPosition, bool enabled, bool firstPerson, float radius)
	{
		if (!enabled || firstPerson || heroPosition is not { } hero || !(radius > 0f) || !float.IsFinite(radius)
			|| !float.IsFinite(hero.X) || !float.IsFinite(hero.Y) || !float.IsFinite(hero.Z))
		{
			return Vector4.Zero;
		}

		return new Vector4(hero.X, hero.Y + FocusHeight, hero.Z, radius);
	}

	/// <summary>Whether <paramref name="next"/> is worth writing over <paramref name="last"/>: on/off changed, or moved over 1 cm. Pure.</summary>
	public static bool NeedsSet(Vector4 last, Vector4 next)
	{
		bool wasOn = last.W > 0f;
		bool isOn = next.W > 0f;
		if (wasOn != isOn)
		{
			return true;
		}

		if (!isOn)
		{
			return false;
		}

		float dx = next.X - last.X;
		float dy = next.Y - last.Y;
		float dz = next.Z - last.Z;
		return dx * dx + dy * dy + dz * dz > MoveTolerance * MoveTolerance || MathF.Abs(next.W - last.W) > MoveTolerance;
	}

	/// <summary>
	/// Once per frame, after the hero's position is known. <paramref name="suppressed"/> is any state that turns
	/// the disc off (first person, a cutscene, photo mode). <paramref name="eye"/> is the main camera's position:
	/// the shader only thins leaves in the pass drawn from there, never in a light's shadow pass, so the tree
	/// still casts. Main thread.
	/// </summary>
	public static void Apply(Vector3? heroPosition, bool suppressed, Vector3 eye = default)
	{
		EnsureHooked();
		Vector4 next = Compute(heroPosition, _enabled, suppressed, Radius);
		if (next.W > 0f && NeedsEye(_lastEye, eye))
		{
			_lastEye = eye;
			RenderingServer.GlobalShaderParameterSet(EyeGlobal.Value, eye);
		}

		if (!NeedsSet(_last, next))
		{
			return;
		}

		_last = next;
		RenderingServer.GlobalShaderParameterSet(Global.Value, next);
	}

	/// <summary>Whether the camera moved over 1 cm since the last write. Pure.</summary>
	public static bool NeedsEye(Vector3 last, Vector3 next) =>
		(next - last).LengthSquared() > MoveTolerance * MoveTolerance;

	/// <summary>Switches the disc off (no hero, region release).</summary>
	public static void Clear() => Apply(null, false);

	private static void EnsureHooked()
	{
		if (_hooked)
		{
			return;
		}

		_hooked = true;
		Reload();
		Refii.Core.Engine_RefiiConfig.OnConfigChanged += (name, _) =>
		{
			if (string.Equals(name, Key, StringComparison.OrdinalIgnoreCase))
			{
				Reload();
			}
		};
	}

	private static void Reload()
	{
		try
		{
			_enabled = Refii.Core.Engine_RefiiConfig.Bool(Refii.Core.Engine_RefiiConfig.Read(out _), Key, true);
		}
		catch (Exception)
		{
			_enabled = true;
		}
	}
}
