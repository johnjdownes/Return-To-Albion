using GdUnit4;
using Refii.Core;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Input;

/// <summary>
/// The Stage 6 audit's input and options fixes: diagonal right-stick travel, stick shaping only
/// where the guest deadzones are known, drift that is not a person, the pad camera's rate, the
/// options page's wheel and explanation fit, and Ultra's restart.
/// </summary>
[TestSuite]
public class Stage6RegressionTests
{
	private const int Right = Engine_StickShaping.GuestRightDeadzone;

	/// <summary>A diagonal push past a small player deadzone reaches the guest on both axes, as the travel it is.</summary>
	[TestCase]
	public void ADiagonalPushClearsTheGuestsAxialDeadzoneOnBothAxes()
	{
		int push = (int)(0.20 * 32767 / System.Math.Sqrt(2.0));
		(int x, int y) = Engine_StickShaping.Shape(push, push, 0.10, Right, 1.0, perAxis: true);
		AssertThat(x).IsGreater(Right);
		AssertThat(y).IsGreater(Right);

		// Radial travel past the player's 10%: (0.20 - 0.10) / 0.90, shared equally by the axes.
		double travel = (0.20 - 0.10) / 0.90;
		double each = travel / System.Math.Sqrt(2.0);
		AssertThat(Engine_StickShaping.PastGuestDeadzone(x, Right)).IsEqualApprox(each, 0.003);
		AssertThat(Engine_StickShaping.PastGuestDeadzone(y, Right)).IsEqualApprox(each, 0.003);
	}

	/// <summary>Per axis keeps the signs, rests inside the deadzone and reaches full on a full push.</summary>
	[TestCase]
	public void PerAxisShapingKeepsSignsRestAndFullTravel()
	{
		(int x, int y) = Engine_StickShaping.Shape(-20000, 15000, 0.10, Right, 1.5, perAxis: true);
		AssertThat(x).IsLess(-Right);
		AssertThat(y).IsGreater(Right);
		AssertThat(Engine_StickShaping.Shape(1000, -1000, 0.10, Right, 1.0, perAxis: true)).IsEqual((0, 0));
		(int fx, int fy) = Engine_StickShaping.Shape(32767, 0, 0.10, Right, 1.0, perAxis: true);
		AssertThat(fx).IsEqual(32767);
		AssertThat(fy).IsEqual(0);
		AssertThat(Engine_StickShaping.Shape(5000, 7000, 0.0, Right, 1.0, perAxis: true)).IsEqual((5000, 7000));
	}

	/// <summary>Only Fable 2 states guest stick deadzones; Fable 3's sticks pass as read.</summary>
	[TestCase]
	public void OnlyFable2ShapesItsSticks()
	{
		AssertThat(Engine_TitleGame.For(Engine_Title.Fable2).GuestStickDeadzones)
			.IsEqual(((int Left, int Right)?)(Engine_StickShaping.GuestLeftDeadzone, Engine_StickShaping.GuestRightDeadzone));
		AssertThat(Engine_TitleGame.For(Engine_Title.Fable3).GuestStickDeadzones is null).IsTrue();
	}

	/// <summary>A resting pad's drift, pushed past the guest's deadzone by a small player deadzone, is not a person.</summary>
	[TestCase]
	public void ShapedDriftIsNotAPersonsInput()
	{
		var drift = new Refii.Game.GameInput.PadState { RightX = 9000, RawRightX = 4000 };
		AssertThat(drift.Active).IsFalse();
		var push = new Refii.Game.GameInput.PadState { RightX = 20000, RawRightX = 20000 };
		AssertThat(push.Active).IsTrue();
	}

	/// <summary>The pad camera turns at the camera's stated RotateSpeed, and at the shipped 120 before any.</summary>
	[TestCase]
	public void ThePadCameraTurnsAtTheStatedRotateSpeed()
	{
		AssertThat(Engine_PadHostCamera.RateFor(0.0)).IsEqual(Engine_PadHostCamera.DegreesPerSecond);
		AssertThat(Engine_PadHostCamera.RateFor(double.NaN)).IsEqual(Engine_PadHostCamera.DegreesPerSecond);
		AssertThat(Engine_PadHostCamera.RateFor(90.0)).IsEqual(90.0);

		var camera = new Engine_PadHostCamera();
		camera.Route(0, true, 1.0 / 60.0, 90.0, out _);
		camera.Route(32767, true, 0.1, 90.0, out double degrees);
		AssertThat(degrees).IsEqualApprox(9.0, 1e-6);
	}

	/// <summary>The wheel walks the cursor a row a notch, kept on the page.</summary>
	[TestCase]
	public void TheWheelWalksTheCursorWithinThePage()
	{
		AssertThat(Refii.Titles.Fable2.Engine_UiScreenLevel.WheelRow(3, -1, 5)).IsEqual(4);
		AssertThat(Refii.Titles.Fable2.Engine_UiScreenLevel.WheelRow(4, -3, 5)).IsEqual(4);
		AssertThat(Refii.Titles.Fable2.Engine_UiScreenLevel.WheelRow(0, 2, 5)).IsEqual(0);
		AssertThat(Refii.Titles.Fable2.Engine_UiScreenLevel.WheelRow(0, 1, 0)).IsEqual(0);
	}

	/// <summary>An explanation that cannot fit is cut at a word with an ellipsis, never mid-word.</summary>
	[TestCase]
	public void AnOverlongExplanationIsCutAtAWord()
	{
		const string text = "Choose stereo, surround or headphones; the game mixes for it.";
		AssertThat(Refii.Ui.Engine_UiOptionsDescriptionFit.Cut(text, _ => true)).IsEqual(text);
		string cut = Refii.Ui.Engine_UiOptionsDescriptionFit.Cut(text, candidate => candidate.Length <= 24);
		AssertThat(cut).IsEqual("Choose stereo, surround…");
		AssertThat(Refii.Ui.Engine_UiOptionsDescriptionFit.Cut(text, _ => false)).IsEqual(string.Empty);
	}

	/// <summary>Entering or leaving Ultra needs a restart; Standard to Low does not.</summary>
	[TestCase]
	public void UltraChangesNeedARestart()
	{
		AssertThat(SettingMetadata.NeedsRestart(Engine_LowLatency.Key, "low", "ultra")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestart(Engine_LowLatency.Key, "ultra", "standard")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestart(Engine_LowLatency.Key, "standard", "low")).IsFalse();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_LowLatency.Key, "ultra")).IsTrue();
		AssertThat(SettingMetadata.NeedsRestartAt(Engine_LowLatency.Key, "low")).IsFalse();
		AssertThat(System.Array.IndexOf(Engine_LowLatency.ModesFor(true), Engine_LowLatency.Ultra)).IsEqual(-1);
		AssertThat(System.Array.IndexOf(Engine_LowLatency.ModesFor(false), Engine_LowLatency.Ultra)).IsGreaterEqual(0);
	}

	/// <summary>A target lock's refusal ends with the lock, so the free camera takes turns again.</summary>
	[TestCase]
	public void ALocksRefusalIsClearedWhenTheLockEnds()
	{
		string source = RepoSourceHelper.ReadRepoFile("Fable2/src/vfs/src/hooks/mouse_look.cpp");
		AssertThat(source).Contains("uint32_t g_lock_refused = 0u;");
		AssertThat(source).Contains("if (!locked && g_lock_refused != 0u) {");
		AssertThat(source).Contains("refii_bridge_mouse_look_rotate_speed(static_cast<float>(speed));");
	}

	/// <summary>The Fable 2 stick settings say whose they are, so Fable 3's settings do not list them.</summary>
	[TestCase]
	public void TheStickSettingsBelongToFable2()
	{
		foreach (string key in new[]
		{
			Refii.Game.GameInput.GamepadHostCameraKey, Refii.Game.GameInput.LeftDeadzoneKey,
			Refii.Game.GameInput.RightDeadzoneKey, Refii.Game.GameInput.CameraCurveKey,
		})
		{
			AssertThat(RuntimeCVarSet.TryGet(key, out RuntimeCVarDefinition? definition)).IsTrue();
			AssertThat(definition!.OwnerTitle).IsEqual(Engine_Title.Fable2.Folder);
		}
	}
}
