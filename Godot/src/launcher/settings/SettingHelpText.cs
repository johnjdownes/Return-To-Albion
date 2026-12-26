using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Refii.Launcher.Core;

/// <summary>A setting in a few lines: its name, what it does, what its present choice means, and its cost.</summary>
public readonly record struct SettingBrief(string Title, string About, string Choice, string Cost);

/// <summary>
/// Plain-language descriptions and per-option breakdowns shown when hovering over any setting
/// info icon or label across the launcher.
/// </summary>
public static class SettingHelpText
{
	public readonly record struct OptionHelp(string Value, string Label, string Explanation);

	/// <summary>Tooltip text for the Visual Look selector in the Graphics/Display hero card.</summary>
	public static string ForLook()
	{
		var sb = new StringBuilder();
		sb.Append("Chooses the overall lighting and tone-mapping pipeline used to draw the world (requires restarting the game if switching between Modern and Classic).");
		sb.Append("\n\nOptions:");
		sb.Append("\n\u2022 Modern (Fable) — Remastered PBR lighting and materials with Fable II's signature warm contrast curve.");
		sb.Append("\n\u2022 Modern (Filmic) — Remastered PBR lighting paired with an ACES filmic tone curve for softer bright highlights.");
		sb.Append("\n\u2022 Classic (Original) (Experimental) — Legacy 2008 Xbox 360 shaders and constants (currently experimental/broken; Modern is recommended).");
		sb.Append("\n\u2022 Custom — Shown automatically when Lighting Pipeline and Tone Curve are edited separately.");
		return sb.ToString();
	}

	/// <summary>Tooltip text for the Graphics Preset selector in the hero card.</summary>
	public static string ForGraphicsPreset() =>
		BuildOptionBlock(
			"Graphics Preset",
			"Sets your overall performance and quality tier at once without changing Visual Look or HD Enhanced Textures. Applies next launch where shader/restart settings differ.",
			OptionTables[GraphicsPresets.Key]);

	/// <summary>Tooltip text for the composite Window Mode selector on Display.</summary>
	public static string ForWindowMode()
	{
		var sb = new StringBuilder();
		sb.Append("Chooses how the game window is presented on your screen.");
		sb.Append("\n\nOptions:");
		sb.Append("\n\u2022 Windowed — Normal resizable desktop window with a title bar and border.");
		sb.Append("\n\u2022 Borderless Windowed — Fills the screen with no border and lets you Alt-Tab instantly.");
		sb.Append("\n\u2022 Exclusive Fullscreen — Gives the display exclusively to the game (Desktop only).");
		sb.Append("\n\nKey: fullscreen / borderless  |  Default: Windowed");
		return sb.ToString();
	}

	/// <summary>The composite Window Mode row in brief, at <paramref name="mode"/> ("windowed", "borderless" or "fullscreen").</summary>
	public static SettingBrief BriefWindowMode(string title, string mode) => new(
		title,
		"Chooses how the game window is presented on your screen.",
		mode switch
		{
			"borderless" => "Borderless Windowed: fills the screen with no border and lets you Alt-Tab instantly.",
			"fullscreen" => "Exclusive Fullscreen: gives the display exclusively to the game.",
			_ => "Windowed: a normal resizable window with a title bar and border.",
		},
		string.Empty);

	/// <summary>The Visual Look row in brief, at <paramref name="look"/>.</summary>
	public static SettingBrief BriefLook(string title, string look) => new(
		title,
		"Chooses how the world is lit and coloured.",
		look switch
		{
			"modern_fable" => "Modern (Fable): remastered lighting and materials with Fable II's warm contrast.",
			"modern_filmic" => "Modern (Filmic): remastered lighting and materials with softer bright highlights.",
			"classic" => "Classic (Original): the 2008 shaders. Experimental and not finished; Modern is recommended.",
			_ => "Custom: the lighting and the tone curve were set separately.",
		},
		string.Empty);

	/// <summary>The Graphics Preset row in brief, at <paramref name="preset"/>.</summary>
	public static SettingBrief BriefGraphicsPreset(string title, string preset)
	{
		OptionHelp chosen = Array.Find(OptionTables[GraphicsPresets.Key], option => option.Value == preset);
		return new SettingBrief(
			title,
			"Sets the graphics settings together: pick one that runs well, then change single settings below if you like.",
			chosen.Label is null ? string.Empty : $"{chosen.Label}: {chosen.Explanation}",
			string.Empty);
	}

	/// <summary>
	/// <paramref name="definition"/> in brief, for the panel's explanation area: what it does, what its present
	/// value means and when a change applies, and what it costs. Every other choice is in <see cref="ForSetting"/>.
	/// </summary>
	public static SettingBrief Brief(RuntimeCVarDefinition definition, IReadOnlyDictionary<string, string> values)
	{
		SettingPresentation meta = SettingMetadata.Classify(definition);
		string about = !string.IsNullOrWhiteSpace(meta.Summary) ? meta.Summary
			: Docs.TryGetValue(definition.Name, out SettingDoc? doc) ? doc.Overview
			: RuntimeSettingsModel.FormatDescription(definition);
		string current = values.TryGetValue(definition.Name, out string? value) ? value.Trim().Trim('"') : definition.DefaultValue;
		IReadOnlyList<OptionHelp> options = ResolveOptionsHelp(definition, values);
		OptionHelp chosen = options.FirstOrDefault(option => RuntimeConfig.SameValue(option.Value, current));
		string choice = chosen.Label is null || chosen.Label == chosen.Explanation ? string.Empty : $"{chosen.Label}: {chosen.Explanation}";
		string timing = definition.ApplyTiming == SettingApplyTiming.NextLevelLoad ? "Applies at the next loading screen." : string.Empty;
		return new SettingBrief(
			meta.Label,
			choice.Length == 0 ? about : WithoutChoices(about, options),
			choice.Length == 0 ? timing : timing.Length == 0 ? choice : choice + " " + timing,
			SettingMetadata.CostOf(definition.Name)?.Badge() ?? string.Empty);
	}

	/// <summary><paramref name="about"/> without the sentences that go through the choices ("Off: ..."), when others remain.</summary>
	internal static string WithoutChoices(string about, IReadOnlyList<OptionHelp> options)
	{
		string kept = string.Join(' ', System.Text.RegularExpressions.Regex.Split(about, @"(?<=\.)\s+")
			.Where(sentence => !options.Any(option => sentence.StartsWith(option.Label + ":", StringComparison.OrdinalIgnoreCase))));
		return kept.Length == 0 ? about : kept;
	}

	/// <summary>Tooltip text for Peak Brightness (nits) inside the HDR calibration modal.</summary>
	public static string ForHdrPeakNits() =>
		"Maximum brightness your HDR monitor can display, in nits. Bounds bright sun glints, explosions, and spell highlights so they don't clip.\n\n"
		+ "Range: 100 – 10,000 nits  |  Standard: 1000 nits (0 uses what the OS/display reports)\nKey: hdr_peak_nits";

	/// <summary>Tooltip text for Paper White (nits) inside the HDR calibration modal.</summary>
	public static string ForHdrReferenceNits() =>
		"Baseline brightness for normal SDR diffuse surfaces, menus, and UI text when HDR output is active, in nits.\n\n"
		+ "Range: 50 – 1,000 nits  |  Recommended: 200 nits (0 follows your OS HDR/SDR slider)\nKey: hdr_reference_nits";

	/// <summary>Plain-language help for a keyboard/mouse binding row.</summary>
	public static string ForKeybinding(RuntimeCVarDefinition definition, SettingPresentation meta)
	{
		string desc = RuntimeSettingsModel.FormatDescription(definition);
		string defVal = string.IsNullOrEmpty(definition.DefaultValue) ? "Mod default / None" : definition.DefaultValue;
		return $"{meta.Label}: {desc}\n\nClick Primary or Secondary to press a new key or mouse button (Esc cancels, Delete or right-click clears).\n\nKey: {definition.Name}  |  Default: {defVal}";
	}

	/// <summary>Plain-language help for a setting inside the Advanced Lighting &amp; Shadows dialog.</summary>
	public static string ForLightingDialogSetting(
		string cvarName,
		string title,
		string fallbackDescription,
		IReadOnlyDictionary<string, string>? values = null)
	{
		if (RuntimeCVarSet.TryGet(cvarName, out RuntimeCVarDefinition? def))
		{
			return ForSetting(def, values);
		}

		return $"{title}\n\n{fallbackDescription}\n\nKey: {cvarName}";
	}

	/// <summary>
	/// Full plain-language tooltip for any runtime CVar, explaining what it does, what each selectable
	/// option means (or numeric range/zero behaviour), its hardware cost, and when changes apply.
	/// </summary>
	public static string ForSetting(
		RuntimeCVarDefinition definition,
		IReadOnlyDictionary<string, string>? values = null)
	{
		SettingPresentation meta = SettingMetadata.Classify(definition);
		var sb = new StringBuilder();

		string overview = Docs.TryGetValue(definition.Name, out SettingDoc? doc)
			? doc.Overview
			: PickOverview(definition, meta);
		sb.Append(overview);

		IReadOnlyList<OptionHelp> options = ResolveOptionsHelp(definition, values);
		if (options.Count > 0)
		{
			sb.Append("\n\nOptions:");
			for (int i = 0; i < options.Count; i++)
			{
				sb.Append("\n\u2022 ").Append(options[i].Label).Append(" — ").Append(options[i].Explanation);
			}
		}
		else if (definition.Type == RuntimeCVarType.Bool)
		{
			sb.Append("\n\nOptions:");
			sb.Append("\n\u2022 On — Enables this feature.");
			sb.Append("\n\u2022 Off — Leaves this feature disabled.");
		}
		else if (meta.Range is { } range)
		{
			sb.Append("\n\nRange: ")
				.Append(FormatBound(range.Min, definition.Type == RuntimeCVarType.Int, range.Suffix))
				.Append(" to ")
				.Append(FormatBound(range.Max, definition.Type == RuntimeCVarType.Int, range.Suffix));
			if (range.AllowGreater)
			{
				sb.Append(" (higher values allowed)");
			}
			if (range.ZeroLabel is not null)
			{
				sb.Append("  |  0 = ").Append(range.ZeroLabel);
			}
		}

		if (SettingMetadata.CostOf(definition.Name) is { } cost)
		{
			sb.Append("\n\n").Append(cost.Describe());
		}

		string timingNote = definition.ApplyTiming switch
		{
			SettingApplyTiming.NextLaunch => "Applies on next game launch.",
			SettingApplyTiming.NextLevelLoad => "Applies on the next area/level load.",
			_ => "Applies immediately.",
		};
		string defText = string.IsNullOrEmpty(definition.DefaultValue) ? "(empty)" : definition.DefaultValue;
		sb.Append($"\n\n{timingNote}\nKey: {definition.Name}  |  Default: {defText}");
		return sb.ToString();
	}

	/// <summary>Verifies that every option in <paramref name="definition"/> has plain-language help coverage.</summary>
	internal static bool CoversAllAllowedOptions(RuntimeCVarDefinition definition)
	{
		if (definition.Name is "display_resolution" or Refii.Audio.Engine_AudioSettings.DeviceKey)
		{
			return Docs.ContainsKey(definition.Name) && ResolveOptionsHelp(definition, values: null).Count > 0;
		}

		List<RuntimeCVarOption> parsed = RuntimeSettingsModel.ParseAllowedValues(definition.AllowedValues);
		if (parsed.Count == 0)
		{
			return true;
		}

		if (definition.Name == "drs_target_fps")
		{
			return OptionTables.ContainsKey("drs_target_fps");
		}

		if (definition.Name == "dynamic_sky_time_of_day")
		{
			return OptionTables.ContainsKey("dynamic_sky_time_of_day");
		}

		if (!OptionTables.TryGetValue(definition.Name, out OptionHelp[]? table))
		{
			return false;
		}

		for (int i = 0; i < parsed.Count; i++)
		{
			string val = parsed[i].Value;
			bool found = false;
			for (int j = 0; j < table.Length; j++)
			{
				if (string.Equals(table[j].Value, val, StringComparison.OrdinalIgnoreCase) &&
					!string.IsNullOrWhiteSpace(table[j].Explanation))
				{
					found = true;
					break;
				}
			}
			if (!found)
			{
				return false;
			}
		}

		return true;
	}

	private static IReadOnlyList<OptionHelp> ResolveOptionsHelp(
		RuntimeCVarDefinition definition,
		IReadOnlyDictionary<string, string>? values)
	{
		if (OptionTables.TryGetValue(definition.Name, out OptionHelp[]? explicitList))
		{
			// The ones this engine offers, as the setting's own list does.
			OptionHelp[] offered = Array.FindAll(explicitList, option => SettingMetadata.OffersOption(definition.Name, option.Value));
			return definition.Name == Refii.Core.Engine_LowLatency.Key && SettingMetadata.HasReflex
				? Array.ConvertAll(offered, option => Refii.Core.Engine_LowLatency.ReflexMode(option.Value) == 0
					? option
					: option with { Explanation = option.Explanation + " Also uses NVIDIA Reflex on GeForce cards, which helps most when the card is the limit." })
				: offered;
		}

		if (definition.Name == "display_resolution")
		{
			return new[]
			{
				new OptionHelp("native", "Match Window", "Matches the internal 3D base resolution to your live window size."),
				new OptionHelp("size", "Fixed Size (e.g. 1920x1080)", "Sets the window resolution (chosen sizes fit the active Aspect Ratio)."),
			};
		}

		if (definition.Name == Refii.Audio.Engine_AudioSettings.DeviceKey)
		{
			return new[]
			{
				new OptionHelp("Default", "Default", "Automatically follows your operating system's active audio output device."),
				new OptionHelp("named", "Specific Device", "Pins audio output to the selected speakers or headphones (falls back cleanly if unplugged)."),
			};
		}

		if (values is not null)
		{
			List<RuntimeCVarOption> dynamicOpts = RuntimeSettingsModel.OptionsFor(definition, values);
			if (dynamicOpts.Count > 0)
			{
				return dynamicOpts
					.Select(o => new OptionHelp(o.Value, o.Label, o.Label))
					.ToArray();
			}
		}

		return Array.Empty<OptionHelp>();
	}

	private static string PickOverview(RuntimeCVarDefinition definition, SettingPresentation meta)
	{
		string formattedDesc = RuntimeSettingsModel.FormatDescription(definition);
		if (!string.IsNullOrWhiteSpace(meta.Summary) && !formattedDesc.StartsWith(meta.Summary, StringComparison.Ordinal))
		{
			return $"{meta.Summary} {formattedDesc}";
		}

		return !string.IsNullOrWhiteSpace(formattedDesc) ? formattedDesc : meta.Label;
	}

	private static string BuildOptionBlock(string title, string overview, IReadOnlyList<OptionHelp> options)
	{
		var sb = new StringBuilder();
		sb.Append(overview);
		if (options.Count > 0)
		{
			sb.Append("\n\nOptions:");
			for (int i = 0; i < options.Count; i++)
			{
				sb.Append("\n\u2022 ").Append(options[i].Label).Append(" — ").Append(options[i].Explanation);
			}
		}
		return sb.ToString();
	}

	private static string FormatBound(double val, bool isInt, string suffix)
	{
		string num = isInt
			? ((int)Math.Round(val)).ToString(CultureInfo.InvariantCulture)
			: val.ToString("0.##", CultureInfo.InvariantCulture);
		return num + suffix;
	}

	private static OptionHelp O(string value, string label, string explanation) =>
		new(value, label, explanation);

	private static readonly Dictionary<string, OptionHelp[]> OptionTables = new(StringComparer.Ordinal)
	{
		[GraphicsPresets.Key] = new[]
		{
			O("ultra_low", "Ultra Low", "Uses Ultra Low unshaded leaves, cut-outs, and shadowless lighting for integrated or low-power GPUs."),
			O("low", "Low", "Uses Lite surface shaders, compact shadows, distant tree billboards, and reduced foliage for high frame rates."),
			O("balanced", "Balanced", "Full surface shaders, volumetric fog, 2048 sun shadows, and 2 shadowing lamps — built for smooth 60 FPS play."),
			O("high", "High", "Enables Temporal AA, real-time SDFGI global illumination, 4096 sun shadows, and parallax occlusion mapping."),
			O("ultra", "Ultra", "Full-resolution SDFGI, 8192 sun shadows, 8 shadowing lamps, BC7 textures, POM + Sun Self-Shadow, and furthest draw distances."),
			O("custom", "Custom", "Shown automatically when any setting belonging to a preset is adjusted individually."),
		},

		["display_aspect"] = new[]
		{
			O("16:9", "16:9", "Standard widescreen monitors and TVs (e.g. 1280x720, 1920x1080, 2560x1440, 3840x2160)."),
			O("16:10", "16:10", "Tall widescreen laptops and displays such as Steam Deck (1280x800, 1920x1200)."),
			O("4:3", "4:3", "Classic square monitors and CRT resolutions."),
			O("21:9", "21:9", "Ultrawide displays (2560x1080, 3440x1440, 3840x1600)."),
			O("32:9", "32:9", "Super-ultrawide dual-monitor displays (3840x1080, 5120x1440)."),
		},

		["ui_text_style"] = new[]
		{
			O("console", "Xbox 360", "Draws menu and HUD letters snapped to whole pixels with crisp 360-style alpha blending."),
			O("smooth", "Smooth", "Draws smooth modern font antialiasing with slightly softer edges."),
		},

		["vsync_mode"] = new[]
		{
			O("mailbox", "Mailbox", "Shows the newest completed frame without tearing or halving FPS on slight dips (if supported by your GPU/driver)."),
			O("on", "On", "Waits strictly for every display refresh — eliminates tearing, adds latency, and drops to half refresh if a frame misses."),
			O("adaptive", "Adaptive", "Syncs frames when hitting target FPS and allows brief tearing instead of stuttering if FPS drops (Vulkan only)."),
			O("off", "Off", "Presents frames immediately with lowest input lag, though screen tearing may be visible."),
		},

		[Refii.Core.Engine_LowLatency.Key] = new[]
		{
			O("standard", "Standard", "Allows up to 27 ms smoothing buffer so late game ticks stay fluid without visible hitches."),
			O("low", "Low", "Shrinks smoothing margin to 13 ms for quicker visual response while keeping threaded rendering."),
			O("ultra", "Ultra", "Shrinks margin to 7 ms and disables separate render thread on next launch for minimal input latency (needs CPU headroom)."),
		},

		["rendering_driver"] = new[]
		{
			O("d3d12", "Direct3D 12", "Microsoft DirectX 12 backend (Windows only; required for HDR display output)."),
			O("vulkan", "Vulkan", "Cross-platform Vulkan backend (supports Adaptive VSync and RenderDoc captures)."),
		},

		[Refii.Game.GamePerfOverlay.ModeKey] = new[]
		{
			O("compact", "Compact", "Single compact line showing FPS, frame time, and 1% lows."),
			O("detailed", "Detailed", "Full breakdown of FPS, CPU/GPU frame times, draw calls, and VRAM."),
			O("graph", "Graph", "Live scrolling frame-time graph alongside average, 1% low, and 0.1% low FPS."),
		},

		[Refii.Game.GamePerfOverlay.CornerKey] = new[]
		{
			O("top_left", "Top Left", "Places the performance overlay in the top-left corner."),
			O("top_right", "Top Right", "Places the performance overlay in the top-right corner."),
			O("bottom_left", "Bottom Left", "Places the performance overlay in the bottom-left corner."),
			O("bottom_right", "Bottom Right", "Places the performance overlay in the bottom-right corner."),
		},

		[Refii.Core.Engine_DynamicResolution.TargetKey] = new[]
		{
			O("0", "Auto", "Automatically targets your Frame Rate Limit if set, or your display's refresh rate otherwise."),
			O("30", "30 – 240 FPS", "Holds the chosen target FPS (30, 40, 45, 50, 60, 72, 75, 90, 100, 120, 144, 165, 180, 200, or 240) by adjusting 3D scale."),
		},

		["msaa"] = new[]
		{
			O("0", "Off", "Disables hardware multisampling (lowest GPU bandwidth cost)."),
			O("2", "2x", "Light geometry edge smoothing."),
			O("4", "4x", "Balanced hardware edge smoothing."),
			O("8", "8x", "Maximum hardware edge smoothing at high GPU bandwidth and VRAM cost."),
		},

		["screen_space_aa"] = new[]
		{
			O("off", "Off", "Disables post-process edge smoothing."),
			O("fxaa", "FXAA", "Fast single-pass anti-aliasing that smooths jagged edges with slight overall softness."),
			O("smaa", "SMAA", "Higher-quality morphological edge smoothing that keeps sharper texture detail than FXAA."),
		},

		["render_scaler"] = new[]
		{
			O("bilinear", "Bilinear", "Standard smooth hardware scaling; also used for native 100% and supersampling (>100%)."),
			O("fsr", "FSR 1.0", "AMD spatial upscaling with edge sharpening (works only when rendering below 100%)."),
			O("fsr2", "FSR 2.2", "AMD temporal upscaling and reconstruction across frames (also acts as temporal AA at 100% Native)."),
			O("dlss", "NVIDIA DLSS", "NVIDIA's trained upscaler for RTX cards (Native is DLAA). Uses FSR 2.2 where the card or driver cannot."),
			O("fsr4", "AMD FSR 4", "AMD's trained upscaler on recent Radeon cards, FSR 3.1 on any other card. Uses FSR 2.2 where neither runs."),
			O("nearest", "Nearest", "Sharp pixel-duplicated scaling without blurring (works only below 100%)."),
		},

		["fsr_quality"] = new[]
		{
			O("custom", "Custom (3D Render Scale)", "Follows whatever percentage is set on the 3D Render Scale slider."),
			O("native", "Native (100%)", "Full resolution: the upscaler only smooths edges (no effect under FSR 1.0)."),
			O("ultra_quality", "Ultra Quality (77%)", "Highest-fidelity sub-native preset (1.3x upscale)."),
			O("quality", "Quality (67%)", "Balanced quality preset (1.5x upscale)."),
			O("balanced", "Balanced (59%)", "Performance-oriented preset (1.7x upscale)."),
			O("performance", "Performance (50%)", "Half-axis internal resolution (2x upscale) for big FPS gains."),
			O("ultra_performance", "Ultra Performance (33%)", "Lowest internal resolution (3x upscale) for high-DPI/4K screens on slower GPUs."),
		},

		[Refii.Core.Engine_Rtx.FrameGenerationKey] = new[]
		{
			O("off", "Off", "Shows only the frames the game draws."),
			O("2x", "2x", "One generated frame after each drawn one (RTX 40 cards and newer)."),
			O("3x", "3x", "Two generated frames after each drawn one (RTX 50 cards)."),
			O("4x", "4x", "Three generated frames after each drawn one (RTX 50 cards), for very fast displays."),
		},

		[Refii.Core.Engine_Rtx.PresetKey] = new[]
		{
			O("off", "Off", "Light, shadows and reflections are drawn without rays, as before."),
			O("low", "Low", "Sun and lamp shadows and the shade in corners, with the fewest rays."),
			O("medium", "Medium", "Adds reflections, water, leaf shadows and lamp shafts."),
			O("high", "High", "Adds bounced light and traces the most rays for everything."),
			O("custom", "Custom", "Shown automatically when the single effects are changed one by one."),
		},

		[Refii.Core.Engine_Rtx.SunShadowsKey] = new[]
		{
			O("off", "Off", "The sun's shadows come from shadow maps, as before."),
			O("low", "Low", "Fewest rays: grainier soft edges, cheapest."),
			O("medium", "Medium", "Smoother soft edges at a moderate cost."),
			O("high", "High", "Most rays: the cleanest soft edges."),
		},

		[Refii.Core.Engine_Rtx.LampShadowsKey] = new[]
		{
			O("off", "Off", "Lamps cast their live shadows from shadow cubes, as before."),
			O("low", "Low", "Fewest rays: softer and slower to follow changes, cheapest."),
			O("medium", "Medium", "Steadier shadows at a moderate cost."),
			O("high", "High", "Most rays: the cleanest picture."),
		},

		[Refii.Core.Engine_Rtx.AmbientOcclusionKey] = new[]
		{
			O("off", "Off", "The shade in corners comes from the screen-space search, as before."),
			O("low", "Low", "Fewest rays: softer and slower to follow changes, cheapest."),
			O("medium", "Medium", "Steadier shade at a moderate cost."),
			O("high", "High", "Most rays: the cleanest picture."),
		},

		[Refii.Core.Engine_Rtx.BouncedLightKey] = new[]
		{
			O("off", "Off", "Bounced light comes from the global illumination alone, as before."),
			O("low", "Low", "Fewest rays: softer and slower to follow changes, cheapest."),
			O("medium", "Medium", "Steadier light at a moderate cost."),
			O("high", "High", "Most rays: the cleanest picture."),
		},

		[Refii.Core.Engine_Rtx.ReflectionsKey] = new[]
		{
			O("off", "Off", "Surfaces keep the painted reflections they shipped with."),
			O("low", "Low", "Fewest rays: softer and slower to follow changes, cheapest."),
			O("medium", "Medium", "Sharper reflections at a moderate cost."),
			O("high", "High", "Most rays: the cleanest picture."),
		},

		["anisotropic_filtering"] = new[]
		{
			O("0", "Off", "Disables anisotropic filtering; slanted roads and floors blur quickly with distance."),
			O("2", "2x", "Very light texture sharpening at shallow angles."),
			O("4", "4x", "Balanced default sharpening on cobbles, floors, and paths."),
			O("8", "8x", "Sharp ground and floor textures at wide angles."),
			O("16", "16x", "Maximum clarity on roads and surfaces at shallow angles with minimal modern GPU cost."),
		},

		["texture_upscaling_model"] = new[]
		{
			O("resample", "resample", "Fast built-in classical image filter with clean, faithful texture detail."),
			O("realesrgan", "realesrgan", "Neural AI upscaler using downloaded/local weights (falls back to resample if models are missing)."),
		},

		["texture_compression_quality"] = new[]
		{
			O("standard", "Standard", "Compresses enhanced textures as BC1/BC3 for half the VRAM of BC7."),
			O("high", "High (BC7)", "Uses BC7 compression to avoid colour banding on smooth gradients at double opaque texture VRAM (Desktop only)."),
		},

		["texture_upscaling_when"] = new[]
		{
			O("boot", "boot", "Enhances textures behind the startup screen so areas look sharp immediately upon loading."),
			O("play", "play", "Enhances textures on demand during gameplay (shorter startup, brief sharpening pop-in on first view)."),
			O("off", "off", "Disables texture upscaling everywhere while leaving cached settings intact."),
		},

		[Refii.Models.Engine_ParallaxQuality.Key] = new[]
		{
			O("off", "Off", "Draws close-up cobblestone, brick, and wood planks flat."),
			O("offset", "Offset", "Fast single-sample depth shift matching the classic remastered surface relief."),
			O("pom", "POM", "Marches through height maps so raised stones and bricks realistically occlude lower crevices (Modern Full shaders only)."),
			O("pom_shadow", "POM + Shadow", "Adds sun self-shadowing inside cobblestone and brick crevices (highest close-range pixel cost; Modern Full shaders only)."),
		},

		["lighting_preset"] = new[]
		{
			O("performance", "Performance", "45m lamp reach, 30m lamp shadows, 2048 ground AO & static shadows — fast in dense towns."),
			O("balanced", "Balanced", "65m lamp reach, 50m lamp shadows, 4096 ground AO, 2048 static shadows."),
			O("quality", "Quality", "85m lamp reach, 70m lamp shadows, 8192 ground AO, 4096 static shadows."),
			O("custom", "Custom", "Shown automatically when lighting ranges or map sizes are edited individually."),
		},

		["colour_grading"] = new[]
		{
			O("original", "Original", "Neutral pass-through matching shipped colours (Modern mode only)."),
			O("natural", "Natural", "Slightly toned-down saturation with balanced white point and gentle contrast."),
			O("storybook", "Storybook", "Warmer highlights, slightly richer colour, and soft highlight roll-off."),
			O("muted", "Muted", "Cooler, desaturated palette with deeper shadows."),
		},

		["sun_shadow_splits"] = new[]
		{
			O("2", "2 Cascades (Lower GPU load)", "Splits directional shadows into 2 cascades — cuts shadow geometry work significantly."),
			O("4", "4 Cascades (Crisper near shadows)", "Splits directional shadows into 4 cascades for sharper shadows near and far."),
		},

		["sun_shadow_map"] = new[]
		{
			O("1024", "1024 x 1024 (Mobile)", "Compact low-res sun shadow map suited for phones or entry GPUs."),
			O("2048", "2048 x 2048 (Performance)", "Sharp enough for 1080p play with good GPU performance."),
			O("4096", "4096 x 4096 (Standard)", "Crisp sun shadow edges for standard desktop displays."),
			O("8192", "8192 x 8192 (Ultra)", "Ultra-fine sun shadows tailored for 4K displays at high VRAM/GPU cost."),
		},

		["sun_shadow_filter"] = new[]
		{
			O("0", "Hard", "Unfiltered crisp pixelated shadow edges (cheapest)."),
			O("1", "Soft Very Low", "Minimal shadow edge softening."),
			O("2", "Soft Low", "Light soft shadow edges."),
			O("3", "Soft Medium", "Smooth balanced shadow edges (default)."),
			O("4", "Soft High", "Very smooth shadow edges for high-quality presets."),
			O("5", "Soft Ultra", "Maximum shadow filter smoothness at higher shader cost."),
		},

		["tree_shadow_reach"] = new[]
		{
			O("full", "Full Cascade Depth (recommended)", "Trees cast shadows across the entire Sun Shadow Distance."),
			O("stated", "Stated Range (authentic 360)", "Stops tree shadows at each tree's original Xbox 360 distance, saving shadow draw calls."),
		},

		["sdfgi_quality"] = new[]
		{
			O("auto", "Auto", "Uses balanced engine defaults (8 rays, 30-frame settle, 4-frame light update)."),
			O("low", "Low", "8 rays, slow update rate — lowest GI GPU load."),
			O("medium", "Medium", "16 rays, 20-frame settle — cleaner indirect light."),
			O("high", "High", "32 rays, 15-frame settle — responsive, low-noise bounced light."),
			O("ultra", "Ultra", "64 rays updating every frame — minimal noise at highest GPU cost."),
		},

		["water_quality"] = new[]
		{
			O("low", "Low", "Fast sky-dome reflections and 2-octave ripples (also used in Classic lighting)."),
			O("balanced", "Balanced", "Adds planar reflections, contact SSR, 3-octave normals, and underwater clarity."),
			O("high", "High", "Higher-resolution planar reflections, rain ripples, and sharper shoreline foam."),
			O("ultra", "Ultra", "Maximum reflection resolution and full water detail."),
		},

		[Refii.Lighting.Engine_BakePolicy.Key] = new[]
		{
			O("true", "Before playing", "Bakes every area's lamp shadows and ground AO up front (~2.5 GB disk) for stutter-free play."),
			O("while_playing", "While playing", "Bakes each area once the first time you enter it (short load stutter on first visit)."),
			O("false", "Off", "Skips baking completely and uses zero extra disk space."),
		},

		["static_shadow_resolution"] = new[]
		{
			O("2048", "2048 (Default)", "Balanced 6x6 baked fixture shadow atlas (lowest VRAM)."),
			O("4096", "4096 (High)", "Crisp 8x8 baked fixture shadow atlas."),
			O("8192", "8192 (Ultra)", "Ultra-sharp 8x8 atlas using substantially more VRAM."),
		},

		["terrain_ao_resolution"] = new[]
		{
			O("2048", "2048 (Performance)", "Coarser 2D ground contact AO map — fast bake, lowest VRAM (SSAO Auto traces half-res)."),
			O("4096", "4096 (Balanced)", "Balanced 2D ground contact AO map (SSAO Auto traces half-res)."),
			O("8192", "8192 (Quality)", "Very crisp ground contact AO map (causes SSAO Auto to trace at full resolution)."),
		},

		["ssao_quality"] = new[]
		{
			O("auto", "Auto", "Follows Ground Contact AO Resolution (full-res at 8192, half-res otherwise)."),
			O("low", "Low", "Half resolution with 2 directions x 3 steps — fastest GTAO."),
			O("medium", "Medium", "Half resolution with 3 directions x 3 steps."),
			O("high", "High", "Half resolution with 4 directions x 5 steps — high quality at ~1/4 of Full's 4K cost."),
			O("full", "Full", "Full native resolution with 4 directions x 5 steps — sharpest crevices at high GPU cost."),
		},

		["shaft_quality"] = new[]
		{
			O("auto", "Auto", "Traces light shafts in 8 steps."),
			O("fine", "Fine", "Increases to 12 steps when shafts run at quarter resolution (1440p+ or <4096 sun map) to preserve detail."),
		},

		["lighting_model"] = new[]
		{
			O("modern", "Modern", "Remastered PBR lighting, live sky ambient, GI, SSAO, and modern post-processing."),
			O("classic", "Classic", "Translated 2008 Xbox 360 shaders and lighting constants (next launch)."),
		},

		["modern_tone_curve"] = new[]
		{
			O("fable", "Fable (Stylised HDR + CDF contrast)", "Restores Fable II's stylized contrast curve, highlight shoulder, and shadow toe."),
			O("filmic", "Filmic (Interiors only)", "Applies ACES filmic tone curve indoors and keeps Fable styling outdoors."),
			O("all", "All (Filmic everywhere)", "Applies ACES filmic tone mapping indoors and outdoors."),
		},

		["dynamic_sky_weather"] = new[]
		{
			O("theme", "theme", "Lets each region choose weather dynamically from its authored theme."),
			O("clear", "clear", "Forces bright clear skies."),
			O("partlycloudy", "partlycloudy", "Forces scattered fair-weather clouds."),
			O("cloudy", "cloudy", "Forces thick cloud cover."),
			O("overcast", "overcast", "Forces heavy grey overcast skies."),
			O("rain", "rain", "Forces steady rainfall."),
			O("storm", "storm", "Forces heavy rain, wind, and lightning."),
			O("snow", "snow", "Forces snowfall."),
			O("fog", "fog", "Forces thick atmospheric mist/fog."),
			O("lightrain", "lightrain", "Forces light drizzle."),
			O("lightsnow", "lightsnow", "Forces light flurries."),
			O("blizzard", "blizzard", "Forces intense driving snowstorm."),
		},

		["dynamic_sky_time_of_day"] = new[]
		{
			O("auto", "auto", "Follows the game's natural day/night clock."),
			O("0..23", "0 – 23 (Hour of Day)", "Locks the procedural sky to that hour (0 = midnight, 6 = dawn, 12 = noon, 18 = dusk)."),
		},

		["dynamic_sky_aurora"] = new[]
		{
			O("auto", "auto", "Gives each clear night roughly a 10% chance to display aurora."),
			O("on", "on", "Shows aurora every night when Dynamic Sky is enabled."),
			O("off", "off", "Never draws night aurora."),
		},

		[Refii.Models.Engine_ShaderVariant.Key] = new[]
		{
			O("full", "Full", "Full feature shaders including parallax relief, skin scattering, surface weather, and cloud shadows."),
			O("lite", "Lite", "Compiles out heavy features to reduce GPU registers while keeping the scene look consistent."),
			O("lite_flat", "Lite (Flat Ground)", "Lite shaders plus terrain normal/cavity maps compiled out for extra fill-rate speed."),
			O("ultra_low", "Ultra Low", "Maximally simplified leaf, cut-out, and prop shaders for weak/integrated GPUs."),
		},

		["lite_material_folds_low_ram"] = new[]
		{
			O("off", "Off", "Disables material-flag shader folding in low-RAM mode to save native shader memory."),
			O("const", "No extra builds", "Folds only switches shared across all materials."),
			O("normal", "With the normal map", "Includes normal-map presence folds while limiting variant count."),
			O("all", "All", "Folds every fixed material flag into dedicated shader variants (best GPU speed)."),
		},

		[Refii.Models.Engine_GroundShading.Key] = new[]
		{
			O("full", "Full", "Evaluates ground contact shadow on every pixel."),
			O("near", "Near the ground", "Skips ground contact lookup on surfaces more than 1 m above the ground (same look, faster)."),
			O("fast", "Fast", "Evaluates ground contact on object vertices instead of pixels."),
			O("fastest", "Fastest", "Evaluates ground contact at vertices on both objects and terrain."),
			O("off", "Off", "Disables baked ground contact shading in Lite Modern shaders."),
		},

		[Refii.Models.Engine_ShaderVariant.NormalMapsKey] = new[]
		{
			O("full", "Full", "Uses each model's stored vertex tangents (highest bump accuracy)."),
			O("direct", "Direct", "Samples normal maps with simplified tangent handling."),
			O("fast", "Fast", "Computes screen-space tangents in pixel shaders instead of reading vertex tangents."),
			O("off", "Off", "Omits normal maps on Lite models completely (fastest, flat surfaces)."),
		},

		[Refii.Level.Engine_AtmosphereExtinctionLut.FogKey] = new[]
		{
			O("full", "Full", "Evaluates the complete analytical fog formula per pixel."),
			O("lean", "Lean", "Streamlined exact fog calculation with unused branches removed."),
			O("table", "Table", "Looks up fog transmittance in a 1D LUT (fastest under Modern lighting; acts as Lean under Classic)."),
		},

		[Refii.Models.Engine_CharacterShading.NormalMapsKey] = new[]
		{
			O("full", "As the world", "Uses standard vertex tangents on character clothing and skin."),
			O("fast", "Fast", "Derives character normal-map tangents per pixel on Lite builds."),
		},

		[Refii.Models.Engine_CharacterShading.GroundAoKey] = new[]
		{
			O("near", "As objects", "Checks ground contact near every character surface."),
			O("origin", "From the feet", "Estimates ground contact from height above character origin."),
			O("off", "Off", "Drops ground contact shadow on characters."),
		},

		[Refii.Models.Engine_FlatCutouts.DebugKey] = new[]
		{
			O("off", "Off", "Normal cut-out foliage and hedge rendering."),
			O("opaque", "Opaque", "Diagnostic: draws cut-outs without alpha discard."),
			O("depth_only", "Depth only", "Diagnostic: depth prepass visualization."),
			O("hidden", "Hidden", "Diagnostic: hides cut-outs to isolate GPU cost."),
		},

		[Refii.Core.Engine_LevelCaches.RegionCacheBudgetKey] = new[]
		{
			O("auto", "Auto", "Keeps ~256 MB on D3D12 or ~512 MB on Vulkan across area transitions when VRAM allows."),
			O("0", "Off (clear at each region)", "Clears cached world textures on every area change to minimize VRAM usage."),
			O("256", "256 MB", "Retains up to 256 MB of shared textures between areas."),
			O("512", "512 MB", "Retains up to 512 MB of shared textures between areas."),
			O("1024", "1 GB", "Retains up to 1 GB for instant re-entry on 8 GB+ GPUs."),
			O("2048", "2 GB", "Retains up to 2 GB across regions for high-VRAM GPUs."),
		},

		[Refii.Core.Engine_VramPressure.TierKey] = new[]
		{
			O("auto", "Auto", "Upscales to full target size while VRAM is free and steps down cleanly near 80%/95% GPU memory."),
			O("full", "Full", "Always allocates full upscaled dimensions regardless of VRAM headroom."),
			O("tight", "Tight (half size)", "Halves upscaled world texture dimensions to conserve VRAM."),
			O("source", "Original size", "Keeps new world textures at original shipped dimensions."),
		},

		[Refii.Entities.Engine_EntityPropLevers.BatchesKey] = new[]
		{
			O("auto", "Auto", "Uses large prop batches when beneficial."),
			O("off", "Off", "Draws each placed object independently (more draw calls, simpler culling)."),
			O("on", "On", "Merges still objects into large batches to reduce draw calls."),
			O("cells", "Cells", "Groups still objects into spatial square cells sized by Object Group Size."),
		},

		[Refii.Core.Engine_MemoryTier.LowRamModeKey] = new[]
		{
			O("auto", "Auto", "Turns low-memory optimizations on automatically below 7 GB system RAM."),
			O("on", "On", "Forces low-memory caches and on-demand UI construction."),
			O("off", "Off", "Keeps standard desktop/high-RAM caches."),
		},

		[Refii.AndroidRuntime.AndroidLoadPlacement.Key] = new[]
		{
			O("off", "Off", "Lets the OS schedule threads normally during level loading."),
			O("workers", "Workers", "Pins background build workers to big cores during loads."),
			O("workers_main", "Workers and main thread", "Pins both workers and the main thread to big cores while loading."),
		},

		[Refii.Audio.Engine_AudioSettings.DynamicRangeKey] = new[]
		{
			O("home_theater", "Home theatre", "Full uncompressed dynamic range between quiet whispers and loud combat."),
			O("headphones", "Headphones", "Light compression tailored for headphones."),
			O("night", "Night mode", "Boosts quiet dialogue and tames loud booms for late-night play."),
		},

		[Refii.Core.Engine_PhotoMode.SupersampleKey] = new[]
		{
			O("1", "1x", "Saves Photo Mode shots at screen resolution."),
			O("2", "2x", "Saves ultra-sharp supersampled 2x photos (4x on 1080p = 4K)."),
			O("4", "4x", "Saves maximum-resolution 4x supersampled photos (capped at 8K desktop / 4K mobile)."),
		},

		[Refii.Ui.Engine_AchievementToastMode.Key] = new[]
		{
			O("full", "Toast and chime", "Shows the unlock banner and plays the achievement sound."),
			O("silent", "Toast only", "Shows the unlock banner silently without a chime."),
			O("off", "Off", "Hides achievement popups (unlocks are still saved)."),
		},

		["lighting_debug_view"] = new[]
		{
			O("0", "Off", "Normal full-frame rendering."),
			O("1", "Bake and ambient only", "Shows only baked lightmaps/vertex colour and ambient light."),
			O("2", "Direct light only", "Shows only live directional and placed lights."),
			O("3", "Raw albedo", "Displays unshaded surface colour textures."),
			O("4", "Normal-map darkening", "Shows normal-map micro-shadowing diagnostics."),
			O("5", "Bake mode", "Visualizes which bake mode each surface uses."),
			O("6", "Sun shadow term", "Visualizes the sun shadow mask."),
			O("7", "Sun NdotL (signed)", "Visualizes raw sun surface facing dot product."),
			O("8", "View-space normal", "Displays view-space surface normals."),
			O("9", "Direct light on white", "Displays direct lighting isolated on flat white surfaces."),
			O("10", "Front/back facing", "Highlights triangle front/back orientation."),
			O("11", "Ambient occlusion", "Isolates combined baked and screen-space AO."),
		},

		[Refii.Core.Engine_Accessibility.ColorblindModeKey] = new[]
		{
			O("off", "Off", "No colour vision correction applied."),
			O("protanopia", "Protanopia (red)", "Adjusts colours to separate red/green confusion for red-blindness."),
			O("deuteranopia", "Deuteranopia (green)", "Adjusts colours to separate red/green confusion for green-blindness."),
			O("tritanopia", "Tritanopia (blue)", "Adjusts colours to separate blue/yellow confusion."),
		},

		[Refii.Core.Engine_Accessibility.SubtitleSizeKey] = new[]
		{
			O("small", "Small", "Compact subtitle text."),
			O("default", "Default", "Standard readable subtitle size."),
			O("large", "Large", "Enlarged subtitle text."),
			O("larger", "Larger", "Extra-large subtitle text for couch/handheld readability."),
		},

		[Refii.Core.Engine_Accessibility.SubtitleBackdropKey] = new[]
		{
			O("off", "Off", "No shaded box behind subtitles."),
			O("light", "See-through", "Translucent dark panel behind subtitle lines."),
			O("solid", "Solid", "Nearly opaque dark panel for maximum text contrast."),
		},

		[Refii.Core.Engine_ControllerOptions.GyroModeKey] = new[]
		{
			O("off", "Off", "Disables gyroscope camera aiming."),
			O("aim", "While aiming", "Activates gyro camera turning only while aiming in ranged/magic/first-person view."),
			O("always", "Always", "Keeps gyro camera turning active throughout normal movement."),
		},

		[Refii.Core.Engine_ControllerOptions.LightbarKey] = new[]
		{
			O("off", "Off", "Leaves the controller lightbar at default/off."),
			O("health", "Health", "Shifts DualSense / DualShock 4 lightbar colour with remaining health."),
			O("morality", "Morality", "Tints DualSense / DualShock 4 lightbar to reflect Hero purity/corruption."),
		},

		[Refii.Camera.Engine_CameraScreens.ModeKey] = new[]
		{
			O("shared", "Shared screen", "Original Fable II tether where both players share one camera."),
			O("split", "Split screen", "Always gives each co-op player their own independent camera half."),
			O("hybrid", "Split when apart", "Shares one screen when close and automatically splits when players walk apart."),
		},

		[Refii.Game.GameSplitView.OrientationKey] = new[]
		{
			O("vertical", "Vertical (side by side)", "Player 1 on the left half, Player 2 on the right half."),
			O("horizontal", "Horizontal (top and bottom)", "Player 1 on the top half, Player 2 on the bottom half."),
		},

		["glyph_style"] = new[]
		{
			O("auto", "Automatic (follow the controller)", "Detects Xbox, PlayStation, or Switch controllers per player automatically."),
			O("xbox", "Xbox", "Always displays Xbox button icons (A/B/X/Y)."),
			O("playstation", "PlayStation", "Always displays PlayStation symbols."),
			O("switch", "Switch", "Always displays Nintendo Switch button icons."),
		},

		["log_level"] = new[]
		{
			O("trace", "trace", "Extremely detailed per-event logging (huge log files)."),
			O("debug", "debug", "Developer diagnostic messages plus normal logs."),
			O("info", "info", "Standard informational messages, warnings, and errors."),
			O("warn", "warn", "Logs only warnings and errors."),
			O("error", "error", "Logs errors only."),
			O("critical", "critical", "Logs critical failures only."),
			O("off", "off", "Disables runtime file logging."),
		},

		["present_effect"] = new[]
		{
			O("bilinear", "Bilinear", "Standard smooth bilinear image filter for final presenter output."),
		},

		["resolution"] = new[]
		{
			O("custom", "Custom", "Uses the manual guest video_mode_width and video_mode_height values."),
			O("480p", "480p", "Forces legacy 480p guest presentation preset."),
			O("540p", "540p", "Forces 540p guest presentation preset."),
			O("720p", "720p", "Forces native Xbox 360 720p presentation preset."),
			O("900p", "900p", "Forces 900p presentation preset."),
			O("1080p", "1080p", "Forces 1080p presentation preset."),
			O("1440p", "1440p", "Forces 1440p presentation preset."),
			O("1800p", "1800p", "Forces 1800p presentation preset."),
			O("2160p", "2160p", "Forces 4K (2160p) presentation preset."),
			O("4k", "4K", "Forces 4K UHD presentation preset."),
		},

		["swap_post_effect"] = new[]
		{
			O("none", "None", "No legacy guest-swap post anti-aliasing filter."),
			O("fxaa", "FXAA", "Legacy fast approximate edge smoothing during guest swap."),
			O("fxaa_extreme", "FXAA Extreme", "Stronger legacy FXAA pass on swapped guest buffers."),
		},

		["readback_resolve"] = new[]
		{
			O("none", "None", "Skips expensive GPU-to-CPU render-target readbacks (fastest)."),
			O("fast", "Fast", "Minimal GPU readback resolve when requested."),
			O("some", "Some", "Partial GPU readback resolve coverage."),
			O("full", "Full", "Full GPU render-target readback resolve (highest CPU/GPU sync cost)."),
		},

		["input_backend"] = new[]
		{
			O("sdl", "SDL", "Uses SDL controller backend supporting Xbox, PlayStation, Switch, and standard PC pads."),
			O("xinput", "XInput", "Uses native Windows XInput controller backend (Xbox controllers only)."),
		},
	};

	private static readonly Dictionary<string, SettingDoc> Docs = new(StringComparer.Ordinal)
	{
		["monitor"] = new("Selects which physical display fullscreen opens on (0 = your primary screen)."),
		["display_resolution"] = new("Selects the game's window size or base display resolution (Match Window keeps 1:1 desktop window size; presets adapt to your chosen Aspect Ratio)."),
		[Refii.Audio.Engine_AudioSettings.DeviceKey] = new("Selects which physical speaker, headset, or DAC receives game audio."),
		["max_fps"] = new("Caps the maximum rendered frames per second to save power and keep thermals steady. The game's simulation speed is unaffected."),
		["unfocused_max_fps"] = new("Caps FPS when you Alt-Tab out of the window to reduce GPU usage while the game runs in the background."),
		[Refii.Game.GameFpsCounter.Key] = new("Displays a small live frame-rate readout in the top-left corner."),
		["render_scale_percent"] = new("Controls the internal 3D rendering resolution as a percentage of window size while keeping all HUD and menu text razor-sharp."),
		[Refii.Core.Engine_DynamicResolution.EnabledKey] = new("Automatically steps 3D render scale down when the GPU falls below your target FPS and raises it back up when headroom returns. MSAA is turned off while it is on."),
		[Refii.Core.Engine_DynamicResolution.MinKey] = new("Sets the lowest 3D resolution percentage Dynamic Resolution is allowed to drop to."),
		[Refii.Core.Engine_DynamicResolution.MaxKey] = new("Sets the highest 3D resolution percentage Dynamic Resolution starts at and returns to when GPU headroom is available."),
		["fsr_sharpness"] = new("Controls AMD FSR sharpening intensity (0.0 is sharpest; higher values soften the sharpening pass)."),
		["taa"] = new("Temporal Anti-Aliasing blends jittered frames to smooth shimmering grass, edges, and specular highlights."),
		["hdr_output"] = new("Enables true high dynamic range output on compatible HDR monitors so bright sun glints and fire extend beyond SDR white."),
		["bloom_scale"] = new("Adjusts the strength of soft light glow around bright sources."),
		["lighting_preset"] = new("Quickly sets lamp lighting reach, dynamic shadow range, and ground/static shadow map resolutions together."),
		["sdfgi_enabled"] = new("Enables real-time bounced sky and surface global illumination (Forward+ Modern look only). Disabling gives a large FPS boost on weaker GPUs."),
		["gi_half_resolution"] = new("Evaluates indirect bounced lighting at half resolution for major GPU savings with minimal visual change."),
		["volumetric_fog"] = new("Enables 3D volumetric fog and light shafts streaming through mist, canopies, and windows."),
		["sun_shadows"] = new("Lets the sun and moon cast dynamic shadows across every outdoor level rather than only themes that flagged them."),
		["sun_shadow_distance"] = new("Maximum distance from the camera in metres where dynamic sun and moon shadows are drawn (0 disables them)."),
		["placed_light_shadows"] = new("Allows nearby torches, lanterns, and braziers to cast live dynamic shadows."),
		["placed_shadow_limit"] = new("Caps how many nearby lamps cast live dynamic shadows simultaneously."),
		["placed_shadow_range"] = new("Distance in metres beyond which placed torch/lamp shadows fade out."),
		["placed_light_range"] = new("Distance in metres beyond which placed torch and lamp illumination fades out."),
		["screen_space_ao"] = new("Adds real-time screen-space ambient occlusion darkening inside corners and crevices (Modern mode)."),
		["baked_ao_enabled"] = new("Enables pre-baked self-occlusion on models and cropped ground-contact shadows (Modern mode)."),
		["texture_upscaling_enabled"] = new("Enables runtime upscaling of shipped textures for sharper surfaces, UI, and terrain."),
		["texture_orm_enabled"] = new("Packs cavity occlusion, roughness, metallic, and height maps for Modern PBR materials."),
		["texture_orm_height_enabled"] = new("Derives surface height fields from normal maps into ORM alpha for parallax relief; turning off saves half the ORM VRAM."),
		[Refii.Hero.Engine_SkinSurfaces.Key] = new("Softens shadow edges and adds warm light scatter across bare skin (Modern Full shaders only)."),
		["dynamic_sky_and_weather"] = new("Replaces static skies with a live procedural sky dome featuring moving clouds, sun/moon cycles, storms, and rain/snow."),
		["dynamic_sky_lighting_override"] = new("Drives the scene's directional sun light from the procedural sky dome instead of the area's static light rig."),
		["dynamic_sky_cloud_shadows"] = new("Projects moving shadows from clouds onto the world (requires Dynamic Sky, Lighting Override, and Full shaders)."),
		["dynamic_sky_volumetric_clouds"] = new("Switches Dynamic Sky clouds from fast 2D layers to raymarched 3D volumetric clouds."),
		["dynamic_sky_surface_weather"] = new("Makes outdoor stone, roads, and roofs visibly wet in rain with puddles, or accumulate melting snow (requires Full shaders)."),
		["hdr_2d"] = new("Keeps 2D and composition render targets in 16-bit half-float precision; turning off halves colour bandwidth unless HDR display output is active."),
		["mouse_input"] = new("Enables or completely disables mouse look, menu clicking, and pointer capture."),
		["mouse_lock"] = new("Keeps the mouse cursor trapped inside the game window during active play."),
		["controller_vibration"] = new("Toggles controller and handheld rumble feedback."),
		["tracy"] = new("Enables the built-in Tracy CPU/GPU profiler starting on next launch."),
		["tracy_advanced"] = new("Adds CPU call-stack and context-switch sampling to Tracy profiler captures."),
		["renderdoc"] = new("Arms RenderDoc's Vulkan capture layer at next launch (for graphics debugging only — heavily reduces FPS)."),
	};

	private sealed record SettingDoc(string Overview);
}
