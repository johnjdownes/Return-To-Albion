using System;
using System.Collections.Generic;
using Godot;
using Refii.Core;

namespace Refii.Fx;

/// <summary>
/// FLAMES IN TRACED REFLECTIONS. Rays see solid things only, so a fire would light the water and yet be missing from it.
/// This tells the engine where the glowing quads of the effects are, and the water, glass and metal shaders and the
/// engine's own reflections add them to what they see.
/// </summary>
/// <remarks>
/// Only quads that face the camera and add their light: flames, sparks, embers and glows. Smoke darkens rather than
/// glows, and ribbons and flat quads face something else. Nothing is gathered while nothing traces reflections.
/// </remarks>
public static class Engine_RayGlow
{
	/// <summary>The most quads the engine takes.</summary>
	public const int MaxQuads = 1024;

	/// <summary>The most textures the engine takes.</summary>
	public const int MaxTextures = 32;

	/// <summary>Metres from the eye within which an effect's quads are sent.</summary>
	public const float Reach = 60f;

	/// <summary>The effects this near go first, should there be more than <see cref="MaxQuads"/>.</summary>
	private const float FirstReach = 15f;

	/// <summary>Numbers a quad takes (<c>RenderingServer.scenario_set_ray_traced_glow</c>).</summary>
	public const int Stride = 16;

	/// <summary>One quad in its effect's own space.</summary>
	public readonly record struct Quad(
		Vector3 Position, float HalfWidth, float HalfHeight, float Roll, Vector2 UvOffset, Vector2 UvSize, Color Colour, string Texture, bool InLayer);

	private static readonly Lazy<bool> Supported = new(() =>
		!Engine_AppRoot.IsTestHost && RenderingServer.Singleton.HasMethod(Names.SetGlow));

	private static readonly float[] Numbers = new float[MaxQuads * Stride];
	private static readonly Dictionary<string, int> TextureIndex = new(StringComparer.OrdinalIgnoreCase);
	private static readonly List<FableFx> Found = new();
	private static Godot.Collections.Array<Rid>? _textures;
	private static Vector3 _sentFrom;
	private static Rid _sentTo;
	private static bool _sent;

	/// <summary>Whether anything traces reflections now, so flames have to be told of.</summary>
	public static bool Wanted => (Engine_Rtx.ReflectionsTraced || Engine_Rtx.WaterTraced) && Supported.Value;

	/// <summary>Set when an effect's quads changed, moved, came or went.</summary>
	internal static bool Dirty { get; set; }

	/// <summary>Quads sent last, for the debug channel.</summary>
	public static int Count { get; private set; }

	/// <summary>
	/// How bright a quad <paramref name="distance"/> metres away is drawn, against its own colour: the factors of
	/// <c>fx_particle_add.gdshader</c>, and once more the boost that the additive layer's compositing applies. Pure.
	/// </summary>
	public static float Brightness(float distance, float emissionBoost, bool inLayer)
	{
		float boost = MathF.Max(emissionBoost, 1f);
		float t = Math.Clamp((distance - 12f) / 33f, 0f, 1f);
		float fade = 1f + ((0.35f - 1f) * (t * t * (3f - (2f * t))));
		return fade * (1f + ((boost - 1f) * fade)) * (inLayer ? boost : 1f);
	}

	/// <summary>
	/// A quad from the six corners that <c>Engine_FxSystem.EmitBillboard</c> writes: lower left, upper right, lower
	/// right, lower left, upper left, upper right. False for one that does not face the camera or cannot be seen. Pure.
	/// </summary>
	public static bool TryQuad(
		Vector3 position, Vector2 lowerLeft, Vector2 lowerRight, Vector2 upperLeft, Vector2 uvLowerLeft, Vector2 uvUpperRight,
		Color colour, string texture, bool inLayer, out Quad quad)
	{
		Vector2 across = lowerRight - lowerLeft;
		float halfWidth = across.Length() * 0.5f;
		float halfHeight = (upperLeft - lowerLeft).Length() * 0.5f;
		var shown = new Color(MathF.Max(colour.R * colour.A, 0f), MathF.Max(colour.G * colour.A, 0f), MathF.Max(colour.B * colour.A, 0f), 1f);
		quad = new Quad(
			position, halfWidth, halfHeight, MathF.Atan2(across.Y, across.X),
			new Vector2(uvLowerLeft.X, uvUpperRight.Y), new Vector2(uvUpperRight.X - uvLowerLeft.X, uvLowerLeft.Y - uvUpperRight.Y),
			shown, texture, inLayer);
		return halfWidth > 0.005f && halfHeight > 0.005f && MathF.Max(shown.R, MathF.Max(shown.G, shown.B)) > 0.01f;
	}

	/// <summary>Writes <paramref name="quad"/> as the engine takes it. Pure.</summary>
	public static void Write(Span<float> into, in Quad quad, Vector3 position, float scale, int texture, float brightness)
	{
		into[0] = position.X;
		into[1] = position.Y;
		into[2] = position.Z;
		into[3] = texture;
		into[4] = quad.HalfWidth * scale;
		into[5] = quad.HalfHeight * scale;
		into[6] = quad.Roll;
		into[7] = 0f;
		into[8] = quad.UvOffset.X;
		into[9] = quad.UvOffset.Y;
		into[10] = quad.UvSize.X;
		into[11] = quad.UvSize.Y;
		into[12] = quad.Colour.R * brightness;
		into[13] = quad.Colour.G * brightness;
		into[14] = quad.Colour.B * brightness;
		into[15] = 0f;
	}

	/// <summary>After every effect has stepped: tells the engine what changed. Main thread, once a frame (<see cref="Engine_FxDriver"/>).</summary>
	internal static void Publish(List<FableFx> systems, Vector3? eye)
	{
		if (!Wanted || eye is not { } from)
		{
			Clear();
			return;
		}

		if (!Dirty && from.DistanceSquaredTo(_sentFrom) < 1f)
		{
			return;
		}

		Dirty = false;
		_sentFrom = from;
		Found.Clear();
		foreach (FableFx fx in systems)
		{
			if (fx.Glow.Count != 0 && fx.IsVisibleInTree() && fx.WorldPosition.DistanceSquaredTo(from) < Reach * Reach)
			{
				Found.Add(fx);
			}
		}

		TextureIndex.Clear();
		int count = 0;
		Rid scenario = default;
		for (int pass = 0; pass < 2; pass++)
		{
			foreach (FableFx fx in Found)
			{
				if (fx.WorldPosition.DistanceSquaredTo(from) < FirstReach * FirstReach != (pass == 0))
				{
					continue;
				}

				if (!scenario.IsValid)
				{
					scenario = fx.GetWorld3D().Scenario;
				}

				Append(fx, from, ref count);
			}
		}

		Found.Clear();
		if (count == 0)
		{
			Clear();
			return;
		}

		Godot.Collections.Array<Rid> textures = _textures ??= new();
		textures.Clear();
		foreach (string name in TextureIndex.Keys)
		{
			textures.Add(FableFx.TextureRid(name));
		}

		if (_sent && _sentTo != scenario)
		{
			Clear();
		}

		RenderingServer.Singleton.Call(Names.SetGlow, scenario, Variant.CreateFrom(Numbers.AsSpan(0, count * Stride)), textures);
		_sentTo = scenario;
		_sent = true;
		Count = count;
	}

	private static void Append(FableFx fx, Vector3 eye, ref int count)
	{
		Transform3D place = fx.WorldTransform;
		float scale = place.Basis.X.Length();
		float boost = Lighting.Engine_PostFxParams.EmissionBoost;
		List<Quad> glow = fx.Glow;
		for (int i = 0; i < glow.Count && count < MaxQuads; i++)
		{
			Quad quad = glow[i];
			if (!TextureIndex.TryGetValue(quad.Texture, out int texture))
			{
				if (TextureIndex.Count == MaxTextures || !FableFx.TextureRid(quad.Texture).IsValid)
				{
					continue;
				}

				texture = TextureIndex.Count;
				TextureIndex[quad.Texture] = texture;
			}

			Vector3 position = place * quad.Position;
			Write(Numbers.AsSpan(count * Stride, Stride), quad, position, scale, texture, Brightness(position.DistanceTo(eye), boost, quad.InLayer));
			count++;
		}
	}

	private static void Clear()
	{
		if (!_sent)
		{
			return;
		}

		_sent = false;
		Count = 0;
		Dirty = true;
		if (_sentTo.IsValid)
		{
			_textures!.Clear();
			RenderingServer.Singleton.Call(Names.SetGlow, _sentTo, Array.Empty<float>(), _textures);
		}
	}

	/// <summary>The engine's method; apart, so that the test host makes no <see cref="StringName"/>.</summary>
	private static class Names
	{
		public static readonly StringName SetGlow = "scenario_set_ray_traced_glow";
	}
}
