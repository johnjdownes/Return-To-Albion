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

	/// <summary>The spell cue's ring, at 1080 lines tall: the outer radius round the dot (a targeted cast) and round the hero (an area cast), the ring's width, the outline's extra width.</summary>
	public const float RingOuterPixels = 15f;
	public const float WideRingOuterPixels = 32f;
	public const float RingWidthPixels = 3f;

	/// <summary>The ring on the target: its outer radius and width.</summary>
	public const float TargetOuterPixels = 20f;

	/// <summary>The gap between two charge segments, in degrees, and the alpha of one not yet charged.</summary>
	public const float GapDegrees = 10f;
	public const float FaintAlpha = 0.3f;

	/// <summary>How deep the full charge's pulse dims the bright segments, and its rate in cycles per second.</summary>
	public const float PulseDepth = 0.3f;
	public const float PulseRate = 1.2f;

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

	/// <summary>
	/// The triangles of segments <paramref name="from"/> up to (not including) <paramref name="to"/> of a ring of
	/// <paramref name="count"/> equal arcs (the first centred at the top, clockwise), each narrowed by
	/// <see cref="GapDegrees"/>, between <paramref name="inner"/> and <paramref name="outer"/> radius. Pure.
	/// </summary>
	internal static Vector3[] SegmentVertices(int count, int from, int to, float inner, float outer)
	{
		count = Math.Clamp(count, 1, 64);
		from = Math.Clamp(from, 0, count);
		to = Math.Clamp(to, from, count);
		float span = MathF.Tau / count;
		float gap = count > 1 ? Mathf.DegToRad(GapDegrees) : 0f;
		int steps = StepsFor(count);
		var vertices = new Vector3[(to - from) * steps * 6];
		int at = 0;
		for (int segment = from; segment < to; ++segment)
		{
			float start = (segment * span) - (span * 0.5f) + (gap * 0.5f);
			float width = span - gap;
			for (int i = 0; i < steps; ++i)
			{
				float a = start + (width * i / steps);
				float b = start + (width * (i + 1) / steps);
				// Clockwise from the top: the canvas's +Y is up.
				Vector3 ia = new(inner * MathF.Sin(a), inner * MathF.Cos(a), 0f);
				Vector3 oa = new(outer * MathF.Sin(a), outer * MathF.Cos(a), 0f);
				Vector3 ib = new(inner * MathF.Sin(b), inner * MathF.Cos(b), 0f);
				Vector3 ob = new(outer * MathF.Sin(b), outer * MathF.Cos(b), 0f);
				vertices[at++] = ia;
				vertices[at++] = oa;
				vertices[at++] = ob;
				vertices[at++] = ia;
				vertices[at++] = ob;
				vertices[at++] = ib;
			}
		}

		return vertices;
	}

	/// <summary>The straight pieces one arc is cut into: at least 6, and about 48 to the whole circle, so a lone ring is round.</summary>
	internal static int StepsFor(int count) => Math.Max(6, (int)MathF.Ceiling(48f / Math.Clamp(count, 1, 64)));

	/// <summary>An array mesh of those segments (no surface when there are none).</summary>
	internal static ArrayMesh SegmentMesh(int count, int from, int to, float inner, float outer)
	{
		Vector3[] vertices = SegmentVertices(count, from, to, inner, outer);
		if (vertices.Length == 0)
		{
			return new ArrayMesh();
		}

		var uvs = new Vector2[vertices.Length];
		Array.Fill(uvs, new Vector2(0.5f, 0.5f));
		return Mesh(vertices, uvs);
	}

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

	/// <summary>The spell cue while a spell charges (<see cref="FirstPersonSpellCue.Read"/>); None draws no ring.</summary>
	public FirstPersonSpellCue.Reading Spell { get; set; } = FirstPersonSpellCue.Reading.None;

	/// <summary>Where the release's target is, in the seat's canvas units; null (off screen or behind) hides the ring on it.</summary>
	public Vector2? TargetPoint { get; set; }

	/// <summary>Moves whenever the dot's visibility or size changes (the HUD's redraw gate).</summary>
	public ulong VisualGeneration { get; private set; }

	private MeshInstance3D? _outline;
	private MeshInstance3D? _dot;
	private float _lastUnit = -1f;
	private float _lastScale = -1f;
	private bool _lastShown;
	private MeshInstance3D? _segmentOutline;
	private MeshInstance3D? _segmentBright;
	private MeshInstance3D? _segmentFaint;
	private MeshInstance3D? _targetRing;
	private ShaderMaterial? _brightMaterial;
	private FirstPersonSpellCue.Reading _lastSpell = FirstPersonSpellCue.Reading.None;
	private float _lastSpellUnit = -1f;
	private int _lastPulse = -1;
	private Vector2? _lastTarget;
	private bool _targetShown;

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

		_brightMaterial = Material(new Color(1f, 1f, 1f, Alpha));
		_segmentOutline = new MeshInstance3D
		{
			Name = "SegmentOutline", MaterialOverride = Material(new Color(0f, 0f, 0f, Alpha)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
		};
		_segmentFaint = new MeshInstance3D
		{
			Name = "SegmentFaint", MaterialOverride = Material(new Color(1f, 1f, 1f, FaintAlpha)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, Position = new Vector3(0f, 0f, 0.005f),
		};
		_segmentBright = new MeshInstance3D
		{
			Name = "SegmentBright", MaterialOverride = _brightMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, Position = new Vector3(0f, 0f, 0.01f),
		};
		_targetRing = new MeshInstance3D
		{
			Name = "TargetRing", MaterialOverride = Material(new Color(1f, 1f, 1f, Alpha)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
		};
		AddChild(_segmentOutline);
		AddChild(_segmentFaint);
		AddChild(_segmentBright);
		AddChild(_targetRing);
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

		// An area cue turns the dot into the wide segmented ring; the dot stays for a targeted cast and with no spell.
		FirstPersonSpellCue.Reading spell = shown ? Spell : FirstPersonSpellCue.Reading.None;
		bool dotShown = shown && spell.Kind != FirstPersonSpellCueKind.Area;
		if (dotShown != _lastShown)
		{
			_lastShown = dotShown;
			_outline.Visible = dotShown;
			_dot.Visible = dotShown;
			++VisualGeneration;
		}

		PlaceSpell(spell, unit * PieceScale);
	}

	/// <summary>The spell cue: the segmented charge ring, its pulse while full, and the ring on the target. Touches the scene only on change.</summary>
	private void PlaceSpell(FirstPersonSpellCue.Reading spell, float unit)
	{
		if (_segmentOutline is null || _segmentBright is null || _segmentFaint is null || _targetRing is null || _brightMaterial is null)
		{
			return;
		}

		bool charging = spell.Kind != FirstPersonSpellCueKind.None;
		if (spell.Kind != _lastSpell.Kind || spell.Level != _lastSpell.Level || spell.Segments != _lastSpell.Segments || unit != _lastSpellUnit)
		{
			_lastSpell = spell with { Target = 0u };
			_lastSpellUnit = unit;
			if (charging)
			{
				float outer = (spell.Kind == FirstPersonSpellCueKind.Area ? WideRingOuterPixels : RingOuterPixels) * unit;
				float inner = outer - (RingWidthPixels * unit);
				float edge = OutlinePixels * unit;
				_segmentBright.Mesh = SegmentMesh(spell.Segments, 0, spell.Level, inner, outer);
				_segmentFaint.Mesh = SegmentMesh(spell.Segments, spell.Level, spell.Segments, inner, outer);
				_segmentOutline.Mesh = SegmentMesh(spell.Segments, 0, spell.Segments, Math.Max(inner - edge, 0f), outer + edge);
			}

			_segmentOutline.Visible = charging;
			_segmentBright.Visible = charging;
			_segmentFaint.Visible = charging;
			++VisualGeneration;
		}

		// The full charge pulses: a brightness change on the bright segments, four brightness steps, so the HUD redraws a few times a second.
		int pulse = 0;
		if (charging && spell.Full)
		{
			float wave = 0.5f + (0.5f * MathF.Sin((float)(Time.GetTicksMsec() / 1000.0 * PulseRate * MathF.Tau)));
			pulse = 1 + (int)MathF.Round(wave * 3f);
		}

		if (pulse != _lastPulse)
		{
			_lastPulse = pulse;
			float dim = pulse == 0 ? 0f : PulseDepth * (1f - ((pulse - 1) / 3f));
			_brightMaterial.SetShaderParameter(ParamTint, new Color(1f, 1f, 1f, Alpha * (1f - dim)));
			++VisualGeneration;
		}

		// The ring on the target (a targeted cast whose target is on this view); the dot stays either way. The mesh is
		// built once per size; a moving target only moves the node.
		Vector2? point = spell.Kind == FirstPersonSpellCueKind.Target ? TargetPoint : null;
		bool ringShown = point is not null;
		if (ringShown)
		{
			if (unit != _targetUnit)
			{
				_targetUnit = unit;
				float outer = TargetOuterPixels * unit;
				_targetRing.Mesh = SegmentMesh(1, 0, 1, outer - (RingWidthPixels * unit), outer);
				++VisualGeneration;
			}

			if (point != _lastTarget)
			{
				_lastTarget = point;
				_targetRing.Position = new Vector3(point!.Value.X, point.Value.Y, 0.02f);
				++VisualGeneration;
			}
		}

		if (ringShown != _targetShown)
		{
			_targetShown = ringShown;
			_targetRing.Visible = ringShown;
			++VisualGeneration;
		}
	}

	private float _targetUnit = -1f;
}
