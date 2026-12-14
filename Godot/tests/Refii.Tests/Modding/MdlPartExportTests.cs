namespace Refii.Tests.Modding;

using System.Collections.Generic;
using System.Linq;
using Godot;
using GdUnit4;
using Refii.Models;
using Refii.Mods;
using static GdUnit4.Assertions;

/// <summary>
/// The studio's model export end to end in memory: a two-part mesh becomes a glb whose meshes carry
/// the names the importer sends to parts 0 and 1, with every surface present.
/// </summary>
[TestSuite]
public class MdlPartExportTests
{
    private static Godot.Collections.Array Surface(int vertices, float baseX, bool floatCustom, bool tree = false)
    {
        var positions = new Vector3[vertices];
        var normals = new Vector3[vertices];
        var uvs = new Vector2[vertices];
        for (int i = 0; i < vertices; i++)
        {
            positions[i] = new Vector3(baseX + i, i % 2, 0);
            normals[i] = Vector3.Back;
            uvs[i] = new Vector2(i * 0.1f, 0.5f);
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = positions;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = Enumerable.Range(0, vertices).ToArray();
        if (floatCustom)
        {
            arrays[(int)Mesh.ArrayType.Custom0] = new float[vertices * 4];
        }

        if (tree)
        {
            for (int channel = 1; channel <= 3; channel++)
            {
                arrays[(int)Mesh.ArrayType.Custom0 + channel] = new float[vertices * 4];
            }
        }

        return arrays;
    }

    [TestCase, RequireGodotRuntime]
    public void ATwoPartMeshExportsAsMeshesNamedForTheirParts()
    {
        var mesh = new ArrayMesh();
        // Surface 0 is merged across both parts (3 vertices of each) and carries a float custom channel.
        Mesh.ArrayFormat custom = (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RgbaFloat << 13);
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Surface(6, 0, true), null, null, custom);
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Surface(3, 10, false));
        mesh.SetMeta(Engine_MdlMesh.SourceVertexMapMeta, new[] { 0, 1, 2, 3, 4, 5, 3, 4, 5 });
        mesh.SetMeta(Engine_MdlMesh.SourceVertexTotalMeta, 6);

        var root = new Node3D { Name = "fixture" };
        int added = Engine_MdlPartExport.AddParts(root, mesh, new[] { 3, 3 }, _ => null);
        AssertThat(added).IsEqual(2);

        var doc = new GltfDocument();
        var state = new GltfState();
        AssertThat(doc.AppendFromScene(root, state)).IsEqual(Error.Ok);
        byte[] glb = doc.GenerateBuffer(state);
        root.Free();

        bool read = Engine_GltfReader.TryRead(glb, out GltfModel model, out string error);
        AssertThat(read ? string.Empty : error).IsEqual(string.Empty);
        List<int> parts = model.Primitives.Select(p => ModMeshOverlays.PartOf(p.MeshName)).OrderBy(p => p).ToList();
        // Part 0 holds surface 0's first triangle; part 1 its second triangle and the whole of surface 1.
        AssertThat(parts).IsEqual(new List<int> { 0, 1, 1 });
        AssertThat(model.Primitives.Sum(p => p.TriangleCount)).IsEqual(3);
    }

    /// <summary>
    /// A tree surface's recorded arrays hold CUSTOM1..3 as floats while the loader hands Godot a lean form; the
    /// export takes its formats from the arrays, so the surface is accepted and the model still splits.
    /// </summary>
    [TestCase, RequireGodotRuntime]
    public void ATreeShapedSurfaceStillSplitsByPart()
    {
        var mesh = new ArrayMesh();
        int a = Engine_MdlSurfaceArrays.Add(mesh, Mesh.PrimitiveType.Triangles, Surface(6, 0, false, tree: true), null);
        int b = Engine_MdlSurfaceArrays.Add(mesh, Mesh.PrimitiveType.Triangles, Surface(3, 10, false, tree: true), null);
        AssertThat(a).IsEqual(0);
        AssertThat(b).IsEqual(1);
        mesh.SetMeta(Engine_MdlMesh.SourceVertexMapMeta, new[] { 0, 1, 2, 3, 4, 5, 3, 4, 5 });
        mesh.SetMeta(Engine_MdlMesh.SourceVertexTotalMeta, 6);

        var root = new Node3D { Name = "tree" };
        int added = Engine_MdlPartExport.AddParts(root, mesh, new[] { 3, 3 }, _ => null);
        int meshes = root.GetChildren().OfType<MeshInstance3D>().Sum(i => i.Mesh.GetSurfaceCount());
        root.Free();

        AssertThat(added).IsEqual(2);
        // Part 0: one triangle; part 1: one from the merged surface and the whole second surface. None refused.
        AssertThat(meshes).IsEqual(3);
    }
}
