using System.Collections.Generic;

namespace Refii.Ui;

/// <summary>
/// THE CAMERA COMFORT ROWS IN GAME (9B-2a AAA-32): field of view, camera distance and camera shake, on
/// <see cref="Engine_UiSettingsPage"/>. All three move the picture only and apply at once
/// (<see cref="Refii.Camera.Engine_CameraComfort"/>). One page for every title.
/// </summary>
public sealed class Engine_UiCameraOptions : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:camera";

	public static Engine_UiCameraOptions Page { get; } = new();

	private Engine_UiCameraOptions()
		: base("Camera", "REFII_CAMERA", PageRows())
	{
	}

	private static RowSpec Spec(string key) => new(key, "REFII_SET_" + Token(key), "REFII_SET_" + Token(key) + "_DESC");

	/// <summary>The page's rows, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => new[]
	{
		Spec(Refii.Camera.Engine_CameraComfort.FovKey),
		Spec(Refii.Camera.Engine_CameraComfort.DistanceKey),
		Spec(Refii.Camera.Engine_CameraComfort.ShakeKey) with { Step = 10 },
	};
}
