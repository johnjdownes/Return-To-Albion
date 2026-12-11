namespace Refii.Tests.Ui;

using GdUnit4;
using Godot;
using static GdUnit4.Assertions;
using Refii.Ui;

/// <summary>
/// The options page's explanation: wrapped to the layout's width in the page's own units whatever
/// basis the cloned label art carries, and never wider than the clip band it is drawn through.
/// </summary>
[TestSuite]
public class OptionsPageDescriptionTests
{
	private static Engine_UiOptionsPageLayout Layout(float width) => new()
	{
		Slots = 0,
		Leaves = new[] { "Leaf" },
		HeadingArt = "OptionName",
		LabelArt = "Subtitles",
		PickArt = "Subtitles_pickbox",
		SliderArt = "slider1",
		AcceptArt = "Learn",
		CancelArt = "Learn",
		AcceptText = "Done",
		CancelText = "Cancel",
		AcceptTag = "GUI_ACCEPT",
		CancelTag = "GUI_CANCEL",
		PickText = "text",
		SliderGroup = "grp",
		SliderPip = "pip",
		Describes = true,
		DescriptionWidth = width,
	};

	private static MeshInstance3D LabelArt(float scale)
	{
		var label = new MeshInstance3D { Name = "Subtitles", Transform = new Transform3D(Basis.FromScale(new Vector3(scale, scale, 1f)), Vector3.Zero) };
		label.SetMeta("text_size", 18);
		label.SetMeta("text_box", new Vector2(250f, 40f));
		label.SetMeta("text_halign", 1);
		return label;
	}

	[TestCase, RequireGodotRuntime]
	public void TheWrapWidthIsTheLayoutsInLeafUnitsWhateverTheBasis()
	{
		foreach (float scale in new[] { 0.5f, 1f, 2f, 3.5f })
		{
			var label = LabelArt(scale);
			Engine_UiOptionsPageView.DescriptionText(label, Layout(420f), 16);

			float meshWidth = ((Vector2)label.GetMeta("text_box")).X;
			AssertThat(meshWidth * scale).IsEqualApprox(420f, 0.001f);
			AssertThat((int)label.GetMeta("text_wrap")).IsEqual(1);
			label.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void ABuiltViewWrapsTheDescriptionAtTheLayoutsWidth()
	{
		var presentation = new Node3D();
		presentation.AddChild(LabelArt(2f));
		var theme = new Engine_UiTheme();
		theme.Catalogue(presentation, "test");
		var view = new Engine_UiOptionsPageView();
		view.Build(theme, Layout(420f));

		var description = (MeshInstance3D)view.GetNode("Description");
		float unit = Mathf.Abs(description.Transform.Basis.Scale.X);
		AssertThat(((Vector2)description.GetMeta("text_box")).X * unit).IsEqualApprox(420f, 0.001f);
		view.Free();
		presentation.Free();
	}

	[TestCase]
	public void AClipBandNarrowerThanTheWidthNarrowsTheWrap()
	{
		// A 400-wide band: the text stands inside it, less the outline's margin.
		AssertThat(Engine_UiOptionsPageView.ClippedWidth(new Vector4(-200f, 0f, 200f, 10f), 1f, 420f)).IsEqualApprox(394f, 0.001f);
		// Under a 2x layout the node's own units are half the layout's.
		AssertThat(Engine_UiOptionsPageView.ClippedWidth(new Vector4(-200f, 0f, 200f, 10f), 2f, 210f)).IsEqualApprox(197f, 0.001f);
		// A band wider than the width, or the shaders' open default, leaves it alone.
		AssertThat(Engine_UiOptionsPageView.ClippedWidth(new Vector4(-300f, 0f, 300f, 10f), 1f, 420f)).IsEqualApprox(420f, 0.001f);
		AssertThat(Engine_UiOptionsPageView.ClippedWidth(new Vector4(-1e9f, -1e9f, 1e9f, 1e9f), 1f, 420f)).IsEqualApprox(420f, 0.001f);
	}
}
