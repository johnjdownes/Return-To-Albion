using Godot;

namespace Refii.Lighting;

/// <summary>
/// Starts a view's temporal history over on the frame its picture stops continuing its own last drawn
/// frame: a camera cut, and a co-op view that draws again after not drawing (the halves at a split, the
/// window at a merge or when player two leaves).
/// </summary>
/// <remarks>
/// Our engine has one call for it, <c>RenderingServer.ViewportDropTemporalHistory</c> (tools/godot-engine): TAA,
/// FSR 2, DLSS, frame generation and the ray tracing effects all take the view's next frame as their first.
/// Nothing else moves: SDFGI, the volumetric fog and our shafts keep what they gathered.
/// </remarks>
public static class Engine_TemporalHistory
{
	/// <summary>Main thread: what <paramref name="camera"/>'s view draws this frame does not continue its last drawn picture.</summary>
	public static void Drop(Camera3D? camera)
	{
		if (camera is not null && GodotObject.IsInstanceValid(camera))
		{
			Drop(camera.GetViewport());
		}
	}

	/// <summary>Main thread: what <paramref name="view"/> draws this frame does not continue its last drawn picture.</summary>
	public static void Drop(Viewport? view)
	{
		if (view is not null)
		{
			RenderingServer.ViewportDropTemporalHistory(view.GetViewportRid());
		}
	}
}
