using System;
using System.Collections.Generic;
using Refii.Core;

namespace Refii.Launcher.Core;

/// <summary>
/// Ray tracing, DLSS, Ray Reconstruction, FSR 4, Frame Generation and NVIDIA Reflex together: which of them are on, and how to turn them off
/// in one go. The launcher offers that after a crash.
/// </summary>
public static class ExperimentalGraphics
{
	/// <summary>
	/// The settings to change in <paramref name="values"/> so that none of them is on; empty when none is. DLSS and FSR 4 become
	/// FSR 2.2, which runs on every card at the same resolution. Low latency goes back to Standard only where it means Reflex.
	/// </summary>
	public static IReadOnlyDictionary<string, string> WaysOff(IReadOnlyDictionary<string, string> values)
	{
		var changes = new Dictionary<string, string>(StringComparer.Ordinal);
		void Want(string key, string off)
		{
			string now = values.TryGetValue(key, out string? stored) && stored.Length != 0 ? stored : RuntimeCVarSet.DefaultOf(key);
			if (!GraphicsPresets.SameValue(now, off))
			{
				changes[key] = off;
			}
		}

		foreach ((string key, string off) in RayTracingPresets.Values(RayTracingPresets.Off)!)
		{
			Want(key, off);
		}

		Want(Engine_Rtx.RayReconstructionKey, "false");
		Want(Engine_Rtx.LatePostKey, "false");
		Want(Engine_Rtx.FrameGenerationKey, "off");
		if (SettingMetadata.HasReflex)
		{
			Want(Engine_LowLatency.Key, Engine_LowLatency.Standard);
		}

		if (values.TryGetValue("render_scaler", out string? scaler) &&
			scaler.Trim().Trim('"').ToLowerInvariant() is Engine_Rtx.DlssScaler or Engine_Rtx.Fsr4Scaler)
		{
			changes["render_scaler"] = "fsr2";
		}

		return changes;
	}
}
