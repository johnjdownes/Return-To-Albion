using Godot;

namespace Refii.Ui;

/// <summary>
/// A HOST-DRAWN WINDOW'S CLIP on the UI shaders, for text and art a host view scrolls itself (the
/// host box's paper, <see cref="Engine_UiPaperBox"/>; a template page's body,
/// <see cref="Engine_UiTemplatePage"/>). `clip_rect` compares in laid-out space, so the band,
/// stated in a view's own space, goes through that view's layout transform; the seat rides the
/// material as `clip_seat`, restated on every paint because a re-mesh builds a fresh material and
/// the host stamps the seat only as a node enters the tree.
/// </summary>
public static class Engine_UiClipBand
{
	private static readonly StringName ClipRectName = "clip_rect";

	private static readonly StringName ClipSeatName = "clip_seat";

	/// <summary>
	/// Clips <paramref name="mesh"/> and its inline icons to <paramref name="band"/>, stated in
	/// <paramref name="space"/>'s own coordinates. Nothing while the view is out of the tree.
	/// </summary>
	public static void Paint(MeshInstance3D mesh, Node3D space, Rect2 band)
	{
		if (!Resolve(space, band, out Vector4 rect, out Vector4 seat))
		{
			return;
		}

		Stamp(mesh, rect, seat);
	}

	/// <summary>
	/// <paramref name="band"/> in <paramref name="space"/> as the shaders take it: the band in
	/// laid-out space, and the seat. One layout transform per call, so a caller clipping many
	/// meshes to one band resolves once and <see cref="Stamp"/>s each. False while the view is
	/// out of the tree.
	/// </summary>
	public static bool Resolve(Node3D space, Rect2 band, out Vector4 rect, out Vector4 seat)
	{
		rect = default;
		seat = default;
		if (!space.IsInsideTree())
		{
			return false;
		}

		Transform3D layout = Engine_UiSeats.LayoutTransform(space);
		Vector3 a = layout * new Vector3(band.Position.X, band.Position.Y, 0f);
		Vector3 b = layout * new Vector3(band.End.X, band.End.Y, 0f);
		rect = new Vector4(
			Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y), Mathf.Max(a.X, b.X), Mathf.Max(a.Y, b.Y));
		seat = SeatOf(space);
		return true;
	}

	/// <summary>Puts a resolved band on <paramref name="mesh"/> and its inline icons.</summary>
	public static void Stamp(MeshInstance3D mesh, Vector4 rect, Vector4 seat)
	{
		Set(mesh, rect, seat);
		foreach (Node child in mesh.GetChildren())
		{
			if (child is MeshInstance3D icon && Engine_UiTheme.IsInlineIcon(icon))
			{
				Set(icon, rect, seat);
			}
		}
	}

	/// <summary>
	/// The band <paramref name="mesh"/> carries, if it carries one: false for a mesh without a UI
	/// material, or whose `clip_rect` is unset or still the unbounded default.
	/// </summary>
	public static bool TryRead(MeshInstance3D mesh, out Vector4 rect, out Vector4 seat)
	{
		rect = default;
		seat = new Vector4(1f, 1f, 0f, 0f);
		if (mesh.MaterialOverride is not ShaderMaterial material || !Engine_UiSceneBuilder.IsUiShader(material.Shader))
		{
			return false;
		}

		Variant clip = material.GetShaderParameter(ClipRectName);
		if (clip.VariantType != Variant.Type.Vector4)
		{
			return false;
		}

		rect = clip.AsVector4();
		if (rect.X <= -1e8f && rect.Y <= -1e8f && rect.Z >= 1e8f && rect.W >= 1e8f)
		{
			return false;
		}

		Variant seated = material.GetShaderParameter(ClipSeatName);
		if (seated.VariantType == Variant.Type.Vector4)
		{
			seat = seated.AsVector4();
		}

		return true;
	}

	/// <summary>Takes the clip off <paramref name="mesh"/> again.</summary>
	public static void Clear(MeshInstance3D mesh)
	{
		if (Engine_UiSceneBuilder.EnsureOwnedMaterial(mesh) is { } material)
		{
			material.SetShaderParameter(ClipRectName, new Vector4(-1e9f, -1e9f, 1e9f, 1e9f));
		}
	}

	private static void Set(MeshInstance3D mesh, Vector4 rect, Vector4 seat)
	{
		if (Engine_UiSceneBuilder.EnsureOwnedMaterial(mesh) is not { } material)
		{
			return;
		}

		material.SetShaderParameter(ClipRectName, rect);
		material.SetShaderParameter(ClipSeatName, seat);
	}

	/// <summary>The seat of the menu layer above <paramref name="node"/>, as the shaders take it.</summary>
	public static Vector4 SeatOf(Node3D node)
	{
		for (Node? up = node.GetParent(); up is not null; up = up.GetParent())
		{
			if (up is Node3D layer && layer.IsInGroup(Engine_UiSeats.MenuLayerGroupName.Value))
			{
				return new Vector4(layer.Scale.X, layer.Scale.Y, layer.Position.X, layer.Position.Y);
			}
		}

		return new Vector4(1f, 1f, 0f, 0f);
	}
}
