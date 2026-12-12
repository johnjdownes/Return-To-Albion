using GdUnit4;
using Godot;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests.Ui;

/// <summary>A host window's band lands on text meshes (and their inline icons) as it does on art.</summary>
[TestSuite]
public sealed class ClipBandTextTests
{
	private static MeshInstance3D TextMesh(Node parent)
	{
		var mesh = new MeshInstance3D
		{
			Mesh = new QuadMesh(),
			MaterialOverride = Engine_UiSceneBuilder.TextMaterial(Colors.White, null),
		};
		parent.AddChild(mesh);
		return mesh;
	}

	[TestCase, RequireGodotRuntime]
	public void ABandIsStampedOnATextMeshInATree()
	{
		var space = new Node3D { Position = new Vector3(10f, 20f, 0f) };
		var tree = (SceneTree)Engine.GetMainLoop();
		tree.Root.AddChild(space);
		try
		{
			MeshInstance3D text = TextMesh(space);
			Engine_UiClipBand.Paint(text, space, new Rect2(0f, 0f, 100f, 50f));
			Vector4 rect = ((ShaderMaterial)text.MaterialOverride).GetShaderParameter("clip_rect").AsVector4();
			AssertThat(rect.X).IsEqual(10f);
			AssertThat(rect.Y).IsEqual(20f);
			AssertThat(rect.Z).IsEqual(110f);
			AssertThat(rect.W).IsEqual(70f);
		}
		finally
		{
			space.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void ARepaintAfterAFreshMaterialRestoresTheBand()
	{
		var space = new Node3D();
		var tree = (SceneTree)Engine.GetMainLoop();
		tree.Root.AddChild(space);
		try
		{
			MeshInstance3D text = TextMesh(space);
			var band = new Rect2(0f, 0f, 40f, 30f);
			Engine_UiClipBand.Paint(text, space, band);

			// A re-mesh from nothing builds a material that carries no band.
			text.MaterialOverride = Engine_UiSceneBuilder.TextMaterial(Colors.White, null);
			Engine_UiClipBand.Paint(text, space, band);
			Vector4 rect = ((ShaderMaterial)text.MaterialOverride).GetShaderParameter("clip_rect").AsVector4();
			AssertThat(rect.Z).IsEqual(40f);
			AssertThat(rect.W).IsEqual(30f);
		}
		finally
		{
			space.QueueFree();
		}
	}

	private static Vector4 ClipOf(MeshInstance3D mesh) =>
		((ShaderMaterial)mesh.MaterialOverride).GetShaderParameter("clip_rect").AsVector4();

	private static MeshInstance3D Art(Node parent, Vector4? clip)
	{
		ShaderMaterial material = Engine_UiSceneBuilder.IconMaterial(new PlaceholderTexture2D(), 1f);
		if (clip is { } rect)
		{
			material.SetShaderParameter("clip_rect", rect);
		}

		var mesh = new MeshInstance3D { Mesh = new QuadMesh(), MaterialOverride = material };
		parent.AddChild(mesh);
		return mesh;
	}

	[TestCase, RequireGodotRuntime]
	public void ARowLabelTakesItsArtsClipAfterEveryRepaint()
	{
		var row = new Node3D();
		var tree = (SceneTree)Engine.GetMainLoop();
		tree.Root.AddChild(row);
		try
		{
			var band = new Vector4(-50f, -20f, 50f, 20f);
			MeshInstance3D art = Art(row, band);
			MeshInstance3D label = TextMesh(row);

			// A label painted on a fresh text material carries no band.
			AssertThat(Engine_UiClipBand.TryRead(label, out _, out _)).IsFalse();
			Engine_FrontEndMenuView.CarryArtClip(row, label);
			AssertThat(ClipOf(label)).IsEqual(band);

			// A repaint builds another fresh material; the carry restates the band.
			label.MaterialOverride = Engine_UiSceneBuilder.TextMaterial(Colors.White, null);
			AssertThat(Engine_UiClipBand.TryRead(label, out _, out _)).IsFalse();
			Engine_FrontEndMenuView.CarryArtClip(row, label);
			AssertThat(ClipOf(label)).IsEqual(band);

			// The art's own clip is untouched.
			AssertThat(ClipOf(art)).IsEqual(band);
		}
		finally
		{
			row.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void ARowWhoseArtHasNoClipLeavesItsLabelUnclipped()
	{
		var row = new Node3D();
		var tree = (SceneTree)Engine.GetMainLoop();
		tree.Root.AddChild(row);
		try
		{
			Art(row, null);
			MeshInstance3D label = TextMesh(row);
			Engine_FrontEndMenuView.CarryArtClip(row, label);
			AssertThat(Engine_UiClipBand.TryRead(label, out _, out _)).IsFalse();
		}
		finally
		{
			row.QueueFree();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void TheRegionBandGoesOnPlainTextAndNeverWidensANestedWindow()
	{
		var book = new Node3D();
		var tree = (SceneTree)Engine.GetMainLoop();
		tree.Root.AddChild(book);
		try
		{
			var content = new Node3D();
			book.AddChild(content);
			var tighter = new Vector4(1f, 2f, 3f, 4f);
			MeshInstance3D plain = Art(content, null);
			MeshInstance3D nested = Art(content, tighter);
			MeshInstance3D region = Art(content, new Vector4(-9f, -9f, 9f, 9f));

			const int regionMask = 7;
			int Mask(MeshInstance3D mesh) => mesh == nested ? 3 : mesh == region ? regionMask : -1;
			int stamped = Engine_UiOwnedBook.ClipRegion(content, book, new Rect2(0f, 0f, 100f, 60f), regionMask, Mask);

			AssertThat(stamped).IsEqual(2);
			AssertThat(ClipOf(plain)).IsEqual(new Vector4(0f, 0f, 100f, 60f));
			AssertThat(ClipOf(region)).IsEqual(new Vector4(0f, 0f, 100f, 60f));
			AssertThat(ClipOf(nested)).IsEqual(tighter);
		}
		finally
		{
			book.QueueFree();
		}
	}

	[TestCase]
	public void ARegionMaskIsTakenOnlyByItsOwnAndByUnmaskedUnclippedMeshes()
	{
		AssertThat(Engine_UiOwnedBook.CarriesRegionMask(7, 7, true)).IsTrue();
		AssertThat(Engine_UiOwnedBook.CarriesRegionMask(-1, 7, false)).IsTrue();
		AssertThat(Engine_UiOwnedBook.CarriesRegionMask(-1, 7, true)).IsFalse();
		AssertThat(Engine_UiOwnedBook.CarriesRegionMask(3, 7, false)).IsFalse();
	}
}
