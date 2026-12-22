using System;
using Godot;
using Refii.Core;

namespace Refii.Camera;

/// <summary>
/// THE FIRST-PERSON EFFECT FADE: particle effects within about a metre of the eye are thinned out (never removed)
/// while the drawn view is a first-person eye, so a spell cast around the hero can be seen through. The shaders read
/// the global <see cref="GlobalName"/> (fx_soft.gdshaderinc, <c>fx_eye_fade</c>); this class sets it from the
/// <see cref="Key"/> setting and the eye's weight, and only when it changes.
/// </summary>
/// <remarks>
/// SPLIT SCREEN. One global serves both halves, so it is set only while BOTH halves are in first person; with one half
/// in first person it stays 0 (the other half would be thinned too). A lone player's own eye decides.
/// </remarks>
public static class Engine_FirstPersonEffectFade
{
	/// <summary>The setting: how much the effects at the eye are thinned, 0 (off) to 1.</summary>
	public const string Key = "first_person_effect_fade";

	/// <summary>The setting when nothing is configured.</summary>
	public const float DefaultAmount = 0.65f;

	/// <summary>The shader global the setting is stated through (project.godot [shader_globals]).</summary>
	public const string GlobalName = "fable_fx_eye_fade";

	/// <summary>The eye's weight above which the view counts as a first-person eye.</summary>
	public const float MinWeight = 0.5f;

	private static float _last;

	static Engine_FirstPersonEffectFade()
	{
		Engine_RefiiConfig.OnConfigChanged += (name, _) =>
		{
			if (name.Equals(Key, StringComparison.OrdinalIgnoreCase))
			{
				Amount = Read();
			}
		};
	}

	/// <summary>The setting as last read, 0..1.</summary>
	public static float Amount { get; private set; } = Read();

	/// <summary>The setting from a config's values, held to 0..1 (a bad one is the default).</summary>
	public static float From(System.Collections.Generic.IReadOnlyDictionary<string, string> values)
	{
		float amount = Engine_RefiiConfig.Float(values, Key, DefaultAmount);
		return float.IsFinite(amount) ? Math.Clamp(amount, 0f, 1f) : DefaultAmount;
	}

	private static float Read()
	{
		try
		{
			return From(Engine_RefiiConfig.Read(out _));
		}
		catch (Exception)
		{
			return DefaultAmount;
		}
	}

	/// <summary>
	/// What the global should be: <paramref name="amount"/> (the setting, 0 is off) while the drawn eye's
	/// <paramref name="weight"/> is above <see cref="MinWeight"/>, and on a split screen only while
	/// <paramref name="bothFirstPerson"/>; otherwise 0. Pure.
	/// </summary>
	public static float Value(float amount, float weight, bool split, bool bothFirstPerson)
	{
		if (!float.IsFinite(amount) || amount <= 0f || !(weight > MinWeight) || (split && !bothFirstPerson))
		{
			return 0f;
		}

		return Math.Min(amount, 1f);
	}

	/// <summary>
	/// Sets the global from the eyes' state this frame (called from <see cref="Engine_FirstPersonEye.Apply"/>); touches
	/// the renderer only when the value changes.
	/// </summary>
	internal static void Follow()
	{
		float value = 0f;
		if (Amount > 0f && (Engine_FirstPersonEye.InFirstPerson(1) || Engine_FirstPersonEye.InFirstPerson(2)))
		{
			bool split = Engine_Views.Split;
			bool both = Engine_FirstPersonEye.InFirstPerson(1) && Engine_FirstPersonEye.InFirstPerson(2);
			int window = Refii.Mods.ModInput.PadPlayer(1);
			float weight = split
				? Math.Min(Engine_FirstPersonEye.PresenceWeight(1), Engine_FirstPersonEye.PresenceWeight(2))
				: Engine_FirstPersonEye.InFirstPerson(window) ? Engine_FirstPersonEye.PresenceWeight(window) : 0f;
			value = Value(Amount, weight, split, both);
		}

		Set(value);
	}

	/// <summary>Back to 0: a session's end and the tree's exit.</summary>
	public static void Release() => Set(0f);

	private static void Set(float value)
	{
		if (value == _last)
		{
			return;
		}

		_last = value;
		try
		{
			RenderingServer.GlobalShaderParameterSet(GlobalName, value);
		}
		catch (Exception)
		{
		}
	}
}
