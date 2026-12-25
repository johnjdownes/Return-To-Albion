namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Refii.Launcher;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

/// <summary>
/// The settings menu stays simple: each tab opens with a short list, fine-tuning is folded away, options that depend
/// on another come and go with it, and one area under the list explains the highlighted setting.
/// </summary>
[TestSuite]
public sealed class SettingsPanelDetailsTests
{
	[BeforeTest]
	public void StandInForAPcWithOurEngine() =>
		SettingMetadata.CapabilitiesOverride = SettingMetadata.DesktopForwardPlus | SettingCapabilities.RtxEngine | SettingCapabilities.RayTracingEngine;

	[AfterTest]
	public void BackToThisPlatform() => SettingMetadata.CapabilitiesOverride = null;

	private static Dictionary<string, string> Defaults() =>
		RuntimeCVarSet.All.GroupBy(definition => definition.Name)
			.ToDictionary(group => group.Key, group => group.First().DefaultValue, StringComparer.Ordinal);

	private static bool Shows(string key, params (string Key, string Value)[] set)
	{
		Dictionary<string, string> values = Defaults();
		foreach ((string name, string value) in set)
		{
			values[name] = value;
		}

		return SettingMetadata.IsContextuallyVisible(RuntimeCVarSet.All.First(definition => definition.Name == key), values);
	}

	/// <summary>No tab opens with a wall of settings: what most players change comes first, the rest is under Advanced.</summary>
	[TestCase]
	public void EveryTabOpensWithAShortList()
	{
		foreach (SettingsTab tab in new[] { SettingsTab.Display, SettingsTab.Graphics, SettingsTab.Audio, SettingsTab.Gameplay, SettingsTab.Controls, SettingsTab.Accessibility })
		{
			string[] first = RuntimeCVarSet.All
				.Where(definition => SettingMetadata.Classify(definition) is { Tier: SettingTier.Essential } meta && meta.Tab == tab && RuntimeConfig.ShouldShowCVar(definition) && Shows(definition.Name))
				.Select(definition => definition.Name).ToArray();
			AssertThat(first.Length).OverrideFailureMessage($"{tab} opens with {first.Length}: {string.Join(", ", first)}").IsBetween(1, 20);
		}
	}

	[TestCase]
	public void DependentSettingsFollowTheirParent()
	{
		AssertThat(Shows("vibration_strength", ("controller_vibration", "false"))).IsFalse();
		AssertThat(Shows("vibration_strength", ("controller_vibration", "true"))).IsTrue();

		// Ray Reconstruction works with DLSS alone; one already on stays in sight, so it can be turned off.
		string rays = Refii.Core.Engine_Rtx.RayReconstructionKey;
		AssertThat(Shows(rays, ("render_scaler", "fsr"))).IsFalse();
		AssertThat(Shows(rays, ("render_scaler", Refii.Core.Engine_Rtx.DlssScaler))).IsTrue();
		AssertThat(Shows(rays, ("render_scaler", "fsr"), (rays, "true"))).IsTrue();

		// An upscaler that smooths edges itself takes the other smoothing's place; one that is on stays in sight.
		AssertThat(Shows("screen_space_aa", ("render_scaler", Refii.Core.Engine_Rtx.DlssScaler), ("screen_space_aa", "off"))).IsFalse();
		AssertThat(Shows("screen_space_aa", ("render_scaler", Refii.Core.Engine_Rtx.DlssScaler), ("screen_space_aa", "fxaa"))).IsTrue();
		AssertThat(Shows("screen_space_aa", ("render_scaler", "bilinear"), ("screen_space_aa", "off"))).IsTrue();

		AssertThat(SettingMetadata.HasDependents("render_scaler")).IsTrue();
		AssertThat(SettingMetadata.HasDependents(rays)).IsFalse();
	}

	/// <summary>Every section has a stated place, so a new one is placed on purpose rather than at the end.</summary>
	[TestCase]
	public void TheMainSectionsHaveAStatedPlace()
	{
		foreach (RuntimeCVarDefinition definition in RuntimeCVarSet.All)
		{
			SettingPresentation meta = SettingMetadata.Classify(definition);
			if (meta.Tier == SettingTier.Essential && meta.Tab is SettingsTab.Display or SettingsTab.Graphics or SettingsTab.Gameplay or SettingsTab.Controls)
			{
				AssertThat(SettingMetadata.SectionRank(meta.Section)).OverrideFailureMessage($"{definition.Name}: {meta.Section}").IsLess(SettingMetadata.SectionRank("no such section"));
			}
		}
	}

	[TestCase]
	public void TheBriefSaysWhatThePresentChoiceMeans()
	{
		Dictionary<string, string> values = Defaults();
		RuntimeCVarDefinition vsync = RuntimeCVarSet.All.First(definition => definition.Name == "vsync_mode");
		values["vsync_mode"] = "off";
		SettingBrief brief = SettingHelpText.Brief(vsync, values);
		AssertThat(brief.Title).IsEqual(SettingMetadata.Label(vsync));
		AssertThat(brief.Choice).StartsWith("Off: ");
		AssertThat(brief.About).NotContains("Mailbox:");
		AssertThat(brief.About).IsNotEmpty();

		foreach (RuntimeCVarDefinition definition in RuntimeCVarSet.All)
		{
			AssertThat(SettingHelpText.Brief(definition, values).About).OverrideFailureMessage(definition.Name).IsNotEmpty();
		}
	}

	[TestCase, RequireGodotRuntime]
	public async Task HighlightingARowExplainsIt()
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var holder = new Control { Size = new Vector2(900, 700) };
		try
		{
			var panel = new SettingsPanel { Size = new Vector2(900, 700) };
			holder.AddChild(panel);
			tree.Root.AddChild(holder);
			panel.Configure(null, 16, SmartStyle.FromTheme(Colors.White, Colors.Black));
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertThat(panel.HighlightedKey).IsNull();
			AssertThat(panel.DetailsText.About).IsEqual(LauncherText.Get("settings.details.hint"));

			RuntimeCVarDefinition vsync = RuntimeCVarSet.All.First(definition => definition.Name == "vsync_mode");
			SettingInfoIcon icon = Icon(panel, vsync.Name);
			AssertThat(icon.Modulate.A).IsEqual(0f);
			((Control)icon.GetParent()).EmitSignal(Control.SignalName.MouseEntered);
			AssertThat(panel.HighlightedKey).IsEqual(vsync.Name);
			AssertThat(panel.DetailsText.Title).IsEqual(SettingMetadata.Label(vsync));
			AssertThat(panel.DetailsText.Choice).IsNotEmpty();
			AssertThat(icon.Modulate.A).IsEqual(1f);

			// The keyboard and a pad reach it the same way, and the row left goes quiet.
			SettingInfoIcon other = Icon(panel, "max_fps");
			Control slider = Under((Control)other.GetParent()).OfType<HSlider>().First();
			slider.EmitSignal(Control.SignalName.FocusEntered);
			AssertThat(panel.HighlightedKey).IsEqual("max_fps");
			AssertThat(icon.Modulate.A).IsEqual(0f);
		}
		finally
		{
			holder.QueueFree();
		}
	}

	private static SettingInfoIcon Icon(Node root, string key) =>
		Under(root).OfType<SettingInfoIcon>().First(icon => icon.SettingKey == key);

	private static IEnumerable<Node> Under(Node root) =>
		root.GetChildren().SelectMany(child => new[] { child }.Concat(Under(child)));
}
