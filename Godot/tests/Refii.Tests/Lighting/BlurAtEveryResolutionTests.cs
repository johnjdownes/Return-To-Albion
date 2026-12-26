namespace Refii.Tests.Lighting;

using GdUnit4;
using Godot;
using Refii.Lighting;
using static GdUnit4.Assertions;

/// <summary>A glow covers the same part of the screen at every resolution, and is round on every shape of screen.</summary>
[TestSuite]
public sealed class BlurAtEveryResolutionTests
{
	[TestCase]
	public void TheTitlesOwnSizeKeepsItsSevenTaps()
	{
		(float sigma, int reach) = Engine_PostFxModel.GaussianFor(new Vector2I(320, 180), Engine_PostFxEffect.BloomSigmaScale);
		AssertThat(Mathf.IsEqualApprox(sigma, Engine_PostFxEffect.BloomSigmaScale)).IsTrue();
		AssertThat(reach).IsEqual(Engine_PostFxModel.GaussianTaps - 1);
		AssertThat(Engine_PostFxEffect.HighlightGrow(360)).IsEqual(1f);
	}

	[TestCase]
	public void TheBlurKeepsItsShareOfTheScreen()
	{
		foreach (Vector2I screen in new Vector2I[] { new(1920, 1080), new(2560, 1440), new(3440, 1440), new(3840, 2160), new(7680, 4320) })
		{
			(float sigma, int reach) = Engine_PostFxModel.GaussianFor(screen / 4, 2.2f);
			AssertThat(Mathf.Abs((sigma / (screen.Y / 4)) - (2.2f / 180f)) < 1e-4f).OverrideFailureMessage($"{screen}: {sigma}").IsTrue();
			AssertThat(reach >= sigma * 2.6f && reach <= sigma * 2.9f).OverrideFailureMessage($"{screen}: {reach} for {sigma}").IsTrue();
		}
	}

	[TestCase]
	public void NoSizeIsTooSmall()
	{
		(float sigma, int reach) = Engine_PostFxModel.GaussianFor(new Vector2I(1, 1), 2f);
		AssertThat(sigma > 0f && float.IsFinite(sigma)).IsTrue();
		AssertThat(reach).IsEqual(6);
	}
}
