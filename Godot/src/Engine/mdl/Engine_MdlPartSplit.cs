using System;
using System.Collections.Generic;

namespace Refii.Models;

/// <summary>One mesh surface as the splitter sees it: how many vertices it has and its triangle list.</summary>
/// <param name="VertexCount">The surface's vertex count.</param>
/// <param name="Indices">Triangle corner indices into the surface's vertices, three per triangle.</param>
public readonly record struct MdlPartSplitSurface(int VertexCount, int[] Indices);

/// <summary>The triangles of one surface that belong to one part.</summary>
/// <param name="Surface">The surface's index in the mesh.</param>
/// <param name="Indices">Triangle corner indices into that surface's own vertices, three per triangle.</param>
public readonly record struct MdlPartSurfaceTriangles(int Surface, int[] Indices);

/// <summary>What <see cref="Engine_MdlPartSplit.Split"/> found.</summary>
/// <param name="Parts">For each part, the triangles it owns, per surface that has any.</param>
/// <param name="MixedTriangles">Triangles whose three vertices came from different parts (or from an unknown source) and were put with the part of their first vertex that has one.</param>
/// <param name="StrayTriangles">Triangles none of whose vertices has a usable source index, which stayed in part 0.</param>
public sealed record MdlPartSplitResult(
    IReadOnlyList<IReadOnlyList<MdlPartSurfaceTriangles>> Parts,
    int MixedTriangles,
    int StrayTriangles);

/// <summary>
/// SPLITS A LOADED MODEL MESH BACK INTO THE MODEL'S OWN PARTS. The loader merges surfaces by
/// material across parts, so one mesh surface can hold triangles of several parts; the mesh's
/// source-vertex map (<c>Engine_MdlMesh.SourceVertexMapMeta</c>) says which vertex of the model's
/// concatenated part buffers each emitted vertex came from, and a source index falls in exactly
/// one part by the cumulative part vertex counts. Pure data, no engine types, so it is testable
/// without a running engine.
/// </summary>
public static class Engine_MdlPartSplit
{
    /// <summary>The part that owns a source vertex index, or -1 when it is negative or beyond every part.</summary>
    /// <param name="partVertexCounts">Each part's vertex count, in the model's order.</param>
    /// <param name="sourceIndex">The vertex's index in the concatenated part buffers.</param>
    public static int PartOfSourceVertex(IReadOnlyList<int> partVertexCounts, int sourceIndex)
    {
        if (sourceIndex < 0)
        {
            return -1;
        }

        long end = 0;
        for (int part = 0; part < partVertexCounts.Count; part++)
        {
            end += Math.Max(0, partVertexCounts[part]);
            if (sourceIndex < end)
            {
                return part;
            }
        }

        return -1;
    }

    /// <summary>
    /// Whether a source map can drive a split: it exists and its length is the surfaces' total vertex count.
    /// </summary>
    /// <param name="surfaces">The mesh's surfaces.</param>
    /// <param name="sourceMap">The flat source map.</param>
    public static bool IsConsistent(IReadOnlyList<MdlPartSplitSurface> surfaces, IReadOnlyList<int>? sourceMap)
    {
        if (sourceMap is null)
        {
            return false;
        }

        long total = 0;
        foreach (MdlPartSplitSurface surface in surfaces)
        {
            total += surface.VertexCount;
        }

        return total == sourceMap.Count;
    }

    /// <summary>
    /// Hands every triangle to a part. A triangle goes to the part of its first vertex that has a known
    /// part. When its three vertices disagree it still goes there and is counted in <see cref="MdlPartSplitResult.MixedTriangles"/>.
    /// A first vertex with a negative or out-of-range source index (surfaces the loader appended
    /// beyond the model's own vertices, such as far LODs, carry -1) defers to the first of the
    /// triangle's vertices that has a known part; only a triangle none of whose vertices has one
    /// stays in part 0, counted in <see cref="MdlPartSplitResult.StrayTriangles"/>.
    /// A triangle with a corner index outside its surface's vertices names no vertex and is left out, in no count.
    /// </summary>
    /// <param name="partVertexCounts">Each part's vertex count, in the model's order.</param>
    /// <param name="surfaces">The mesh's surfaces in order.</param>
    /// <param name="sourceMap">For every vertex of every surface in order, its index in the model's own buffers.</param>
    /// <exception cref="ArgumentException">The map length is not the surfaces' total vertex count.</exception>
    public static MdlPartSplitResult Split(
        IReadOnlyList<int> partVertexCounts,
        IReadOnlyList<MdlPartSplitSurface> surfaces,
        IReadOnlyList<int> sourceMap)
    {
        if (!IsConsistent(surfaces, sourceMap))
        {
            throw new ArgumentException("The source map does not cover the surfaces' vertices.", nameof(sourceMap));
        }

        int partCount = Math.Max(1, partVertexCounts.Count);
        var working = new List<int>[partCount][];
        for (int p = 0; p < partCount; p++)
        {
            working[p] = new List<int>[surfaces.Count];
        }

        int mixed = 0;
        int stray = 0;
        int baseVertex = 0;
        for (int s = 0; s < surfaces.Count; s++)
        {
            int[] indices = surfaces[s].Indices;
            int vertexCount = surfaces[s].VertexCount;
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                int a = indices[t];
                int b = indices[t + 1];
                int c = indices[t + 2];
                if ((uint)a >= (uint)vertexCount || (uint)b >= (uint)vertexCount || (uint)c >= (uint)vertexCount)
                {
                    // It would be used to index the vertices later.
                    continue;
                }

                int pa = PartAt(a);
                int pb = PartAt(b);
                int pc = PartAt(c);
                int part = pa >= 0 ? pa : pb >= 0 ? pb : pc;
                if (part < 0)
                {
                    // No vertex has a usable source: keep the triangle in part 0 rather than lose it.
                    part = 0;
                    ++stray;
                }

                if (pa != pb || pa != pc)
                {
                    ++mixed;
                }

                part = Math.Min(part, partCount - 1);
                List<int> list = working[part][s] ??= new List<int>();
                list.Add(a);
                list.Add(b);
                list.Add(c);
            }

            baseVertex += vertexCount;

            int PartAt(int vertex) => PartOfSourceVertex(partVertexCounts, sourceMap[baseVertex + vertex]);
        }

        var parts = new List<IReadOnlyList<MdlPartSurfaceTriangles>>(partCount);
        for (int p = 0; p < partCount; p++)
        {
            var list = new List<MdlPartSurfaceTriangles>();
            for (int s = 0; s < surfaces.Count; s++)
            {
                if (working[p][s] is { Count: > 0 } triangles)
                {
                    list.Add(new MdlPartSurfaceTriangles(s, triangles.ToArray()));
                }
            }

            parts.Add(list);
        }

        return new MdlPartSplitResult(parts, mixed, stray);
    }
}
