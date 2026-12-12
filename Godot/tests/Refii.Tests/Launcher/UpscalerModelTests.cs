namespace Refii.Tests.Launcher;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using GdUnit4;
using Refii.Launcher.Core;
using Refii.Textures;
using static GdUnit4.Assertions;

/// <summary>
/// Real-ESRGAN model management (AAA-10) without a network or a GPU: the folder rules the game and
/// the launcher share (list, locate, scale, import, remove, library present), choosing a model in
/// the settings, the downloader's refusals and checksum handling, and the catalog's placeholders.
/// Every test works in a fresh temporary folder and deletes it.
/// </summary>
[TestSuite]
public sealed class UpscalerModelTests
{
	/// <summary>Two complete pairs, a lone .param, a lone .bin and a stray file list as exactly the two pairs.</summary>
	[TestCase]
	public void ListFindsOnlyCompletePairsInNameOrder()
	{
		string root = Fixture();
		try
		{
			string models = Folder(root, "models");
			Pair(models, "realesr-general-x4v3", 10, 30);
			Pair(models, "4xLSDIRCompactC3", 5, 7);
			File.WriteAllBytes(Path.Combine(models, "lonely.param"), new byte[3]);
			File.WriteAllBytes(Path.Combine(models, "orphan.bin"), new byte[3]);
			File.WriteAllText(Path.Combine(models, "readme.txt"), "not a model");

			IReadOnlyList<Engine_UpscalerModels.UpscalerModelFiles> found = Engine_UpscalerModels.List([models]);
			AssertThat(found.Select(model => model.Name).ToArray()).ContainsExactly("4xLSDIRCompactC3", "realesr-general-x4v3");
			AssertThat(found[0].Bytes).IsEqual(12L);
			AssertThat(found[1].Bytes).IsEqual(40L);
			AssertThat(found[0].Scale).IsEqual(4);
			AssertThat(found[1].Scale).IsEqual(4);
			AssertThat(found[1].Directory).IsEqual(models);
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>The scale is read exactly as the native ModelScale reads it.</summary>
	[TestCase]
	public void ScaleIsReadFromTheNameAsTheNativeSideReadsIt()
	{
		AssertThat(Engine_UpscalerModels.ScaleFromName("realesr-general-x4v3")).IsEqual(4);
		AssertThat(Engine_UpscalerModels.ScaleFromName("4xLSDIRCompactC3")).IsEqual(4);
		AssertThat(Engine_UpscalerModels.ScaleFromName("model-x2")).IsEqual(2);
		AssertThat(Engine_UpscalerModels.ScaleFromName("MODEL-X3")).IsEqual(3);
		AssertThat(Engine_UpscalerModels.ScaleFromName("x9-then-x8")).IsEqual(8);
		AssertThat(Engine_UpscalerModels.ScaleFromName("plain")).IsEqual(4);
	}

	/// <summary>A name in both folders is listed once, from the first folder.</summary>
	[TestCase]
	public void ListKeepsTheFirstFolderOfADuplicateName()
	{
		string root = Fixture();
		try
		{
			string first = Folder(root, "models");
			string second = Folder(root, "bin");
			Pair(first, "same", 1, 1);
			Pair(second, "same", 5, 5);
			Pair(second, "other", 1, 1);

			IReadOnlyList<Engine_UpscalerModels.UpscalerModelFiles> found = Engine_UpscalerModels.List([first, second]);
			AssertThat(found.Count).IsEqual(2);
			AssertThat(found[0].Name).IsEqual("same");
			AssertThat(found[0].Directory).IsEqual(first);
			AssertThat(found[0].Bytes).IsEqual(2L);
			AssertThat(found[1].Name).IsEqual("other");
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>Locate: the configured name wherever it is, else the first listed model; nothing gives null; a missing folder is skipped.</summary>
	[TestCase]
	public void LocateFindsTheConfiguredNameElseTheFirstModel()
	{
		string root = Fixture();
		try
		{
			string models = Folder(root, "models");
			string bin = Folder(root, "bin");
			string missing = Path.Combine(root, "missing");
			AssertThat(Engine_UpscalerModels.Locate("wanted", [missing, models, bin])).IsNull();

			Pair(models, "b-model", 1, 1);
			Pair(bin, "wanted", 1, 1);
			Pair(bin, "a-model", 1, 1);

			Engine_UpscalerModels.UpscalerModelFiles? exact = Engine_UpscalerModels.Locate("wanted", [missing, models, bin]);
			AssertThat(exact!.Value.Name).IsEqual("wanted");
			AssertThat(exact.Value.Directory).IsEqual(bin);

			// Absent: the models folder's first model wins over bin's alphabetically earlier one.
			Engine_UpscalerModels.UpscalerModelFiles? fallback = Engine_UpscalerModels.Locate("absent", [missing, models, bin]);
			AssertThat(fallback!.Value.Name).IsEqual("b-model");
			AssertThat(fallback.Value.Directory).IsEqual(models);
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>Use writes both keys and returns them; UseClassical writes resample; InUse reads them back; bad names throw.</summary>
	[TestCase]
	public void SwitchingWritesTheRightWeightsName()
	{
		var values = new Dictionary<string, string>(StringComparer.Ordinal);
		IReadOnlyList<string> changed = UpscalerModelChoice.Use(values, "realesr-general-x4v3");
		AssertThat(changed.ToArray()).ContainsExactlyInAnyOrder("texture_upscaling_model", "texture_upscaling_weights");
		AssertThat(values["texture_upscaling_model"]).IsEqual("realesrgan");
		AssertThat(values["texture_upscaling_weights"]).IsEqual("realesr-general-x4v3");
		AssertThat(UpscalerModelChoice.InUse(values)).IsEqual("realesr-general-x4v3");

		AssertThat(UpscalerModelChoice.UseClassical(values).ToArray()).ContainsExactly("texture_upscaling_model");
		AssertThat(values["texture_upscaling_model"]).IsEqual("resample");
		AssertThat(UpscalerModelChoice.InUse(values)).IsNull();

		// Missing keys read as the definitions' defaults (resample).
		AssertThat(UpscalerModelChoice.InUse(new Dictionary<string, string>(StringComparer.Ordinal))).IsNull();

		foreach (string bad in new[] { "../x", string.Empty, "a/b", ".hidden", new string('a', 65) })
		{
			AssertThrown(() => UpscalerModelChoice.Use(values, bad)).IsInstanceOf<ArgumentException>();
		}

		AssertThat(values["texture_upscaling_weights"]).IsEqual("realesr-general-x4v3");
	}

	/// <summary>Import copies pairs, skips invalid names, leaves no .part files, and overwrites on a second import.</summary>
	[TestCase]
	public void ImportCopiesPairsAndOverwrites()
	{
		string root = Fixture();
		try
		{
			string source = Folder(root, "source");
			string models = Path.Combine(root, "models");
			Pair(source, "good-x2", 4, 6);
			Pair(source, "bad name", 1, 1);
			File.WriteAllBytes(Path.Combine(source, "lonely.param"), new byte[1]);

			UpscalerImportResult first = Engine_UpscalerModels.Import(source, models);
			AssertThat(first.Imported.ToArray()).ContainsExactly("good-x2");
			AssertThat(first.Skipped.Select(skip => skip.Name).ToArray()).ContainsExactly("bad name");
			AssertThat(File.ReadAllBytes(Path.Combine(models, "good-x2.bin")).Length).IsEqual(6);
			AssertThat(Directory.GetFiles(models, "*.part").Length).IsEqual(0);
			AssertThat(File.Exists(Path.Combine(models, "lonely.param"))).IsFalse();

			Pair(source, "good-x2", 4, 9);
			UpscalerImportResult second = Engine_UpscalerModels.Import(source, models);
			AssertThat(second.Imported.ToArray()).ContainsExactly("good-x2");
			AssertThat(File.ReadAllBytes(Path.Combine(models, "good-x2.bin")).Length).IsEqual(9);
			AssertThat(Directory.GetFiles(models, "*.part").Length).IsEqual(0);

			// Importing the models folder into itself does nothing, and says why.
			UpscalerImportResult self = Engine_UpscalerModels.Import(models, models);
			AssertThat(self.Imported.Count).IsEqual(0);
			AssertThat(self.Skipped.Count).IsEqual(0);
			AssertThat(self.AlreadyModelsFolder).IsTrue();
			AssertThat(first.AlreadyModelsFolder).IsFalse();
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>
	/// Replacing a model whose new .param cannot be placed leaves the model unlisted: the old .param
	/// is gone before the new .bin lands, so ncnn never sees the old graph beside the new weights.
	/// </summary>
	[TestCase]
	public void AFailedReplaceNeverLeavesAMismatchedPair()
	{
		string root = Fixture();
		try
		{
			string source = Folder(root, "source");
			string models = Folder(root, "models");
			Pair(models, "swap-x2", 3, 3);
			Pair(source, "swap-x2", 4, 8);
			AssertThat(Engine_UpscalerModels.List([models]).Select(model => model.Name).ToArray()).ContainsExactly("swap-x2");

			// A directory where the .param's temporary copy goes makes that one step fail.
			Directory.CreateDirectory(Path.Combine(models, "swap-x2.param.part"));
			UpscalerImportResult result = Engine_UpscalerModels.Import(source, models);

			AssertThat(result.Imported.Count).IsEqual(0);
			AssertThat(result.Skipped.Select(skip => skip.Name).ToArray()).ContainsExactly("swap-x2");
			AssertThat(File.Exists(Path.Combine(models, "swap-x2.param"))).IsFalse();
			AssertThat(File.ReadAllBytes(Path.Combine(models, "swap-x2.bin")).Length).IsEqual(8);
			AssertThat(Engine_UpscalerModels.List([models]).Count).IsEqual(0);

			// Once the blocker is gone, importing again restores a whole, matching pair.
			Directory.Delete(Path.Combine(models, "swap-x2.param.part"));
			AssertThat(Engine_UpscalerModels.Import(source, models).Imported.ToArray()).ContainsExactly("swap-x2");
			AssertThat(File.ReadAllBytes(Path.Combine(models, "swap-x2.param")).Length).IsEqual(4);
			AssertThat(Engine_UpscalerModels.List([models]).Single().Bytes).IsEqual(12L);
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>
	/// What the game will run: the configured model when installed; else the first model found,
	/// marked as a fallback; else nothing (the classical filter); and the classical filter when chosen.
	/// </summary>
	[TestCase]
	public void TheEffectiveChoiceIsWhatTheGameLoads()
	{
		string root = Fixture();
		try
		{
			string models = Folder(root, "models");
			string bin = Folder(root, "bin");
			var values = new Dictionary<string, string>(StringComparer.Ordinal)
			{
				["texture_upscaling_model"] = "realesrgan",
				["texture_upscaling_weights"] = "realesr-general-x4v3",
			};

			// None installed.
			UpscalerEffectiveChoice none = UpscalerModelChoice.Effective(values, [models, bin]);
			AssertThat(none.Kind).IsEqual(UpscalerEffectiveKind.NeuralWithoutModel);
			AssertThat(none.Model).IsNull();
			AssertThat(none.IsConfigured).IsFalse();
			AssertThat(none.StatusLine).IsEqual("No model installed - the game uses the classical filter");

			// Only another model installed: the game falls back to it, and the line says so.
			Pair(bin, "4xFoo", 1, 1);
			UpscalerEffectiveChoice fallback = UpscalerModelChoice.Effective(values, [models, bin]);
			AssertThat(fallback.Kind).IsEqual(UpscalerEffectiveKind.Neural);
			AssertThat(fallback.Model).IsEqual("4xFoo");
			AssertThat(fallback.Configured).IsEqual("realesr-general-x4v3");
			AssertThat(fallback.IsConfigured).IsFalse();
			AssertThat(fallback.StatusLine).IsEqual("In use: 4xFoo (neural) - realesr-general-x4v3 is not installed");
			AssertThat(fallback.Model).IsEqual(Engine_UpscalerModels.Locate("realesr-general-x4v3", [models, bin])!.Value.Name);

			// The configured model installed: an exact match, wherever it is.
			Pair(models, "realesr-general-x4v3", 1, 1);
			UpscalerEffectiveChoice exact = UpscalerModelChoice.Effective(values, [models, bin]);
			AssertThat(exact.Kind).IsEqual(UpscalerEffectiveKind.Neural);
			AssertThat(exact.Model).IsEqual("realesr-general-x4v3");
			AssertThat(exact.IsConfigured).IsTrue();
			AssertThat(exact.StatusLine).IsEqual("In use: realesr-general-x4v3 (neural)");

			// The classical filter chosen: no model is looked up, whatever is installed.
			UpscalerModelChoice.UseClassical(values);
			UpscalerEffectiveChoice classical = UpscalerModelChoice.Effective(values, [models, bin]);
			AssertThat(classical.Kind).IsEqual(UpscalerEffectiveKind.Classical);
			AssertThat(classical.Model).IsNull();
			AssertThat(classical.IsConfigured).IsFalse();
			AssertThat(classical.StatusLine).IsEqual("In use: classical filter");
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>
	/// Locate reports the model under its on-disk name, as List does, so the dialog's row and the
	/// game's model agree even when the settings spell it in another case (a Windows file system
	/// finds it anyway). OnDiskName matches case-insensitively everywhere, so that path runs here.
	/// </summary>
	[TestCase]
	public void TheLocatedNameIsTheNameOnDisk()
	{
		string root = Fixture();
		try
		{
			string models = Folder(root, "models");
			Pair(models, "realesr-x4", 1, 1);

			AssertThat(Engine_UpscalerModels.OnDiskName(models, "RealESR-X4")).IsEqual("realesr-x4");
			AssertThat(Engine_UpscalerModels.OnDiskName(models, "realesr-x4")).IsEqual("realesr-x4");
			AssertThat(Engine_UpscalerModels.OnDiskName(models, "absent")).IsEqual("absent");
			AssertThat(Engine_UpscalerModels.OnDiskName(Path.Combine(root, "missing"), "x")).IsEqual("x");

			Engine_UpscalerModels.UpscalerModelFiles? exact = Engine_UpscalerModels.Locate("realesr-x4", [models]);
			AssertThat(exact!.Value.Name).IsEqual(Engine_UpscalerModels.List([models]).Single().Name);

			// Where the folder is case-sensitive and holds both spellings, the exact one wins.
			Pair(models, "RealESR-X4", 1, 1);
			if (Engine_UpscalerModels.List([models]).Count == 2)
			{
				AssertThat(Engine_UpscalerModels.OnDiskName(models, "RealESR-X4")).IsEqual("RealESR-X4");
				AssertThat(Engine_UpscalerModels.Locate("RealESR-X4", [models])!.Value.Name).IsEqual("RealESR-X4");
			}
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>A settings value of "" (two quote marks) reads as the definition's default, as the game reads it.</summary>
	[TestCase]
	public void AnEmptyQuotedValueReadsAsTheDefault()
	{
		var values = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["texture_upscaling_model"] = "realesrgan",
			["texture_upscaling_weights"] = "\"\"",
		};
		string defaultWeights = RuntimeCVarSet.DefaultOf("texture_upscaling_weights").Trim().Trim('"');
		AssertThat(defaultWeights.Length > 0).IsTrue();
		AssertThat(UpscalerModelChoice.InUse(values)).IsEqual(defaultWeights);

		values["texture_upscaling_weights"] = "  \"some-model-x2\"  ";
		AssertThat(UpscalerModelChoice.InUse(values)).IsEqual("some-model-x2");

		// An empty quoted backend reads as the default backend (the classical filter).
		values["texture_upscaling_model"] = "\"\"";
		AssertThat(UpscalerModelChoice.InUse(values)).IsNull();
		AssertThat(UpscalerModelChoice.Effective(values, []).Kind).IsEqual(UpscalerEffectiveKind.Classical);
	}

	/// <summary>Remove deletes from the models folder only, and refuses invalid names.</summary>
	[TestCase]
	public void RemoveDeletesOnlyFromTheModelsFolder()
	{
		string root = Fixture();
		try
		{
			string models = Folder(root, "models");
			string bin = Folder(root, "bin");
			Pair(models, "mine", 1, 1);
			Pair(bin, "shipped", 1, 1);

			AssertThat(Engine_UpscalerModels.Remove("shipped", models)).IsFalse();
			AssertThat(File.Exists(Path.Combine(bin, "shipped.param"))).IsTrue();
			AssertThat(Engine_UpscalerModels.Remove("../bin/shipped", models)).IsFalse();
			AssertThat(File.Exists(Path.Combine(bin, "shipped.bin"))).IsTrue();

			AssertThat(Engine_UpscalerModels.Remove("mine", models)).IsTrue();
			AssertThat(File.Exists(Path.Combine(models, "mine.param"))).IsFalse();
			AssertThat(File.Exists(Path.Combine(models, "mine.bin"))).IsFalse();
			AssertThat(Engine_UpscalerModels.Remove("mine", models)).IsFalse();
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>Names: letters, digits, '.', '_' and '-', 1-64 long, no leading dot, no "..".</summary>
	[TestCase]
	public void ValidNamesAreFileNamesThatCannotClimbOut()
	{
		foreach (string good in new[] { "realesr-general-x4v3", "4xLSDIRCompactC3", "a", "model_v1.2", new string('a', 64) })
		{
			AssertThat(Engine_UpscalerModels.IsValidName(good)).OverrideFailureMessage($"'{good}'").IsTrue();
		}

		foreach (string bad in new[] { string.Empty, ".x", "a..b", "a/b", "a\\b", "a b", "ü", new string('a', 65) })
		{
			AssertThat(Engine_UpscalerModels.IsValidName(bad)).OverrideFailureMessage($"'{bad}'").IsFalse();
		}

		// Windows device names, in any case and before an extension, are refused on every system.
		foreach (string device in new[] { "CON", "con", "Prn", "aux", "NUL", "nul.x4", "NUL.param", "COM1", "com9", "LPT1", "lpt9.model" })
		{
			AssertThat(Engine_UpscalerModels.IsValidName(device)).OverrideFailureMessage($"'{device}'").IsFalse();
		}

		// Only the exact device stems: longer names that start with one are ordinary names.
		foreach (string ordinary in new[] { "console", "nul-x4", "auxiliary.x2", "COM0", "COM10", "LPT", "com1x", "connect" })
		{
			AssertThat(Engine_UpscalerModels.IsValidName(ordinary)).OverrideFailureMessage($"'{ordinary}'").IsTrue();
		}
	}

	/// <summary>CheckUrl takes an absolute https URL only.</summary>
	[TestCase]
	public void CheckUrlAcceptsHttpsOnly()
	{
		AssertThat(UpscalerModelDownloader.CheckUrl("https://github.com/o/r/releases/download/t/m.bin")).IsEqual(string.Empty);
		foreach (string bad in new[] { "http://github.com/m.bin", "/releases/m.bin", "m.bin", "not a url", string.Empty, "ftp://x/m.bin" })
		{
			AssertThat(UpscalerModelDownloader.CheckUrl(bad)).OverrideFailureMessage($"'{bad}'").IsNotEqual(string.Empty);
		}
	}

	/// <summary>VerifyAndPlace installs a file with the right hash, and with a wrong one deletes the temporary and installs nothing.</summary>
	[TestCase]
	public void VerifyAndPlaceChecksTheHash()
	{
		string root = Fixture();
		try
		{
			byte[] content = { 1, 2, 3, 4, 5 };
			string sha = Convert.ToHexString(SHA256.HashData(content));
			string temp = Path.Combine(root, "m.bin.download");
			string final = Path.Combine(root, "m.bin");

			File.WriteAllBytes(temp, content);
			AssertThat(UpscalerModelDownloader.VerifyAndPlace(temp, final, sha.ToLowerInvariant())).IsEqual(string.Empty);
			AssertThat(File.Exists(temp)).IsFalse();
			AssertThat(File.ReadAllBytes(final)).IsEqual(content);

			File.Delete(final);
			File.WriteAllBytes(temp, content);
			string wrong = new string('0', 64);
			AssertThat(UpscalerModelDownloader.VerifyAndPlace(temp, final, wrong)).IsEqual(UpscalerModelDownloader.ChecksumError);
			AssertThat(File.Exists(temp)).IsFalse();
			AssertThat(File.Exists(final)).IsFalse();
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>An unpublished (placeholder) model is refused at once, with no network and no files.</summary>
	[TestCase]
	public void DownloadingAnUnpublishedModelIsRefusedAtOnce()
	{
		string root = Fixture();
		try
		{
			string models = Path.Combine(root, "models");
			var placeholder = new UpscalerModelFile(
				"https://example.invalid/" + UpscalerModelCatalog.PlaceholderMarker + "/m.param",
				UpscalerModelCatalog.PlaceholderMarker + "-SHA256");
			var unpublished = new UpscalerModelDownload("m", "M", "BSD-3-Clause", "About", placeholder, placeholder);
			AssertThat(unpublished.IsPublished).IsFalse();
			string error = UpscalerModelDownloader.DownloadAsync(
				unpublished, models, null, CancellationToken.None).GetAwaiter().GetResult();
			AssertThat(error).IsEqual(UpscalerModelDownloader.NotPublishedError);
			AssertThat(Directory.Exists(models)).IsFalse();
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>Every catalog entry is a valid, published BSD-3-Clause model pinned to its release assets; records pin only when real.</summary>
	[TestCase]
	public void TheCatalogEntryIsPublishedAndPinned()
	{
		AssertThat(UpscalerModelCatalog.Models.Count > 0).IsTrue();
		foreach (UpscalerModelDownload model in UpscalerModelCatalog.Models)
		{
			AssertThat(Engine_UpscalerModels.IsValidName(model.Name)).IsTrue();
			AssertThat(model.Licence).IsEqual("BSD-3-Clause");
			AssertThat(model.Param.IsPinned).IsTrue();
			AssertThat(model.Bin.IsPinned).IsTrue();
			AssertThat(model.IsPublished).IsTrue();
			AssertThat((model.Param.Url + model.Param.Sha256 + model.Bin.Url + model.Bin.Sha256)
				.Contains(UpscalerModelCatalog.PlaceholderMarker, StringComparison.Ordinal)).IsFalse();
		}

		UpscalerModelDownload general = UpscalerModelCatalog.Models.Single(model => model.Name == "realesr-general-x4v3");
		const string release = "https://github.com/johnjdownes/Return-To-Albion/releases/download/upscaler-models-v1/";
		AssertThat(general.Param.Url).IsEqual(release + "realesr-general-x4v3.param");
		AssertThat(general.Param.Sha256).IsEqual("b41dac5ec6a213cc6983792f5e66b066e906aead0e6eaed9bc4644b281186921");
		AssertThat(general.Bin.Url).IsEqual(release + "realesr-general-x4v3.bin");
		AssertThat(general.Bin.Sha256).IsEqual("6e92abc6d75cd0e7f7a0a91e7514bc7694f3cbbfe31a5b2a1bbb04b3ee0bdee2");

		// Every entry is pinned exactly: the names are unique, carry a scale the native parser
		// (ModelScale in upscaler.cpp: first 'x' or 'X' followed by 2..8) reads as 4, and
		// each file sits on the release under its own name.
		AssertThat(UpscalerModelCatalog.Models.Select(model => model.Name).Distinct().Count())
			.IsEqual(UpscalerModelCatalog.Models.Count);
		var expected = new Dictionary<string, (string Param, string Bin)>
		{
			["realesr-general-x4v3"] = ("b41dac5ec6a213cc6983792f5e66b066e906aead0e6eaed9bc4644b281186921", "6e92abc6d75cd0e7f7a0a91e7514bc7694f3cbbfe31a5b2a1bbb04b3ee0bdee2"),
			["realesr-animevideov3-x4"] = ("7ba1e53c63d312abd1aca189518dfd6662ad87a3b348bcd52c0f21178dc80fc4", "3aa6f227bb87747bd3b5387304f0391ed7dbbb35ce9f9efdc15e5bfd14e48643"),
			["realesrgan-x4plus-anime-6b"] = ("8fb8b2a113e8310988e147fd1d25f4175766ec52a9416eff358b1ba1f1c5f6ed", "8ae291bcc76a4c0ef390e3083320de7f3beb43e82df689f6f2e4caa46e93516c"),
		};
		AssertThat(UpscalerModelCatalog.Models.Count).IsEqual(expected.Count);
		foreach (UpscalerModelDownload model in UpscalerModelCatalog.Models)
		{
			AssertThat(expected.ContainsKey(model.Name)).IsTrue();
			AssertThat(model.Param.Url).IsEqual(release + model.Name + ".param");
			AssertThat(model.Bin.Url).IsEqual(release + model.Name + ".bin");
			AssertThat(model.Param.Sha256).IsEqual(expected[model.Name].Param);
			AssertThat(model.Bin.Sha256).IsEqual(expected[model.Name].Bin);
			AssertThat(Engine_UpscalerModels.ScaleFromName(model.Name)).IsEqual(4);
		}

		var pinned = new UpscalerModelFile(
			"https://github.com/owner/repo/releases/download/upscaler-models-v1/m.bin", new string('a', 63) + "F");
		AssertThat(pinned.IsPinned).IsTrue();
		AssertThat((pinned with { Url = "http://github.com/owner/repo/m.bin" }).IsPinned).IsFalse();
		AssertThat((pinned with { Url = "https://github.com/PLACEHOLDER/repo/m.bin" }).IsPinned).IsFalse();
		AssertThat((pinned with { Sha256 = new string('a', 63) }).IsPinned).IsFalse();
		AssertThat((pinned with { Sha256 = new string('g', 64) }).IsPinned).IsFalse();
		AssertThat(new UpscalerModelDownload("m", "M", "BSD-3-Clause", "About", pinned, pinned).IsPublished).IsTrue();
	}

	/// <summary>A 404 reads as "not available yet"; other failures keep the refused message; success is empty.</summary>
	[TestCase]
	public void StatusErrorMapsNotFoundToNotAvailable()
	{
		AssertThat(UpscalerModelDownloader.StatusError(System.Net.HttpStatusCode.NotFound))
			.IsEqual(UpscalerModelDownloader.NotAvailableError);
		AssertThat(UpscalerModelDownloader.StatusError(System.Net.HttpStatusCode.Forbidden))
			.IsEqual("The download was refused (HTTP 403).");
		AssertThat(UpscalerModelDownloader.StatusError(System.Net.HttpStatusCode.InternalServerError))
			.IsEqual("The download was refused (HTTP 500).");
		AssertThat(UpscalerModelDownloader.StatusError(System.Net.HttpStatusCode.OK)).IsEqual(string.Empty);
	}

	/// <summary>The native library counts under each of its four file names, and not when absent.</summary>
	[TestCase]
	public void LibraryPresentKnowsEveryFileName()
	{
		string root = Fixture();
		try
		{
			AssertThat(Engine_UpscalerModels.LibraryPresent(root)).IsFalse();
			foreach (string file in new[] { "refii_upscaler.dll", "librefii_upscaler.dll", "librefii_upscaler.so", "librefii_upscaler.dylib" })
			{
				string path = Path.Combine(root, file);
				File.WriteAllBytes(path, new byte[1]);
				AssertThat(Engine_UpscalerModels.LibraryPresent(root)).OverrideFailureMessage(file).IsTrue();
				File.Delete(path);
			}

			AssertThat(Engine_UpscalerModels.LibraryPresent(root)).IsFalse();
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	/// <summary>The game looks in the models folder first, then beside the native library.</summary>
	[TestCase]
	public void TheModelsFolderIsSearchedBeforeBin()
	{
		AssertThat(Engine_UpscalerModels.FolderName).IsEqual("upscaler-models");
		string library = File.ReadAllText(Path.Combine(
			RepoSourceHelper.RepoRoot, "Godot", "src", "Engine", "tex", "Engine_TexEnhance.cs"));
		AssertThat(library).Contains("Engine_UpscalerModels.Locate(configured, directories)");
		string esrgan = File.ReadAllText(Path.Combine(
			RepoSourceHelper.RepoRoot, "Godot", "src", "Engine", "tex", "Engine_TexRealEsrgan.cs"));
		AssertThat(esrgan).NotContains("FindAnyWeights");
	}

	private static string Fixture()
	{
		string root = Path.Combine(Path.GetTempPath(), "refii-upscaler-models-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		return root;
	}

	private static string Folder(string root, string name)
	{
		string path = Path.Combine(root, name);
		Directory.CreateDirectory(path);
		return path;
	}

	private static void Pair(string directory, string name, int paramBytes, int binBytes)
	{
		File.WriteAllBytes(Path.Combine(directory, name + ".param"), new byte[paramBytes]);
		File.WriteAllBytes(Path.Combine(directory, name + ".bin"), new byte[binBytes]);
	}
}
