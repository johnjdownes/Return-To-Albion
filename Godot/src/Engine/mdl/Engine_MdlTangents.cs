using System;
using System.Buffers;
using System.Collections.Generic;
using System.Numerics;

namespace Refii.Models;

/// <summary>
/// Builds and repairs the tangent frame (xyz plus handedness w, four floats a vertex) a normal map
/// is read in. Pure arithmetic over float arrays: no Godot type is used, so it is testable on its own.
/// </summary>
/// <remarks>
/// The shader builds <c>BINORMAL = cross(NORMAL, TANGENT) * w</c>. The generated <c>w</c> is chosen
/// so that binormal runs along +V, the direction <see cref="Engine_TangentFrameProbe"/> measures the
/// shipped frames against, and the tangent runs along +U.
/// </remarks>
public static class Engine_MdlTangents
{
    /// <summary>A tangent whose normalised dot with the normal is above this lies along it: no frame.</summary>
    private const float ParallelLimit = 0.99f;

    private const float DeterminantEpsilon = 1e-12f;

    /// <summary>
    /// A frame for every vertex from the positions, normals and UVs of the triangle list.
    /// </summary>
    /// <param name="positions">Three floats a vertex.</param>
    /// <param name="normals">Three floats a vertex.</param>
    /// <param name="uvs">Two floats a vertex.</param>
    /// <param name="indices">Triangles; a trailing partial triangle and an out-of-range index are ignored.</param>
    /// <param name="vertexCount">How many vertices the arrays describe.</param>
    /// <param name="levels">
    /// Coarser levels' index lists over the same vertices, or null. A vertex that the first list's
    /// triangles gave no usable contribution (it is in none, or only in degenerate ones) takes the
    /// levels' triangles instead; a vertex the first list did give one is not changed by them.
    /// </param>
    /// <returns>An exact-size array of <c>vertexCount * 4</c> finite floats.</returns>
    /// <remarks>
    /// Each triangle gives a tangent (along dP/dU) and a bitangent (along dP/dV) from its position and UV
    /// deltas, their length growing with the triangle's size. A vertex adds them, unnormalised, weighted by the
    /// triangle's angle at that corner, so a vertex shared by triangles of very different size is not pulled to
    /// the small ones, in space or in UV. The sum's tangent is then made perpendicular to the normal.
    /// A triangle with no area, or none in UV space, adds nothing. A vertex that gathered nothing
    /// usable, or whose tangent lies along its normal, falls back to the perpendicular of its
    /// bitangent, and failing that to any unit vector perpendicular to its normal.
    /// </remarks>
    public static float[] Generate(
        ReadOnlySpan<float> positions, ReadOnlySpan<float> normals, ReadOnlySpan<float> uvs,
        ReadOnlySpan<int> indices, int vertexCount, IReadOnlyList<uint[]>? levels = null)
    {
        var result = new float[Math.Max(vertexCount, 0) * 4];
        if (vertexCount <= 0)
        {
            return result;
        }

        // The sums live in rented arrays: a model load builds these once per surface.
        float[] sums = ArrayPool<float>.Shared.Rent(vertexCount * 6);
        Array.Clear(sums, 0, vertexCount * 6);
        bool[]? reached = null;
        try
        {
            bool enough = positions.Length >= vertexCount * 3 && uvs.Length >= vertexCount * 2;
            if (enough)
            {
                Accumulate(positions, uvs, indices, vertexCount, sums, null);
                if (levels is { Count: > 0 })
                {
                    // Which vertices the first list gave a frame: the levels add to the others only.
                    reached = ArrayPool<bool>.Shared.Rent(vertexCount);
                    for (int v = 0; v < vertexCount; v++)
                    {
                        reached[v] = sums[v * 6] != 0f || sums[v * 6 + 1] != 0f || sums[v * 6 + 2] != 0f ||
                            sums[v * 6 + 3] != 0f || sums[v * 6 + 4] != 0f || sums[v * 6 + 5] != 0f;
                    }

                    for (int l = 0; l < levels.Count; l++)
                    {
                        Accumulate(positions, uvs, MemoryMarshalCast(levels[l]), vertexCount, sums, reached);
                    }
                }
            }

            for (int v = 0; v < vertexCount; v++)
            {
                Vector3 normal = v * 3 + 2 < normals.Length ? At(normals, v) : Vector3.Zero;
                Vector3 tangent = new(sums[v * 6], sums[v * 6 + 1], sums[v * 6 + 2]);
                Vector3 bitangent = new(sums[v * 6 + 3], sums[v * 6 + 4], sums[v * 6 + 5]);
                Write(result, v, normal, tangent, bitangent);
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(sums);
            if (reached is not null)
            {
                ArrayPool<bool>.Shared.Return(reached);
            }
        }

        return result;
    }

    private static ReadOnlySpan<int> MemoryMarshalCast(uint[] level) =>
        System.Runtime.InteropServices.MemoryMarshal.Cast<uint, int>(level.AsSpan());

    /// <summary>Adds one index list's triangles to the sums, skipping the vertices flagged in <paramref name="skip"/>.</summary>
    private static void Accumulate(
        ReadOnlySpan<float> positions, ReadOnlySpan<float> uvs, ReadOnlySpan<int> indices, int vertexCount,
        float[] sums, bool[]? skip)
    {
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int i0 = indices[t], i1 = indices[t + 1], i2 = indices[t + 2];
            if ((uint)i0 >= (uint)vertexCount || (uint)i1 >= (uint)vertexCount || (uint)i2 >= (uint)vertexCount)
            {
                continue;
            }

            if (skip is not null && skip[i0] && skip[i1] && skip[i2])
            {
                continue;
            }

            Vector3 p0 = At(positions, i0), p1 = At(positions, i1), p2 = At(positions, i2);
            Vector3 e1 = p1 - p0, e2 = p2 - p0;
            float du1 = uvs[i1 * 2] - uvs[i0 * 2], dv1 = uvs[i1 * 2 + 1] - uvs[i0 * 2 + 1];
            float du2 = uvs[i2 * 2] - uvs[i0 * 2], dv2 = uvs[i2 * 2 + 1] - uvs[i0 * 2 + 1];
            float det = du1 * dv2 - du2 * dv1;
            if (!float.IsFinite(det) || MathF.Abs(det) <= DeterminantEpsilon)
            {
                continue;
            }

            // The sign alone, not a division by det: the direction is the same, and a sliver in UV space gives a
            // short vector instead of a huge one that swamps its neighbours.
            float side = MathF.Sign(det);
            Vector3 dPdu = (e1 * dv2 - e2 * dv1) * side;
            Vector3 dPdv = (e2 * du1 - e1 * du2) * side;
            if (!IsUsable(dPdu) || !IsUsable(dPdv) || !IsUsable(Vector3.Cross(e1, e2)))
            {
                continue;
            }

            if (skip is null || !skip[i0])
            {
                Add(sums, i0, dPdu, dPdv, Angle(p1 - p0, p2 - p0));
            }

            if (skip is null || !skip[i1])
            {
                Add(sums, i1, dPdu, dPdv, Angle(p2 - p1, p0 - p1));
            }

            if (skip is null || !skip[i2])
            {
                Add(sums, i2, dPdu, dPdv, Angle(p0 - p2, p1 - p2));
            }
        }
    }

    /// <summary>How many vertices of <paramref name="tangents"/> have no usable frame.</summary>
    /// <remarks>
    /// A vertex is broken when any of its four floats is not finite, its tangent has no length, or
    /// its tangent lies along its normal (after normalising, |dot| above 0.99). It is the cheap scan
    /// that decides whether <see cref="Repair"/> is worth running: it allocates nothing.
    /// </remarks>
    public static int CountBroken(ReadOnlySpan<float> tangents, ReadOnlySpan<float> normals, int vertexCount)
    {
        int broken = 0;
        for (int v = 0; v < vertexCount; v++)
        {
            if (IsBroken(tangents, normals, v))
            {
                broken++;
            }
        }

        return broken;
    }

    /// <summary>
    /// Replaces, in place, only the vertices <see cref="CountBroken"/> counts with a generated
    /// frame, and returns how many that was. Every other float is left bit-for-bit as it was.
    /// </summary>
    /// <param name="tangents">The array to repair, four floats a vertex.</param>
    /// <param name="normals">Three floats a vertex.</param>
    /// <param name="positions">Three floats a vertex.</param>
    /// <param name="uvs">Two floats a vertex.</param>
    /// <param name="indices">The triangle list the generated frames come from.</param>
    /// <param name="vertexCount">How many vertices the arrays describe.</param>
    /// <param name="broken">What <see cref="CountBroken"/> returned for these arrays; zero returns at once.</param>
    /// <param name="levels">Coarser levels' index lists, as for <see cref="Generate"/>.</param>
    public static int Repair(
        float[] tangents, ReadOnlySpan<float> normals, ReadOnlySpan<float> positions, ReadOnlySpan<float> uvs,
        ReadOnlySpan<int> indices, int vertexCount, int broken, IReadOnlyList<uint[]>? levels = null)
    {
        if (broken <= 0)
        {
            return 0;
        }

        float[] generated = Generate(positions, normals, uvs, indices, vertexCount, levels);
        int repaired = 0;
        for (int v = 0; v < vertexCount; v++)
        {
            if (!IsBroken(tangents, normals, v))
            {
                continue;
            }

            Array.Copy(generated, v * 4, tangents, v * 4, 4);
            repaired++;
        }

        return repaired;
    }

    /// <summary>
    /// Whether every vertex of <paramref name="tangents"/> holds exactly the placeholder the model
    /// writer fills in for a model that had no tangents (<see cref="Engine_MdlWriter.PlaceholderTangentX"/>
    /// and its siblings). No real frame is that at every vertex. Any other constant array is left to
    /// <see cref="CountBroken"/> and <see cref="Repair"/>, like any shipped frame.
    /// </summary>
    public static bool IsPlaceholder(ReadOnlySpan<float> tangents, int vertexCount)
    {
        // Numeric equality: the Z-up to Y-up conversion turns a zero into a negative zero.
        for (int v = 0; v < vertexCount; v++)
        {
            if (tangents[v * 4] != Engine_MdlWriter.PlaceholderTangentX ||
                tangents[v * 4 + 1] != Engine_MdlWriter.PlaceholderTangentY ||
                tangents[v * 4 + 2] != Engine_MdlWriter.PlaceholderTangentZ ||
                tangents[v * 4 + 3] != Engine_MdlWriter.PlaceholderTangentW)
            {
                return false;
            }
        }

        return vertexCount > 0;
    }

    private static bool IsBroken(ReadOnlySpan<float> tangents, ReadOnlySpan<float> normals, int v)
    {
        float x = tangents[v * 4], y = tangents[v * 4 + 1], z = tangents[v * 4 + 2], w = tangents[v * 4 + 3];
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) || !float.IsFinite(w))
        {
            return true;
        }

        var tangent = new Vector3(x, y, z);
        float lengthSquared = tangent.LengthSquared();
        if (!(lengthSquared > 0f) || !float.IsFinite(lengthSquared))
        {
            return true;
        }

        // No normal to compare against: the tangent is not shown to be wrong.
        if (v * 3 + 2 >= normals.Length)
        {
            return false;
        }

        Vector3 normal = At(normals, v);
        float normalSquared = normal.LengthSquared();
        if (!(normalSquared > 0f) || !float.IsFinite(normalSquared))
        {
            return false;
        }

        // |dot| > limit * |t| * |n|, squared on both sides.
        float dot = Vector3.Dot(tangent, normal);
        return dot * dot > ParallelLimit * ParallelLimit * lengthSquared * normalSquared;
    }

    /// <summary>Writes vertex <paramref name="v"/>'s frame from its normal and the summed tangent and bitangent.</summary>
    private static void Write(float[] result, int v, Vector3 normal, Vector3 tangent, Vector3 bitangent)
    {
        float normalLength = normal.Length();
        if (!(normalLength > 0f) || !float.IsFinite(normalLength))
        {
            // No normal to be perpendicular to: a fixed, finite frame.
            result[v * 4] = 1f;
            result[v * 4 + 3] = 1f;
            return;
        }

        normal /= normalLength;

        // Gram-Schmidt: the tangent's part along the normal is removed. The residual is judged
        // against the length it came from, because rounding leaves a residual that grows with it.
        float before = tangent.Length();
        Vector3 orthogonal = tangent - normal * Vector3.Dot(normal, tangent);
        float length = orthogonal.Length();
        if (!(before > 0f) || !float.IsFinite(before) || !(length > 1e-3f * before) || !float.IsFinite(length))
        {
            // The tangent is missing or along the normal: the bitangent's perpendicular still has
            // the right side of the surface; failing that, any perpendicular.
            Vector3 across = Vector3.Cross(bitangent, normal);
            float acrossLength = across.Length();
            Vector3 any = acrossLength > 1e-3f * bitangent.Length() && float.IsFinite(acrossLength) && acrossLength > 0f
                ? across / acrossLength
                : AnyPerpendicular(normal);
            result[v * 4] = any.X;
            result[v * 4 + 1] = any.Y;
            result[v * 4 + 2] = any.Z;
            result[v * 4 + 3] = 1f;
            return;
        }

        orthogonal /= length;
        result[v * 4] = orthogonal.X;
        result[v * 4 + 1] = orthogonal.Y;
        result[v * 4 + 2] = orthogonal.Z;

        // The shader's binormal is cross(normal, tangent) * w: w picks the side that lies along dP/dV.
        result[v * 4 + 3] = Vector3.Dot(Vector3.Cross(normal, orthogonal), bitangent) < 0f ? -1f : 1f;
    }

    private static Vector3 AnyPerpendicular(Vector3 unitNormal)
    {
        // The world axis the normal is least along, so the cross product cannot come out short.
        Vector3 axis = MathF.Abs(unitNormal.X) <= MathF.Abs(unitNormal.Y) && MathF.Abs(unitNormal.X) <= MathF.Abs(unitNormal.Z)
            ? Vector3.UnitX
            : MathF.Abs(unitNormal.Y) <= MathF.Abs(unitNormal.Z) ? Vector3.UnitY : Vector3.UnitZ;
        return Vector3.Normalize(Vector3.Cross(unitNormal, axis));
    }

    private static void Add(float[] sums, int v, Vector3 tangent, Vector3 bitangent, float weight)
    {
        if (!(weight > 0f) || !float.IsFinite(weight))
        {
            return;
        }

        int at = v * 6;
        sums[at] += tangent.X * weight;
        sums[at + 1] += tangent.Y * weight;
        sums[at + 2] += tangent.Z * weight;
        sums[at + 3] += bitangent.X * weight;
        sums[at + 4] += bitangent.Y * weight;
        sums[at + 5] += bitangent.Z * weight;
    }

    /// <summary>The angle between two edges; zero when either has no length.</summary>
    private static float Angle(Vector3 a, Vector3 b) =>
        MathF.Atan2(Vector3.Cross(a, b).Length(), Vector3.Dot(a, b));

    private static bool IsUsable(Vector3 v) =>
        float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && v.LengthSquared() > 0f &&
        float.IsFinite(v.LengthSquared());

    private static Vector3 At(ReadOnlySpan<float> values, int v) =>
        new(values[v * 3], values[v * 3 + 1], values[v * 3 + 2]);
}
