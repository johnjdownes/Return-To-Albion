namespace Refii.Tests.Core;

using System;
using GdUnit4;
using Godot;
using Refii.Models;
using static GdUnit4.Assertions;
using Counts = Refii.Models.Engine_TangentFrameProbe.Counts;

/// <summary>
/// The generated and repaired tangent frames: pure arithmetic over synthetic meshes, and the mesh
/// builder's choice between a shipped frame, a generated one and none.
/// </summary>
[TestSuite]
public class MdlTangentsTests
{
	// A quad in the XZ plane, normal +Y, U along +X and V along +Z.
	private static readonly float[] QuadPositions = { 0, 0, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1 };
	private static readonly float[] QuadNormals = { 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0 };
	private static readonly float[] QuadUvs = { 0, 0, 1, 0, 1, 1, 0, 1 };
	private static readonly int[] QuadIndices = { 0, 1, 2, 0, 2, 3 };

	private static System.Numerics.Vector3 TangentOf(float[] t, int v) => new(t[v * 4], t[v * 4 + 1], t[v * 4 + 2]);

	private static System.Numerics.Vector3 NormalOf(float[] n, int v) => new(n[v * 3], n[v * 3 + 1], n[v * 3 + 2]);

	private static void AssertFrame(float[] tangents, float[] normals, int vertexCount)
	{
		for (int v = 0; v < vertexCount; v++)
		{
			System.Numerics.Vector3 t = TangentOf(tangents, v);
			AssertThat(float.IsFinite(t.X) && float.IsFinite(t.Y) && float.IsFinite(t.Z) && float.IsFinite(tangents[v * 4 + 3])).IsTrue();
			AssertThat(MathF.Abs(t.Length() - 1f) < 1e-4f).OverrideFailureMessage($"vertex {v} not unit: {t.Length()}").IsTrue();
			AssertThat(MathF.Abs(System.Numerics.Vector3.Dot(t, NormalOf(normals, v))) < 1e-4f)
				.OverrideFailureMessage($"vertex {v} not perpendicular").IsTrue();
			AssertThat(MathF.Abs(tangents[v * 4 + 3])).IsEqual(1f);
		}
	}

	[TestCase]
	public void AFlatQuadGetsATangentAlongPlusUAndABinormalAlongPlusV()
	{
		float[] t = Engine_MdlTangents.Generate(QuadPositions, QuadNormals, QuadUvs, QuadIndices, 4);
		AssertThat(t.Length).IsEqual(16);
		AssertFrame(t, QuadNormals, 4);
		for (int v = 0; v < 4; v++)
		{
			AssertThat(MathF.Abs(TangentOf(t, v).X - 1f) < 1e-5f).IsTrue();
		}

		// Godot's binormal is cross(normal, tangent) * w; the probe must find it along +V.
		var c = new Counts();
		Engine_TangentFrameProbe.Accumulate(QuadPositions, QuadUvs, QuadNormals, t, QuadIndices, ref c);
		AssertThat(c.BinormalAlongPlusV).IsEqual(6L);
		AssertThat(c.BinormalAlongMinusV).IsEqual(0L);
		AssertThat(c.TangentAlongPlusU).IsEqual(6L);
		AssertThat(t[3]).IsEqual(-1f);
	}

	[TestCase]
	public void AMirroredUvHalfFlipsTheHandedness()
	{
		// Two quads side by side; the second has its U running the other way.
		float[] positions = { 0, 0, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1, 2, 0, 0, 3, 0, 0, 3, 0, 1, 2, 0, 1 };
		float[] normals = new float[24];
		for (int v = 0; v < 8; v++)
		{
			normals[v * 3 + 1] = 1f;
		}

		float[] uvs = { 0, 0, 1, 0, 1, 1, 0, 1, 1, 0, 0, 0, 0, 1, 1, 1 };
		int[] indices = { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
		float[] t = Engine_MdlTangents.Generate(positions, normals, uvs, indices, 8);
		AssertFrame(t, normals, 8);
		AssertThat(t[3]).IsEqual(-1f);
		AssertThat(t[4 * 4 + 3]).IsEqual(1f);

		// Along the mirrored half the tangent still follows +U, which now runs along -X.
		AssertThat(t[4 * 4] < -0.99f).IsTrue();
		var c = new Counts();
		Engine_TangentFrameProbe.Accumulate(positions, uvs, normals, t, indices, ref c);
		AssertThat(c.BinormalAlongMinusV).IsEqual(0L);
		AssertThat(c.TangentAlongMinusU).IsEqual(0L);
	}

	[TestCase]
	public void ACylinderSideFollowsUAroundIt()
	{
		const int segments = 16;
		int vertexCount = (segments + 1) * 2;
		var positions = new float[vertexCount * 3];
		var normals = new float[vertexCount * 3];
		var uvs = new float[vertexCount * 2];
		for (int i = 0; i <= segments; i++)
		{
			float u = i / (float)segments;
			float angle = u * MathF.Tau;
			for (int row = 0; row < 2; row++)
			{
				int v = i * 2 + row;
				positions[v * 3] = MathF.Cos(angle);
				positions[v * 3 + 1] = row;
				positions[v * 3 + 2] = MathF.Sin(angle);
				normals[v * 3] = MathF.Cos(angle);
				normals[v * 3 + 2] = MathF.Sin(angle);
				uvs[v * 2] = u;
				uvs[v * 2 + 1] = row;
			}
		}

		var indices = new int[segments * 6];
		for (int i = 0; i < segments; i++)
		{
			int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
			int at = i * 6;
			indices[at] = a; indices[at + 1] = c; indices[at + 2] = b;
			indices[at + 3] = b; indices[at + 4] = c; indices[at + 5] = d;
		}

		float[] t = Engine_MdlTangents.Generate(positions, normals, uvs, indices, vertexCount);
		AssertFrame(t, normals, vertexCount);

		// U grows with the angle, so the tangent is d/dangle of (cos, sin) = (-sin, cos).
		for (int i = 0; i <= segments; i++)
		{
			float angle = i / (float)segments * MathF.Tau;
			var expected = new System.Numerics.Vector3(-MathF.Sin(angle), 0f, MathF.Cos(angle));
			for (int row = 0; row < 2; row++)
			{
				AssertThat(System.Numerics.Vector3.Dot(TangentOf(t, i * 2 + row), expected) > 0.99f)
					.OverrideFailureMessage($"segment {i} row {row}").IsTrue();
			}
		}

		var counts = new Counts();
		Engine_TangentFrameProbe.Accumulate(positions, uvs, normals, t, indices, ref counts);
		AssertThat(counts.BinormalAlongMinusV).IsEqual(0L);
		AssertThat(counts.BinormalAlongPlusV > 0L).IsTrue();
	}

	[TestCase]
	public void DegenerateTrianglesGiveFiniteFramesAndAPerpendicularFallback()
	{
		// Vertex 0..2: a triangle with no area. 3..5: area but every UV the same. 6: not in a triangle.
		float[] positions = { 0, 0, 0, 1, 0, 0, 2, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 5, 5, 5 };
		float[] normals = { 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 1 };
		float[] uvs = { 0, 0, 1, 0, 2, 0, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0, 0 };
		int[] indices = { 0, 1, 2, 3, 4, 5 };
		float[] t = Engine_MdlTangents.Generate(positions, normals, uvs, indices, 7);
		AssertFrame(t, normals, 7);
	}

	[TestCase]
	public void NonFiniteInputNeverProducesNaN()
	{
		float[] positions = { 0, 0, 0, float.NaN, 0, 0, 0, 0, 1, 0, 0, float.PositiveInfinity };
		float[] normals = { 0, 1, 0, float.NaN, 1, 0, 0, 0, 0, 0, 1, 0 };
		float[] uvs = { 0, 0, 1, 0, float.NaN, 1, 0, 1 };
		int[] indices = { 0, 1, 2, 0, 2, 3, 0, 1, 99 };
		float[] t = Engine_MdlTangents.Generate(positions, normals, uvs, indices, 4);
		for (int i = 0; i < t.Length; i++)
		{
			AssertThat(float.IsFinite(t[i])).OverrideFailureMessage($"float {i}").IsTrue();
		}
	}

	[TestCase]
	public void RepairFixesExactlyTheBrokenVerticesAndNothingElse()
	{
		// A longer fan so there are enough vertices to break three of and leave the rest.
		const int count = 8;
		var positions = new float[count * 3];
		var normals = new float[count * 3];
		var uvs = new float[count * 2];
		var tangents = new float[count * 4];
		for (int v = 0; v < count; v++)
		{
			positions[v * 3] = v;
			positions[v * 3 + 2] = v % 2;
			normals[v * 3 + 1] = 1f;
			uvs[v * 2] = v * 0.25f;
			uvs[v * 2 + 1] = v % 2;

			// Valid but unlike the generated frame, so an untouched one is told apart bit for bit.
			tangents[v * 4] = 0.6f;
			tangents[v * 4 + 2] = 0.8f;
			tangents[v * 4 + 3] = v % 3 == 0 ? -1f : 1f;
		}

		var indices = new int[(count - 2) * 3];
		for (int i = 0; i < count - 2; i++)
		{
			indices[i * 3] = i;
			indices[i * 3 + 1] = i + 1;
			indices[i * 3 + 2] = i + 2;
		}

		tangents[1 * 4] = float.NaN;
		tangents[3 * 4] = 0f;
		tangents[3 * 4 + 1] = 0f;
		tangents[3 * 4 + 2] = 0f;
		tangents[6 * 4] = 0f;
		tangents[6 * 4 + 1] = 1f;
		tangents[6 * 4 + 2] = 0f;

		var before = (float[])tangents.Clone();
		AssertThat(Engine_MdlTangents.CountBroken(tangents, normals, count)).IsEqual(3);
		AssertThat(Engine_MdlTangents.Repair(tangents, normals, positions, uvs, indices, count, 3)).IsEqual(3);

		for (int v = 0; v < count; v++)
		{
			bool broken = v is 1 or 3 or 6;
			bool identical = true;
			for (int k = 0; k < 4; k++)
			{
				identical &= BitConverter.SingleToUInt32Bits(tangents[v * 4 + k]) == BitConverter.SingleToUInt32Bits(before[v * 4 + k]);
			}

			AssertThat(identical).OverrideFailureMessage($"vertex {v}").IsEqual(!broken);
		}

		AssertThat(Engine_MdlTangents.CountBroken(tangents, normals, count)).IsEqual(0);
	}

	[TestCase]
	public void RepairLeavesAValidArrayAlone()
	{
		float[] tangents = Engine_MdlTangents.Generate(QuadPositions, QuadNormals, QuadUvs, QuadIndices, 4);
		var before = (float[])tangents.Clone();
		AssertThat(Engine_MdlTangents.Repair(tangents, QuadNormals, QuadPositions, QuadUvs, QuadIndices, 4, Engine_MdlTangents.CountBroken(tangents, QuadNormals, 4))).IsEqual(0);
		AssertThat(tangents).IsEqual(before);
	}

	private static MdlGeometry Quad(float[] tangents, string normalMap)
	{
		var geo = new MdlGeometry
		{
			Name = "quad",
			Positions = (float[])QuadPositions.Clone(),
			Normals = (float[])QuadNormals.Clone(),
			Uvs = (float[])QuadUvs.Clone(),
			Tangents = tangents,
			Indices = new uint[] { 0, 1, 2, 0, 2, 3 },
			Material = new MdlMaterial { Normal = normalMap },
		};
		return geo;
	}

	private static (bool Basis, Variant Tangent) Apply(MdlGeometry geo, bool classic)
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		Godot.Vector3[] vertices = new Godot.Vector3[4];
		Godot.Vector3[] normals = new Godot.Vector3[4];
		Godot.Vector2[] uvs = new Godot.Vector2[4];
		for (int v = 0; v < 4; v++)
		{
			vertices[v] = new Godot.Vector3(geo.Positions[v * 3], geo.Positions[v * 3 + 1], geo.Positions[v * 3 + 2]);
			normals[v] = new Godot.Vector3(geo.Normals[v * 3], geo.Normals[v * 3 + 1], geo.Normals[v * 3 + 2]);
			uvs[v] = new Godot.Vector2(geo.Uvs[v * 2], geo.Uvs[v * 2 + 1]);
		}

		int[] indices = { 0, 1, 2, 0, 2, 3 };
		bool basis = Engine_MdlMesh.ApplyTangents(geo, 4, vertices, normals, uvs, indices, arrays, classic);
		return (basis, arrays[(int)Mesh.ArrayType.Tangent]);
	}

	[TestCase, RequireGodotRuntime]
	public void AZeroTangentSurfaceWithANormalMapGetsAFrameInTheModernLook()
	{
		int before = Engine_MdlMesh.SurfacesWithGeneratedTangents;
		(bool basis, Variant tangent) = Apply(Quad(new float[16], "n.tex"), classic: false);
		AssertThat(basis).IsTrue();
		AssertThat(tangent.VariantType).IsEqual(Variant.Type.PackedFloat32Array);
		float[] t = tangent.AsFloat32Array();
		AssertThat(t.Length).IsEqual(16);
		AssertFrame(t, QuadNormals, 4);
		AssertThat(Engine_MdlMesh.SurfacesWithGeneratedTangents).IsEqual(before + 1);
	}

	[TestCase, RequireGodotRuntime]
	public void AnAbsentTangentArrayWithANormalMapGetsAFrameToo()
	{
		(bool basis, Variant tangent) = Apply(Quad(Array.Empty<float>(), "n.tex"), classic: false);
		AssertThat(basis).IsTrue();
		AssertThat(tangent.AsFloat32Array().Length).IsEqual(16);
	}

	[TestCase, RequireGodotRuntime]
	public void TheClassicLookAndASurfaceWithoutANormalMapStayAsTheyWere()
	{
		int generated = Engine_MdlMesh.SurfacesWithGeneratedTangents;
		(bool classicBasis, Variant classicTangent) = Apply(Quad(new float[16], "n.tex"), classic: true);
		AssertThat(classicBasis).IsFalse();
		AssertThat(classicTangent.VariantType).IsEqual(Variant.Type.Nil);

		(bool plainBasis, Variant plainTangent) = Apply(Quad(new float[16], string.Empty), classic: false);
		AssertThat(plainBasis).IsFalse();
		AssertThat(plainTangent.VariantType).IsEqual(Variant.Type.Nil);
		AssertThat(Engine_MdlMesh.SurfacesWithGeneratedTangents).IsEqual(generated);

		// A shipped frame passes through untouched, in either look.
		float[] shipped = { 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, -1 };
		foreach (bool classic in new[] { true, false })
		{
			(bool basis, Variant tangent) = Apply(Quad((float[])shipped.Clone(), "n.tex"), classic);
			AssertThat(basis).IsTrue();
			AssertThat(tangent.AsFloat32Array()).IsEqual(shipped);
		}
	}

	[TestCase, RequireGodotRuntime]
	public void ABrokenVertexOfAShippedFrameIsRepairedAndTheRestKept()
	{
		float[] shipped = { 1, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 1, 1, 0, 0, -1 };
		long before = Engine_MdlMesh.TangentsRepaired;
		int surfacesBefore = Engine_MdlMesh.SurfacesWithRepairedTangents;
		(bool basis, Variant tangent) = Apply(Quad((float[])shipped.Clone(), "n.tex"), classic: false);
		AssertThat(Engine_MdlMesh.SurfacesWithRepairedTangents).IsEqual(surfacesBefore + 1);
		AssertThat(basis).IsTrue();
		float[] t = tangent.AsFloat32Array();
		AssertThat(Engine_MdlMesh.TangentsRepaired).IsEqual(before + 2);
		for (int v = 0; v < 4; v++)
		{
			bool broken = v is 1 or 2;
			for (int k = 0; k < 4; k++)
			{
				if (!broken)
				{
					AssertThat(t[v * 4 + k]).IsEqual(shipped[v * 4 + k]);
				}
			}
		}

		AssertFrame(new[] { t[4], t[5], t[6], t[7] }, new float[] { 0, 1, 0 }, 1);
	}

	[TestCase]
	public void TheProbeReplyCarriesTheLoaderCounters()
	{
		var reply = Engine_TangentFrameProbe.Describe(null);
		AssertThat(reply.ContainsKey("tangentsGeneratedSurfaces")).IsTrue();
		AssertThat(reply.ContainsKey("tangentsRepairedSurfaces")).IsTrue();
		AssertThat(reply.ContainsKey("tangentsRepairedVertices")).IsTrue();
		AssertThat((int)reply["tangentsGeneratedSurfaces"]!).IsEqual(Engine_MdlMesh.SurfacesWithGeneratedTangents);
		AssertThat((long)reply["tangentsRepairedVertices"]!).IsEqual(Engine_MdlMesh.TangentsRepaired);
	}

	[TestCase]
	public void AVertexOnlyACoarserLevelReachesGetsAUvConsistentFrame()
	{
		// Vertices 4 and 5 sit beside the quad and are in no LOD 0 triangle; one level reaches them.
		float[] positions = { 0, 0, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0, 1 };
		float[] normals = new float[18];
		for (int v = 0; v < 6; v++)
		{
			normals[v * 3 + 1] = 1f;
		}

		float[] uvs = { 0, 0, 1, 0, 1, 1, 0, 1, 2, 0, 2, 1 };
		uint[][] levels = { new uint[] { 1, 4, 2, 2, 4, 5 } };
		float[] t = Engine_MdlTangents.Generate(positions, normals, uvs, QuadIndices, 6, levels);
		AssertFrame(t, normals, 6);
		for (int v = 4; v < 6; v++)
		{
			AssertThat(t[v * 4] > 0.99f).OverrideFailureMessage($"vertex {v}").IsTrue();
			AssertThat(t[v * 4 + 3]).IsEqual(-1f);
		}

		// LOD 0's own vertices are what they were without the level.
		float[] alone = Engine_MdlTangents.Generate(positions, normals, uvs, QuadIndices, 6);
		for (int i = 0; i < 16; i++)
		{
			AssertThat(BitConverter.SingleToUInt32Bits(t[i])).IsEqual(BitConverter.SingleToUInt32Bits(alone[i]));
		}
	}

	[TestCase]
	public void ATangentSumAlongTheNormalStillGivesAPerpendicularFrame()
	{
		// The normal is off the axes, so removing the tangent's part along it leaves a rounding
		// residual, not an exact zero; the tangent sum is 100 times the normal.
		var n = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(1f, 2f, 3f));
		System.Numerics.Vector3 along = n * 100f;

		// V runs along some other direction in the surface so the bitangent is usable.
		System.Numerics.Vector3 other = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(n, System.Numerics.Vector3.UnitZ));
		float[] positions = { 0, 0, 0, along.X, along.Y, along.Z, other.X, other.Y, other.Z };
		float[] normals = { n.X, n.Y, n.Z, n.X, n.Y, n.Z, n.X, n.Y, n.Z };
		float[] uvs = { 0, 0, 1, 0, 0, 1 };
		int[] indices = { 0, 1, 2 };
		float[] t = Engine_MdlTangents.Generate(positions, normals, uvs, indices, 3);
		AssertFrame(t, normals, 3);
		AssertThat(Engine_MdlTangents.CountBroken(t, normals, 3)).IsEqual(0);
	}

	[TestCase]
	public void OnlyTheWritersPlaceholderIsNotAFrame()
	{
		AssertThat(Engine_MdlTangents.IsPlaceholder(new float[] { 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1 }, 3)).IsTrue();
		AssertThat(Engine_MdlTangents.IsPlaceholder(new float[] { 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1 }, 3)).IsTrue();
		AssertThat(Engine_MdlTangents.IsPlaceholder(new float[] { 1, 0, 0, 1, 1, 0, 0, -1 }, 2)).IsFalse();
		AssertThat(Engine_MdlTangents.IsPlaceholder(new float[] { 0, 0, 1, 1, 0, 0, 1, 1 }, 2)).IsFalse();
	}

	[TestCase, RequireGodotRuntime]
	public void ThePlaceholderArrayWithANormalMapIsGeneratedWhole()
	{
		float[] constant = { 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1 };
		(bool basis, Variant tangent) = Apply(Quad(constant, "n.tex"), classic: false);
		AssertThat(basis).IsTrue();
		float[] t = tangent.AsFloat32Array();
		AssertFrame(t, QuadNormals, 4);
		AssertThat(t[3]).IsEqual(-1f);
	}

	[TestCase, RequireGodotRuntime]
	public void AnotherConstantValidArrayPassesThroughUnchanged()
	{
		// Every vertex the same, valid, and not the placeholder: a frame the file really shipped.
		float[] constant = { 0, 0, 1, -1, 0, 0, 1, -1, 0, 0, 1, -1, 0, 0, 1, -1 };
		long repaired = Engine_MdlMesh.TangentsRepaired;
		int generated = Engine_MdlMesh.SurfacesWithGeneratedTangents;
		(bool basis, Variant tangent) = Apply(Quad((float[])constant.Clone(), "n.tex"), classic: false);
		AssertThat(basis).IsTrue();
		AssertThat(tangent.AsFloat32Array()).IsEqual(constant);
		AssertThat(Engine_MdlMesh.TangentsRepaired).IsEqual(repaired);
		AssertThat(Engine_MdlMesh.SurfacesWithGeneratedTangents).IsEqual(generated);
	}

	[TestCase, RequireGodotRuntime]
	public void TheAffectedSurfacesAreNamedInTheProbeReply()
	{
		var geo = Quad(new float[16], "n.tex");
		geo.Name = "named_quad_surface";
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		var vertices = new Godot.Vector3[4];
		var normals = new Godot.Vector3[4];
		var uvs = new Godot.Vector2[4];
		Engine_MdlMesh.ApplyTangents(geo, 4, vertices, normals, uvs, new[] { 0, 1, 2, 0, 2, 3 }, arrays, false, "models/test.mdl");

		var reply = Engine_TangentFrameProbe.Describe(null);
		var names = (string[])reply["tangentsAffectedSurfaces"]!;
		AssertThat(names.Length <= 16).IsTrue();
		bool found = Array.Exists(names, n => n.Contains("models/test.mdl named_quad_surface"));
		if (names.Length < 16)
		{
			AssertThat(found).IsTrue();
		}
	}

	/// <summary>
	/// The tangent at a vertex shared by a triangle with U along +X and one whose dP/dU runs along +Z: its corners
	/// at <paramref name="size"/> from the shared one, its UVs as given.
	/// </summary>
	private static System.Numerics.Vector3 SharedTangent(float size, float[] otherUvs)
	{
		float[] positions = { 0, 0, 0, 1, 0, 0, 0, 0, 1, -size, 0, 0, 0, 0, -size };
		float[] normals = { 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0 };
		float[] uvs = { 0, 0, 1, 0, 0, 1, otherUvs[0], otherUvs[1], otherUvs[2], otherUvs[3] };
		return TangentOf(Engine_MdlTangents.Generate(positions, normals, uvs, new[] { 0, 1, 2, 0, 3, 4 }, 5), 0);
	}

	[TestCase]
	public void ASliverInUvSpaceDoesNotSwampItsNeighbour() =>
		AssertThat(SharedTangent(1f, new[] { 0f, 0.001f, -0.001f, 0f }).X > 0.99f).IsTrue();

	[TestCase]
	public void AnOverflowedLengthAddsNothing() =>
		AssertThat(SharedTangent(1e10f, new[] { 0f, 1f, -1f, 0f }).X > 0.99f).IsTrue();
}
