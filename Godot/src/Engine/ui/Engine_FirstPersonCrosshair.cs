using System;
using Godot;

namespace Refii.Ui;

/// <summary>
/// THE FIRST-PERSON CENTRE DOT: a small white dot with a dark outline at the middle of a player's own
/// view while they are in first person and not aiming (a gun aim draws the game's own reticule at the
/// centre). One per player view — the window for a lone player, each half on a split screen — seated
/// like the reticule and addressable as a HUD widget (<see cref="Engine_HudWidgets.FirstPersonCrosshair"/>).
/// Redrawn only when something about it changes.
/// </summary>
public sealed partial class Engine_FirstPersonCrosshair : Node3D
{
	/// <summary>The setting that turns the dot on (default on).</summary>
	public const string Key = "first_person_crosshair";

	/// <summary>The dot's radius at 1080 lines tall, in pixels.</summary>
	public const float RadiusPixels = 4f;

	/// <summary>The outline's width at 1080 lines tall, in pixels.</summary>
	public const float OutlinePixels = 1f;

	/// <summary>The dot's alpha.</summary>
	public const float Alpha = 0.85f;

	private const float DesignHeight = 1080f;
	private const int Segments = 24;

	private static readonly StringName ParamTint = "tint";
	private static readonly StringName ParamTex = "tex";

	// Lazy: a static initializer that makes a Godot native crashes the test host.
	private static readonly Lazy<Shader> MarkerShader =
		new(() => GD.Load<Shader>("res://src/Engine/ui/ui_world_marker.gdshader"));
	private static readonly Lazy<ImageTexture> WhiteTexture = new(() =>
	{
		Image image = Image.CreateEmpty(2, 2, false, Image.Format.Rgba8);
		image.Fill(Colors.White);
		return ImageTexture.CreateFromImage(image);
	});

	/// <summary>
	/// Whether the dot shows: the setting is on, the player's camera is in first person, the game is in play
	/// with the HUD shown, and the guest's own aim reticule for that player is not up.
	/// </summary>
	public static bool IsShown(bool settingOn, bool inFirstPerson, bool hudShown, bool reticuleActive) =>
		settingOn && inFirstPerson && hudShown && !reticuleActive;

	/// <summary>A solid unit disc (radius 1) as a triangle fan, its UVs on the white texture's middle.</summary>
	internal static ArrayMesh UnitDisc()
	{
		var vertices = new Vector3[Segments * 3];
		var uvs = new Vector2[Segments * 3];
		for (int i = 0; i < Segments; ++i)
		{
			float a = (float)(i * 2.0 * Math.PI / Segments);
			float b = (float)((i + 1) * 2.0 * Math.PI / Segments);
			vertices[(i * 3) + 0] = Vector3.Zero;
			vertices[(i * 3) + 1] = new Vector3(MathF.Cos(a), MathF.Sin(a), 0f);
			vertices[(i * 3) + 2] = new Vector3(MathF.Cos(b), MathF.Sin(b), 0f);
		}

		Array.Fill(uvs, new Vector2(0.5f, 0.5f));
		return Mesh(vertices, uvs);
	}

	/// <summary>
	/// A flat unit ring (outer radius 1, inner <paramref name="inner"/>): the dot's outline, which never overlaps the
	/// white disc, so both can share one alpha and the dot still reads white.
	/// </summary>
	internal static ArrayMesh UnitRing(float inner)
	{
		var vertices = new Vector3[Segments * 6];
		for (int i = 0; i < Segments; ++i)
		{
			float a = (float)(i * 2.0 * Math.PI / Segments);
			float b = (float)((i + 1) * 2.0 * Math.PI / Segments);
			Vector3 ia = new(inner * MathF.Cos(a), inner * MathF.Sin(a), 0f);
			Vector3 oa = new(MathF.Cos(a), MathF.Sin(a), 0f);
			Vector3 ib = new(inner * MathF.Cos(b), inner * MathF.Sin(b), 0f);
			Vector3 ob = new(MathF.Cos(b), MathF.Sin(b), 0f);
			int at = i * 6;
			vertices[at + 0] = ia;
			vertices[at + 1] = oa;
			vertices[at + 2] = ob;
			vertices[at + 3] = ia;
			vertices[at + 4] = ob;
			vertices[at + 5] = ib;
		}

		var uvs = new Vector2[vertices.Length];
		Array.Fill(uvs, new Vector2(0.5f, 0.5f));
		return Mesh(vertices, uvs);
	}

	/// <summary>An array mesh of triangles with the given positions and UVs.</summary>
	internal static ArrayMesh Mesh(Vector3[] vertices, Vector2[] uvs)
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Godot.Mesh.ArrayType.Max);
		arrays[(int)Godot.Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Godot.Mesh.ArrayType.TexUV] = uvs;
		var mesh = new ArrayMesh();
		Refii.Core.Engine_ArrayMeshes.AddSurface(mesh, Godot.Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}

	/// <summary>A flat unlit material of the HUD's marker shader, tinted <paramref name="tint"/>.</summary>
	internal static ShaderMaterial Material(Color tint)
	{
		var material = new ShaderMaterial { Shader = MarkerShader.Value };
		material.SetShaderParameter(ParamTex, WhiteTexture.Value);
		material.SetShaderParameter(ParamTint, tint);
		return material;
	}

	/// <summary>The view's visible canvas, in the seat's own units; its height sets the dot's size.</summary>
	public Vector2 ViewExtent { get; set; }

	/// <summary>A mod's size for this widget (<c>ui/hud.json</c> <c>scale</c>); 1 is as designed.</summary>
	public float PieceScale { get; set; } = 1f;

	/// <summary>Whether the dot is wanted this frame (<see cref="IsShown"/>).</summary>
	public bool Wanted { get; set; }

	/// <summary>Moves whenever the dot's visibility or size changes (the HUD's redraw gate).</summary>
	public ulong VisualGeneration { get; private set; }

	private MeshInstance3D? _outline;
	private MeshInstance3D? _dot;
	private float _lastUnit = -1f;
	private float _lastScale = -1f;
	private bool _lastShown;

	public override void _Ready()
	{
		ArrayMesh disc = UnitDisc();
		_outline = new MeshInstance3D
		{
			Name = "Outline", Mesh = UnitRing(RadiusPixels / (RadiusPixels + OutlinePixels)), MaterialOverride = Material(new Color(0f, 0f, 0f, Alpha)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
		};
		_dot = new MeshInstance3D
		{
			Name = "Dot", Mesh = disc, MaterialOverride = Material(new Color(1f, 1f, 1f, Alpha)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
			Position = new Vector3(0f, 0f, 0.01f),
		};
		AddChild(_outline);
		AddChild(_dot);
	}

	/// <summary>Applies <see cref="Wanted"/>, <see cref="ViewExtent"/> and <see cref="PieceScale"/>; touches the scene only on change.</summary>
	public void PlaceNow()
	{
		if (_outline is null || _dot is null)
		{
			return;
		}

		bool shown = Wanted && ViewExtent.Y > 0f;
		float unit = ViewExtent.Y / DesignHeight;
		if (shown && (unit != _lastUnit || PieceScale != _lastScale))
		{
			_lastUnit = unit;
			_lastScale = PieceScale;
			float radius = RadiusPixels * unit * PieceScale;
			float outer = (RadiusPixels + OutlinePixels) * unit * PieceScale;
			_dot.Scale = new Vector3(radius, radius, 1f);
			_outline.Scale = new Vector3(outer, outer, 1f);
			++VisualGeneration;
		}

		if (shown != _lastShown)
		{
			_lastShown = shown;
			_outline.Visible = shown;
			_dot.Visible = shown;
			++VisualGeneration;
		}
	}
}
