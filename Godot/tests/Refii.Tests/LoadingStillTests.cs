using System;
using GdUnit4;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>
/// The loading screens' game-frame picture (<see cref="Engine_UiLoadingStill"/>): one mechanism for Fable 2's save
/// picture and Fable 3's screenshot kinds, each taken with the title's UI layer and the loading layer out of the frame.
/// </summary>
[TestSuite]
public sealed class LoadingStillTests
{
	[TestCase]
	public void OnlyTheLatestStillLands()
	{
		AssertThat(Engine_UiLoadingStill.Lands(3, 3)).IsTrue();
		// A newer still, or a drop when the screen went, moved the count on: the frame-end callback takes nothing.
		AssertThat(Engine_UiLoadingStill.Lands(3, 4)).IsFalse();
	}

	[TestCase]
	public void BothTitlesTakeTheirPictureThroughTheSharedStill()
	{
		string fable2 = RepoSourceHelper.ReadGodotFile("src/Titles/Fable2/game/GameLoadingScreen.cs");
		AssertThat(fable2).Contains("Engine_UiLoadingStill.Take(this, new[] { _layer }");
		AssertThat(fable2.Contains("GetTexture()?.GetImage()")).IsFalse();
		string fable2Ui = RepoSourceHelper.ReadGodotFile("src/Titles/Fable2/game/GameUi.cs");
		// The UI layer is hidden while a still is taken: the still's taking state drives the layer through
		// GameUi.UiLayerVisibilityFor (its edge rule is GameUiStillLayerTests').
		AssertThat(fable2Ui).Contains("UiLayerVisibilityFor(Refii.Ui.Engine_UiLoadingStill.Taking, _uiLayer.Visible, ref _uiHiddenForStill)");

		string fable3 = RepoSourceHelper.ReadGodotFile("src/Titles/Fable3/Fable3LoadingScreen.cs");
		AssertThat(fable3).Contains("Engine_UiLoadingStill.Take(this, OutOfTheStill");
		AssertThat(fable3.Contains("GetTexture()?.GetImage()")).IsFalse();
		string fable3Title = RepoSourceHelper.ReadGodotFile("src/Titles/Fable3/Fable3Title.cs");
		AssertThat(fable3Title).Contains("OutOfTheStill = new[] { layer, loading }");
	}

	[TestCase]
	public void TakeGuardsHiddenLayersWithTryCatchFinally()
	{
		string source = RepoSourceHelper.ReadGodotFile("src/Engine/ui/Engine_UiLoadingStill.cs");
		AssertThat(source).Contains("try");
		AssertThat(source).Contains("catch (Exception ex)");
		AssertThat(source).Contains("finally");
		AssertThat(source).Contains("ShowHidden();");

		// The hiding itself is inside the try, so a throw while hiding still brings the layers back.
		int take = source.IndexOf("public static async void Take(", StringComparison.Ordinal);
		int tryAt = source.IndexOf("try", take, StringComparison.Ordinal);
		AssertThat(take).IsGreater(0);
		AssertThat(source.IndexOf("Taking = true;", take, StringComparison.Ordinal)).IsGreater(tryAt);
		AssertThat(source.IndexOf("layer.Visible = false;", take, StringComparison.Ordinal)).IsGreater(tryAt);
	}
}
