namespace Refii.Tests.Core;

using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Ui;

/// <summary>
/// The GUI stage's render target is kept through a short empty spell, and its pipeline warm-up covers every
/// material variant and vertex format. Pure.
/// </summary>
[TestSuite]
public class UiStageTests
{
	private static readonly Godot.Vector2I Parked = new(2, 2);
	private static readonly Godot.Vector2I Full = new(1920, 1080);

	[TestCase]
	public void TheStageParksOnlyAfterTheGrace()
	{
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(true, Full, Parked, 0)).IsEqual(Full);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(true, new Godot.Vector2I(1, 1), Full, 0)).IsEqual(Parked);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(false, Full, Full, 0)).IsEqual(Full);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(false, Full, Full, 2.9)).IsEqual(Full);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(false, Full, Full, Engine_UiFigureStage.ParkAfterSeconds)).IsEqual(Parked);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(false, Full, Parked, 0)).IsEqual(Parked);
	}

	[TestCase]
	public void TheWarmUpCoversEveryMaterialVariantAndFormat()
	{
		var features = Engine_UiStageMaterial.AllFeatures();
		AssertThat(features.Count).IsEqual(24);
		AssertThat(features.Distinct().Count()).IsEqual(24);
		var formats = Engine_UiStageWarmup.Formats();
		AssertThat(formats.Distinct().Count()).IsEqual(formats.Count);
		AssertThat(formats.Any(format => format.Skinned)).IsTrue();
		AssertThat(formats.Any(format => format.Skinned && format.Uv2)).IsFalse();
	}

	[TestCase, RequireGodotRuntime]
	public void TheWarmUpsSkinnedQuadsAreSkinned()
	{
		var host = (Godot.SceneTree)Godot.Engine.GetMainLoop();
		Engine_UiStageWarmup.End();
		try
		{
			Engine_UiStageWarmup.Pump(host.Root);
			Engine_UiStageWarmup.Pump(host.Root);
			var stage = host.Root.GetNode<Engine_UiFigureStage>("StageWarmup");
			var quads = stage.View.GetChildren().OfType<Godot.MeshInstance3D>().ToList();
			var skinned = quads.Where(quad =>
				(((Godot.ArrayMesh)quad.Mesh).SurfaceGetFormat(0) & Godot.Mesh.ArrayFormat.FormatBones) != 0).ToList();
			AssertThat(skinned.Count > 0).IsTrue();
			foreach (Godot.MeshInstance3D quad in skinned)
			{
				AssertThat(quad.Skin is { } skin && skin.GetBindCount() == 1).IsTrue();
				AssertThat(quad.GetNodeOrNull(quad.Skeleton) is Godot.Skeleton3D bones && bones.GetBoneCount() == 1).IsTrue();
			}

			AssertThat(quads.Except(skinned).All(quad => quad.Skin is null)).IsTrue();
		}
		finally
		{
			Engine_UiStageWarmup.End();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void AWarmUpThatThrowsKeepsNoMaterials()
	{
		const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
		var materials = (System.Collections.ICollection)typeof(Engine_UiStageWarmup).GetField("Materials", Hidden)!.GetValue(null)!;
		Engine_UiStageWarmup.End();
		try
		{
			// No host to stand the stage under: the start throws after the materials are built.
			AssertThat(Engine_UiStageWarmup.Pump(null!)).IsFalse();
			AssertThat(materials.Count).IsEqual(0);
		}
		finally
		{
			typeof(Engine_UiStageWarmup).GetField("_done", Hidden)!.SetValue(null, false);
		}
	}

	[TestCase, RequireGodotRuntime]
	public void FramingAShownStageSaysItIsUnparked()
	{
		var host = (Godot.SceneTree)Godot.Engine.GetMainLoop();
		var stage = new Engine_UiFigureStage();
		try
		{
			host.Root.AddChild(stage);
			System.Reflection.FieldInfo parked = typeof(Engine_UiFigureStage).GetField(
				"_parked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
			stage.Visible = true;
			AssertThat((bool)parked.GetValue(stage)!).IsTrue();
			stage.Frame(100f, 200f, new Godot.Vector2I(640, 360));
			AssertThat((bool)parked.GetValue(stage)!).IsFalse();
		}
		finally
		{
			stage.Free();
		}
	}
}
