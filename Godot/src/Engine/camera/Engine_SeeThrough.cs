using System;
using Godot;

namespace Refii.Camera;

/// <summary>
/// `camera_see_through_trees`: the tree shaders thin out tree branches and leaves in a screen disc
/// around the hero, so a canopy between the camera and the hero never hides them. This sets the
/// shader global <c>fable_see_through_views</c>, a mat4 with one slot per view (split-screen co-op
/// draws two): column 0 is player one's focus (xyz: the hero's chest in world space, w: the disc's
/// radius in metres at the hero's depth; w of 0 is off), column 1 that view's camera position, and
/// columns 2 and 3 the same for player two. The shader picks the slot whose camera position is the one
/// it is drawing from.
/// </summary>
/// <remarks>
/// Trees only (the FABLE_TREE_WIND shaders); shadows are untouched. A slot is off while its player's
/// camera is first person, in a cutscene or in photo mode, and with no hero; a single (shared) view
/// keeps only slot one. The global is written only when a slot switches on or off, or moves by more
/// than a centimetre.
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

	private static readonly Lazy<StringName> Global = new(() => new StringName("fable_see_through_views"));

	private static Projection _last = new(Vector4.Zero, Vector4.Zero, Vector4.Zero, Vector4.Zero);
	private static bool _enabled = true;
	private static bool _hooked;

	/// <summary>One slot's focus: (hero + up, radius), or zero when off or there is no hero. Pure.</summary>
	public static Vector4 Compute(Vector3? heroPosition, bool enabled, bool suppressed, float radius)
	{
		if (!enabled || suppressed || heroPosition is not { } hero || !(radius > 0f) || !float.IsFinite(radius)
			|| !float.IsFinite(hero.X) || !float.IsFinite(hero.Y) || !float.IsFinite(hero.Z))
		{
			return Vector4.Zero;
		}

		return new Vector4(hero.X, hero.Y + FocusHeight, hero.Z, radius);
	}

	/// <summary>
	/// The global's value from the two slots' focus (<see cref="Compute"/>) and camera positions. A slot whose
	/// focus radius is 0 is off and has its camera position zeroed, so an off slot always packs the same. Pure.
	/// </summary>
	public static Projection Pack(Vector4 focus1, Vector3 eye1, Vector4 focus2, Vector3 eye2) =>
		new(
			focus1,
			focus1.W > 0f ? new Vector4(eye1.X, eye1.Y, eye1.Z, 0f) : Vector4.Zero,
			focus2,
			focus2.W > 0f ? new Vector4(eye2.X, eye2.Y, eye2.Z, 0f) : Vector4.Zero);

	/// <summary>Whether one slot (focus and camera position) is worth writing over its last value. Pure.</summary>
	public static bool SlotNeedsSet(Vector4 lastFocus, Vector4 lastEye, Vector4 nextFocus, Vector4 nextEye)
	{
		bool wasOn = lastFocus.W > 0f;
		bool isOn = nextFocus.W > 0f;
		if (wasOn != isOn)
		{
			return true;
		}

		if (!isOn)
		{
			return false;
		}

		return (nextFocus - lastFocus).LengthSquared() > MoveTolerance * MoveTolerance
			|| MathF.Abs(nextFocus.W - lastFocus.W) > MoveTolerance
			|| (nextEye - lastEye).LengthSquared() > MoveTolerance * MoveTolerance;
	}

	/// <summary>Whether <paramref name="next"/> is worth writing over <paramref name="last"/>: a slot switched on or off, or moved over 1 cm or changed radius. Pure.</summary>
	public static bool NeedsSet(Projection last, Projection next) =>
		SlotNeedsSet(last.X, last.Y, next.X, next.Y) || SlotNeedsSet(last.Z, last.W, next.Z, next.W);

	/// <summary>
	/// Once per frame, after the hero positions are known. A <c>suppressed</c> flag is any state that turns that
	/// view's disc off (first person, a cutscene, photo mode, no camera). The eyes are the views' camera positions:
	/// the shader only thins the tree in the pass drawn from there, never in a light's shadow pass, so the tree
	/// still casts. Player two's slot is for split-screen only. Main thread.
	/// </summary>
	public static void Apply(
		Vector3? hero1, bool suppressed1, Vector3 eye1,
		Vector3? hero2 = null, bool suppressed2 = true, Vector3 eye2 = default)
	{
		EnsureHooked();
		Projection next = Pack(
			Compute(hero1, _enabled, suppressed1, Radius), eye1,
			Compute(hero2, _enabled, suppressed2, Radius), eye2);
		if (!NeedsSet(_last, next))
		{
			return;
		}

		_last = next;
		// The Projection's Variant registers a finalizable Disposer; disposed here it dies in gen0.
		Variant value = next;
		RenderingServer.GlobalShaderParameterSet(Global.Value, value);
		value.Dispose();
	}

	/// <summary>
	/// Whether a view's disc is off: the scene is off (photo mode, a cutscene), there is no view for
	/// the slot, or the player's head is hidden (first person).
	/// </summary>
	public static bool SlotSuppressed(bool sceneOff, bool hasView, bool headHidden) =>
		sceneOff || !hasView || headHidden;

	/// <summary>Switches both discs off (no hero, region release, classic rendering).</summary>
	public static void Clear() => Apply(null, true, default);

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
