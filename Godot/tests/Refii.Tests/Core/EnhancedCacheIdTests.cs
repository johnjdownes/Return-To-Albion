namespace Refii.Tests.Core;

using System.IO;
using System.Text.RegularExpressions;
using GdUnit4;
using Refii.Textures;
using static GdUnit4.Assertions;

/// <summary>
/// The enhanced texture cache's key part: one helper builds it for every lookup, so the fast paths
/// and the store cannot disagree, and colour BC7 entries never collide with BC1/BC3 ones.
/// </summary>
[TestSuite]
public class EnhancedCacheIdTests
{
	/// <summary>A compressed albedo with colour BC7 gets the wrap and bc7 suffixes.</summary>
	[TestCase]
	public void AlbedoWithColourBc7IsWrapBc7() =>
		AssertThat(Engine_TexLibrary.EnhancedCacheId("id", TexSemantic.Albedo, compress: true, colourBc7: true))
			.IsEqual("id-wrap-bc7");

	/// <summary>Without colour BC7 the key is what it was before the setting existed.</summary>
	[TestCase]
	public void AlbedoWithoutColourBc7IsWrap() =>
		AssertThat(Engine_TexLibrary.EnhancedCacheId("id", TexSemantic.Albedo, compress: true, colourBc7: false))
			.IsEqual("id-wrap");

	/// <summary>Normal maps stay BC5, so they never carry the bc7 suffix.</summary>
	[TestCase]
	public void NormalMapsNeverCarryBc7() =>
		AssertThat(Engine_TexLibrary.EnhancedCacheId("id", TexSemantic.Normal, compress: true, colourBc7: true))
			.IsEqual("id-wrap");

	/// <summary>A raw (CPU-sampled) result is not block compressed, so colour BC7 does not apply.</summary>
	[TestCase]
	public void RawResultsNeverCarryBc7() =>
		AssertThat(Engine_TexLibrary.EnhancedCacheId("id", TexSemantic.Albedo, compress: false, colourBc7: true))
			.IsEqual("id-raw-wrap");

	/// <summary>UI art does not wrap, but does take colour BC7.</summary>
	[TestCase]
	public void UiTakesBc7WithoutWrap()
	{
		AssertThat(Engine_TexLibrary.EnhancedCacheId("id", TexSemantic.Ui, compress: true, colourBc7: true))
			.IsEqual("id-bc7");
		AssertThat(Engine_TexLibrary.EnhancedCacheId("id", TexSemantic.Ui, compress: true, colourBc7: false))
			.IsEqual("id");
	}

	/// <summary>
	/// No enhanced key is built from a bare backend id any more: the fast paths used to, and so
	/// missed every wrapped entry. Whitespace is dropped first so a reflowed call cannot hide one.
	/// </summary>
	[TestCase]
	public void EnhancedKeysAreBuiltFromTheHelper()
	{
		string library = Regex.Replace(File.ReadAllText(Path.Combine(
			RepoSourceHelper.RepoRoot, "Godot", "src", "Engine", "tex", "Engine_TexLibrary.cs")), @"\s+", string.Empty);
		AssertThat(Regex.Matches(library, Regex.Escape("EnhancedCacheId(backend.Id,")).Count).IsEqual(4);
		AssertThat(library.Contains("KeyFromBaseKey(knownBaseKey,semantic,backend.Id", System.StringComparison.Ordinal)).IsFalse();
		AssertThat(library.Contains("Key(earlySource,TexSemantic.Ui,backend.Id", System.StringComparison.Ordinal)).IsFalse();
		AssertThat(library.Contains("Key(source,semantic,backend.Id,scale)", System.StringComparison.Ordinal)).IsFalse();
	}
}
