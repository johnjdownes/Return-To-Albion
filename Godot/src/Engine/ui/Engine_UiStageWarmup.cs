using System.Collections.Generic;
using Godot;

namespace Refii.Ui;

/// <summary>
/// THE ITEM PREVIEWS' PIPELINES, BUILT UNDER A LOADING SCREEN. The GUI stage
/// (<see cref="Engine_UiFigureStage"/>) draws in a world of its own, with its own MSAA and lit Godot
/// materials, so none of the level's warm-up (<c>Engine_PipelineWarmup</c>) reaches it: the first item
/// of each kind shown in a menu compiled its pipelines on the render thread and froze the menu for
/// seconds. Once a session, while a load holds the screen, every stage material
/// (<see cref="Engine_UiStageMaterial.Build"/>) is drawn on every vertex format a model produces, on a
/// real stage at a small size (pipelines depend on the shader, the vertex format, the samples and the
/// buffer formats, not on the size).
/// </summary>
public static class Engine_UiStageWarmup
{
	/// <summary>Instances added a frame.</summary>
	private const int PerFrame = 48;

	/// <summary>Frames the stage draws after the last instance is added.</summary>
	private const int DrawnFrames = 3;

	private const int ViewSize = 64;

	/// <summary>
	/// The warm materials, kept for the session: Godot frees a material's shader, and the pipelines built
	/// for it, when the last material with those features goes.
	/// </summary>
	private static readonly List<StandardMaterial3D> Materials = new();

	private static readonly List<ArrayMesh> Meshes = new();

	private static Engine_UiFigureStage? _stage;

	/// <summary>The one-bone rig every skinned quad is bound to: without one the unskinned pipeline is what draws.</summary>
	private static Skeleton3D? _skeleton;
	private static Skin? _skin;
	private static int _next;
	private static int _drawn;
	private static ulong _startedAt;
	private static bool _done;

	/// <summary>One vertex format a model's surface can have.</summary>
	internal readonly record struct Format(bool Tangents, bool Colour, bool Uv2, bool Skinned, bool TiledUv);

	/// <summary>
	/// The formats the model builder (<c>Engine_MdlMesh</c>) produces for what a stage shows: position,
	/// normal and UV always; a tangent frame, a self-occlusion colour or a lightmap UV; bones and weights
	/// for a skinned body (never with a lightmap UV); and a tiled UV, which keeps a surface uncompressed.
	/// </summary>
	internal static IReadOnlyList<Format> Formats() => new[]
	{
		new Format(false, false, false, false, false),
		new Format(true, false, false, false, false),
		new Format(false, true, false, false, false),
		new Format(true, true, false, false, false),
		new Format(false, false, true, false, false),
		new Format(true, false, true, false, false),
		new Format(true, false, false, false, true),
		new Format(false, false, false, true, false),
		new Format(true, false, false, true, false),
		new Format(true, true, false, true, false),
	};

	/// <summary>
	/// One frame of the warm-up, in <paramref name="host"/>'s tree: true while it still has work. Call while a
	/// load holds the screen; <see cref="End"/> when the hold ends.
	/// </summary>
	public static bool Pump(Node host)
	{
		if (_done)
		{
			return false;
		}

		// A warm-up is a nicety: whatever it throws, the load goes on.
		try
		{
			return Step(host);
		}
		catch (System.Exception e)
		{
			GD.PushWarning($"[ui-stage] warm-up failed: {e.Message}");
			_done = true;
			Release();
			Materials.Clear();
			return false;
		}
	}

	private static bool Step(Node host)
	{
		if (_stage is null || !GodotObject.IsInstanceValid(_stage))
		{
			Start(host);
			return true;
		}

		SubViewport view = _stage.View;
		int total = Materials.Count * Meshes.Count;
		if (_next < total)
		{
			int columns = Mathf.CeilToInt(Mathf.Sqrt(total));
			IReadOnlyList<Format> formats = Formats();
			for (int i = 0; i < PerFrame && _next < total; ++i, ++_next)
			{
				// A tiny quad in a grid two metres in front of the camera, all of it in view.
				var at = new Vector3(
					((_next % columns) / (float)columns) - 0.5f, ((_next / columns) / (float)columns) - 0.5f, -2f);
				var quad = new MeshInstance3D
				{
					Mesh = Meshes[_next % Meshes.Count],
					MaterialOverride = Materials[_next / Meshes.Count],
					Position = at,
				};
				view.AddChild(quad);
				if (formats[_next % Meshes.Count].Skinned)
				{
					quad.Skin = _skin;
					quad.Skeleton = quad.GetPathTo(_skeleton!);
				}
			}

			return true;
		}

		if (++_drawn < DrawnFrames)
		{
			return true;
		}

		GD.Print($"[ui-stage] warmed {total} pipeline combination(s) in {Time.GetTicksMsec() - _startedAt} ms");
		_done = true;
		Release();
		return false;
	}

	/// <summary>Takes an unfinished warm-up down (the hold ended or the level went); the next hold starts it again.</summary>
	public static void End()
	{
		if (!_done)
		{
			Release();
			Materials.Clear();
		}
	}

	private static void Release()
	{
		if (_stage is not null && GodotObject.IsInstanceValid(_stage))
		{
			_stage.QueueFree();
		}

		_stage = null;
		_skeleton = null;
		_skin = null;
		Meshes.Clear();
		_next = 0;
		_drawn = 0;
	}

	private static void Start(Node host)
	{
		Release();
		Materials.Clear();
		_startedAt = Time.GetTicksMsec();
		ImageTexture white = Texel(Colors.White);
		ImageTexture flat = Texel(new Color(0.5f, 0.5f, 1f));
		foreach (Engine_UiStageMaterial.StageFeatures features in Engine_UiStageMaterial.AllFeatures())
		{
			Materials.Add(Engine_UiStageMaterial.Build(features, white, flat, white));
		}

		foreach (Format format in Formats())
		{
			Meshes.Add(Quad(format));
		}

		// Never shown: a stage's quad appears in the page only while a figure stands. Under the window's root, not
		// under the level: the level's own warm-up walks its subtree, and would take these quads as the world's.
		_stage = new Engine_UiFigureStage { Name = "StageWarmup" };
		host.GetTree().Root.AddChild(_stage);
		_stage.View.Size = new Vector2I(ViewSize, ViewSize);
		_stage.View.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
		_skeleton = new Skeleton3D();
		_skeleton.AddBone("warmup");
		_stage.View.AddChild(_skeleton);
		_skin = new Skin();
		_skin.AddBind(0, Transform3D.Identity);
	}

	private static ImageTexture Texel(Color colour)
	{
		Image image = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
		image.Fill(colour);
		return ImageTexture.CreateFromImage(image);
	}

	/// <summary>A tiny quad in <paramref name="format"/>, added as the model builder adds its surfaces.</summary>
	private static ArrayMesh Quad(Format format)
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		float tile = format.TiledUv ? 16f : 1f;
		var uvs = new[] { new Vector2(0, 0), new Vector2(tile, 0), new Vector2(tile, tile), new Vector2(0, tile) };
		const float Half = 0.005f;
		arrays[(int)Mesh.ArrayType.Vertex] = new[]
		{
			new Vector3(-Half, -Half, 0), new Vector3(Half, -Half, 0), new Vector3(Half, Half, 0), new Vector3(-Half, Half, 0),
		};
		arrays[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Back, Vector3.Back, Vector3.Back, Vector3.Back };
		arrays[(int)Mesh.ArrayType.TexUV] = uvs;
		arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 2, 1, 0, 3, 2 };
		if (format.Tangents)
		{
			arrays[(int)Mesh.ArrayType.Tangent] = new float[]
			{
				1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1,
			};
		}

		if (format.Colour)
		{
			arrays[(int)Mesh.ArrayType.Color] = new[] { Colors.White, Colors.White, Colors.White, Colors.White };
		}

		if (format.Uv2)
		{
			arrays[(int)Mesh.ArrayType.TexUV2] = uvs;
		}

		if (format.Skinned)
		{
			arrays[(int)Mesh.ArrayType.Bones] = new int[16];
			arrays[(int)Mesh.ArrayType.Weights] = new float[]
			{
				1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0,
			};
		}

		var mesh = new ArrayMesh();
		Refii.Models.Engine_MdlSurfaceArrays.Add(mesh, Mesh.PrimitiveType.Triangles, arrays, null);
		return mesh;
	}
}
