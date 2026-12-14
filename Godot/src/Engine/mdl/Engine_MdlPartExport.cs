using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Models;

/// <summary>
/// BUILDS THE SCENE A MODEL EXPORT WRITES: one <see cref="MeshInstance3D"/> per LOD-0 part, so a glTF
/// that is imported again replaces every part (<c>ModMeshOverlays.PartOf</c> sends a mesh named
/// <c>part2</c> to the third part).
/// </summary>
/// <remarks>
/// THE NAME THE IMPORTER READS IS THE GLTF MESH'S, not its node's. Godot's glTF writer takes a mesh's
/// name from the ArrayMesh's resource name and a node's from the node, and both share one unique-name
/// set, so a node and a mesh both called <c>part0</c> come out as <c>part02</c> and <c>part12</c>. The meshes
/// therefore carry <c>partN</c> and the nodes a name that cannot collide with it.
/// </remarks>
public static class Engine_MdlPartExport
{
    /// <summary>
    /// Adds the model's geometry under <paramref name="root"/>: one instance per part when the mesh can be
    /// split, otherwise the whole mesh as one instance named for part 0.
    /// </summary>
    /// <param name="root">The scene root to add to.</param>
    /// <param name="mesh">The loaded model mesh.</param>
    /// <param name="partVertexCounts">The model's LOD-0 part vertex counts, or null when unknown.</param>
    /// <param name="materialFor">The material a surface of <paramref name="mesh"/> is exported with.</param>
    /// <returns>The number of part instances added.</returns>
    public static int AddParts(
        Node3D root, ArrayMesh mesh, IReadOnlyList<int>? partVertexCounts, Func<int, Material?> materialFor)
    {
        int surfaceCount = mesh.GetSurfaceCount();
        var materials = new Material?[surfaceCount];
        for (int i = 0; i < surfaceCount; i++)
        {
            materials[i] = materialFor(i);
        }

        var built = TryBuildParts(mesh, partVertexCounts, materials);
        if (built is null)
        {
            // Whole model as one mesh, still named so a round trip puts it on part 0.
            mesh.ResourceName = "part0";
            var single = new MeshInstance3D { Mesh = mesh, Name = NodeName(0) };
            root.AddChild(single);
            single.Owner = root;
            for (int i = 0; i < surfaceCount; i++)
            {
                single.SetSurfaceOverrideMaterial(i, materials[i]);
            }

            return 1;
        }

        foreach ((int part, ArrayMesh partMesh, List<Material?> partMaterials) in built)
        {
            var instance = new MeshInstance3D { Mesh = partMesh, Name = NodeName(part) };
            root.AddChild(instance);
            instance.Owner = root;
            for (int i = 0; i < partMaterials.Count; i++)
            {
                instance.SetSurfaceOverrideMaterial(i, partMaterials[i]);
            }
        }

        return built.Count;
    }

    /// <summary>A part's node name: never equal to the part's mesh name, see the class remarks.</summary>
    private static string NodeName(int part) => $"Part{part.ToString(System.Globalization.CultureInfo.InvariantCulture)}Node";

    /// <summary>
    /// Every part's mesh, or null when the model is written whole: it has one part, blend shapes, no source-vertex
    /// map that matches the mesh and the parts, or a part surface Godot refused to build (the export must never
    /// claim success with geometry missing).
    /// </summary>
    private static List<(int Part, ArrayMesh Mesh, List<Material?> Materials)>? TryBuildParts(
        ArrayMesh mesh, IReadOnlyList<int>? partVertexCounts, Material?[] materials)
    {
        if (partVertexCounts is null || partVertexCounts.Count < 2 || mesh.GetBlendShapeCount() > 0 ||
            !mesh.HasMeta(Engine_MdlMesh.SourceVertexMapMeta))
        {
            return null;
        }

        long partTotal = 0;
        foreach (int count in partVertexCounts)
        {
            partTotal += count;
        }

        if (mesh.HasMeta(Engine_MdlMesh.SourceVertexTotalMeta) &&
            mesh.GetMeta(Engine_MdlMesh.SourceVertexTotalMeta).AsInt32() != partTotal)
        {
            return null;
        }

        int[] sourceMap = mesh.GetMeta(Engine_MdlMesh.SourceVertexMapMeta).AsInt32Array();
        int surfaceCount = mesh.GetSurfaceCount();

        // Each surface's arrays are read once (a readback is a GPU stall) and reused below.
        var arrays = new Godot.Collections.Array[surfaceCount];
        var surfaces = new List<MdlPartSplitSurface>(surfaceCount);
        for (int i = 0; i < surfaceCount; i++)
        {
            arrays[i] = Engine_MdlSurfaceArrays.Of(mesh, i);
            if (arrays[i].Count <= (int)Mesh.ArrayType.Vertex ||
                arrays[i][(int)Mesh.ArrayType.Vertex].VariantType != Variant.Type.PackedVector3Array)
            {
                return null;
            }

            int vertexCount = arrays[i][(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
            int[] indices = arrays[i][(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil
                ? System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Range(0, vertexCount - (vertexCount % 3)))
                : arrays[i][(int)Mesh.ArrayType.Index].AsInt32Array();
            surfaces.Add(new MdlPartSplitSurface(vertexCount, indices));
        }

        if (!Engine_MdlPartSplit.IsConsistent(surfaces, sourceMap))
        {
            return null;
        }

        MdlPartSplitResult split = Engine_MdlPartSplit.Split(partVertexCounts, surfaces, sourceMap);
        if (split.MixedTriangles > 0 || split.StrayTriangles > 0)
        {
            GD.Print($"[mod_manager] model export: {split.MixedTriangles} triangle(s) span parts (kept with the part of " +
                $"their first known vertex), {split.StrayTriangles} have no source vertex (kept in part0)");
        }

        var result = new List<(int, ArrayMesh, List<Material?>)>();
        for (int part = 0; part < split.Parts.Count; part++)
        {
            if (split.Parts[part].Count == 0)
            {
                continue;
            }

            var partMesh = new ArrayMesh { ResourceName = "part" + part.ToString(System.Globalization.CultureInfo.InvariantCulture) };
            var partMaterials = new List<Material?>();
            foreach (MdlPartSurfaceTriangles triangles in split.Parts[part])
            {
                Godot.Collections.Array compact = CompactSurface(arrays[triangles.Surface], triangles.Indices);

                // The custom-channel formats come from the arrays themselves, run through the same tree-stream
                // reduction the loader applies: the recorded arrays predate it, so the GPU surface's own format
                // (RGBA8 CUSTOM1, no CUSTOM2/3 for a tree) would not match them. Eight bone weights are stated
                // by a flag the arrays cannot carry, so that bit comes from the source surface. The arrays come
                // back decompressed, so no compression flag is passed.
                Godot.Collections.Array built = Engine_MdlTreeStreams.ForGodot(compact);
                ulong flags = (ulong)Engine_MdlTransfer.FormatOf(built) |
                    ((ulong)mesh.SurfaceGetFormat(triangles.Surface) & (ulong)Mesh.ArrayFormat.FlagUse8BoneWeights);
                int before = partMesh.GetSurfaceCount();
                Refii.Core.Engine_ArrayMeshes.AddSurface(partMesh, Mesh.PrimitiveType.Triangles, built, null, null, (Mesh.ArrayFormat)flags);
                if (partMesh.GetSurfaceCount() <= before)
                {
                    GD.Print($"[mod_manager] model export: part {part} surface {triangles.Surface} was refused by the engine; " +
                        "exporting the whole model as one mesh");
                    return null;
                }

                string name = mesh.SurfaceGetName(triangles.Surface);
                if (name.Length != 0)
                {
                    partMesh.SurfaceSetName(before, name);
                }

                partMaterials.Add(materials[triangles.Surface]);
            }

            result.Add((part, partMesh, partMaterials));
        }

        return result;
    }

    /// <summary>
    /// One surface's arrays cut down to the vertices a set of triangles uses, in first-use order, with the
    /// triangle indices re-pointed at the compacted vertices. Every per-vertex array the surface has is carried:
    /// position, normal, tangent, colour, both UV sets, the custom channels, bones and weights.
    /// </summary>
    private static Godot.Collections.Array CompactSurface(Godot.Collections.Array source, int[] triangleIndices)
    {
        int vertexCount = source[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
        var remap = new int[vertexCount];
        Array.Fill(remap, -1);
        var used = new List<int>();
        var indices = new int[triangleIndices.Length];
        for (int i = 0; i < triangleIndices.Length; i++)
        {
            int old = triangleIndices[i];
            if (remap[old] < 0)
            {
                remap[old] = used.Count;
                used.Add(old);
            }

            indices[i] = remap[old];
        }

        var result = new Godot.Collections.Array();
        result.Resize((int)Mesh.ArrayType.Max);
        for (int type = 0; type < (int)Mesh.ArrayType.Max; type++)
        {
            if (type == (int)Mesh.ArrayType.Index)
            {
                result[type] = indices;
                continue;
            }

            Variant value = source[type];
            switch (value.VariantType)
            {
                case Variant.Type.PackedVector3Array:
                    result[type] = Gather(value.AsVector3Array(), vertexCount, used);
                    break;
                case Variant.Type.PackedVector2Array:
                    result[type] = Gather(value.AsVector2Array(), vertexCount, used);
                    break;
                case Variant.Type.PackedColorArray:
                    result[type] = Gather(value.AsColorArray(), vertexCount, used);
                    break;
                case Variant.Type.PackedFloat32Array:
                    result[type] = Gather(value.AsFloat32Array(), vertexCount, used);
                    break;
                case Variant.Type.PackedInt32Array:
                    result[type] = Gather(value.AsInt32Array(), vertexCount, used);
                    break;
                case Variant.Type.PackedByteArray:
                    result[type] = Gather(value.AsByteArray(), vertexCount, used);
                    break;
            }
        }

        return result;
    }

    /// <summary>The chosen vertices of a per-vertex array whose stride (values per vertex) is its length over the vertex count.</summary>
    private static T[] Gather<T>(T[] source, int vertexCount, List<int> used)
    {
        int stride = vertexCount == 0 ? 0 : source.Length / vertexCount;
        var picked = new T[used.Count * stride];
        for (int v = 0; v < used.Count; v++)
        {
            Array.Copy(source, used[v] * stride, picked, v * stride, stride);
        }

        return picked;
    }
}
