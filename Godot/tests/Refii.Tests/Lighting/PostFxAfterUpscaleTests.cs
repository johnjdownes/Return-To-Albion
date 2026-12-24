using System.IO;
using GdUnit4;
using Refii.Lighting;
using static GdUnit4.Assertions;

namespace Refii.Tests.Lighting;

/// <summary>The part of the post chain that can run after DLSS or FSR (<see cref="Engine_PostFxAfterUpscale"/>).</summary>
[TestSuite]
public class PostFxAfterUpscaleTests
{
	/// <summary>FSR 2, MetalFX Temporal, DLSS and FSR 4 run before tone mapping; the engine's other modes scale the finished picture.</summary>
	[TestCase]
	public void OnlyUpscalersThatRunBeforeToneMappingHaveAPlaceAfterThem()
	{
		for (int mode = 0; mode < 8; mode++)
		{
			AssertThat(Engine_PostFxAfterUpscale.IsTemporalUpscaler(mode)).IsEqual(mode is 2 or 4 or 6 or 7);
		}
	}

	/// <summary>
	/// The picture can be larger than the depth and the saturation mask, so neither is read at a pixel of the picture. With
	/// one size, the pixel read is the same as before.
	/// </summary>
	[TestCase]
	public void DepthIsReadAtItsOwnSize()
	{
		string Shader(string name) => File.ReadAllText(Path.Combine(RepoSourceHelper.RepoRoot, "Godot", "src/Engine/Lighting", name));
		string composite = Shader("fable_postfx_composite.glsl");
		AssertThat(composite).Contains("texelFetch(depth_tex, scene_coord, 0)").Contains("texelFetch(satmask_tex, scene_coord, 0)")
			.NotContains("texelFetch(depth_tex, coord");
		AssertThat(Shader("fable_postfx_dof_downscale.glsl")).NotContains("texelFetch(depth_tex, at,");
		foreach ((int picture, int scene) in new[] { (1080, 1080), (2160, 1080), (1440, 961), (7, 3) })
		{
			int last = -1;
			for (int at = 0; at < picture; at++)
			{
				int read = (at * 2 + 1) * scene / (picture * 2);
				AssertThat(read >= last && read < scene && (picture != scene || read == at)).IsTrue();
				last = read;
			}

			AssertThat(last).IsEqual(scene - 1);
		}
	}
}
