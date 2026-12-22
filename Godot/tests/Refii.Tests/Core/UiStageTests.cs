namespace Refii.Tests.Core;

using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Ui;

/// <summary>
/// The GUI stage's render target is kept through a short empty spell, and its pipeline warm-up covers every
/// material variant and vertex format. Pure.
/// </summary>
[TestSuite]
public class UiStageTests
{
	private static readonly Godot.Vector2I Parked = new(2, 2);
	private static readonly Godot.Vector2I Full = new(1920, 1080);

	[TestCase]
	public void TheStageParksOnlyAfterTheGrace()
	{
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(true, Full, Parked, 0)).IsEqual(Full);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(true, new Godot.Vector2I(1, 1), Full, 0)).IsEqual(Parked);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(false, Full, Full, 0)).IsEqual(Full);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(false, Full, Full, 2.9)).IsEqual(Full);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(false, Full, Full, Engine_UiFigureStage.ParkAfterSeconds)).IsEqual(Parked);
		AssertThat(Engine_UiFigureStage.ResolveViewportSize(false, Full, Parked, 0)).IsEqual(Parked);
	}

	[TestCase]
	public void TheWarmUpCoversEveryMaterialVariantAndFormat()
	{
		var features = Engine_UiStageMaterial.AllFeatures();
		AssertThat(features.Count).IsEqual(24);
		AssertThat(features.Distinct().Count()).IsEqual(24);
		var formats = Engine_UiStageWarmup.Formats();
		AssertThat(formats.Distinct().Count()).IsEqual(formats.Count);
		AssertThat(formats.Any(format => format.Skinned)).IsTrue();
		AssertThat(formats.Any(format => format.Skinned && format.Uv2)).IsFalse();
	}
}
