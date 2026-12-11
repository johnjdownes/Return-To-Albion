namespace Refii.Tests.Core;

using System;
using System.Collections.Generic;
using System.IO;
using GdUnit4;
using Refii.Models;
using static GdUnit4.Assertions;
using Counts = Refii.Models.Engine_TangentFrameProbe.Counts;

/// <summary>
/// The tangent-frame probe's counting: which way Godot's binormal runs against V and the tangent
/// against U. Pure arithmetic over arrays; no Godot object is built.
/// </summary>
[TestSuite]
public class TangentFrameProbeTests
{
	// The quad's first triangle, in the XZ plane: P0 (0,0,0), P1 (1,0,0), P2 (0,0,1), so
	// e1 = (1,0,0) and e2 = (0,0,1). The normal is +Y for every vertex.
	private static readonly float[] Positions = { 0, 0, 0, 1, 0, 0, 0, 0, 1 };
	private static readonly float[] Normals = { 0, 1, 0, 0, 1, 0, 0, 1, 0 };
	private static readonly int[] Indices = { 0, 1, 2 };

	private static float[] Tangents(float x, float w) =>
		new[] { x, 0, 0, w, x, 0, 0, w, x, 0, 0, w };

	private static Counts Run(float[] uvs, float[] tangents)
	{
		var c = new Counts();
		Engine_TangentFrameProbe.Accumulate(Positions, uvs, Normals, tangents, Indices, ref c);
		return c;
	}

	[TestCase]
	public void VGrowingAlongPlusZWithPlusWGivesABinormalAlongMinusV()
	{
		// UVs (0,0) (1,0) (0,1): du1=1 dv1=0 du2=0 dv2=1, det=1.
		// dPdu = (e1*1 - e2*0)/1 = (1,0,0); dPdv = (e2*1 - e1*0)/1 = (0,0,1).
		// T = +X, N = +Y, w = +1: B = cross(+Y, +X) * 1 = -Z; dot(B, dPdv) = -1 -> MinusV.
		// dot(T, dPdu) = +1 -> PlusU. Three corners, none mirrored.
		Counts c = Run(new float[] { 0, 0, 1, 0, 0, 1 }, Tangents(1f, 1f));
		AssertThat(c.BinormalAlongMinusV).IsEqual(3L);
		AssertThat(c.BinormalAlongPlusV).IsEqual(0L);
		AssertThat(c.TangentAlongPlusU).IsEqual(3L);
		AssertThat(c.TangentAlongMinusU).IsEqual(0L);
		AssertThat(c.Mirrored).IsEqual(0L);
		AssertThat(c.Corners).IsEqual(3L);
		AssertThat(c.Skipped).IsEqual(0L);
		AssertThat(Engine_TangentFrameProbe.VerdictV(c)).IsEqual("minus-v");
		AssertThat(Engine_TangentFrameProbe.VerdictU(c)).IsEqual("plus-u");
	}

	[TestCase]
	public void AMinusWFlipsTheBinormalToPlusV()
	{
		// Same triangle; w = -1: B = cross(+Y, +X) * -1 = +Z; dot(B, dPdv) = +1 -> PlusV.
		// The tangent is untouched by w: PlusU. Every corner is mirrored.
		Counts c = Run(new float[] { 0, 0, 1, 0, 0, 1 }, Tangents(1f, -1f));
		AssertThat(c.BinormalAlongPlusV).IsEqual(3L);
		AssertThat(c.BinormalAlongMinusV).IsEqual(0L);
		AssertThat(c.TangentAlongPlusU).IsEqual(3L);
		AssertThat(c.Mirrored).IsEqual(3L);
		AssertThat(Engine_TangentFrameProbe.VerdictV(c)).IsEqual("plus-v");
	}

	[TestCase]
	public void FlippingTheVOfTheUvsFlipsTheResult()
	{
		// UVs (0,1) (1,1) (0,0): du1=1 dv1=0 du2=0 dv2=-1, det = 1*-1 - 0*0 = -1.
		// dPdu = (e1*-1 - e2*0)/-1 = (1,0,0); dPdv = (e2*1 - e1*0)/-1 = (0,0,-1).
		// w = +1: B = -Z; dot(B, dPdv) = +1 -> PlusV (it was MinusV with V unflipped).
		// w = -1: B = +Z; dot = -1 -> MinusV. The tangent still runs along +U.
		float[] flipped = { 0, 1, 1, 1, 0, 0 };
		Counts plus = Run(flipped, Tangents(1f, 1f));
		AssertThat(plus.BinormalAlongPlusV).IsEqual(3L);
		AssertThat(plus.BinormalAlongMinusV).IsEqual(0L);
		AssertThat(plus.TangentAlongPlusU).IsEqual(3L);

		Counts minus = Run(flipped, Tangents(1f, -1f));
		AssertThat(minus.BinormalAlongMinusV).IsEqual(3L);
		AssertThat(minus.BinormalAlongPlusV).IsEqual(0L);
	}

	[TestCase]
	public void UvsTurnedNinetyDegreesUseTheCrossTerms()
	{
		// V runs along X, U along Z. UVs (0,0) (0,1) (1,0) for P0 (0,0,0), P1 (1,0,0), P2 (0,0,1):
		// du1=0 dv1=1 du2=1 dv2=0, det = 0*0 - 1*1 = -1.
		// dPdu = (e1*dv2 - e2*dv1)/det = (0 - (0,0,1))/-1 = (0,0,1).
		// dPdv = (e2*du1 - e1*du2)/det = (0 - (1,0,0))/-1 = (1,0,0).
		// T = +Z (tangent along U), N = +Y, w = +1: B = cross(+Y, +Z) = +X; dot(B, dPdv) = +1 -> PlusV.
		// dot(T, dPdu) = +1 -> PlusU. With w = -1, B = -X -> MinusV.
		float[] uvs = { 0, 0, 0, 1, 1, 0 };
		float[] along = { 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1 };
		var c = new Counts();
		Engine_TangentFrameProbe.Accumulate(Positions, uvs, Normals, along, Indices, ref c);
		AssertThat(c.BinormalAlongPlusV).IsEqual(3L);
		AssertThat(c.BinormalAlongMinusV).IsEqual(0L);
		AssertThat(c.TangentAlongPlusU).IsEqual(3L);
		AssertThat(c.TangentAlongMinusU).IsEqual(0L);
		AssertThat(c.Skipped).IsEqual(0L);

		float[] mirrored = { 0, 0, 1, -1, 0, 0, 1, -1, 0, 0, 1, -1 };
		var m = new Counts();
		Engine_TangentFrameProbe.Accumulate(Positions, uvs, Normals, mirrored, Indices, ref m);
		AssertThat(m.BinormalAlongMinusV).IsEqual(3L);
		AssertThat(m.BinormalAlongPlusV).IsEqual(0L);
	}

	[TestCase]
	public void ReversingTheWindingGivesTheSameCounts()
	{
		// Swapping P1 and P2 swaps (e1, du1, dv1) with (e2, du2, dv2): det changes sign and
		// dPdu, dPdv come out the same, so the counts match the {0,1,2} order.
		float[] uvs = { 0, 0, 1, 0, 0, 1 };
		float[] tangents = Tangents(1f, 1f);
		var forward = new Counts();
		Engine_TangentFrameProbe.Accumulate(Positions, uvs, Normals, tangents, new[] { 0, 1, 2 }, ref forward);
		var reversed = new Counts();
		Engine_TangentFrameProbe.Accumulate(Positions, uvs, Normals, tangents, new[] { 0, 2, 1 }, ref reversed);
		AssertThat(reversed.BinormalAlongMinusV).IsEqual(forward.BinormalAlongMinusV);
		AssertThat(reversed.BinormalAlongPlusV).IsEqual(forward.BinormalAlongPlusV);
		AssertThat(reversed.TangentAlongPlusU).IsEqual(forward.TangentAlongPlusU);
		AssertThat(reversed.TangentAlongMinusU).IsEqual(forward.TangentAlongMinusU);
		AssertThat(reversed.Corners).IsEqual(forward.Corners);
		AssertThat(reversed.Skipped).IsEqual(forward.Skipped);
		AssertThat(reversed.BinormalAlongMinusV).IsEqual(3L);
	}

	[TestCase]
	public void AnIndexTailThatIsNotATriangleIsSkipped()
	{
		var c = new Counts();
		Engine_TangentFrameProbe.Accumulate(
			Positions, new float[] { 0, 0, 1, 0, 0, 1 }, Normals, Tangents(1f, 1f), new[] { 0, 1, 2, 0, 1 }, ref c);
		AssertThat(c.Skipped).IsEqual(2L);
		AssertThat(c.Corners).IsEqual(3L);
	}

	[TestCase]
	public void ATangentAlongMinusXCountsAsMinusU()
	{
		// UVs unflipped: dPdu = (1,0,0). T = -X: dot(T, dPdu) = -1 -> MinusU.
		// w = +1: B = cross(+Y, -X) = +Z; dot(B, dPdv=(0,0,1)) = +1 -> PlusV.
		Counts c = Run(new float[] { 0, 0, 1, 0, 0, 1 }, Tangents(-1f, 1f));
		AssertThat(c.TangentAlongMinusU).IsEqual(3L);
		AssertThat(c.TangentAlongPlusU).IsEqual(0L);
		AssertThat(c.BinormalAlongPlusV).IsEqual(3L);
		AssertThat(Engine_TangentFrameProbe.VerdictU(c)).IsEqual("minus-u");
	}

	[TestCase]
	public void DegenerateUvsAreOnlySkipped()
	{
		Counts c = Run(new float[] { 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f }, Tangents(1f, 1f));
		AssertThat(c.Skipped).IsEqual(3L);
		AssertThat(c.Corners).IsEqual(0L);
		AssertThat(c.BinormalAlongPlusV).IsEqual(0L);
		AssertThat(c.BinormalAlongMinusV).IsEqual(0L);
		AssertThat(c.TangentAlongPlusU).IsEqual(0L);
		AssertThat(c.TangentAlongMinusU).IsEqual(0L);
		AssertThat(c.Mirrored).IsEqual(0L);
		AssertThat(Engine_TangentFrameProbe.Verdict(c)).IsEqual("v=no data u=no data");
	}

	[TestCase]
	public void AZeroTangentIsSkippedForThatCornerOnly()
	{
		float[] tangents = Tangents(1f, 1f);
		tangents[0] = 0f;
		Counts c = Run(new float[] { 0, 0, 1, 0, 0, 1 }, tangents);
		AssertThat(c.Skipped).IsEqual(1L);
		AssertThat(c.Corners).IsEqual(2L);
		AssertThat(c.BinormalAlongMinusV).IsEqual(2L);
	}

	[TestCase]
	public void TheVerdictThresholdsAreNinetyFivePercent()
	{
		var plus = new Counts { BinormalAlongPlusV = 95, BinormalAlongMinusV = 5 };
		AssertThat(Engine_TangentFrameProbe.VerdictV(plus)).IsEqual("plus-v");
		var minus = new Counts { BinormalAlongPlusV = 5, BinormalAlongMinusV = 95 };
		AssertThat(Engine_TangentFrameProbe.VerdictV(minus)).IsEqual("minus-v");
		var mixed = new Counts { BinormalAlongPlusV = 60, BinormalAlongMinusV = 40 };
		AssertThat(Engine_TangentFrameProbe.VerdictV(mixed)).IsEqual("mixed");
		AssertThat(Engine_TangentFrameProbe.VerdictV(new Counts())).IsEqual("no data");

		var u = new Counts { TangentAlongPlusU = 96, TangentAlongMinusU = 4 };
		AssertThat(Engine_TangentFrameProbe.VerdictU(u)).IsEqual("plus-u");
	}

	[TestCase]
	public void MergeAddsEveryField()
	{
		var a = new Counts { BinormalAlongPlusV = 1, BinormalAlongMinusV = 2, TangentAlongPlusU = 3, TangentAlongMinusU = 4, Mirrored = 5, Corners = 6, Skipped = 7 };
		var b = new Counts { BinormalAlongPlusV = 10, BinormalAlongMinusV = 20, TangentAlongPlusU = 30, TangentAlongMinusU = 40, Mirrored = 50, Corners = 60, Skipped = 70 };
		a.Merge(b);
		AssertThat(a.BinormalAlongPlusV).IsEqual(11L);
		AssertThat(a.BinormalAlongMinusV).IsEqual(22L);
		AssertThat(a.TangentAlongPlusU).IsEqual(33L);
		AssertThat(a.TangentAlongMinusU).IsEqual(44L);
		AssertThat(a.Mirrored).IsEqual(55L);
		AssertThat(a.Corners).IsEqual(66L);
		AssertThat(a.Skipped).IsEqual(77L);
	}

	[TestCase]
	public void TheModelsOurGltfConverterMadeReachAVerdict()
	{
		// glTF-converted, not the game's own data: this only proves the probe runs on real files.
		string[] models =
		{
			Path.Combine("Fable2", "mods-src", "skate", "art", "inventory", "weapons", "skateboard", "skateboard.mdl"),
			Path.Combine("Fable2", "mods-src", "portal_gun", "art", "inventory", "weapons", "portal_gun", "portal_gun.mdl"),
		};

		foreach (string relative in models)
		{
			byte[] bytes = File.ReadAllBytes(Path.Combine(RepoSourceHelper.RepoRoot, relative));
			AssertThat(Engine_MdlData.TryParseInfo(bytes, out MdlInfo info, out string error))
				.OverrideFailureMessage($"{relative}: {error}").IsTrue();
			AssertThat(Engine_MdlGeometry.TryBuild(bytes, info, out List<MdlGeometry> surfaces)).IsTrue();

			var total = new Counts();
			foreach (MdlGeometry surface in surfaces)
			{
				if (surface.Tangents.Length == 0 || surface.Uvs.Length == 0 || surface.Normals.Length == 0)
				{
					continue;
				}

				int[] indices = new int[surface.Indices.Length];
				for (int i = 0; i < indices.Length; ++i)
				{
					indices[i] = (int)surface.Indices[i];
				}

				Engine_TangentFrameProbe.Accumulate(
					surface.Positions, surface.Uvs, surface.Normals, surface.Tangents, indices, ref total);
			}

			Console.WriteLine($"[tangent-probe] {relative}: surfaces={surfaces.Count} +V={total.BinormalAlongPlusV} " +
				$"-V={total.BinormalAlongMinusV} +U={total.TangentAlongPlusU} -U={total.TangentAlongMinusU} " +
				$"mirrored={total.Mirrored} corners={total.Corners} skipped={total.Skipped} " +
				$"verdict={Engine_TangentFrameProbe.Verdict(total)}");
			AssertThat(Engine_TangentFrameProbe.VerdictV(total)).IsNotEqual("no data");
			AssertThat(Engine_TangentFrameProbe.VerdictU(total)).IsNotEqual("no data");
		}
	}
}
