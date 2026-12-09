namespace Refii.Titles.Fable2;

using System;
using System.Collections.Generic;

/// <summary>
/// Fable 2's desktop graphics presets over the shared ones (GraphicsPresets): temporal anti-aliasing
/// in High and Ultra, which the shared presets leave at SMAA.
/// </summary>
/// <remarks>
/// WHY. SMAA alone leaves the 4K frame's sub-pixel shimmer (foliage, thin geometry, wet highlights)
/// as it was. Fable 2's frame is ready for a temporal resolve: its trees report their sway as motion
/// (Engine_TreeMotion), its specular is anti-aliased (fable_specular_aa_power), its shaft rays follow
/// the jitter, and the boot warm-up compiles the motion-vector pipelines. High and Ultra resolve with
/// TAA at native resolution (about a third of a millisecond at 4K). SMAA goes in both, as the
/// temporal resolve covers it. Every preset states `taa` so switching presets always sets it.
///
/// FSR 2 STAYS OPT-IN. No preset turns on a render scaler
/// (LiveUltraLowBugAndHitchTests.AllForwardPresetsDisableFsrByDefaultMakingItOptInOnly), so FSR 2 at
/// Native, which resolves and sharpens at about 1.5 to 2.5 ms at 4K, is the player's choice.
///
/// GTAO (`ssao_quality`): Ultra traces Full's rays at half resolution (High) instead of at full
/// resolution, about a quarter of the cost at 4K; the other presets keep Auto.
/// </remarks>
internal static class Fable2GraphicsPresets
{
	private static readonly IReadOnlyDictionary<string, string> Off =
		new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["taa"] = "false",
			["ssao_quality"] = "auto",
		};

	private static readonly IReadOnlyDictionary<string, string> High =
		new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["taa"] = "true",
			["screen_space_aa"] = "off",
			["ssao_quality"] = "auto",
		};

	private static readonly IReadOnlyDictionary<string, string> Ultra =
		new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["taa"] = "true",
			["screen_space_aa"] = "off",
			// Ultra's 8192 ground AO bake put GTAO at full resolution: 40 taps a pixel at 4K.
			// High keeps those rays at half resolution, behind the cross-bilateral upsample.
			["ssao_quality"] = "high",
		};

	/// <summary>The values set over the shared preset <paramref name="preset"/> (canonical name); null for none.</summary>
	public static IReadOnlyDictionary<string, string>? For(string preset) => preset switch
	{
		"ultra_low" or "low" or "balanced" => Off,
		"high" => High,
		"ultra" => Ultra,
		_ => null,
	};

	/// <summary>The summary for a preset whose anti-aliasing Fable 2 changes; null keeps the shared one.</summary>
	public static string? Summary(string preset) => preset switch
	{
		"high" => "Native 100%, TAA, real-time SDFGI global illumination, 4096 sun & 4 cubemap lamp shadows — recommended for discrete GPUs.",
		"ultra" => "Native 100%, TAA, full-res SDFGI, 8192 4-cascade sun shadows, 8 cubemap lamp shadows & extended draw reach.",
		_ => null,
	};
}
