using System;
using System.IO;
using System.Text;
using GdUnit4;
using Refii.Core;
using Refii.Host;
using Refii.Mods;
using Refii.Titles.Fable2;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>
/// Unit tests verifying UTF-8 FNV-1 hash parity across consolidated engine/host/save helpers and
/// <see cref="Engine_RenderDoc.IsValidCaptureLength"/> bounds validation.
/// </summary>
[TestSuite]
public sealed class Engine_GameHashTests
{
	/// <summary>
	/// Confirms <see cref="Engine_GameHash.Fnv1(string?)"/>,
	/// <see cref="Engine_GameHash.Fnv1(ReadOnlySpan{char})"/>, and
	/// <see cref="Engine_GameHash.Fnv1(ReadOnlySpan{byte})"/> agree across empty, ASCII,
	/// non-ASCII, and > 256-byte inputs (exercising the pooled UTF-8 path).
	/// </summary>
	[TestCase]
	public void Fnv1OverloadsAgreeAcrossEmptyAsciiNonAsciiAndLongStrings()
	{
		AssertThat(Engine_GameHash.Fnv1((string?)null)).IsEqual(Engine_GameHash.Fnv1Basis);
		AssertThat(Engine_GameHash.Fnv1(string.Empty)).IsEqual(Engine_GameHash.Fnv1Basis);
		AssertThat(Engine_GameHash.Fnv1(ReadOnlySpan<char>.Empty)).IsEqual(Engine_GameHash.Fnv1Basis);

		string[] samples =
		{
			"Health",
			"GUI_BACK",
			"Starý hrob",
			"Albion_🎮_Hero",
			new string('a', 400),
			string.Concat(System.Linq.Enumerable.Repeat("český_text_", 40)),
		};

		foreach (string sample in samples)
		{
			byte[] utf8 = Encoding.UTF8.GetBytes(sample);
			uint expected = Engine_GameHash.Fnv1(utf8);
			AssertThat(Engine_GameHash.Fnv1(sample)).IsEqual(expected);
			AssertThat(Engine_GameHash.Fnv1(sample.AsSpan())).IsEqual(expected);
			AssertThat(HostBridge.Fnv1(sample)).IsEqual(expected);
			AssertThat(RefiiHost.Fnv1(sample)).IsEqual(expected);
			AssertThat(Engine_SaveLuaStream.Fnv(sample)).IsEqual(expected);
		}
	}

	/// <summary>
	/// Confirms <see cref="Engine_GameHash.Fnv1Lower"/>, <see cref="Engine_GameHash.ResourcePath"/>,
	/// and <see cref="Engine_GameHash.AttributeId"/> preserve their engine-matched hashes.
	/// </summary>
	[TestCase]
	public void Fnv1LowerResourcePathAndSdbmMatchKnownVectors()
	{
		AssertThat(Engine_GameHash.Fnv1Lower("Gui_Back")).IsEqual(Engine_GameHash.Fnv1("gui_back"));
		AssertThat(Engine_GameHash.ResourcePath(@"Art/GUI/Frames/Frames_04.tex"))
			.IsEqual(Engine_GameHash.ResourcePath(@"art\gui\frames\frames_04.tex"));
		AssertThat(Engine_GameHash.AttributeId("opacity") & ~Engine_GameHash.AttributeIdMask).IsEqual(0u);
		AssertThat(Engine_GameHash.Sdbm(new string('x', 101)))
			.IsEqual(Engine_GameHash.Sdbm(new string('x', 150)));
	}

	/// <summary>
	/// Verifies <see cref="Engine_RenderDoc.IsValidCaptureLength"/> rejects negative, zero, and
	/// oversized buffer lengths while accepting valid positive lengths up to <see cref="Engine_RenderDoc.MaxCapturePathBytes"/>.
	/// </summary>
	[TestCase]
	public void RenderDocCaptureLengthValidationRejectsInvalidBounds()
	{
		AssertThat(Engine_RenderDoc.IsValidCaptureLength(-1)).IsFalse();
		AssertThat(Engine_RenderDoc.IsValidCaptureLength(0)).IsFalse();
		AssertThat(Engine_RenderDoc.IsValidCaptureLength(1)).IsTrue();
		AssertThat(Engine_RenderDoc.IsValidCaptureLength(Engine_RenderDoc.MaxCapturePathBytes)).IsTrue();
		AssertThat(Engine_RenderDoc.IsValidCaptureLength(Engine_RenderDoc.MaxCapturePathBytes + 1)).IsFalse();
	}
}
