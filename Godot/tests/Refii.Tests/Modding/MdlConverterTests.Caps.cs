namespace Refii.Tests.Modding;

using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Models;
using Refii.Mods;

/// <summary>
/// The four limits a `.mdl.glb` used to stop at, each lifted and round-tripped on a synthetic
/// model: a mesh past 65,535 vertices spills into added parts, glTF meshes named `partN` replace
/// those parts, a part with cloth, fur or a tree layout can be replaced, and sections carry a
/// hide region (inherited from the template, or named in the glTF's extras).
/// </summary>
public partial class MdlConverterTests
{
	/// <summary>A flat grid of <paramref name="side"/> x <paramref name="side"/> vertices, glTF space, with 32-bit indices.</summary>
	private static GlbPrimitive Grid(int side, string meshName = "FixtureMesh")
	{
		var positions = new float[side * side * 3];
		for (int y = 0; y < side; y++)
		{
			for (int x = 0; x < side; x++)
			{
				int v = (y * side) + x;
				positions[v * 3] = x * 0.01f;
				positions[(v * 3) + 2] = y * 0.01f;
			}
		}

		var indices = new List<uint>();
		for (int y = 0; y + 1 < side; y++)
		{
			for (int x = 0; x + 1 < side; x++)
			{
				uint a = (uint)((y * side) + x);
				uint b = a + 1;
				uint c = a + (uint)side;
				uint d = c + 1;
				indices.AddRange(new[] { a, c, b, b, c, d });
			}
		}

		return new GlbPrimitive { Positions = positions, WideIndices = indices.ToArray(), MeshName = meshName };
	}

	[TestCase]
	public void APrimitivePastTheIndexRangeIsCutIntoWholePiecesThatFit()
	{
		// A strip of four triangles over six vertices, cut at four vertices a piece.
		var whole = new GltfPrimitive
		{
			Positions = new float[] { 0, 0, 0, 1, 0, 0, 0, 1, 0, 1, 1, 0, 0, 2, 0, 1, 2, 0 },
			Uvs = new float[] { 0, 0, 1, 0, 0, 1, 1, 1, 0, 2, 1, 2 },
			Indices = new uint[] { 0, 1, 2, 2, 1, 3, 2, 3, 4, 4, 3, 5 },
			Material = 2,
			MeshName = "part1",
			HideRegion = "arms",
		};

		List<GltfPrimitive> pieces = Engine_MdlImport.SplitToIndexRange(whole, limit: 4).ToList();
		AssertThat(pieces.Count).IsGreater(1);
		AssertThat(pieces.Sum(p => p.TriangleCount)).IsEqual(4);

		int consumed = 0;
		foreach (GltfPrimitive piece in pieces)
		{
			AssertThat(piece.VertexCount).IsLessEqual(4);
			AssertThat(piece.Material).IsEqual(2);
			AssertThat(piece.MeshName).IsEqual("part1");
			AssertThat(piece.HideRegion).IsEqual("arms");
			for (int i = 0; i < piece.Indices.Length; i++)
			{
				uint original = whole.Indices[consumed + i];
				uint now = piece.Indices[i];
				for (int k = 0; k < 3; k++)
				{
					AssertThat(piece.Positions[(now * 3) + k]).IsEqual(whole.Positions[(original * 3) + k]);
				}

				AssertThat(piece.Uvs[now * 2]).IsEqual(whole.Uvs[original * 2]);
			}

			consumed += piece.Indices.Length;
		}

		// One that fits is not copied at all.
		AssertThat(ReferenceEquals(Engine_MdlImport.SplitToIndexRange(whole).Single(), whole)).IsTrue();
	}

	[TestCase]
	public void AMeshPastSixtyFiveThousandVerticesSpillsIntoAddedParts()
	{
		byte[] mdl = BuildMdl(new Fixture { Parts = { Triangle(), Triangle() }, SectionFlag = 1, SecondStreamSets = 1 });
		GlbPrimitive grid = Grid(260);
		byte[] glb = BuildGlb(new GlbScene { Primitives = { grid } });

		AssertThat(ModMeshOverlays.TryConvert(glb, mdl, out byte[] rebuilt, out string error, out int vertices, out int triangles))
			.OverrideFailureMessage(Msg(error)).IsTrue();
		AssertThat(triangles).IsEqual(259 * 259 * 2);
		AssertThat(vertices).IsGreaterEqual(260 * 260);

		MdlInfo info = Parse(rebuilt);
		AssertThat(info.RigidCount).IsEqual(3u);
		AssertThat(info.MeshBuffers.Count).IsEqual(3);
		AssertThat(info.MeshBuffers[0].VertexCount).IsLessEqual((uint)ushort.MaxValue);
		AssertThat(info.MeshBuffers[1].VertexCount).IsLessEqual((uint)ushort.MaxValue);
		AssertThat((int)(info.MeshBuffers[0].VertexCount + info.MeshBuffers[1].VertexCount)).IsEqual(vertices);
		AssertThat((int)(info.MeshBuffers[0].FaceCount + info.MeshBuffers[1].FaceCount)).IsEqual(triangles * 3);

		// The untouched second part is carried after the added one, and the lightmap channel
		// covers every rigid vertex — the added part's included.
		AssertThat(info.MeshBuffers[2].VertexCount).IsEqual(3u);
		AssertThat(info.LightmapUvs.Length).IsEqual((vertices + 3) * 2);
		AssertThat(info.MeshBuffers[1].Lod0PartIndex).IsEqual(1u);
	}

	[TestCase]
	public void MeshesNamedForPartsReplaceThoseParts()
	{
		byte[] mdl = BuildMdl(new Fixture { Parts = { Triangle(), Triangle(), Triangle() } });

		GlbPrimitive first = CubePrimitive();
		first.MeshName = "part0";
		GlbPrimitive third = CubePrimitive();
		third.MeshName = "Part 2";
		third.Positions = third.Positions.Concat(new float[] { 5, 5, 5 }).ToArray();
		third.Uvs = third.Uvs!.Concat(new float[] { 0, 0 }).ToArray();
		byte[] glb = BuildGlb(new GlbScene { Primitives = { first, third } });

		AssertThat(ModMeshOverlays.TryConvert(glb, mdl, out byte[] rebuilt, out string error)).OverrideFailureMessage(Msg(error)).IsTrue();
		MdlInfo info = Parse(rebuilt);
		AssertThat(info.MeshBuffers.Count).IsEqual(3);
		AssertThat(info.MeshBuffers[0].VertexCount).IsEqual(8u);
		AssertThat(info.MeshBuffers[1].VertexCount).IsEqual(3u);
		AssertThat(info.MeshBuffers[2].VertexCount).IsEqual(9u);

		AssertThat(ModMeshOverlays.PartOf("part_12")).IsEqual(12);
		AssertThat(ModMeshOverlays.PartOf("Mesh")).IsEqual(0);
		AssertThat(ModMeshOverlays.PartOf("department3")).IsEqual(0);
	}

	[TestCase]
	public void AMeshNamingAPartTheModelLacksIsRefusedByName()
	{
		byte[] mdl = BuildMdl(new Fixture { Parts = { Triangle() } });
		GlbPrimitive cube = CubePrimitive();
		cube.MeshName = "part4";
		byte[] glb = BuildGlb(new GlbScene { Primitives = { cube } });

		AssertThat(ModMeshOverlays.TryConvert(glb, mdl, out _, out string error)).IsFalse();
		AssertThat(error).Contains("part4");
	}

	[TestCase]
	public void AClothedPartIsReplacedAndItsSimulationDropped()
	{
		Part clothed = Triangle();
		clothed.Cloth = true;
		Part other = Triangle();
		other.Cloth = true;
		byte[] mdl = BuildMdl(new Fixture { Parts = { clothed, other } });
		AssertThat(Parse(mdl).ClothBlocks.Count).IsEqual(2);

		byte[] glb = BuildGlb(new GlbScene { Primitives = { CubePrimitive() } });
		AssertThat(ModMeshOverlays.TryConvert(glb, mdl, out byte[] rebuilt, out string error)).OverrideFailureMessage(Msg(error)).IsTrue();

		MdlInfo info = Parse(rebuilt);
		AssertThat(info.MeshBuffers[0].VertexCount).IsEqual(8u);
		AssertThat(info.ClothBlocks.Count).IsEqual(1);
		AssertThat(info.ClothBlocks[0].RecordIndex).IsEqual(1u);
	}

	[TestCase]
	public void AFurredSkinnedPartIsReplacedAndItsBlocksDropped()
	{
		Part furred = Triangle(skinned: true);
		furred.Cloth = true;
		furred.Fur = true;
		byte[] mdl = BuildMdl(new Fixture { Parts = { furred }, Bones = new[] { "Root" }, BoneParents = new[] { -1 } });
		MdlInfo before = Parse(mdl);
		AssertThat(before.FurBlocks.Count).IsEqual(1);
		AssertThat(before.ClothBlocks.Count).IsEqual(1);

		(float[] positions, float[] uvs, ushort[] indices) = Cube();
		var boneIndices = new byte[8 * 4];
		byte[] boneWeights = Enumerable.Range(0, 8).SelectMany(_ => new byte[] { 255, 0, 0, 0 }).ToArray();
		AssertThat(Engine_MdlWriter.TryReplaceMesh(
				mdl, before, 0, positions, uvs, new float[24], Array.Empty<float>(), indices, null,
				boneIndices, boneWeights, out byte[] after, out string error))
			.OverrideFailureMessage(Msg(error)).IsTrue();

		MdlInfo info = Parse(after);
		AssertThat(info.MeshBuffers[0].VertexCount).IsEqual(8u);
		AssertThat(info.FurBlocks.Count).IsEqual(0);
		AssertThat(info.ClothBlocks.Count).IsEqual(0);
	}

	[TestCase]
	public void ATreePartIsResizedAndStandsStillInTheWind()
	{
		Part tree = Triangle();
		tree.Tree = true;
		byte[] mdl = BuildMdl(new Fixture { Parts = { Triangle(), tree }, SectionFlag = 1, Materials = 2 });
		MdlInfo before = Parse(mdl);
		AssertThat(before.MeshBuffers[1].IsEngineTree).IsTrue();

		(float[] positions, float[] uvs, ushort[] indices) = Cube();
		var sections = new[] { new MdlSectionSpec { MaterialIndex = 1, StartIndex = 0, TriangleCount = 12 } };
		AssertThat(Engine_MdlWriter.TryReplaceMesh(
				mdl, before, 1, positions, uvs, new float[24], Array.Empty<float>(), indices, sections,
				null, null, out byte[] after, out string error))
			.OverrideFailureMessage(Msg(error)).IsTrue();

		MdlInfo info = Parse(after);
		MdlMeshBuffer buffer = info.MeshBuffers[1];
		AssertThat(buffer.IsEngineTree).IsTrue();
		AssertThat(buffer.VertexCount).IsEqual(8u);
		AssertThat(buffer.FaceCount).IsEqual(36u);
		AssertThat(buffer.MeshIndex).IsEqual(1u);
		AssertThat(info.LightmapUvs.Length).IsEqual((3 + 8) * 2);
		for (int v = 0; v < 8; v++)
		{
			int p = buffer.VertexOffset + (v * Engine_MdlWriter.TreeStride);
			for (int k = 0; k < 3; k++)
			{
				AssertThat(HalfAt(after, p + 20 + (k * 2))).IsEqual(HalfAt(after, p + (k * 2)));
			}

			AssertThat(U32At(after, p + 28)).IsEqual(0u);
			AssertThat(U32At(after, p + 32)).IsEqual(0u);
		}

		// A tree part is one draw: two materials is refused, by reason.
		var two = new[]
		{
			new MdlSectionSpec { MaterialIndex = 0, StartIndex = 0, TriangleCount = 6 },
			new MdlSectionSpec { MaterialIndex = 1, StartIndex = 18, TriangleCount = 6 },
		};
		AssertThat(Engine_MdlWriter.TryReplaceMesh(
				mdl, before, 1, positions, uvs, new float[24], Array.Empty<float>(), indices, two,
				null, null, out _, out string refusal)).IsFalse();
		AssertThat(refusal).Contains("one material");
	}

	[TestCase]
	public void SectionsCarryTheirHideRegion()
	{
		Part body = Triangle();
		body.Region = 0;
		byte[] mdl = BuildMdl(new Fixture { Parts = { body }, HideRegions = new[] { "torso", "arms" } });

		// Named in nothing: inherited from the template's section of the same material.
		byte[] plain = BuildGlb(new GlbScene { Primitives = { CubePrimitive() } });
		AssertThat(ModMeshOverlays.TryConvert(plain, mdl, out byte[] inherited, out string error)).OverrideFailureMessage(Msg(error)).IsTrue();
		AssertThat(Parse(inherited).MeshBuffers[0].SubMeshes[0].RegionIndex).IsEqual(0u);

		// Named by the glTF's extras.
		GlbPrimitive arms = CubePrimitive();
		arms.HideRegion = "Arms";
		AssertThat(ModMeshOverlays.TryConvert(BuildGlb(new GlbScene { Primitives = { arms } }), mdl, out byte[] named, out error))
			.OverrideFailureMessage(Msg(error)).IsTrue();
		AssertThat(Parse(named).MeshBuffers[0].SubMeshes[0].RegionIndex).IsEqual(1u);

		GlbPrimitive none = CubePrimitive();
		none.HideRegion = "none";
		AssertThat(ModMeshOverlays.TryConvert(BuildGlb(new GlbScene { Primitives = { none } }), mdl, out byte[] cleared, out error))
			.OverrideFailureMessage(Msg(error)).IsTrue();
		AssertThat(Parse(cleared).MeshBuffers[0].SubMeshes[0].RegionIndex).IsEqual(Engine_MdlWriter.NoHideRegion);

		GlbPrimitive legs = CubePrimitive();
		legs.HideRegion = "legs";
		AssertThat(ModMeshOverlays.TryConvert(BuildGlb(new GlbScene { Primitives = { legs } }), mdl, out _, out error)).IsFalse();
		AssertThat(error).Contains("legs").Contains("torso, arms");
	}

	[TestCase]
	public void AddingAPartCopiesItsRecordAndRestatesTheCounts()
	{
		byte[] mdl = BuildMdl(new Fixture
		{
			Parts = { Triangle(), Triangle(), Triangle(skinned: true) },
			Bones = new[] { "Root" },
			BoneParents = new[] { -1 },
			SectionFlag = 1,
			LodCount = 2,
		});
		MdlInfo before = Parse(mdl);

		AssertThat(Engine_MdlWriter.TryAddPart(mdl, before, 0, out byte[] after, out string error)).OverrideFailureMessage(Msg(error)).IsTrue();
		MdlInfo info = Parse(after);
		AssertThat(info.RigidCount).IsEqual(3u);
		AssertThat(info.SkinnedCount).IsEqual(1u);
		AssertThat(info.MeshBuffers.Count).IsEqual(4);
		AssertThat(info.MeshBuffers[1].VertexCount).IsEqual(3u);
		AssertThat(info.MeshBuffers[1].Lod0PartIndex).IsEqual(1u);
		AssertThat(info.LightmapUvs.Length).IsEqual(9 * 2);
		AssertThat(info.LodSizes[1]).IsEqual(0u);

		// A skinned part too.
		AssertThat(Engine_MdlWriter.TryAddPart(after, info, 3, out byte[] twice, out error)).OverrideFailureMessage(Msg(error)).IsTrue();
		AssertThat(Parse(twice).SkinnedCount).IsEqual(2u);
	}
}
