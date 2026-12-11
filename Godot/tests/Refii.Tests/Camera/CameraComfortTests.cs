namespace Refii.Tests.Camera;

using System.Collections.Generic;
using GdUnit4;
using Godot;
using Refii.Camera;
using static GdUnit4.Assertions;

/// <summary>
/// CAMERA COMFORT (9B-2a AAA-32): the field-of-view and distance offsets, what a situation allows of
/// them, the easing toward them, and the camera shake taken back out of the drawn block. Pure.
/// </summary>
[TestSuite]
public class CameraComfortTests
{
	private static void Near(Vector3 actual, Vector3 expected, float tolerance = 1e-4f) =>
		AssertThat(actual.DistanceTo(expected) <= tolerance).OverrideFailureMessage($"{actual} is not {expected}").IsTrue();

	[TestCase]
	public void TheSettingsAreHeldToTheirRanges()
	{
		Engine_CameraComfort.Settings read = Engine_CameraComfort.From(new Dictionary<string, string>
		{
			[Engine_CameraComfort.FovKey] = "45",
			[Engine_CameraComfort.DistanceKey] = "-9",
			[Engine_CameraComfort.ShakeKey] = "40",
		});
		AssertThat(read.FovOffset).IsEqual(Engine_CameraComfort.MaxFov);
		AssertThat(read.DistanceOffset).IsEqual(Engine_CameraComfort.MinDistance);
		AssertThat(read.ShakeScale).IsEqualApprox(0.4f, 1e-6f);
		AssertThat(read.Any).IsTrue();
		AssertThat(Engine_CameraComfort.From(new Dictionary<string, string>())).IsEqual(Engine_CameraComfort.Settings.Default);
		AssertThat(Engine_CameraComfort.Settings.Default.Any).IsFalse();
	}

	[TestCase]
	public void AShotKeepsItsFramingAndTheCameraDoesNotPullBackIndoorsOrAiming()
	{
		var settings = new Engine_CameraComfort.Settings(10f, 2f, 1f);
		AssertThat(Engine_CameraComfort.Target(settings, new(false, false, false))).IsEqual((10f, 2f));
		AssertThat(Engine_CameraComfort.Target(settings, new(true, false, false))).IsEqual((0f, 0f));
		AssertThat(Engine_CameraComfort.Target(settings, new(false, true, false))).IsEqual((10f, 0f));
		AssertThat(Engine_CameraComfort.Target(settings, new(false, false, true))).IsEqual((10f, 0f));

		// Closer in is allowed indoors: there is nothing behind the camera to clip.
		var closer = new Engine_CameraComfort.Settings(0f, -0.5f, 1f);
		AssertThat(Engine_CameraComfort.Target(closer, new(false, true, false))).IsEqual((0f, -0.5f));
	}

	[TestCase]
	public void AnOffsetEasesAndALongFrameIsCapped()
	{
		AssertThat(Engine_CameraComfort.Step(0f, 10f, 0.1f, Engine_CameraComfort.FovRate)).IsEqualApprox(4f, 1e-5f);
		AssertThat(Engine_CameraComfort.Step(9f, 10f, 0.1f, Engine_CameraComfort.FovRate)).IsEqual(10f);
		AssertThat(Engine_CameraComfort.Step(0f, -3f, 5f, Engine_CameraComfort.DistanceRate)).IsEqualApprox(-1.5f, 1e-5f);
		AssertThat(Engine_CameraComfort.Step(2f, 0f, 0f, Engine_CameraComfort.DistanceRate)).IsEqual(2f);
		AssertThat(Engine_CameraComfort.Step(2f, 0f, float.NaN, Engine_CameraComfort.DistanceRate)).IsEqual(2f);
	}

	[TestCase]
	public void TheCameraMovesAlongItsOwnBackAxisAndTheFovStaysSane()
	{
		var basis = new Basis(Vector3.Up, Mathf.Pi / 2f);
		var drawn = new Transform3D(basis, new Vector3(1f, 2f, 3f));
		(Transform3D moved, float fov) = Engine_CameraComfort.Apply(drawn, 70f, 15f, 2f);
		Near(moved.Origin, drawn.Origin + basis.Z * 2f);
		AssertThat(moved.Basis.IsEqualApprox(basis)).IsTrue();
		AssertThat(fov).IsEqual(85f);
		AssertThat(Engine_CameraComfort.Apply(drawn, 175f, 20f, 0f).Fov).IsEqual(179f);
		AssertThat(Engine_CameraComfort.Apply(drawn, 5f, -10f, 0f).Fov).IsEqual(1f);
		AssertThat(Engine_CameraComfort.Apply(drawn, 70f, 0f, 0f).Transform).IsEqual(drawn);
	}

	[TestCase]
	public void ShakeIsTakenBackOutInProportion()
	{
		var block = new Engine_CameraRig.Block(
			new Vector3(1.1f, 2f, 3f), Vector3.Up, Vector3.Forward, 70f, false, 0f, true,
			ShakeOffset: new Vector3(0.1f, 0f, 0f));
		Near(Engine_CameraComfort.Calmed(block, 0f).Position, new Vector3(1f, 2f, 3f));
		Near(Engine_CameraComfort.Calmed(block, 0.5f).Position, new Vector3(1.05f, 2f, 3f));
		AssertThat(Engine_CameraComfort.Calmed(block, 1f)).IsEqual(block);

		// A turned shake goes back to the unshaken rows; up stays square to forward.
		Vector3 shakenForward = new Vector3(0.1f, 0f, -1f).Normalized();
		Vector3 shakenUp = new Vector3(0f, 1f, 0.05f).Normalized();
		var turned = block with { Up = shakenUp, Forward = shakenForward, CalmUp = Vector3.Up, CalmForward = Vector3.Forward };
		Engine_CameraRig.Block calm = Engine_CameraComfort.Calmed(turned, 0f);
		Near(calm.Forward, Vector3.Forward);
		Near(calm.Up, Vector3.Up);
		Engine_CameraRig.Block half = Engine_CameraComfort.Calmed(turned, 0.5f);
		AssertThat(Mathf.Abs(half.Up.Dot(half.Forward)) < 1e-4f).IsTrue();
		AssertThat(half.Forward.IsNormalized()).IsTrue();

		// A block with no calm rows stated keeps its orientation.
		Engine_CameraRig.Block unstated = Engine_CameraComfort.Calmed(block with { Up = shakenUp, Forward = shakenForward }, 0f);
		Near(unstated.Forward, shakenForward);
	}
}
