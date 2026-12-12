using System.IO;
using GdUnit4;
using Refii.Video;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>The movie library's culture fallback.</summary>
[TestSuite]
public sealed class Engine_VideoLibraryTests
{
	/// <summary>
	/// A culture whose folder is missing reads en-uk's file, not the alphabetically first culture's
	/// (the bare-name index would hand back de-de's narration).
	/// </summary>
	[TestCase]
	public void AMissingCultureFallsBackToEnglishNotTheFirstFolder()
	{
		string root = Path.Combine(Path.GetTempPath(), "refii-video-" + Path.GetRandomFileName());
		try
		{
			string de = Path.Combine(root, "language", "de-de", "videos");
			string en = Path.Combine(root, "language", "en-uk", "videos");
			Directory.CreateDirectory(de);
			Directory.CreateDirectory(en);
			File.WriteAllBytes(Path.Combine(de, "X.bik"), new byte[] { 1, 1, 1 });
			File.WriteAllBytes(Path.Combine(en, "X.bik"), new byte[] { 2, 2, 2 });

			Engine_VideoLibrary library = Engine_VideoLibrary.Load(root);

			AssertThat(library.Read(@"game:\data\language\es-es\videos\X.bik")).IsEqual(new byte[] { 2, 2, 2 });
			AssertThat(library.Read(@"game:\data\language\de-de\videos\X.bik")).IsEqual(new byte[] { 1, 1, 1 });
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}
}
