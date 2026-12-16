using Refii.Models;

namespace Refii.Ui;

/// <summary>How a stage surface covers what is behind it.</summary>
public enum UiStageCoverKind
{
	/// <summary>Opaque: no alpha test, no blend.</summary>
	Solid,

	/// <summary>Alpha-tested at one threshold, writing depth.</summary>
	Cutout,

	/// <summary>An alpha-tested opaque pass (keeps what is almost fully opaque, writing depth) plus a blended pass for the soft edges.</summary>
	Translucent,
}

/// <summary>A stage surface's cover and the alpha threshold of its tested pass.</summary>
/// <param name="Kind">How it covers.</param>
/// <param name="Threshold">The tested pass's alpha reference, 0..1; unused for <see cref="UiStageCoverKind.Solid"/>.</param>
public readonly record struct UiStageCover(UiStageCoverKind Kind, float Threshold);

/// <summary>
/// The cover choice of a GUI-stage surface (<see cref="Engine_UiStageMaterial"/>), kept pure so it can be
/// tested without a GPU. It follows the world: a cutout is tested at the material's own reference
/// (<c>128.5/255</c> for a cutout-only texture), and a translucent surface (fur, feathers, fringes) draws an
/// opaque pass that keeps alpha above <c>254.5/255</c> and writes depth, then a blended pass for the soft
/// edges. A single blended pass that writes no depth sorts its layers wrongly and lets the stage's rim light
/// show through the back faces, which looked like see-through, blue-tinted holes in chest pieces.
/// </summary>
public static class Engine_UiStageCoverRules
{
	/// <summary>
	/// Picks the cover.
	/// </summary>
	/// <param name="hasBlendedNextPass">The source carries a blended next pass (translucent diffuse).</param>
	/// <param name="scissorOn">The Modern material states <c>alpha_scissor_on</c> true.</param>
	/// <param name="scissorThreshold">The Modern material's <c>alpha_scissor_threshold</c>, or NaN when unstated.</param>
	/// <param name="classicThreshold">The Classic material's <c>xr_alpha_threshold</c> (set only for an alpha-tested
	/// texture), or NaN when it states none.</param>
	public static UiStageCover Choose(
		bool hasBlendedNextPass, bool scissorOn, float scissorThreshold, float classicThreshold)
	{
		float stated = scissorOn && Valid(scissorThreshold)
			? scissorThreshold
			: Valid(classicThreshold) ? classicThreshold : float.NaN;

		if (hasBlendedNextPass)
		{
			return new UiStageCover(UiStageCoverKind.Translucent,
				Valid(stated) ? stated : Engine_MdlMaterial.OpaquePassAlpha);
		}

		if (scissorOn || Valid(classicThreshold))
		{
			return new UiStageCover(UiStageCoverKind.Cutout,
				Valid(stated) ? stated : Engine_MdlMaterial.CutoutAlpha);
		}

		return new UiStageCover(UiStageCoverKind.Solid, 0f);
	}

	private static bool Valid(float threshold) => !float.IsNaN(threshold) && threshold > 0f && threshold < 1f;
}
