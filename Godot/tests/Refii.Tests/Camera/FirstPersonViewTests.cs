namespace Refii.Tests.Camera;

using System;
using System.IO;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Entities;
using Refii.Mods;
using Refii.Tests.Modding;

/// <summary>
/// The core's half of first person: the head is hidden exactly in a player's stated first-person camera mode
/// (<see cref="Engine_FirstPersonView"/>), and the engine's camera chunk applies the <c>fp_*</c> tune keys inside the
/// game's first-person camera.
/// </summary>
[TestSuite]
public class FirstPersonViewTests
{
    [TestCase]
    public void TheCoreHidesAHeroHeadExactlyInItsPlayersStatedFirstPerson()
    {
        AssertThat(Engine_FirstPersonView.FirstPersonMode).IsEqual(ModApi.Constants.Single(c => c.Name == "CAMERA_FIRST_PERSON").Value);

        // A hero's player is its player-map key; anything else is no player.
        AssertThat(Engine_FirstPersonView.PlayerOf(0x40001000u, 0x40001000u, 0x40002000u)).IsEqual(1);
        AssertThat(Engine_FirstPersonView.PlayerOf(0x40002000u, 0x40001000u, 0x40002000u)).IsEqual(2);
        AssertThat(Engine_FirstPersonView.PlayerOf(0x40003000u, 0x40001000u, 0x40002000u)).IsEqual(0);
        AssertThat(Engine_FirstPersonView.PlayerOf(0u, 0u, 0u)).IsEqual(0);
        AssertThat(Engine_FirstPersonView.PlayerOf(0x40001000u, 0x40001000u, 0u)).IsEqual(1);

        // Hidden only under CAMERA_FIRST_PERSON stated for that hero's own player.
        AssertThat(Engine_FirstPersonView.HeadHidden(1, 8)).IsTrue();
        AssertThat(Engine_FirstPersonView.HeadHidden(2, 8)).IsTrue();
        foreach (int mode in new[] { -1, 0, 1, 2, 3, 4, 7, 9, 10, 11 })
        {
            AssertThat(Engine_FirstPersonView.HeadHidden(1, mode)).OverrideFailureMessage("hidden under mode " + mode).IsFalse();
        }

        AssertThat(Engine_FirstPersonView.HeadHidden(0, 8)).IsFalse();
        AssertThat(Engine_FirstPersonView.HeadHidden(3, 8)).IsFalse();
    }

    [TestCase]
    public void TheHeadHiderFollowsTheStatedModeNotADistance()
    {
        string? root = GodotModScripts.RepoRoot();
        if (root == null)
        {
            return;
        }

        string hider = File.ReadAllText(Path.Combine(root, "Godot", "src", "Engine", "entities", "Engine_FirstPersonHead.cs"));
        AssertThat(hider.Contains("Engine_FirstPersonView.HeadHidden(_player, mode)", StringComparison.Ordinal)).IsTrue();
        AssertThat(hider.Contains("camera_mode(_player)", StringComparison.Ordinal)).IsTrue();
        AssertThat(hider.Contains("Radius", StringComparison.Ordinal)).IsFalse();
        AssertThat(hider.Contains("DistanceTo", StringComparison.Ordinal)).IsFalse();

        // The host hears camera_changed with or without a mod script loaded.
        string host = File.ReadAllText(Path.Combine(root, "Godot", "src", "Engine", "mods", "Engine_RefiiHost.cs"));
        AssertThat(host.Contains("own = own.With(CameraChangedKind);", StringComparison.Ordinal)).IsTrue();

        string entities = RepoSourceHelper.ReadGodotPartials("src/game", "GameEntities");
        AssertThat(entities.Contains("Engine_FirstPersonView.PlayerOf(entity.Address, _principals.One, _principals.Two)", StringComparison.Ordinal)).IsTrue();
    }

    [TestCase]
    public void TheViewTuneKeysAreCatalogedAndTheCoreCameraChunkAppliesThem()
    {
        foreach (string key in new[] { "fp_view", "fp_fov", "fp_pitch_limit", "fp_eye_forward", "fp_eye_height", "fp_face", "fp_scenes" })
        {
            AssertThat(ModApi.CameraTuneMeaning.Contains(key, StringComparison.Ordinal)).OverrideFailureMessage(key + " is not in the catalog").IsTrue();
        }

        // The core camera chunk reads each key where the game's first-person camera reads its own.
        string core = (string)typeof(Refii.Titles.Fable2.CoopHeroLua)
            .GetField("CameraSource", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetRawConstantValue()!;
        foreach (string applied in new[]
                 {
                     "tune.fp_view", "tune.fp_fov", "tune.fp_pitch_limit", "tune.fp_eye_forward", "tune.fp_eye_height", "tune.fp_face", "tune.fp_scenes",
                     "FirstPersonCamera.Activate = C.CamFirstPersonActivate", "FirstPersonCamera.ProcessGameAction = C.CamFirstPersonProcessGameAction",
                     "FirstPersonCamera.FrameUpdate = C.CamFirstPersonFrameUpdate", "set.BestCameraFunction = wrapped",
                     "FirstPersonCamera.GetDesiredPosFromPlayer(self.Player)", "C.CamOverrideFocus(data)", "Refii.in_cutscene(p, Refii.CUTSCENE_FULL)",
                 })
        {
            AssertThat(core.Contains(applied, StringComparison.Ordinal)).OverrideFailureMessage("the core camera chunk lacks " + applied).IsTrue();
        }

        // Both class fields are swapped in around the update and put back after it, an error or not.
        int at = -1;
        foreach (string step in new[]
                 {
                     "FirstPersonCamera.VerticalAngularBound = tune.fp_pitch_limit or 75",
                     "FirstPersonCamera.RotateSpeed = self.RotateSpeed",
                     "pcall(self.UpdateRotations, self)",
                     "FirstPersonCamera.VerticalAngularBound = bound",
                     "FirstPersonCamera.RotateSpeed = class_speed",
                     "error(err, 0)",
                 })
        {
            int next = core.IndexOf(step, at + 1, StringComparison.Ordinal);
            AssertThat(next > at).OverrideFailureMessage("out of order or missing: " + step).IsTrue();
            at = next;
        }

        // The first-person functions never call the game's fade themselves; the one mention is player two's fade book.
        AssertThat(core.Contains(":FadeEntityBasedOnPositionIfNeeded(", StringComparison.Ordinal)).IsFalse();
        AssertThat(core.Contains(".FadeEntityBasedOnPositionIfNeeded(", StringComparison.Ordinal)).IsFalse();
    }
}
