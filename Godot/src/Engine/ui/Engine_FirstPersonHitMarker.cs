using System;
using Godot;
using Refii.Camera;

namespace Refii.Ui;

/// <summary>
/// THE FIRST-PERSON HIT-DIRECTION ARCS: when something hits the player while they are in first person, a
/// short red-orange arc appears on a ring round the view's centre, towards where the hit came from
/// (0 at the top, clockwise to the right), and fades out over <see cref="Engine_HitMarks.LifeSeconds"/>.
/// Up to <see cref="Engine_HitMarks.MaxMarks"/> at once. One per player view, seated like the reticule and
/// addressable as a HUD widget (<see cref="Engine_HudWidgets.FirstPersonHitMarker"/>). The arcs follow the
/// view: each keeps pointing at the place its attacker stood as the camera turns.
/// </summary>
public sealed partial class Engine_FirstPersonHitMarker : Node3D
{
	/// <summary>The setting that turns the arcs on (default on).</summary>
	public const string Key = "first_person_hit_marker";

	/// <summary>
	/// Whether the core wants <c>hit_landed</c> (set each frame by the HUD: the setting is on and a local view is in
	/// first person). The event host adds the kind to the mask while it holds, script or none; false costs nothing.
	/// </summary>
	public static volatile bool Listening;

	/// <summary>The arc's angular width.</summary>
	public const float WidthDegrees = 50f;

	/// <summary>The arc's thickness at 1080 lines tall, in pixels.</summary>
	public const float ThicknessPixels = 6f;

	/// <summary>The ring's radius as a fraction of the view's shorter side.</summary>
	public const float RingFraction = 0.28f;

	private const float DesignHeight = 1080f;
	private const int ArcSegments = 10;

	private static readonly StringName ParamTint = "tint";
	private static readonly Color Tint = new(1f, 0.32f, 0.1f, 1f);

	/// <summary>The marks of this view.</summary>
	public Engine_HitMarks Marks { get; } = new();

	/// <summary>The view's visible canvas, in the seat's own units.</summary>
	public Vector2 ViewExtent { get; set; }

	/// <summary>A mod's size for this widget; 1 is as designed.</summary>
	public float PieceScale { get; set; } = 1f;

	/// <summary>Whether the arcs may show this frame (the dot's HUD conditions, and the setting).</summary>
	public bool Wanted { get; set; }

	/// <summary>The view's camera, for the bearing; null draws nothing.</summary>
	public Camera3D? ViewCamera { get; set; }

	/// <summary>Moves whenever an arc appears, moves, fades or goes (the HUD's redraw gate).</summary>
	public ulong VisualGeneration { get; private set; }

	private readonly MeshInstance3D[] _arcs = new MeshInstance3D[Engine_HitMarks.MaxMarks];
	private readonly ShaderMaterial[] _materials = new ShaderMaterial[Engine_HitMarks.MaxMarks];
	private readonly float[] _lastAlpha = new float[Engine_HitMarks.MaxMarks];
	private readonly float[] _lastAngle = new float[Engine_HitMarks.MaxMarks];
	private readonly bool[] _shown = new bool[Engine_HitMarks.MaxMarks];
	private int _shownCount;
	private float _builtRadius = -1f;
	private float _builtThickness = -1f;
	private ulong _lastPlacedFrame = ulong.MaxValue;

	public override void _Ready()
	{
		for (int i = 0; i < _arcs.Length; ++i)
		{
			_materials[i] = Engine_FirstPersonCrosshair.Material(new Color(Tint, 0f));
			_arcs[i] = new MeshInstance3D
			{
				Name = $"Arc{i}", MaterialOverride = _materials[i],
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
			};
			AddChild(_arcs[i]);
		}
	}

	/// <summary>A hit on this view's player from <paramref name="attacker"/> standing at <paramref name="where"/> (Godot world).</summary>
	public void Hit(uint attacker, Vector3 where) => Marks.Add(attacker, where);

	/// <summary>
	/// An arc of <paramref name="radius"/> and <paramref name="thickness"/>, <see cref="WidthDegrees"/> wide, centred
	/// on the top of the ring (+Y).
	/// </summary>
	internal static ArrayMesh ArcMesh(float radius, float thickness)
	{
		float inner = Math.Max(radius - (thickness * 0.5f), 0f);
		float outer = radius + (thickness * 0.5f);
		float half = Mathf.DegToRad(WidthDegrees * 0.5f);
		var vertices = new Vector3[ArcSegments * 6];
		for (int i = 0; i < ArcSegments; ++i)
		{
			float a = -half + (2f * half * i / ArcSegments);
			float b = -half + (2f * half * (i + 1) / ArcSegments);
			Vector3 ia = new(inner * MathF.Sin(a), inner * MathF.Cos(a), 0f);
			Vector3 oa = new(outer * MathF.Sin(a), outer * MathF.Cos(a), 0f);
			Vector3 ib = new(inner * MathF.Sin(b), inner * MathF.Cos(b), 0f);
			Vector3 ob = new(outer * MathF.Sin(b), outer * MathF.Cos(b), 0f);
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
		return Engine_FirstPersonCrosshair.Mesh(vertices, uvs);
	}

	/// <summary>Ages the marks and places the arcs; once per process frame, touching the scene only on change.</summary>
	public void PlaceNow(double delta)
	{
		ulong frame = Godot.Engine.GetProcessFrames();
		if (_lastPlacedFrame == frame)
		{
			return;
		}

		_lastPlacedFrame = frame;
		Marks.Advance((float)delta);
		if (!Wanted)
		{
			Marks.Clear();
		}

		// Nothing live and nothing drawn: nothing to do.
		if (Marks.Count == 0 && _shownCount == 0)
		{
			return;
		}

		float side = Math.Min(ViewExtent.X, ViewExtent.Y);
		bool drawable = Wanted && ViewCamera is { } camera && GodotObject.IsInstanceValid(camera) && side > 0f;
		float radius = RingFraction * side * PieceScale;
		float thickness = ThicknessPixels * (ViewExtent.Y / DesignHeight) * PieceScale;
		if (drawable && (radius != _builtRadius || thickness != _builtThickness))
		{
			_builtRadius = radius;
			_builtThickness = thickness;
			ArrayMesh mesh = ArcMesh(radius, thickness);
			foreach (MeshInstance3D arc in _arcs)
			{
				arc.Mesh = mesh;
			}

			++VisualGeneration;
		}

		for (int i = 0; i < _arcs.Length; ++i)
		{
			float alpha = 0f;
			float angle = 0f;
			if (drawable && i < Marks.Count)
			{
				Transform3D pose = ViewCamera!.GlobalTransform;
				if (Engine_HitDirection.Angle(-pose.Basis.Z, pose.Origin, Marks.WhereAt(i)) is { } bearing)
				{
					alpha = Marks.AlphaAt(i);
					angle = bearing;
				}
			}

			bool shown = alpha > 0.004f;
			if (_shown[i] != shown)
			{
				_shown[i] = shown;
				_shownCount += shown ? 1 : -1;
				_arcs[i].Visible = shown;
				++VisualGeneration;
			}

			if (!shown)
			{
				continue;
			}

			if (MathF.Abs(angle - _lastAngle[i]) > 1e-4f)
			{
				_lastAngle[i] = angle;
				// Clockwise from the top: the canvas's +Y is up, so a positive bearing turns about -Z.
				_arcs[i].Rotation = new Vector3(0f, 0f, -angle);
				++VisualGeneration;
			}

			if (MathF.Abs(alpha - _lastAlpha[i]) > 1e-3f)
			{
				_lastAlpha[i] = alpha;
				_materials[i].SetShaderParameter(ParamTint, new Color(Tint, alpha));
				++VisualGeneration;
			}
		}
	}
}
