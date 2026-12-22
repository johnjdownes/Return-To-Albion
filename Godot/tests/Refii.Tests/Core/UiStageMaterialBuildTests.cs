namespace Refii.Tests.Core;

using GdUnit4;
using Godot;
using static GdUnit4.Assertions;
using Refii.Ui;

/// <summary>The one stage material builder sets exactly what the features ask for.</summary>
[TestSuite]
public class UiStageMaterialBuildTests
{
	[TestCase, RequireGodotRuntime]
	public void BuildSetsTheFlagsPerFeatures()
	{
		var texture = new PlaceholderTexture2D();
		foreach (Engine_UiStageMaterial.StageFeatures features in Engine_UiStageMaterial.AllFeatures())
		{
			StandardMaterial3D material = Engine_UiStageMaterial.Build(features, texture, texture, texture);
			AssertThat(material.AlbedoTexture is not null).IsEqual(features.Albedo);
			AssertThat(material.NormalEnabled).IsEqual(features.Normal);
			AssertThat(material.EmissionEnabled).IsEqual(features.Emission);
			AssertThat(material.Transparency).IsEqual(features.Cover == UiStageCoverKind.Solid
				? BaseMaterial3D.TransparencyEnum.Disabled
				: BaseMaterial3D.TransparencyEnum.AlphaScissor);
			AssertThat(material.NextPass is not null).IsEqual(features.Cover == UiStageCoverKind.Translucent);
			if (material.NextPass is StandardMaterial3D blended)
			{
				AssertThat(blended.Transparency).IsEqual(BaseMaterial3D.TransparencyEnum.Alpha);
				AssertThat(blended.DepthDrawMode).IsEqual(BaseMaterial3D.DepthDrawModeEnum.Disabled);
			}
		}
	}
}
