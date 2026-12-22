namespace Refii.Tests.Modding;

using GdUnit4;
using Refii.Models;
using static GdUnit4.Assertions;

/// <summary>Splitting a loaded model mesh back into the model's own parts for the studio's model export. No engine type is built.</summary>
[TestSuite]
public class MdlPartSplitTests
{
    private static MdlPartSplitSurface Surface(int vertices, params int[] indices) => new(vertices, indices);

    [TestCase]
    public void OnePartKeepsEveryTriangle()
    {
        MdlPartSplitResult result = Engine_MdlPartSplit.Split(
            new[] { 4 }, new[] { Surface(4, 0, 1, 2, 2, 1, 3) }, new[] { 0, 1, 2, 3 });

        AssertThat(result.Parts.Count).IsEqual(1);
        AssertThat(result.Parts[0].Count).IsEqual(1);
        AssertThat(result.Parts[0][0].Indices).IsEqual(new[] { 0, 1, 2, 2, 1, 3 });
        AssertThat(result.MixedTriangles).IsEqual(0);
        AssertThat(result.StrayTriangles).IsEqual(0);
    }

    [TestCase]
    public void AMergedSurfaceSpanningTwoPartsIsDividedByTriangle()
    {
        // One surface of six vertices: the first three from part 0 (3 vertices), the rest from part 1.
        MdlPartSplitResult result = Engine_MdlPartSplit.Split(
            new[] { 3, 3 }, new[] { Surface(6, 0, 1, 2, 3, 4, 5) }, new[] { 0, 1, 2, 3, 4, 5 });

        AssertThat(result.Parts[0][0].Surface).IsEqual(0);
        AssertThat(result.Parts[0][0].Indices).IsEqual(new[] { 0, 1, 2 });
        AssertThat(result.Parts[1][0].Indices).IsEqual(new[] { 3, 4, 5 });
        AssertThat(result.MixedTriangles).IsEqual(0);
    }

    [TestCase]
    public void ATriangleWhoseVerticesDisagreeGoesWithItsFirstVertexAndIsCounted()
    {
        MdlPartSplitResult result = Engine_MdlPartSplit.Split(
            new[] { 3, 3 }, new[] { Surface(4, 0, 1, 3) }, new[] { 0, 1, 2, 4 });

        AssertThat(result.Parts[0].Count).IsEqual(1);
        AssertThat(result.Parts[1].Count).IsEqual(0);
        AssertThat(result.MixedTriangles).IsEqual(1);
    }

    [TestCase]
    public void AFirstVertexWithoutASourceDefersToAKnownOne()
    {
        // Sources: -1 (appended far LOD), 99 (beyond every part), 2, 3, 0 over parts of two vertices each.
        MdlPartSplitResult result = Engine_MdlPartSplit.Split(
            new[] { 2, 2 }, new[] { Surface(5, 0, 2, 3, 0, 1, 1) }, new[] { -1, 99, 2, 3, 0 });

        // (0, 2, 3): the first vertex is unknown, the second is in part 1, so it goes to part 1 (mixed, not stray).
        AssertThat(result.Parts[1][0].Indices).IsEqual(new[] { 0, 2, 3 });
        // (0, 1, 1): no vertex has a source, so it stays in part 0 and is stray.
        AssertThat(result.Parts[0][0].Indices).IsEqual(new[] { 0, 1, 1 });
        AssertThat(result.MixedTriangles).IsEqual(1);
        AssertThat(result.StrayTriangles).IsEqual(1);
        AssertThat(Engine_MdlPartSplit.PartOfSourceVertex(new[] { 2, 2 }, -1)).IsEqual(-1);
        AssertThat(Engine_MdlPartSplit.PartOfSourceVertex(new[] { 2, 2 }, 4)).IsEqual(-1);
        AssertThat(Engine_MdlPartSplit.PartOfSourceVertex(new[] { 2, 2 }, 3)).IsEqual(1);
    }

    [TestCase]
    public void APartWithNoTrianglesComesBackEmpty()
    {
        MdlPartSplitResult result = Engine_MdlPartSplit.Split(
            new[] { 3, 3, 3 }, new[] { Surface(3, 0, 1, 2) }, new[] { 6, 7, 8 });

        AssertThat(result.Parts.Count).IsEqual(3);
        AssertThat(result.Parts[0].Count).IsEqual(0);
        AssertThat(result.Parts[1].Count).IsEqual(0);
        AssertThat(result.Parts[2].Count).IsEqual(1);
    }

    [TestCase]
    public void AMapOfTheWrongLengthIsInconsistent()
    {
        AssertThat(Engine_MdlPartSplit.IsConsistent(new[] { Surface(3, 0, 1, 2) }, new[] { 0, 1 })).IsFalse();
        AssertThat(Engine_MdlPartSplit.IsConsistent(new[] { Surface(3, 0, 1, 2) }, null)).IsFalse();
        AssertThat(Engine_MdlPartSplit.IsConsistent(new[] { Surface(3, 0, 1, 2) }, new[] { 0, 1, 2 })).IsTrue();
    }

    [TestCase]
    public void ATriangleWithACornerOutsideItsSurfaceIsLeftOut()
    {
        MdlPartSplitResult result = Engine_MdlPartSplit.Split(
            new[] { 3 }, new[] { Surface(3, 0, 1, 2, 0, 1, 7, -1, 1, 2, 0, 3, 2) }, new[] { 0, 1, 2 });

        AssertThat(result.Parts[0][0].Indices).IsEqual(new[] { 0, 1, 2 });
        AssertThat(result.MixedTriangles).IsEqual(0);
        AssertThat(result.StrayTriangles).IsEqual(0);
    }
}
