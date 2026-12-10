namespace Refii.Tests.Modding;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Mods;

/// <summary>
/// The Modding tab's tools (9B-5a AAA-18): named loadouts round trip and come back without the mods
/// since removed; the conflict order says who wins over whom; and the update checks keep their rules
/// (HTTPS only, SHA-256 required, at most daily, newer only), from a mod's own <c>[update]</c> table.
/// </summary>
[TestSuite]
public class ModLoadoutsAndUpdatesTests
{
	private static string NewRoot()
	{
		string root = Path.Combine(Refii.Tests.TestTemp.Root, "refii-loadouts-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		return root;
	}

	private static ModLoadOrder Order(string[] order, string[] enabled)
	{
		var result = new ModLoadOrder();
		result.Order.AddRange(order);
		result.Enabled.AddRange(enabled);
		return result;
	}

	[TestCase]
	public void ALoadoutRoundTripsAndReplacesOneOfTheSameName()
	{
		string root = NewRoot();
		ModLoadOrder order = Order(new[] { "hd-ui", "economy", "camera" }, new[] { "hd-ui", "camera" });
		order.Pins["art/gui/hud.bgf"] = "camera";
		ModLoadouts.Save(root, "Pretty", order);
		ModLoadouts.Save(root, "Plain", Order(new[] { "camera", "hd-ui" }, Array.Empty<string>()));
		ModLoadouts.Save(root, "pretty", order);

		List<ModLoadouts.Loadout> all = ModLoadouts.Read(root);
		AssertThat(all.Select(l => l.Name).ToArray()).ContainsExactly("Plain", "pretty");
		ModLoadouts.Loadout pretty = all[1];
		AssertThat(pretty.Order.ToArray()).ContainsExactly("hd-ui", "economy", "camera");
		AssertThat(pretty.Enabled.ToArray()).ContainsExactly("hd-ui", "camera");
		AssertThat(pretty.Pins["ART/GUI/HUD.BGF"]).IsEqual("camera");
		// Written whole: no temporary file beside it.
		AssertThat(Directory.GetFiles(root).Select(Path.GetFileName).ToArray()).ContainsExactly(ModLoadouts.Filename);

		AssertThat(ModLoadouts.Delete(root, "PLAIN")).IsTrue();
		AssertThat(ModLoadouts.Delete(root, "Plain")).IsFalse();
		AssertThat(ModLoadouts.Read(root).Count).IsEqual(1);
	}

	[TestCase]
	public void UsingALoadoutKeepsNewModsOffAndSkipsRemovedOnes()
	{
		var loadout = new ModLoadouts.Loadout("Set", new List<string> { "gone", "camera", "hd-ui" },
			new List<string> { "gone", "camera" }, new Dictionary<string, string> { ["a.bgf"] = "gone", ["b.bgf"] = "camera" });

		ModLoadOrder order = ModLoadouts.Apply(loadout, new[] { "hd-ui", "camera", "fresh" }, out List<string> missing);
		AssertThat(missing.ToArray()).ContainsExactly("gone");
		AssertThat(order.Order.ToArray()).ContainsExactly("camera", "hd-ui", "fresh");
		AssertThat(order.Enabled.ToArray()).ContainsExactly("camera");
		AssertThat(order.Pins.Keys.ToArray()).ContainsExactly("b.bgf");
	}

	[TestCase]
	public void TheConflictOrderSaysWhoWinsOverWhomAndHowOften()
	{
		var resolved = new List<ResolvedEntry>
		{
			new() { Path = "a", Owner = "hd-ui", Shadowed = new List<string> { "camera", "game" } },
			new() { Path = "b", Owner = "hd-ui", Shadowed = new List<string> { "camera" } },
			new() { Path = "c", Owner = "camera", Shadowed = new List<string> { "economy" } },
			new() { Path = "d", Owner = "economy", Shadowed = new List<string> { "game" } },
			new() { Path = "e", Owner = string.Empty, Shadowed = new List<string>() },
		};

		List<ModConflictOrder.Pair> pairs = ModConflictOrder.Pairs(resolved);
		AssertThat(pairs.Count).IsEqual(2);
		AssertThat(pairs[0]).IsEqual(new ModConflictOrder.Pair("hd-ui", "camera", 2));
		AssertThat(pairs[1]).IsEqual(new ModConflictOrder.Pair("camera", "economy", 1));
		AssertThat(ModConflictOrder.Lines(pairs)[1]).IsEqual("camera  ▶  economy  ·  1 file");
	}

	[TestCase]
	public void AModsUpdateTableIsReadAndWrittenBack()
	{
		const string toml = "title = \"Camera\"\nversion = \"1.2\"\n\n[update]\ntype = \"github\"\nrepo = \"someone/camera-mod\"\nasset = \"camera.f2mod\"\n";
		ModMetadata meta = ModWorkspace.ParseModToml(toml);
		AssertThat(meta.Title).IsEqual("Camera");
		AssertThat(meta.Update).IsEqual(new ModUpdateSource("github", "someone/camera-mod", string.Empty, "camera.f2mod"));

		ModMetadata again = ModWorkspace.ParseModToml(ModWorkspace.FormatModToml(meta));
		AssertThat(again.Update).IsEqual(meta.Update);
		AssertThat(again.Version).IsEqual("1.2");
		AssertThat(ModWorkspace.ParseModToml("title = \"No updates\"").Update).IsNull();
	}

	[TestCase]
	public void OnlyGithubReposAndHttpsAddressesAreSources()
	{
		AssertThat(ModUpdates.Validate(new ModUpdateSource("github", "owner/name", "", ""), out _)).IsTrue();
		AssertThat(ModUpdates.Validate(new ModUpdateSource("github", "owner/name/extra", "", ""), out _)).IsFalse();
		AssertThat(ModUpdates.Validate(new ModUpdateSource("url", "", "https://example.org/mod.json", ""), out _)).IsTrue();
		AssertThat(ModUpdates.Validate(new ModUpdateSource("url", "", "http://example.org/mod.json", ""), out string why)).IsFalse();
		AssertThat(why).Contains("https");
		AssertThat(ModUpdates.Validate(new ModUpdateSource("nexus", "", "", ""), out _)).IsFalse();
		AssertThat(ModUpdates.CheckAddress(new ModUpdateSource("github", "owner/name", "", "")))
			.IsEqual("https://api.github.com/repos/owner/name/releases/latest");
	}

	private const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

	[TestCase]
	public void AUrlSourceOffersANewerVersionWithItsHash()
	{
		var source = new ModUpdateSource("url", "", "https://example.org/mod.json", "");
		string answer = $"{{\"version\":\"1.3\",\"download\":\"https://example.org/camera-1.3.f2mod\",\"sha256\":\"{Sha.ToUpperInvariant()}\"}}";
		ModUpdateOffer? offer = ModUpdates.Read(source, "camera", "1.2", answer, out string reason);
		AssertThat(reason).IsEmpty();
		AssertThat(offer).IsEqual(new ModUpdateOffer("camera", "1.2", "1.3", "https://example.org/camera-1.3.f2mod", Sha));

		AssertThat(ModUpdates.Read(source, "camera", "1.3", answer, out reason)).IsNull();
		AssertThat(reason).IsEmpty();
	}

	[TestCase]
	public void AnOfferWithoutHttpsOrAHashIsRefused()
	{
		var source = new ModUpdateSource("url", "", "https://example.org/mod.json", "");
		AssertThat(ModUpdates.Read(source, "m", "1.0",
			$"{{\"version\":\"2.0\",\"download\":\"http://example.org/m.f2mod\",\"sha256\":\"{Sha}\"}}", out string reason)).IsNull();
		AssertThat(reason).Contains("https");
		AssertThat(ModUpdates.Read(source, "m", "1.0",
			"{\"version\":\"2.0\",\"download\":\"https://example.org/m.f2mod\"}", out reason)).IsNull();
		AssertThat(reason).Contains("SHA-256");
		AssertThat(ModUpdates.Read(source, "m", "1.0", "not json", out reason)).IsNull();
		AssertThat(reason).Contains("JSON");
	}

	[TestCase]
	public void AGithubReleaseOffersItsPackageWithGithubsDigest()
	{
		var source = new ModUpdateSource("github", "someone/camera-mod", "", "");
		string release = "{\"tag_name\":\"v1.4.0\",\"assets\":[" +
			"{\"name\":\"README.txt\",\"browser_download_url\":\"https://github.com/x/README.txt\"}," +
			$"{{\"name\":\"camera.f2mod\",\"browser_download_url\":\"https://github.com/x/camera.f2mod\",\"digest\":\"sha256:{Sha}\"}}]}}";
		ModUpdateOffer? offer = ModUpdates.Read(source, "camera", "1.2", release, out _);
		AssertThat(offer!.Version).IsEqual("1.4.0");
		AssertThat(offer.Download).IsEqual("https://github.com/x/camera.f2mod");
		AssertThat(offer.Sha256).IsEqual(Sha);

		// Two packages and no asset named: it cannot tell which, so it offers nothing.
		string two = "{\"tag_name\":\"v2\",\"assets\":[" +
			$"{{\"name\":\"a.f2mod\",\"browser_download_url\":\"https://github.com/x/a.f2mod\",\"digest\":\"sha256:{Sha}\"}}," +
			$"{{\"name\":\"b.f2mod\",\"browser_download_url\":\"https://github.com/x/b.f2mod\",\"digest\":\"sha256:{Sha}\"}}]}}";
		AssertThat(ModUpdates.Read(source, "camera", "1.2", two, out _)).IsNull();
		AssertThat(ModUpdates.Read(source with { Asset = "b.f2mod" }, "camera", "1.2", two, out _)!.Download)
			.IsEqual("https://github.com/x/b.f2mod");
	}

	[TestCase]
	public void ChecksRunWhenAskedOrOnceADay()
	{
		DateTime now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
		AssertThat(ModUpdates.ShouldCheck(null, now, false)).IsTrue();
		AssertThat(ModUpdates.ShouldCheck(now.AddHours(-23), now, false)).IsFalse();
		AssertThat(ModUpdates.ShouldCheck(now.AddHours(-23), now, true)).IsTrue();
		AssertThat(ModUpdates.ShouldCheck(now.AddHours(-24), now, false)).IsTrue();

		string root = NewRoot();
		AssertThat(ModUpdates.LastCheck(root)).IsNull();
		ModUpdates.RecordCheck(root, now);
		AssertThat(ModUpdates.LastCheck(root)).IsEqual(now);
	}

	[TestCase]
	public void ADownloadMustMatchItsHash()
	{
		string file = Path.Combine(NewRoot(), "mod.f2mod");
		File.WriteAllText(file, "abc");
		const string abc = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
		AssertThat(ModUpdates.Matches(file, abc.ToUpperInvariant())).IsTrue();
		AssertThat(ModUpdates.Matches(file, Sha)).IsFalse();
	}
}
