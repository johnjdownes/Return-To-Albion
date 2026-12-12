namespace Refii.Textures;

/// <summary>
/// THE "COMPARE ENHANCED TEXTURES" SWITCH: one key flips the world between the AI-enhanced textures
/// and the originals, so the player can judge the upscaler from the same spot.
/// </summary>
/// <remarks>
/// IT ADDS NO TEXTURE STATE OF ITS OWN. The pipeline already swaps an enhanced image into the very
/// same <c>ImageTexture</c> every material holds, and <see cref="Engine_TexEnhance.SetEnabled"/>
/// reverts them all by reloading the base from the disk cache (and re-applies from the cache on the
/// way back). So this is only the decision of whether a press may act and which way it goes, kept
/// pure so it is testable without a Godot runtime, plus a thin <see cref="Toggle"/> that calls the
/// existing switch WITHOUT persisting: the player's `texture_upscaling_enabled` setting is never
/// touched, and the next launch enhances again.
///
/// DIRECT3D 12 IS EXCLUDED. Switching between the two forms changes a texture's size, and on D3D12
/// <see cref="Engine_TexLibrary"/> deliberately skips that live replace (replacing an in-use texture's
/// resource under bound descriptor tables can fault the queue; see Engine_TextureUpload), so there the
/// flip would claim a change that never shows. The key says the comparison needs the Vulkan renderer
/// instead. UI textures, which change size too, are never flipped on any driver; only world textures are.
///
/// COST. Nothing is retained: the originals are not kept in memory (that would double a region's
/// texture memory), they are reloaded from the cache on demand and the enhanced copies are freed by
/// the in-place swap. The flip is progressive, not a stall: the revert and the re-apply are queued
/// as background jobs, and while they drain <see cref="Engine_TexLibrary.Pump"/> applies them at a raised
/// budget (about 6 ms a frame, up from 1.5 ms), Ui textures first, then the scene's. Estimated at several
/// seconds for a region's worth of textures (not measured on a 4K card), with the cap keeping frames
/// smooth; the normal cap returns by itself when the jobs are done. Textures that stream in afterwards
/// follow the current state.
/// </remarks>
public static class Engine_TexCompare
{
	/// <summary>What a press of the key does.</summary>
	public enum Outcome
	{
		/// <summary>Enhancement is off or no model is in use: nothing to compare.</summary>
		Unavailable,

		/// <summary>
		/// The renderer is Direct3D 12, where a live texture replace that changes size is deliberately not
		/// done (see <see cref="Engine_TexCompare"/>), so the flip could not be shown.
		/// </summary>
		NeedsVulkan,

		/// <summary>Enhanced textures are showing: switch to the originals.</summary>
		ShowOriginals,

		/// <summary>The originals are showing: switch back to the enhanced textures.</summary>
		ShowEnhanced,
	}

	/// <summary>Whether <paramref name="model"/> names no upscaler (the same spellings the backend factory reads as off).</summary>
	/// <param name="model">The <c>texture_upscaling_model</c> value.</param>
	public static bool ModelIsNone(string? model)
	{
		string value = (model ?? string.Empty).Trim().ToLowerInvariant();
		return value is "" or "0" or "off" or "false" or "no" or "none";
	}

	/// <summary>
	/// Whether the comparison can run: enhancement is switched on in the player's settings, a model
	/// other than none is configured, and a backend is registered. The editor never enhances.
	/// </summary>
	/// <param name="editor">True inside the Godot editor.</param>
	/// <param name="settingEnabled">The player's enhancement setting (not the runtime override: it is false while comparing).</param>
	/// <param name="model">The configured model name.</param>
	/// <param name="backendRegistered">Whether an upscaler backend is registered (it stays registered while the originals show).</param>
	/// <param name="d3d12">True on the Direct3D 12 renderer, where the flip cannot be shown.</param>
	public static bool IsAvailable(bool editor, bool settingEnabled, string? model, bool backendRegistered, bool d3d12 = false) =>
		!editor && settingEnabled && !ModelIsNone(model) && backendRegistered && !d3d12;

	/// <summary>Whether the only thing in the way is the Direct3D 12 renderer.</summary>
	public static bool BlockedByD3D12(bool editor, bool settingEnabled, string? model, bool backendRegistered, bool d3d12) =>
		d3d12 && IsAvailable(editor, settingEnabled, model, backendRegistered);

	/// <summary>The outcome of a press, from whether the comparison is available and what shows now.</summary>
	/// <param name="available">The result of <see cref="IsAvailable"/>.</param>
	/// <param name="enhancedShowing">True while enhanced textures are the ones showing.</param>
	/// <param name="blockedByD3D12">Whether Direct3D 12 is the only blocker (<see cref="BlockedByD3D12"/>).</param>
	public static Outcome Next(bool available, bool enhancedShowing, bool blockedByD3D12 = false) =>
		blockedByD3D12 ? Outcome.NeedsVulkan :
		!available ? Outcome.Unavailable : enhancedShowing ? Outcome.ShowOriginals : Outcome.ShowEnhanced;

	/// <summary>The outcome a press would have right now, read from the live texture settings.</summary>
	public static Outcome Current() =>
		Current(Engine_TextureUpload.IsD3D12Driver);

	private static Outcome Current(bool d3d12)
	{
		bool editor = Godot.Engine.IsEditorHint();
		bool setting = Engine_TexSettings.UpscaleEnabled;
		string model = Engine_TexSettings.Model;
		bool backend = Engine_TexEnhance.Backend is not null;
		return Next(
			IsAvailable(editor, setting, model, backend, d3d12), Engine_TexEnhance.Enabled,
			BlockedByD3D12(editor, setting, model, backend, d3d12));
	}

	/// <summary>
	/// Presses the key: flips the texture set and returns what happened so the caller can say so.
	/// The setting file is left alone.
	/// </summary>
	public static Outcome Toggle()
	{
		Outcome outcome = Current();
		switch (outcome)
		{
			case Outcome.ShowOriginals:
				Engine_TexEnhance.SetEnabled(false);
				break;
			case Outcome.ShowEnhanced:
				Engine_TexEnhance.SetEnabled(true);
				break;
		}

		return outcome;
	}
}
