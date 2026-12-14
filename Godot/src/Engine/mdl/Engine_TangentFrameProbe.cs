using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Vector3 = System.Numerics.Vector3;
using Godot;

namespace Refii.Models;

/// <summary>
/// Measures which way the tangent frame of real meshes runs against their UVs: whether Godot's
/// binormal (`cross(normal, tangent) * sign(tangent.w)`) points along +V or -V, and whether the
/// tangent points along +U or -U. Parallax in the body shader reads the tangent-space view as
/// (T, B, N) and moves the UV by its xy, which is right only when the binormal runs along +V.
/// </summary>
/// <remarks>
/// <see cref="Accumulate"/> is pure arithmetic over arrays, so it is unit-testable. <see cref="Describe"/>
/// is the in-game walker and only reads the arrays the builders recorded on each mesh; it never
/// reads a surface back from the GPU.
/// </remarks>
public static class Engine_TangentFrameProbe
{
	/// <summary>The tally, one count per triangle corner measured.</summary>
	public struct Counts
	{
		public long BinormalAlongPlusV;
		public long BinormalAlongMinusV;
		public long TangentAlongPlusU;
		public long TangentAlongMinusU;

		/// <summary>Corners whose tangent has w &lt; 0.</summary>
		public long Mirrored;

		/// <summary>Corners measured (a vertex shared by several triangles counts once per triangle).</summary>
		public long Corners;

		/// <summary>Corners (or checks) that could not be measured: degenerate UVs, a zero tangent or normal, a dot too small to have a sign.</summary>
		public long Skipped;

		public void Merge(in Counts other)
		{
			BinormalAlongPlusV += other.BinormalAlongPlusV;
			BinormalAlongMinusV += other.BinormalAlongMinusV;
			TangentAlongPlusU += other.TangentAlongPlusU;
			TangentAlongMinusU += other.TangentAlongMinusU;
			Mirrored += other.Mirrored;
			Corners += other.Corners;
			Skipped += other.Skipped;
		}
	}

	private const float DeterminantEpsilon = 1e-12f;
	private const float DotEpsilon = 1e-6f;

	/// <summary>Adds one surface's triangles to <paramref name="c"/>.</summary>
	public static void Accumulate(
		ReadOnlySpan<float> positions, ReadOnlySpan<float> uvs, ReadOnlySpan<float> normals,
		ReadOnlySpan<float> tangents, ReadOnlySpan<int> indices, ref Counts c)
	{
		int vertexCount = positions.Length / 3;
		if (uvs.Length / 2 < vertexCount || normals.Length / 3 < vertexCount || tangents.Length / 4 < vertexCount)
		{
			c.Skipped += indices.Length;
			return;
		}

		// A trailing partial triangle cannot be measured.
		c.Skipped += indices.Length % 3;

		Span<int> corner = stackalloc int[3];
		for (int t = 0; t + 2 < indices.Length; t += 3)
		{
			corner[0] = indices[t];
			corner[1] = indices[t + 1];
			corner[2] = indices[t + 2];
			if ((uint)corner[0] >= (uint)vertexCount || (uint)corner[1] >= (uint)vertexCount ||
				(uint)corner[2] >= (uint)vertexCount)
			{
				c.Skipped += 3;
				continue;
			}

			Vector3 p0 = Position(positions, corner[0]);
			Vector3 e1 = Position(positions, corner[1]) - p0;
			Vector3 e2 = Position(positions, corner[2]) - p0;
			float du1 = uvs[corner[1] * 2] - uvs[corner[0] * 2];
			float dv1 = uvs[corner[1] * 2 + 1] - uvs[corner[0] * 2 + 1];
			float du2 = uvs[corner[2] * 2] - uvs[corner[0] * 2];
			float dv2 = uvs[corner[2] * 2 + 1] - uvs[corner[0] * 2 + 1];
			float det = du1 * dv2 - du2 * dv1;
			if (MathF.Abs(det) <= DeterminantEpsilon || !float.IsFinite(det))
			{
				c.Skipped += 3;
				continue;
			}

			Vector3 dPdu = (e1 * dv2 - e2 * dv1) / det;
			Vector3 dPdv = (e2 * du1 - e1 * du2) / det;
			float lengthU = dPdu.Length();
			float lengthV = dPdv.Length();
			if (!(lengthU > 0f) || !(lengthV > 0f) || !float.IsFinite(lengthU) || !float.IsFinite(lengthV))
			{
				c.Skipped += 3;
				continue;
			}

			for (int k = 0; k < 3; ++k)
			{
				int v = corner[k];
				var tangent = new Vector3(tangents[v * 4], tangents[v * 4 + 1], tangents[v * 4 + 2]);
				var normal = new Vector3(normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]);
				float w = tangents[v * 4 + 3];
				float tangentLength = tangent.Length();
				float normalLength = normal.Length();
				if (!(tangentLength > 0f) || !(normalLength > 0f))
				{
					c.Skipped++;
					continue;
				}

				c.Corners++;
				if (w < 0f)
				{
					c.Mirrored++;
				}

				// Godot: binormal = normalize(cross(normal, tangent) * binormal_sign).
				Vector3 binormal = Vector3.Cross(normal, tangent) * (w < 0f ? -1f : 1f);
				float binormalLength = binormal.Length();
				float alongV = Vector3.Dot(binormal, dPdv);
				if (binormalLength > 0f && MathF.Abs(alongV) > DotEpsilon * binormalLength * lengthV)
				{
					if (alongV > 0f)
					{
						c.BinormalAlongPlusV++;
					}
					else
					{
						c.BinormalAlongMinusV++;
					}
				}
				else
				{
					c.Skipped++;
				}

				float alongU = Vector3.Dot(tangent, dPdu);
				if (MathF.Abs(alongU) > DotEpsilon * tangentLength * lengthU)
				{
					if (alongU > 0f)
					{
						c.TangentAlongPlusU++;
					}
					else
					{
						c.TangentAlongMinusU++;
					}
				}
				else
				{
					c.Skipped++;
				}
			}
		}
	}

	private static Vector3 Position(ReadOnlySpan<float> positions, int vertex) =>
		new(positions[vertex * 3], positions[vertex * 3 + 1], positions[vertex * 3 + 2]);

	private static string Verdict(long plus, long minus, string plusName, string minusName)
	{
		long total = plus + minus;
		if (total == 0)
		{
			return "no data";
		}

		if (plus * 100 >= total * 95)
		{
			return plusName;
		}

		return minus * 100 >= total * 95 ? minusName : "mixed";
	}

	/// <summary>"plus-v", "minus-v", "mixed" or "no data" for the binormal against V.</summary>
	public static string VerdictV(in Counts c) => Verdict(c.BinormalAlongPlusV, c.BinormalAlongMinusV, "plus-v", "minus-v");

	/// <summary>"plus-u", "minus-u", "mixed" or "no data" for the tangent against U.</summary>
	public static string VerdictU(in Counts c) => Verdict(c.TangentAlongPlusU, c.TangentAlongMinusU, "plus-u", "minus-u");

	/// <summary>Both verdicts in one string, such as "v=minus-v u=plus-u".</summary>
	public static string Verdict(in Counts c) => $"v={VerdictV(c)} u={VerdictU(c)}";

	/// <summary>
	/// In game: every ArrayMesh under <paramref name="root"/> (a MeshInstance3D's mesh or a
	/// MultiMeshInstance3D's), once per mesh resource, from the arrays the builders recorded.
	/// </summary>
	/// <remarks>
	/// Skinned meshes are measured in bind pose. A run is only meaningful if `surfacesRead` covers
	/// the props: check `surfacesUnrecorded` (surfaces whose arrays were dropped for memory or never
	/// recorded by the prop streamer) and `surfacesUnusable` before trusting the verdict. `mostMinusV`
	/// and `mostPlusV` list the 20 meshes with the most corners on each side.
	/// `tangentsGeneratedSurfaces`, `tangentsRepairedSurfaces` and `tangentsRepairedVertices` are run
	/// totals from the model loader (<see cref="Engine_MdlMesh"/>), reported even without a root;
	/// `tangentsAffectedSurfaces` names the first 16 surfaces it generated or repaired a frame for.
	/// </remarks>
	public static Dictionary<string, object?> Describe(Node? root)
	{
		var reply = new Dictionary<string, object?>();

		// How many surfaces the model loader gave a frame of its own, or repaired, this run: the
		// meshes walked below already carry those frames, so the walk alone cannot say.
		reply["tangentsGeneratedSurfaces"] = Volatile.Read(ref Engine_MdlMesh.SurfacesWithGeneratedTangents);
		reply["tangentsRepairedSurfaces"] = Volatile.Read(ref Engine_MdlMesh.SurfacesWithRepairedTangents);
		reply["tangentsRepairedVertices"] = Interlocked.Read(ref Engine_MdlMesh.TangentsRepaired);
		reply["tangentsAffectedSurfaces"] = Engine_MdlMesh.TangentSurfaceNames();
		if (root is null)
		{
			return reply;
		}

		var seen = new HashSet<ulong>();
		var perMesh = new List<(string Name, Counts Counts)>();
		var total = new Counts();
		int meshes = 0;
		int surfacesRead = 0;
		int surfacesUnrecorded = 0;
		int surfacesUnusable = 0;

		var stack = new Stack<Node>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Node node = stack.Pop();
			Mesh? mesh = node switch
			{
				MeshInstance3D instance => instance.Mesh,
				MultiMeshInstance3D multi => multi.Multimesh?.Mesh,
				_ => null,
			};

			if (mesh is ArrayMesh array && seen.Add(array.GetInstanceId()))
			{
				meshes++;
				var counts = new Counts();
				for (int s = 0; s < array.GetSurfaceCount(); ++s)
				{
					switch (ReadSurface(array, s, ref counts))
					{
						case SurfaceRead.Read:
							surfacesRead++;
							break;
						case SurfaceRead.Unrecorded:
							surfacesUnrecorded++;
							break;
						default:
							surfacesUnusable++;
							break;
					}
				}

				total.Merge(counts);
				perMesh.Add((NameOf(array), counts));
			}

			foreach (Node child in node.GetChildren())
			{
				stack.Push(child);
			}
		}

		reply["meshes"] = meshes;
		reply["surfacesRead"] = surfacesRead;
		reply["surfacesUnrecorded"] = surfacesUnrecorded;
		reply["surfacesUnusable"] = surfacesUnusable;
		reply["totals"] = CountsOf(total);
		reply["verdict"] = Verdict(total);
		reply["verdictV"] = VerdictV(total);
		reply["verdictU"] = VerdictU(total);
		reply["mostMinusV"] = Worst(perMesh, m => m.BinormalAlongMinusV);
		reply["mostPlusV"] = Worst(perMesh, m => m.BinormalAlongPlusV);
		return reply;
	}

	private static string NameOf(ArrayMesh mesh) =>
		mesh.ResourcePath.Length > 0 ? mesh.ResourcePath
		: mesh.ResourceName.Length > 0 ? mesh.ResourceName
		: "#" + mesh.GetInstanceId();

	/// <summary>The 20 meshes with the most corners on one side, zeros left out.</summary>
	private static List<Dictionary<string, object?>> Worst(
		List<(string Name, Counts Counts)> meshes, Func<Counts, long> side) =>
		meshes
			.Where(m => side(m.Counts) > 0)
			.OrderByDescending(m => side(m.Counts))
			.Take(20)
			.Select(m => new Dictionary<string, object?>
			{
				["mesh"] = m.Name,
				["plusV"] = m.Counts.BinormalAlongPlusV,
				["minusV"] = m.Counts.BinormalAlongMinusV,
			})
			.ToList();

	private enum SurfaceRead
	{
		Read,
		Unrecorded,
		Unusable,
	}

	private static Dictionary<string, object?> CountsOf(in Counts c) => new()
	{
		["binormalAlongPlusV"] = c.BinormalAlongPlusV,
		["binormalAlongMinusV"] = c.BinormalAlongMinusV,
		["tangentAlongPlusU"] = c.TangentAlongPlusU,
		["tangentAlongMinusU"] = c.TangentAlongMinusU,
		["mirrored"] = c.Mirrored,
		["corners"] = c.Corners,
		["skipped"] = c.Skipped,
	};

	/// <summary>One surface from the recorded arrays: unrecorded, unusable (no tangents, UVs or normals, wrong types, not triangles), or read.</summary>
	private static SurfaceRead ReadSurface(ArrayMesh mesh, int surface, ref Counts c)
	{
		try
		{
			if (!Engine_MdlSurfaceArrays.TryGetRecorded(mesh, surface, out Godot.Collections.Array arrays))
			{
				return SurfaceRead.Unrecorded;
			}

			if (arrays.Count <= (int)Mesh.ArrayType.Index ||
				mesh.SurfaceGetPrimitiveType(surface) != Mesh.PrimitiveType.Triangles)
			{
				return SurfaceRead.Unusable;
			}

			if (arrays[(int)Mesh.ArrayType.Vertex].VariantType != Variant.Type.PackedVector3Array ||
				arrays[(int)Mesh.ArrayType.TexUV].VariantType != Variant.Type.PackedVector2Array ||
				arrays[(int)Mesh.ArrayType.Normal].VariantType != Variant.Type.PackedVector3Array ||
				arrays[(int)Mesh.ArrayType.Tangent].VariantType != Variant.Type.PackedFloat32Array)
			{
				return SurfaceRead.Unusable;
			}

			Godot.Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
			Godot.Vector2[] texUv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
			Godot.Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
			float[] tangents = arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
			if (vertices.Length == 0 || texUv.Length < vertices.Length || normals.Length < vertices.Length ||
				tangents.Length < vertices.Length * 4)
			{
				return SurfaceRead.Unusable;
			}

			int[] indices;
			if (arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array)
			{
				indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
			}
			else
			{
				indices = new int[vertices.Length - vertices.Length % 3];
				for (int i = 0; i < indices.Length; ++i)
				{
					indices[i] = i;
				}
			}

			var p = new float[vertices.Length * 3];
			var n = new float[vertices.Length * 3];
			var uv = new float[vertices.Length * 2];
			for (int i = 0; i < vertices.Length; ++i)
			{
				p[i * 3] = vertices[i].X;
				p[i * 3 + 1] = vertices[i].Y;
				p[i * 3 + 2] = vertices[i].Z;
				n[i * 3] = normals[i].X;
				n[i * 3 + 1] = normals[i].Y;
				n[i * 3 + 2] = normals[i].Z;
				uv[i * 2] = texUv[i].X;
				uv[i * 2 + 1] = texUv[i].Y;
			}

			Accumulate(p, uv, n, tangents, indices, ref c);
			return SurfaceRead.Read;
		}
		catch (Exception)
		{
			return SurfaceRead.Unusable;
		}
	}
}
