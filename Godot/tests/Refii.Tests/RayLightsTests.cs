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
		bool Try(Vector2 a, Vector2 b, Vector2 c, Color colour, out Engine_RayGlow.Quad quad) =>
			Engine_RayGlow.TryQuad(Vector3.One, a, b, c, uv0, uv1, colour, "flame", false, out quad);

		AssertThat(Try(new(-2, -1), new(2, -1), new(-2, 1), Colors.White, out Engine_RayGlow.Quad flame)).IsTrue();
		AssertThat(flame.HalfWidth).IsEqualApprox(2f, 1e-5f);
		AssertThat(flame.HalfHeight).IsEqualApprox(1f, 1e-5f);
		AssertThat(Try(new(1, -2), new(1, 2), new(-1, -2), Colors.White, out Engine_RayGlow.Quad turned)).IsTrue();
		AssertThat(turned.Roll).IsEqualApprox(MathF.PI / 2f, 1e-5f);
		AssertThat(turned.HalfWidth).IsEqualApprox(2f, 1e-5f);
		AssertThat(Try(Vector2.Zero, Vector2.Zero, Vector2.Zero, Colors.White, out _)).IsFalse();
		AssertThat(Try(new(-2, -1), new(2, -1), new(-2, 1), Colors.Black, out _)).IsFalse();
		AssertThat(Try(new(-2, -1), new(2, -1), new(-2, 1), new Color(1f, 1f, 1f, 0f), out _)).IsFalse();
	}

	/// <summary>The sixteen numbers in the engine's order.</summary>
	[TestCase]
	public void AQuadIsWrittenAsTheEngineTakesIt()
	{
		var quad = new Engine_RayGlow.Quad(Vector3.Zero, 1f, 2f, 0.5f, new Vector2(0.25f, 0.5f), new Vector2(0.25f, 0.125f), new Color(1f, 0.5f, 0.25f), "flame", false);
		var numbers = new float[Engine_RayGlow.Stride];
		Engine_RayGlow.Write(numbers, quad, new Vector3(7f, 8f, 9f), 2f, 3, 4f);
		AssertThat(numbers).ContainsExactly(7f, 8f, 9f, 3f, 2f, 4f, 0.5f, 0f, 0.25f, 0.5f, 0.25f, 0.125f, 4f, 2f, 1f, 0f);
	}
}
