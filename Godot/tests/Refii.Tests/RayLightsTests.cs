using System;
using GdUnit4;
using Godot;
using Refii.Core;
using Refii.Fx;
using Refii.Lighting;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>What ray tracing is told of lights and flames (Engine_RayLights, Engine_RayGlow): the pure parts.</summary>
[TestSuite]
public sealed class RayLightsTests
{
	/// <summary>Our lights change only for rays that are really there, and each only for the effect that needs it.</summary>
	[TestCase]
	public void LightsChangeOnlyForTheRaysThatNeedThem()
	{
		Engine_Rtx.RayTracing none = default;
		AssertThat(Engine_Rtx.TracedLights(none, "on")).IsEqual((false, false));
		AssertThat(Engine_Rtx.TracedLights(none with { LampShadows = 1 }, "on")).IsEqual((true, false));
		AssertThat(Engine_Rtx.TracedLights(none with { BouncedLight = 1 }, "on")).IsEqual((false, true));
		AssertThat(Engine_Rtx.TracedLights(none with { Reflections = 3 }, "on")).IsEqual((false, true));
		AssertThat(Engine_Rtx.TracedLights(none with { Water = true }, "on")).IsEqual((false, true));
		AssertThat(Engine_Rtx.TracedLights(none with { AmbientOcclusion = 3, SunShadows = 3 }, "on")).IsEqual((false, false));
		AssertThat(Engine_Rtx.TracedLights(none with { LampShadows = 3, BouncedLight = 3 }, "off")).IsEqual((false, false));
	}

	/// <summary>Without the engine, as in this test host, nothing is asked of it.</summary>
	[TestCase]
	public void NothingIsTracedWithoutTheEngine()
	{
		AssertThat(Engine_RayLights.ShadowsTraced).IsFalse();
		AssertThat(Engine_RayLights.SeenOffCamera).IsFalse();
		AssertThat(Engine_RayGlow.Wanted).IsFalse();
	}

	[TestCase]
	public void OnlyNearLightsStayOnOffCamera()
	{
		AssertThat(Engine_RayLights.Near(3f)).IsTrue();
		AssertThat(Engine_RayLights.Near(Engine_RayLights.KeepMetres + 0.1f)).IsFalse();
		AssertThat(Engine_RayLights.Near(float.NaN)).IsFalse();
	}

	/// <summary>A reflected flame is as bright as the shader draws it: full near by, the boost once or twice, a third far off.</summary>
	[TestCase]
	public void AReflectedFlameIsAsBrightAsTheFlame()
	{
		AssertThat(Engine_RayGlow.Brightness(5f, 1f, false)).IsEqualApprox(1f, 1e-5f);
		AssertThat(Engine_RayGlow.Brightness(5f, 0.5f, false)).IsEqualApprox(1f, 1e-5f);
		AssertThat(Engine_RayGlow.Brightness(5f, 2f, false)).IsEqualApprox(2f, 1e-5f);
		AssertThat(Engine_RayGlow.Brightness(5f, 2f, true)).IsEqualApprox(4f, 1e-5f);
		AssertThat(Engine_RayGlow.Brightness(200f, 1f, false)).IsEqualApprox(0.35f, 1e-5f);
	}

	/// <summary>Smoke-black, empty and flat quads are no light, and a turned one keeps its size and turn.</summary>
	[TestCase]
	public void OnlyAQuadThatShinesAtTheCameraIsTaken()
	{
		var uv0 = new Vector2(0f, 1f);
		var uv1 = new Vector2(1f, 0f);
		bool Try(Vector2 a, Vector2 b, Vector2 c, Color colour, out Engine_RayGlow.Quad quad, Engine_RayGlow.Blend blend = Engine_RayGlow.Blend.Add) =>
			Engine_RayGlow.TryQuad(Vector3.One, a, b, c, uv0, uv1, colour, "flame", blend, out quad);

		AssertThat(Try(new(-2, -1), new(2, -1), new(-2, 1), Colors.White, out Engine_RayGlow.Quad flame)).IsTrue();
		AssertThat(flame.HalfWidth).IsEqualApprox(2f, 1e-5f);
		AssertThat(flame.HalfHeight).IsEqualApprox(1f, 1e-5f);
		AssertThat(Try(new(1, -2), new(1, 2), new(-1, -2), Colors.White, out Engine_RayGlow.Quad turned)).IsTrue();
		AssertThat(turned.Roll).IsEqualApprox(MathF.PI / 2f, 1e-5f);
		AssertThat(turned.HalfWidth).IsEqualApprox(2f, 1e-5f);
		AssertThat(Try(Vector2.Zero, Vector2.Zero, Vector2.Zero, Colors.White, out _)).IsFalse();
		AssertThat(Try(new(-2, -1), new(2, -1), new(-2, 1), Colors.Black, out _)).IsFalse();
		AssertThat(Try(new(-2, -1), new(2, -1), new(-2, 1), new Color(1f, 1f, 1f, 0f), out _)).IsFalse();

		// Black smoke hides what is behind it.
		AssertThat(Try(new(-2, -1), new(2, -1), new(-2, 1), new Color(0f, 0f, 0f, 0.5f), out Engine_RayGlow.Quad smoke, Engine_RayGlow.Blend.Cover)).IsTrue();
		AssertThat(smoke.Colour.A).IsEqualApprox(0.5f, 1e-5f);
	}

	/// <summary>The twenty numbers in the engine's order. Only what hides something says how much.</summary>
	[TestCase]
	public void AQuadIsWrittenAsTheEngineTakesIt()
	{
		var quad = new Engine_RayGlow.Quad(
			Vector3.Zero, 1f, 2f, 0.5f, new Vector2(0.25f, 0.5f), new Vector2(0.25f, 0.125f), new Color(1f, 0.5f, 0.25f, 0.75f), "flame", Engine_RayGlow.Blend.Add);
		var numbers = new float[Engine_RayGlow.Stride];
		Engine_RayGlow.Write(numbers, quad, new Vector3(7f, 8f, 9f), Vector3.Zero, 2f, 3, 4f);
		AssertThat(numbers).ContainsExactly(7f, 8f, 9f, 3f, 2f, 4f, 0.5f, 0f, 0.25f, 0.5f, 0.25f, 0.125f, 4f, 2f, 1f, 0f, 0f, 0f, 0f, 0f);
		Engine_RayGlow.Write(numbers, quad with { Blend = Engine_RayGlow.Blend.CoverStraight }, Vector3.Zero, Vector3.Up, 1f, -1, 1f);
		AssertThat(numbers[7]).IsEqual(0.75f);
		AssertThat(numbers[15]).IsEqual(1f);
		AssertThat(numbers[17]).IsEqual(1f);
	}

	/// <summary>
	/// Where the engine finds a corner of the texture on a flat quad: the arithmetic of <c>rt_sprite_at</c>, so that the
	/// two agree on which side is which.
	/// </summary>
	private static Vector3 At(in Engine_RayGlow.Quad quad, Vector2 uv)
	{
		Vector3 engineRight = quad.Facing.Cross(MathF.Abs(quad.Facing.Y) < 0.999f ? Vector3.Up : Vector3.Back).Normalized();
		Vector3 engineUp = engineRight.Cross(quad.Facing);
		Vector2 at = ((uv - quad.UvOffset) / quad.UvSize * 2f) - Vector2.One;
		float x = at.X * quad.HalfWidth, y = -at.Y * quad.HalfHeight;
		float c = MathF.Cos(quad.Roll), s = MathF.Sin(quad.Roll);
		return quad.Position + (engineRight * ((x * c) - (y * s))) + (engineUp * ((x * s) + (y * c)));
	}

	/// <summary>Flat quads, pieces of ribbon and grid cells land where they are drawn, texture and all, whichever way they lie.</summary>
	[TestCase]
	public void AFlatQuadKeepsItsPlaceAndItsTexture()
	{
		foreach (Basis turn in new[] { Basis.Identity, new Basis(Vector3.Right, -MathF.PI / 2f), new Basis(new Vector3(1f, 2f, 3f).Normalized(), 1.1f), new Basis(Vector3.Up, 2.5f) })
		{
			var centre = new Vector3(3f, 1f, -2f);
			Vector3 right = turn.X * 2f, up = turn.Y;
			Vector3 a = centre - right - up, b = centre + right - up, c = centre - right + up, d = centre + right + up;
			Vector2 uvA = new(0.25f, 0.5f), uvB = new(0.5f, 0.5f), uvC = new(0.25f, 0.25f), uvD = new(0.5f, 0.25f);

			// EmitBillboard's order, then a ribbon that runs upward.
			Engine_RayGlow.Strip flat = Engine_RayGlow.StripOf(a, d, b, a, c, d, uvA, uvD, uvB, uvC, Colors.White, Colors.White);
			Engine_RayGlow.Strip ribbon = Engine_RayGlow.StripOf(a, c, b, b, c, d, uvA, uvC, uvB, uvC, Colors.White, Colors.White);
			foreach (Engine_RayGlow.Strip strip in new[] { flat, ribbon })
			{
				AssertThat(Engine_RayGlow.TryFlat(strip, "ring", Engine_RayGlow.Blend.Add, out Engine_RayGlow.Quad quad)).IsTrue();
				AssertThat(At(quad, uvA).DistanceTo(a)).IsLess(1e-3f);
				AssertThat(At(quad, uvB).DistanceTo(b)).IsLess(1e-3f);
				AssertThat(At(quad, uvC).DistanceTo(c)).IsLess(1e-3f);
				AssertThat(At(quad, uvD).DistanceTo(d)).IsLess(1e-3f);
			}
		}
	}

	/// <summary>A straight ribbon becomes a few long pieces; one that bends or breaks off does not go on.</summary>
	[TestCase]
	public void StraightPiecesOfARibbonAreJoined()
	{
		static Engine_RayGlow.Strip Piece(Vector3 from, Vector3 to, float v0, float v1) => new(
			from, from + Vector3.Right, to, to + Vector3.Right, new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(0f, v1), Colors.White);

		Engine_RayGlow.Strip strip = Piece(Vector3.Zero, Vector3.Up, 0f, 0.1f);
		AssertThat(Engine_RayGlow.TryJoin(ref strip, Piece(Vector3.Up, Vector3.Up * 2f, 0.1f, 0.2f))).IsTrue();
		AssertThat(strip.E0).IsEqual(Vector3.Up * 2f);
		AssertThat(strip.UvE0).IsEqual(new Vector2(0f, 0.2f));
		AssertThat(Engine_RayGlow.TryJoin(ref strip, Piece(Vector3.Up * 3f, Vector3.Up * 4f, 0.2f, 0.3f))).IsFalse();
		AssertThat(Engine_RayGlow.TryJoin(ref strip, Piece(Vector3.Up * 2f, (Vector3.Up * 2f) + Vector3.Back, 0.2f, 0.3f))).IsFalse();
		AssertThat(Engine_RayGlow.TryJoin(ref strip, Piece(Vector3.Up * 2f, Vector3.Up * 9f, 0.2f, 0.3f))).IsFalse();
	}

	/// <summary>The magic circle's rings lie flat on the ground where they are drawn, and in few pieces.</summary>
	[TestCase]
	public void TheMagicCircleIsKnownToRays()
	{
		var profile = new Engine_RemasterMagicCircle.CircleProfile { Center = new Vector3(5f, 2f, 5f), CenterY = 2f, Radius = 3f };
		var positions = new Vector3[Engine_RemasterMagicCircle.RingVertexCount];
		var uvs = new Vector2[positions.Length];
		var colours = new Color[positions.Length];
		Engine_RemasterMagicCircle.BuildRingVertices(profile, profile.Center, 3f, 0.9f, null, positions, uvs, colours, new float[Engine_RemasterMagicCircle.AngularBins]);
		var quads = new System.Collections.Generic.List<Engine_RayGlow.Quad>();
		Engine_RemasterMagicCircle.AppendRings(quads, positions, colours, profile.Center, Vector3.One, Vector3.One, 1f);
		AssertThat(quads.Count).IsEqual(Engine_RemasterMagicCircle.AngularBins);
		foreach (Engine_RayGlow.Quad quad in quads)
		{
			AssertThat(MathF.Abs(quad.Facing.Y)).IsGreater(0.99f);
			AssertThat(new Vector2(quad.Position.X - 5f, quad.Position.Z - 5f).Length()).IsLess(3.4f);
			AssertThat(quad.Blend).IsEqual(Engine_RayGlow.Blend.Add);
		}

		quads.Clear();
		Engine_RemasterMagicCircle.AppendRings(quads, positions, colours, profile.Center, Vector3.One, Vector3.One, 0f);
		AssertThat(quads.Count).IsEqual(0);
	}

	/// <summary>
	/// The motes of a magic circle are where the graphics card draws them. The numbers are from a picture of the shader's
	/// own motes, which showed all 48 in these places.
	/// </summary>
	[TestCase]
	public void TheMotesAreWhereTheyAreDrawn()
	{
		var ground = new float[Engine_RemasterMagicCircle.AngularBins];
		for (int i = 0; i < ground.Length; i++)
		{
			ground[i] = 0.4f * MathF.Sin(i * MathF.Tau / ground.Length);
		}

		void Check(int index, Vector3 where, float size, float strength)
		{
			AssertThat(Engine_RemasterMagicCircle.TryMote(index, 5f, 3f, 1.2f, 0.9f, ground, out Vector3 at, out float scale, out float alpha)).IsTrue();
			AssertThat(at.DistanceTo(where)).IsLess(1e-3f);
			AssertThat(scale).IsEqualApprox(size, 1e-3f);
			AssertThat(alpha).IsEqualApprox(strength, 1e-3f);
		}

		Check(0, new(-0.265772f, 1.201852f, 2.9468f), 0.683028f, 0.363849f);
		Check(7, new(1.192095f, 0.500932f, -2.661897f), 0.702251f, 0.833629f);
		Check(40, new(2.060709f, 0.955411f, -2.004638f), 0.543645f, 0.277131f);
		AssertThat(Engine_RemasterMagicCircle.TryMote(40, 1f, 3f, 1.2f, 0.9f, ground, out _, out _, out _)).IsFalse();
	}

	/// <summary>What takes light away reaches the engine with a colour below zero.</summary>
	[TestCase]
	public void DarkeningIsLessThanNoLight()
	{
		var numbers = new float[Engine_RayGlow.Stride];
		foreach ((Engine_RayGlow.Blend blend, float hides) in new[] { (Engine_RayGlow.Blend.Subtract, 0f), (Engine_RayGlow.Blend.CoverSubtract, 0.5f) })
		{
			AssertThat(Engine_RayGlow.TryQuad(
				Vector3.Zero, new(-1, -1), new(1, -1), new(-1, 1), Vector2.Zero, Vector2.One, new Color(1f, 0.5f, 0f, 0.5f), "dark", blend,
				out Engine_RayGlow.Quad quad)).IsTrue();
			Engine_RayGlow.Write(numbers, quad, Vector3.Zero, Vector3.Zero, 1f, 0, 1f);
			AssertThat(numbers[7]).IsEqualApprox(hides, 1e-5f);
			AssertThat(numbers[12]).IsEqualApprox(-0.5f, 1e-5f);
			AssertThat(numbers[13]).IsEqualApprox(-0.25f, 1e-5f);
			AssertThat(numbers[14]).IsEqualApprox(0f, 1e-5f);
		}
	}

	/// <summary>The engine gets the title's haze: the curve its numbers give is the one the shaders draw.</summary>
	[TestCase]
	public void TheHazeIsTheOneThatIsDrawn()
	{
		var state = new Refii.Level.AtmosphereState { HasFog = true, FogOpticalDepthAtFar = 500f, FogRecipFarRange = 1f / 800f, FogExponent = 1.2f };
		state.BetaRayleigh[0] = 0.001f;
		state.BetaMie[0] = 0.002f;
		state.ScatteringMisc[0] = 10f;
		state.ScatteringMisc[2] = 0.05f;
		state.LutHg[0] = 1f;
		state.LutHg[1] = 1f;
		state.LutBetaMiePhase[0] = 0.003f;
		state.LutColourA[0] = state.LutColourB[0] = 0.6f;
		var numbers = new float[Engine_RayHaze.Size];
		Engine_RayHaze.Fill(numbers, state, Vector3.Up, 0.5f);

		// Without the close look-up, whose table starts half an entry later.
		float past = 200f - 10f - 3.90625f;
		float drawn = MathF.Exp(-0.003f * 0.5f * 500f * MathF.Pow(past / 800f, 1.2f));
		float traced = MathF.Exp(-numbers[0] * MathF.Pow(MathF.Min((200f - numbers[3]) * numbers[4], numbers[6]), numbers[5]));
		AssertThat(traced).IsEqualApprox(drawn, 1e-4f);
		AssertThat(new Vector3(numbers[12], numbers[13], numbers[14])).IsEqual(Vector3.Up);
		AssertThat(numbers[16]).IsEqualApprox(0.6f, 1e-3f);
		AssertThat(numbers[Engine_RayHaze.Size - 3]).IsEqualApprox(0.6f, 1e-3f);

		var later = (float[])numbers.Clone();
		later[0] *= 1.005f;
		AssertThat(Engine_RayHaze.Differs(later, numbers)).IsFalse();
		later[0] *= 1.05f;
		AssertThat(Engine_RayHaze.Differs(later, numbers)).IsTrue();
	}
}
