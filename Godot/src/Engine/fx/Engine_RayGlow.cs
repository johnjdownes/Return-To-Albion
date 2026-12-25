using System;
using System.Collections.Generic;
using Godot;
using Refii.Core;
using Refii.Lighting;

namespace Refii.Fx;

/// <summary>
/// FLAMES, SMOKE AND SPELLS IN TRACED REFLECTIONS. Rays see solid things only, so a fire would light the water and yet
/// be missing from it. This tells the engine where the quads of the effects are, and the water, glass and metal shaders
/// and the engine's own reflections add them to what they see.
/// </summary>
/// <remarks>
/// Quads that face the camera (flames, sparks, embers, smoke) face the ray instead. Flat ones and the pieces of ribbons
/// (rings on the ground, trails of blades and spells) keep the way they face; a ribbon's pieces are joined where it is
/// nearly straight. What glows goes before what only hides, should there be too many. Nothing is gathered while nothing
/// traces reflections.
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
	public const int Stride = 20;

	/// <summary>The cosine of the bend up to which two pieces of a ribbon count as one.</summary>
	private const float NearlyStraight = 0.97f;

	/// <summary>What the smoke shaders multiply by while no exposure is published: their <c>fx_exposure</c>.</summary>
	private const float UnexposedSmoke = 10f / 3f;

	/// <summary>How a quad is laid over what is behind it.</summary>
	public enum Blend
	{
		/// <summary>Adds its light.</summary>
		Add,

		/// <summary>Adds its light in the additive layer, whose compositing boosts it once more.</summary>
		AddInLayer,

		/// <summary>Takes its colour away from what is behind it.</summary>
		Subtract,

		/// <summary>Hides what is behind it by its alpha and adds its colour.</summary>
		Cover,

		/// <summary>The same with a colour that is still to be multiplied by the texture's alpha.</summary>
		CoverStraight,

		/// <summary>Hides what is behind it by its alpha and takes its colour away as well.</summary>
		CoverSubtract,
	}

	/// <summary>In place of a texture's name: a round spark, made here.</summary>
	internal const string SparkTexture = ":spark";

	private static ImageTexture? _spark;

	private static Rid TextureRid(string name) => name == SparkTexture ? (_spark ??= MakeSpark()).GetRid() : FableFx.TextureRid(name);

	/// <summary>The motes' own shape (<c>MoteRenderShaderCode</c>), as square roots because the engine squares what it reads.</summary>
	private static ImageTexture MakeSpark()
	{
		const int Size = 32;
		var pixels = new byte[Size * Size * 4];
		for (int i = 0; i < Size * Size; i++)
		{
			float x = (((i % Size) + 0.5f) * 2f / Size) - 1f, y = (((i / Size) + 0.5f) * 2f / Size) - 1f;
			float round = (x * x) + (y * y);
			float light = MathF.Exp(-round * 4.5f) + (0.35f * MathF.Exp(-(MathF.Abs(x) + MathF.Abs(y)) * 9f));
			light *= Math.Clamp(1f - round, 0f, 1f);
			pixels[i * 4] = pixels[(i * 4) + 1] = pixels[(i * 4) + 2] = (byte)((MathF.Sqrt(Math.Clamp(light, 0f, 1f)) * 255f) + 0.5f);
			pixels[(i * 4) + 3] = 255;
		}

		Image image = Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, pixels);
		ImageTexture texture = Refii.Textures.Engine_TextureUpload.CreateFromImageSafe(image);
		Refii.Textures.Engine_TextureUpload.RetireTransientImage(image);
		return texture;
	}

	/// <summary>
	/// One quad in its effect's own space. <paramref name="Colour"/> is multiplied by its alpha already, which stays as
	/// how much it hides. <paramref name="Facing"/> is the way it faces, or zero when it faces whoever looks.
	/// </summary>
	public readonly record struct Quad(
		Vector3 Position, float HalfWidth, float HalfHeight, float Roll, Vector2 UvOffset, Vector2 UvSize, Color Colour, string Texture, Blend Blend, Vector3 Facing = default);

	private static readonly float[] Numbers = new float[MaxQuads * Stride];
	private static readonly Dictionary<string, int> TextureIndex = new(StringComparer.OrdinalIgnoreCase);
	private static readonly List<FableFx> Found = new();
	private static readonly List<Quad> Rings = new();
	private static Godot.Collections.Array<Rid>? _textures;
	private static Vector3 _sentFrom;
	private static Vector3 _sentFromOther;
	private static Rid _sentTo;
	private static bool _sent;

	/// <summary>Whether anything traces reflections now, so flames have to be told of.</summary>
	public static bool Wanted => (Engine_Rtx.ReflectionsTraced || Engine_Rtx.WaterTraced) && Engine_RayLights.EngineTakesThem;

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
		Color colour, string texture, Blend blend, out Quad quad)
	{
		Vector2 across = lowerRight - lowerLeft;
		float halfWidth = across.Length() * 0.5f;
		float halfHeight = (upperLeft - lowerLeft).Length() * 0.5f;
		Color shown = Shown(colour, blend);
		quad = new Quad(
			position, halfWidth, halfHeight, MathF.Atan2(across.Y, across.X),
			new Vector2(uvLowerLeft.X, uvUpperRight.Y), new Vector2(uvUpperRight.X - uvLowerLeft.X, uvLowerLeft.Y - uvUpperRight.Y),
			shown, texture, blend);
		return halfWidth > 0.005f && halfHeight > 0.005f && CanBeSeen(shown, blend);
	}

	/// <summary>
	/// A piece of a flat quad, a ribbon or a ring: from the edge <c>S0-S1</c> to the edge <c>E0-E1</c>, with the texture
	/// coordinates at three of its corners.
	/// </summary>
	public readonly record struct Strip(Vector3 S0, Vector3 S1, Vector3 E0, Vector3 E1, Vector2 UvS0, Vector2 UvS1, Vector2 UvE0, Color Colour, int Pieces = 1);

	/// <summary>
	/// The strip that two triangles out in the world make, in the three orders the effects write them
	/// (<c>EmitBillboard</c>, <c>EmitGroundConformingAlignedQuad</c>, <c>EmitRibbonQuads</c>). Pure.
	/// </summary>
	public static Strip StripOf(
		Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, Vector3 p5, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv4, Color first, Color second) =>
		p0 == p3
			? new Strip(p0, p4, p2, p5, uv0, uv4, uv2, first)
			: new Strip(p0, p2, p1, p5, uv0, uv2, uv1, first.Lerp(second, 0.5f));

	/// <summary>Joins <paramref name="next"/> to <paramref name="strip"/> where it goes straight on from it. Pure.</summary>
	public static bool TryJoin(ref Strip strip, in Strip next)
	{
		if (next.S0.DistanceSquaredTo(strip.E0) > 1e-6f || next.S1.DistanceSquaredTo(strip.E1) > 1e-6f)
		{
			return false;
		}

		Vector3 along = (strip.E0 + strip.E1) - (strip.S0 + strip.S1);
		Vector3 further = (next.E0 + next.E1) - (next.S0 + next.S1);
		float wide = (strip.S1 - strip.S0).Length();
		float length = along.Length() * 0.5f, more = further.Length() * 0.5f;
		if (along.Dot(further) < NearlyStraight * 4f * length * more || length + more > MathF.Max(wide * 4f, 0.5f) ||
			MathF.Abs(next.Colour.A - strip.Colour.A) > 0.25f)
		{
			return false;
		}

		float share = 1f / (strip.Pieces + 1);
		strip = strip with { E0 = next.E0, E1 = next.E1, UvE0 = next.UvE0, Colour = strip.Colour.Lerp(next.Colour, share), Pieces = strip.Pieces + 1 };
		return true;
	}

	/// <summary>The rectangle that comes nearest to <paramref name="strip"/>. False for one that cannot be seen. Pure.</summary>
	public static bool TryFlat(in Strip strip, string texture, Blend blend, out Quad quad)
	{
		Vector3 along = (strip.E0 + strip.E1 - strip.S0 - strip.S1) * 0.5f;
		Vector3 across = (strip.S1 + strip.E1 - strip.S0 - strip.E0) * 0.5f;
		Vector2 uvAlong = strip.UvE0 - strip.UvS0;
		Vector2 uvAcross = strip.UvS1 - strip.UvS0;
		bool turned = MathF.Abs(uvAlong.X) < MathF.Abs(uvAcross.X); // A ribbon: the texture's width lies across it.
		Vector3 right = turned ? across : along;
		Vector3 up = turned ? -along : -across; // The texture's rows run downward.
		var size = new Vector2(turned ? uvAcross.X : uvAlong.X, turned ? uvAlong.Y : uvAcross.Y);
		float width = right.Length(), height = up.Length();
		Color shown = Shown(strip.Colour, blend);
		quad = default;
		Vector3 facing = up.Cross(right);
		if (width < 0.01f || height < 0.01f || facing.LengthSquared() < 1e-10f || !CanBeSeen(shown, blend))
		{
			return false;
		}

		facing = facing.Normalized();
		quad = new Quad(
			(strip.S0 + strip.S1 + strip.E0 + strip.E1) * 0.25f, width * 0.5f, height * 0.5f, RollOf(right, facing),
			strip.UvS0, size, shown, texture, blend, facing);
		return true;
	}

	/// <summary>
	/// The turn of a quad whose right side points along <paramref name="right"/>, against the axes the engine makes from
	/// the way it faces (<c>rt_sprite_at</c> in the engine's <c>rt_scene_inc.glsl</c>). Pure.
	/// </summary>
	public static float RollOf(Vector3 right, Vector3 facing)
	{
		Vector3 engineRight = facing.Cross(MathF.Abs(facing.Y) < 0.999f ? Vector3.Up : Vector3.Back).Normalized();
		return MathF.Atan2(right.Dot(engineRight.Cross(facing)), right.Dot(engineRight));
	}

	private static Color Shown(Color colour, Blend blend)
	{
		float light = blend is Blend.Subtract or Blend.CoverSubtract ? -colour.A : colour.A;
		return new(MathF.Max(colour.R, 0f) * light, MathF.Max(colour.G, 0f) * light, MathF.Max(colour.B, 0f) * light, Math.Clamp(colour.A, 0f, 1f));
	}

	private static bool CanBeSeen(Color shown, Blend blend) =>
		MathF.Max(MathF.Abs(shown.R), MathF.Max(MathF.Abs(shown.G), MathF.Abs(shown.B))) > 0.01f || (blend >= Blend.Cover && shown.A > 0.02f);

	/// <summary>Writes <paramref name="quad"/> as the engine takes it. Pure.</summary>
	public static void Write(Span<float> into, in Quad quad, Vector3 position, Vector3 facing, float scale, int texture, float brightness)
	{
		into[0] = position.X;
		into[1] = position.Y;
		into[2] = position.Z;
		into[3] = texture;
		into[4] = quad.HalfWidth * scale;
		into[5] = quad.HalfHeight * scale;
		into[6] = quad.Roll;
		into[7] = quad.Blend >= Blend.Cover ? quad.Colour.A : 0f;
		into[8] = quad.UvOffset.X;
		into[9] = quad.UvOffset.Y;
		into[10] = quad.UvSize.X;
		into[11] = quad.UvSize.Y;
		into[12] = quad.Colour.R * brightness;
		into[13] = quad.Colour.G * brightness;
		into[14] = quad.Colour.B * brightness;
		into[15] = quad.Blend == Blend.CoverStraight ? 1f : 0f;
		into[16] = facing.X;
		into[17] = facing.Y;
		into[18] = facing.Z;
		into[19] = 0f;
	}

	/// <summary>After every effect has stepped: tells the engine what changed. Main thread, once a frame (<see cref="Engine_FxDriver"/>).</summary>
	internal static void Publish(List<FableFx> systems, Camera3D? camera)
	{
		if (!Wanted || camera is null)
		{
			Clear();
			return;
		}

		// On split screen what is near either player counts: both views see the one list.
		IReadOnlyList<Camera3D> views = Engine_Views.Cameras(camera);
		Vector3 from = views.Count > 0 ? views[0].GlobalPosition : camera.GlobalPosition;
		Vector3 other = views.Count > 1 ? views[1].GlobalPosition : from;
		if (!Dirty && from.DistanceSquaredTo(_sentFrom) < 1f && other.DistanceSquaredTo(_sentFromOther) < 1f)
		{
			return;
		}

		Dirty = false;
		_sentFrom = from;
		_sentFromOther = other;
		Found.Clear();
		foreach (FableFx fx in systems)
		{
			if (fx.Glow.Count != 0 && fx.IsVisibleInTree() && NearestSquared(fx.WorldPosition, from, other) < Reach * Reach)
			{
				Found.Add(fx);
			}
		}

		TextureIndex.Clear();
		int count = 0;
		Rid scenario = default;
		Rings.Clear();
		if (NearestSquared(Engine_RemasterMagicCircle.GatherGlow(Rings) ?? new Vector3(float.MaxValue, 0f, 0f), from, other) < Reach * Reach)
		{
			scenario = camera.GetWorld3D().Scenario;
			foreach (Quad quad in Rings)
			{
				Add(quad, Transform3D.Identity, 1f, from, other, 1f, ref count);
			}
		}

		// Near before far, and what glows before what only hides.
		for (int pass = 0; pass < 4; pass++)
		{
			foreach (FableFx fx in Found)
			{
				if (NearestSquared(fx.WorldPosition, from, other) < FirstReach * FirstReach != ((pass & 1) == 0))
				{
					continue;
				}

				if (!scenario.IsValid)
				{
					scenario = fx.GetWorld3D().Scenario;
				}

				Append(fx, pass >= 2, from, other, ref count);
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
			textures.Add(TextureRid(name));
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

	private static float NearestSquared(Vector3 at, Vector3 eye, Vector3 otherEye) =>
		MathF.Min(at.DistanceSquaredTo(eye), at.DistanceSquaredTo(otherEye));

	private static void Append(FableFx fx, bool covering, Vector3 eye, Vector3 otherEye, ref int count)
	{
		Transform3D place = fx.WorldTransform;
		float scale = place.Basis.X.Length();
		float boost = Engine_PostFxParams.EmissionBoost;
		List<Quad> glow = fx.Glow;
		for (int i = 0; i < glow.Count && count < MaxQuads; i++)
		{
			Quad quad = glow[i];
			if (quad.Blend >= Blend.Cover == covering)
			{
				Add(quad, place, scale, eye, otherEye, boost, ref count);
			}
		}
	}

	private static void Add(in Quad quad, in Transform3D place, float scale, Vector3 eye, Vector3 otherEye, float boost, ref int count)
	{
		if (count >= MaxQuads)
		{
			return;
		}

		int texture = -1;
		if (quad.Texture.Length != 0 && !TextureIndex.TryGetValue(quad.Texture, out texture))
		{
			if (TextureIndex.Count == MaxTextures || !TextureRid(quad.Texture).IsValid)
			{
				return;
			}

			texture = TextureIndex.Count;
			TextureIndex[quad.Texture] = texture;
		}

		Vector3 position = place * quad.Position;
		bool turns = quad.Facing != Vector3.Zero;
		Quad placed = quad;
		if (turns && place.Basis != Basis.Identity)
		{
			// Its roll is against axes made from the way it faces, so both turn with the effect.
			Vector3 facing = (place.Basis * quad.Facing).Normalized();
			Vector3 engineRight = quad.Facing.Cross(MathF.Abs(quad.Facing.Y) < 0.999f ? Vector3.Up : Vector3.Back).Normalized();
			Vector3 right = (engineRight * MathF.Cos(quad.Roll)) + (engineRight.Cross(quad.Facing) * MathF.Sin(quad.Roll));
			placed = quad with { Facing = facing, Roll = RollOf((place.Basis * right).Normalized(), facing) };
		}

		float brightness = quad.Blend switch
		{
			Blend.Add => Brightness(MathF.Sqrt(NearestSquared(position, eye, otherEye)), boost, false),
			Blend.AddInLayer => Brightness(MathF.Sqrt(NearestSquared(position, eye, otherEye)), boost, true),
			_ => Engine_PostFxEffect.ExposurePublished ? 1f : UnexposedSmoke,
		};
		Write(Numbers.AsSpan(count * Stride, Stride), placed, position, placed.Facing, scale, texture, brightness);
		count++;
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
