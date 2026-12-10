namespace Refii.Fx;

/// <summary>
/// Which particle shader files the pipeline warm-up compiles, and the world each is drawn in.
/// FableFx.WarmMaterials builds the materials from this list and Engine_PipelineWarmup draws them.
/// </summary>
/// <remarks>
/// NO GODOT TYPES, ON PURPOSE. The list used to live on FableFx, and reading a static field there
/// runs FableFx's static constructor, which registers the depth-capture globals through
/// RenderingServer; outside the Godot runtime that crashed the test host. The shader paths are
/// FableFx constants, which do not run it.
/// </remarks>
internal static class Engine_FxWarmShaders
{
	/// <summary>Where a warm material is drawn: the world, or one of the two effect layers' own worlds.</summary>
	internal enum WarmLayer
	{
		World,
		Additive,
		Displacement,
	}

	/// <summary>
	/// Every particle shader file a batch material can be built from (FableFx.LookupMaterial's
	/// modes; "add" and "addone" share one), with the world it is drawn in.
	/// </summary>
	internal static readonly (WarmLayer Layer, string Path)[] WarmShaderPaths =
	{
		(WarmLayer.World, FableFx.MixShaderPath),
		(WarmLayer.World, FableFx.AddShaderPath),
		(WarmLayer.World, FableFx.MixAlphaShaderPath),
		(WarmLayer.World, FableFx.DarkenShaderPath),
		(WarmLayer.World, FableFx.SubShaderPath),
		(WarmLayer.Additive, FableFx.AddLayerShaderPath),
		(WarmLayer.Displacement, FableFx.DispShaderPath),
	};
}
