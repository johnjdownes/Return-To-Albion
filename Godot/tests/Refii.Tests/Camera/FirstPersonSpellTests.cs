namespace Refii.Tests.Camera;

using System;
using System.Collections.Generic;
using System.IO;
using GdUnit4;
using Godot;
using Refii.Camera;
using Refii.Launcher.Core;
using Refii.Mods;
using Refii.Titles.Fable2;
using Refii.Ui;
using Refii.Tests;
using static GdUnit4.Assertions;

/// <summary>
/// FIRST-PERSON SPELLS (step 5): the hold's spell-aim flag, the cue the centre dot draws while a spell charges (its
/// kind, level, segments and pulse), the effect fade's rule, the new settings, and the text pins of the native aim, its
/// pump and release entries, the shader and the global.
/// </summary>
[TestSuite]
public class FirstPersonSpellTests
{
	private static string Read(params string[] path) => File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, Path.Combine(path)));

	[TestCase]
	public void TheSpellAimFlagFollowsTheSettingForAPlayerHere()
	{
		AssertThat(FirstPersonRule.SpellAimFlag(true, true)).IsTrue();
		AssertThat(FirstPersonRule.SpellAimFlag(false, true)).IsFalse();
		AssertThat(FirstPersonRule.SpellAimFlag(true, false)).IsFalse();
	}

	[TestCase]
	public void TheStatementChangesWithSpellAim()
	{
		string held = FirstPersonRule.Statement(true, 80, true, true);
		AssertThat(FirstPersonRule.Statement(true, 80, true, true, spellAim: true)).IsNotEqual(held);
		AssertThat(FirstPersonRule.Statement(true, 80, true, true, spellAim: true)).IsEqual(FirstPersonRule.Statement(true, 80, true, true, spellAim: true));
		AssertThat(FirstPersonRule.Statement(false, 80, true, true, spellAim: true)).IsEqual(FirstPersonRule.Statement(false, 80, true, true));
		AssertThat(FirstPersonRule.SpellAimKey).IsEqual("first_person_spell_aim");
	}

	[TestCase]
	public void TheHoldFlagsPackTheAimAndTheSpellBits()
	{
		AssertThat(RefiiHost.CameraHoldFlags(false, false)).IsEqual(0);
		AssertThat(RefiiHost.CameraHoldFlags(true, false)).IsEqual(1);
		AssertThat(RefiiHost.CameraHoldFlags(false, true)).IsEqual(2);
		AssertThat(RefiiHost.CameraHoldFlags(true, true)).IsEqual(3);
	}

	[TestCase]
	public void TheCueNeedsEveryGateAndTheChargingBit()
	{
		AssertThat(FirstPersonSpellCue.Cue(false, true, true, 1u, 0u)).IsEqual(FirstPersonSpellCueKind.None);
		AssertThat(FirstPersonSpellCue.Cue(true, false, true, 1u, 0u)).IsEqual(FirstPersonSpellCueKind.None);
		AssertThat(FirstPersonSpellCue.Cue(true, true, false, 1u, 0u)).IsEqual(FirstPersonSpellCueKind.None);
		AssertThat(FirstPersonSpellCue.Cue(true, true, true, 0u, 5u)).IsEqual(FirstPersonSpellCueKind.None);
		AssertThat(FirstPersonSpellCue.Cue(true, true, true, 2u, 5u)).IsEqual(FirstPersonSpellCueKind.None);
	}

	[TestCase]
	public void ATargetedCastWithATargetIsATargetCueAndAnythingElseIsArea()
	{
		AssertThat(FirstPersonSpellCue.Cue(true, true, true, 3u, 0x1234u)).IsEqual(FirstPersonSpellCueKind.Target);
		AssertThat(FirstPersonSpellCue.Cue(true, true, true, 3u, 0u)).IsEqual(FirstPersonSpellCueKind.Area);
		AssertThat(FirstPersonSpellCue.Cue(true, true, true, 1u, 0x1234u)).IsEqual(FirstPersonSpellCueKind.Area);
	}

	[TestCase]
	public void TheChargeBitsDecodeAndClamp()
	{
		AssertThat(FirstPersonSpellCue.LevelOf(3u << 2)).IsEqual(3);
		AssertThat(FirstPersonSpellCue.LevelOf(0u)).IsEqual(1);
		AssertThat(FirstPersonSpellCue.LevelOf(6u << 2)).IsEqual(5);
		AssertThat(FirstPersonSpellCue.LevelOf(7u << 2)).IsEqual(5);
		AssertThat(FirstPersonSpellCue.SegmentsOf(4u << 5)).IsEqual(4);
		AssertThat(FirstPersonSpellCue.SegmentsOf(0u)).IsEqual(1);
		AssertThat(FirstPersonSpellCue.SegmentsOf(6u << 5)).IsEqual(5);
		AssertThat(FirstPersonSpellCue.SegmentsOf(7u << 5)).IsEqual(5);
		AssertThat(FirstPersonSpellCue.FullOf(0x100u)).IsTrue();
		AssertThat(FirstPersonSpellCue.FullOf(0xFFu)).IsFalse();
	}

	[TestCase]
	public void TheLevelDrawnNeverExceedsTheSegments()
	{
		uint bits = 1u | (5u << 2) | (2u << 5) | 0x100u;
		FirstPersonSpellCue.Reading reading = FirstPersonSpellCue.Read(true, true, true, bits, 0u);
		AssertThat(reading.Kind).IsEqual(FirstPersonSpellCueKind.Area);
		AssertThat(reading.Level).IsEqual(2);
		AssertThat(reading.Segments).IsEqual(2);
		AssertThat(reading.Full).IsTrue();
		FirstPersonSpellCue.Reading target = FirstPersonSpellCue.Read(true, true, true, 3u | (2u << 2) | (5u << 5), 77u);
		AssertThat(target.Kind).IsEqual(FirstPersonSpellCueKind.Target);
		AssertThat(target.Target).IsEqual(77u);
		AssertThat(target.Level).IsEqual(2);
		AssertThat(target.Segments).IsEqual(5);
		AssertThat(target.Full).IsFalse();
		AssertThat(FirstPersonSpellCue.Read(false, true, true, bits, 0u)).IsEqual(FirstPersonSpellCue.Reading.None);
		// Out-of-range words clamp rather than draw nothing.
		FirstPersonSpellCue.Reading wild = FirstPersonSpellCue.Read(true, true, true, 1u, 0u);
		AssertThat(wild.Level).IsEqual(1);
		AssertThat(wild.Segments).IsEqual(1);
	}

	[TestCase]
	public void TheSegmentedRingHasOneArcPerSegmentInRange()
	{
		int perArc = Engine_FirstPersonCrosshair.StepsFor(5) * 6;
		AssertThat(Engine_FirstPersonCrosshair.SegmentVertices(5, 0, 5, 10f, 13f).Length).IsEqual(5 * perArc);
		AssertThat(Engine_FirstPersonCrosshair.SegmentVertices(5, 0, 2, 10f, 13f).Length).IsEqual(2 * perArc);
		AssertThat(Engine_FirstPersonCrosshair.SegmentVertices(5, 2, 5, 10f, 13f).Length).IsEqual(3 * perArc);
		AssertThat(Engine_FirstPersonCrosshair.SegmentVertices(5, 5, 5, 10f, 13f).Length).IsEqual(0);
		AssertThat(Engine_FirstPersonCrosshair.SegmentVertices(3, 4, 9, 10f, 13f).Length).IsEqual(0);
		Vector3[] ring = Engine_FirstPersonCrosshair.SegmentVertices(4, 0, 4, 10f, 13f);
		foreach (Vector3 v in ring)
		{
			float radius = MathF.Sqrt((v.X * v.X) + (v.Y * v.Y));
			AssertThat(radius >= 9.99f && radius <= 13.01f).IsTrue();
		}
	}

	[TestCase]
	public void TheEffectFadeIsOnlyWhereAFirstPersonEyeIs()
	{
		AssertThat(Engine_FirstPersonEffectFade.Value(0.65f, 1f, false, false)).IsEqual(0.65f);
		AssertThat(Engine_FirstPersonEffectFade.Value(0f, 1f, false, false)).IsEqual(0f);
		AssertThat(Engine_FirstPersonEffectFade.Value(0.65f, 0.5f, false, false)).IsEqual(0f);
		AssertThat(Engine_FirstPersonEffectFade.Value(0.65f, 0.51f, false, false)).IsEqual(0.65f);
		AssertThat(Engine_FirstPersonEffectFade.Value(0.65f, 1f, true, false)).IsEqual(0f);
		AssertThat(Engine_FirstPersonEffectFade.Value(0.65f, 1f, true, true)).IsEqual(0.65f);
		AssertThat(Engine_FirstPersonEffectFade.Value(float.NaN, 1f, false, false)).IsEqual(0f);
		AssertThat(Engine_FirstPersonEffectFade.Value(3f, 1f, false, false)).IsEqual(1f);
		AssertThat(Engine_FirstPersonEffectFade.From(new Dictionary<string, string>())).IsEqual(0.65f);
		AssertThat(Engine_FirstPersonEffectFade.From(new Dictionary<string, string> { [Engine_FirstPersonEffectFade.Key] = "9" })).IsEqual(1f);
	}

	[TestCase]
	public void TheNewSettingsAreDefinedOwnedAndDescribed()
	{
		AssertThat(RuntimeCVarSet.TryGet(FirstPersonRule.SpellAimKey, out RuntimeCVarDefinition? spell)).IsTrue();
		AssertThat(spell!.Type).IsEqual(RuntimeCVarType.Bool);
		AssertThat(spell.DefaultValue).IsEqual("true");
		AssertThat(spell.OwnerTitle).IsEqual(Refii.Core.Engine_Title.Fable2.Folder);
		AssertThat(RuntimeCVarSet.TryGet(Engine_FirstPersonEffectFade.Key, out RuntimeCVarDefinition? fade)).IsTrue();
		AssertThat(fade!.Type).IsEqual(RuntimeCVarType.Double);
		AssertThat(fade.DefaultValue).IsEqual("0.65");
		AssertThat(string.IsNullOrEmpty(fade.OwnerTitle)).IsTrue();
		foreach (string key in new[] { FirstPersonRule.SpellAimKey, Engine_FirstPersonEffectFade.Key })
		{
			AssertThat(SettingMetadata.HasExplicit(key)).IsTrue();
			AssertThat(SettingMetadata.ApplyTimingOf(key)).IsEqual(SettingApplyTiming.Live);
		}
	}

	[TestCase]
	public void TheNativeAimWritesTheTargetOnlyBehindTheLockTest()
	{
		string cpp = Read("Fable2", "src", "vfs", "src", "hooks", "fp_spell_aim.cpp");
		int helper = cpp.IndexOf("bool SetTargetUnlocked(", StringComparison.Ordinal);
		int lockTest = cpp.IndexOf("refii_mod_locked_target(&ctx, base, player) != 0", helper, StringComparison.Ordinal);
		int setTarget = cpp.IndexOf("kSetTargetSlot);", helper, StringComparison.Ordinal);
		AssertThat(helper >= 0 && lockTest > helper && setTarget > lockTest).IsTrue();
		// The only call of the slot is that helper's.
		AssertThat(cpp.IndexOf("kSetTargetSlot);", setTarget + 1, StringComparison.Ordinal)).IsEqual(-1);
		AssertThat(cpp.Contains("kForceLockByte", StringComparison.Ordinal)).IsFalse();
	}

	[TestCase]
	public void ThePumpAndTheReleaseAreCalled()
	{
		string commands = Read("Fable2", "src", "vfs", "src", "hooks", "mod_commands.cpp");
		AssertThat(commands.Contains("refii::vfs::PumpFirstPersonSpellAim(work, base);", StringComparison.Ordinal)).IsTrue();
		AssertThat(commands.IndexOf("PumpModAbilities(work, base);", StringComparison.Ordinal) < commands.IndexOf("PumpFirstPersonSpellAim(work, base);", StringComparison.Ordinal)).IsTrue();
		AssertThat(commands.Contains("hold.flags = flags & (REFII_CAMERA_HOLD_AIM | REFII_CAMERA_HOLD_SPELL_AIM);", StringComparison.Ordinal)).IsTrue();
		string events = Read("Fable2", "src", "vfs", "src", "hooks", "mod_events.cpp");
		int start = events.IndexOf("REX_EXTERN(rex_CAbilityActionMagicCast_Start)", StringComparison.Ordinal);
		int release = events.IndexOf("FirstPersonSpellAimAtRelease(ctx, base, ctx.r4.u32);", start, StringComparison.Ordinal);
		int import = events.IndexOf("__imp__rex_CAbilityActionMagicCast_Start(ctx, base);", start, StringComparison.Ordinal);
		AssertThat(start >= 0 && release > start && import > release).IsTrue();
		AssertThat(Read("Fable2", "src", "vfs", "CMakeLists.txt").Contains("hooks/fp_spell_aim.cpp", StringComparison.Ordinal)).IsTrue();
	}

	[TestCase]
	public void TheShaderMultipliesTheEyeFadeIntoEveryPath()
	{
		string code = Read("Godot", "src", "Engine", "fx", "fx_soft.gdshaderinc");
		// The global and the function live in fx_soft_math (guarded), which fx_soft and the add-one layer both include.
		string math = Read("Godot", "src", "Engine", "fx", "fx_soft_math.gdshaderinc");
		AssertThat(math.Contains("global uniform float fable_fx_eye_fade = 0.0;", StringComparison.Ordinal)).IsTrue();
		AssertThat(code.Contains("fable_fx_eye_fade", StringComparison.Ordinal)).IsFalse();
		AssertThat(Read("Godot", "src", "Engine", "fx", "fx_particle_addone.gdshader").Contains("fx_eye_fade(VERTEX)", StringComparison.Ordinal)).IsTrue();
		// The guest particle's alpha test uses the depth fade alone; the eye fade comes after it.
		string guest = Read("Godot", "src", "Engine", "fx", "fx_guest_particle_pixel.gdshaderinc");
		AssertThat(guest.IndexOf("if (alpha >= xr_alpha_threshold) {", StringComparison.Ordinal) < guest.IndexOf("fx_eye_fade(VERTEX)", StringComparison.Ordinal)).IsTrue();
		// fx_soft_fade_by is the depth fade (every path of it, the FX_HARD one and the zero-distance return too) times the eye fade.
		AssertThat(code.Contains("return fx_eye_fade(view_pos) * fx_soft_fade_depth(inv, out_alpha, view_pos, screen_uv, inv_proj, inv_view);", StringComparison.Ordinal)).IsTrue();
		AssertThat(math.Contains("smoothstep(0.15, 1.0, length(view_pos))", StringComparison.Ordinal)).IsTrue();
		AssertThat(Read("Godot", "project.godot").Contains("fable_fx_eye_fade={", StringComparison.Ordinal)).IsTrue();
		AssertThat(Engine_FirstPersonEffectFade.GlobalName).IsEqual("fable_fx_eye_fade");
	}

	[TestCase]
	public void TheStatedKeysAreMirroredOnTheHostAndInTheNativeHeader()
	{
		string host = Read("Godot", "src", "host", "HostBridge.UiAndHud.cs");
		foreach (string line in new[] { "FirstPersonSpellOne = 27,", "FirstPersonSpellTwo = 28,", "FirstPersonSpellTargetOne = 29,", "FirstPersonSpellTargetTwo = 30," })
		{
			AssertThat(host.Contains(line, StringComparison.Ordinal)).OverrideFailureMessage(line).IsTrue();
		}

		AssertThat(Read("src", "runtime", "include", "core", "payload_bridge.h").Contains("bits 5-7 the segments", StringComparison.Ordinal)).IsTrue();
		string aim = Read("Fable2", "src", "vfs", "src", "hooks", "fp_spell_aim.cpp");
		AssertThat(aim.Contains("kStatedBitsOne = 27;", StringComparison.Ordinal) && aim.Contains("kStatedTargetOne = 29;", StringComparison.Ordinal)).IsTrue();
	}

	[TestCase]
	public void TheNativePackingMatchesTheHostDecode()
	{
		string header = Read("Fable2", "src", "vfs", "src", "hooks", "fp_spell_aim_pick.h");
		AssertThat(header.Contains($"kChargingBit = {FirstPersonSpellCue.ChargingBit}u;", StringComparison.Ordinal)).IsTrue();
		AssertThat(header.Contains($"kTargetedBit = {FirstPersonSpellCue.TargetedBit}u;", StringComparison.Ordinal)).IsTrue();
		AssertThat(header.Contains($"kLevelShift = {FirstPersonSpellCue.LevelShift}u;", StringComparison.Ordinal)).IsTrue();
		AssertThat(header.Contains($"kSegmentsShift = {FirstPersonSpellCue.SegmentsShift}u;", StringComparison.Ordinal)).IsTrue();
		AssertThat(header.Contains($"kFullBit = 0x{FirstPersonSpellCue.FullBit:X}u;", StringComparison.Ordinal)).IsTrue();
		AssertThat(header.Contains("<< kLevelShift", StringComparison.Ordinal) && header.Contains("<< kSegmentsShift", StringComparison.Ordinal)).IsTrue();
	}

	[TestCase]
	public void TheTargetRingMovesWithoutRebuildingItsMesh()
	{
		string code = Read("Godot", "src", "Engine", "ui", "Engine_FirstPersonCrosshair.cs");
		int move = code.IndexOf("if (point != _lastTarget)", StringComparison.Ordinal);
		int next = code.IndexOf("if (ringShown != _targetShown)", move, StringComparison.Ordinal);
		string movePath = code[move..next];
		AssertThat(movePath.Contains("SegmentMesh", StringComparison.Ordinal)).IsFalse();
		AssertThat(movePath.Contains("_targetRing.Position", StringComparison.Ordinal)).IsTrue();
		// The mesh is rebuilt only when the size changes.
		AssertThat(code.IndexOf("if (unit != _targetUnit)", StringComparison.Ordinal) is >= 0 and var sized && sized < move).IsTrue();
	}

	[TestCase]
	public void ALoneRingIsRoundAndTheStepsScaleWithTheArc()
	{
		AssertThat(Engine_FirstPersonCrosshair.StepsFor(1)).IsEqual(48);
		AssertThat(Engine_FirstPersonCrosshair.StepsFor(5)).IsEqual(10);
		AssertThat(Engine_FirstPersonCrosshair.StepsFor(64)).IsEqual(6);
		AssertThat(Engine_FirstPersonCrosshair.SegmentVertices(1, 0, 1, 10f, 13f).Length).IsEqual(48 * 6);
	}
}
