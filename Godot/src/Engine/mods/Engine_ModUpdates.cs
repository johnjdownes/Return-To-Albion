using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Refii.Mods;

/// <summary>
/// Where a mod's author publishes new versions: its <c>mod.toml</c>'s optional <c>[update]</c> table.
/// <c>type = "github"</c> with <c>repo = "owner/name"</c> (the public Releases API, no key; <c>asset</c>
/// picks the release file when there is more than one package), or <c>type = "url"</c> with an HTTPS
/// <c>url</c> to a JSON file <c>{ "version", "download", "sha256" }</c>.
/// </summary>
public sealed record ModUpdateSource(string Type, string Repo, string Url, string Asset);

/// <summary>A newer version a mod's source offers: where to download it and the SHA-256 it must have.</summary>
public sealed record ModUpdateOffer(string Mod, string Installed, string Version, string Download, string Sha256);

/// <summary>
/// MOD UPDATE CHECKS (AAA-18, decided 9 Dec): each mod names its own source; there is no central
/// Refii server, no Nexus, no mod.io. The rules every check keeps:
/// <list type="bullet">
/// <item>HTTPS only, for the source and the download alike.</item>
/// <item>A SHA-256 is required, and the download must match it before it is installed.</item>
/// <item>Checks run when the player asks, or at most once a day (<see cref="ShouldCheck"/>).</item>
/// <item>The player confirms each download, and the saves are backed up before an install.</item>
/// </list>
/// This class is the pure part: what a source is allowed to be, how its answer reads, and the hash
/// check. The launcher's Modding tab does the fetching and asking.
/// </summary>
public static class ModUpdates
{
	public const string GitHub = "github";
	public const string Url = "url";

	/// <summary>How often a check runs unasked.</summary>
	public static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);

	/// <summary>The file in the mods folder that remembers when the last check ran.</summary>
	public const string LastCheckFileName = "update-check.txt";

	private static readonly Regex RepoPattern = new(@"^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9._-]{1,100}$", RegexOptions.CultureInvariant);
	private static readonly Regex HexSha256 = new("^[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant);

	/// <summary>Whether a source can be checked; <paramref name="error"/> says why not.</summary>
	public static bool Validate(ModUpdateSource source, out string error)
	{
		error = string.Empty;
		switch (source.Type)
		{
			case GitHub when !RepoPattern.IsMatch(source.Repo):
				error = $"update repo \"{source.Repo}\" is not owner/name";
				return false;
			case GitHub:
				return true;
			case Url when !IsHttps(source.Url):
				error = "update url must be an https:// address";
				return false;
			case Url:
				return true;
			default:
				error = $"update type \"{source.Type}\" is not github or url";
				return false;
		}
	}

	/// <summary>Whether a text is an absolute https:// URL with a host.</summary>
	public static bool IsHttps(string? text) =>
		Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length != 0;

	/// <summary>The address a source's check reads.</summary>
	public static string CheckAddress(ModUpdateSource source) =>
		source.Type == GitHub ? $"https://api.github.com/repos/{source.Repo}/releases/latest" : source.Url;

	/// <summary>Whether to check now: asked for, or a day since the last check (none counts as long ago).</summary>
	public static bool ShouldCheck(DateTime? lastCheckUtc, DateTime nowUtc, bool requested) =>
		requested || lastCheckUtc is null || nowUtc - lastCheckUtc.Value >= CheckInterval;

	/// <summary>When the last check ran, from the mods folder; null when never.</summary>
	public static DateTime? LastCheck(string modsRoot)
	{
		string path = Path.Combine(modsRoot, LastCheckFileName);
		try
		{
			return File.Exists(path) && DateTime.TryParse(File.ReadAllText(path).Trim(), CultureInfo.InvariantCulture,
				DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime when)
				? when
				: null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	/// <summary>Remembers that a check ran at <paramref name="nowUtc"/>.</summary>
	public static void RecordCheck(string modsRoot, DateTime nowUtc) =>
		Refii.Launcher.Core.AtomicFile.WriteAllText(Path.Combine(modsRoot, LastCheckFileName),
			nowUtc.ToString("O", CultureInfo.InvariantCulture) + "\n", new System.Text.UTF8Encoding(false));

	/// <summary>
	/// What a source's answer offers for <paramref name="mod"/> at <paramref name="installed"/>: an offer
	/// when it names a newer version with an HTTPS download and a SHA-256, else null with
	/// <paramref name="reason"/> said (empty when the mod is simply up to date).
	/// </summary>
	public static ModUpdateOffer? Read(ModUpdateSource source, string mod, string installed, string answer, out string reason)
	{
		reason = string.Empty;
		string version, download, sha;
		try
		{
			using JsonDocument document = JsonDocument.Parse(answer);
			JsonElement root = document.RootElement;
			if (source.Type == GitHub)
			{
				(version, download, sha) = ReadGitHubRelease(root, source.Asset);
			}
			else
			{
				version = Text(root, "version");
				download = Text(root, "download");
				sha = Text(root, "sha256");
			}
		}
		catch (JsonException exception)
		{
			reason = "the update source's answer is not JSON: " + exception.Message;
			return null;
		}

		version = version.TrimStart('v', 'V');
		if (version.Length == 0)
		{
			reason = "the update source names no version";
			return null;
		}

		if (ModRequirement.CompareVersions(version, installed) <= 0)
		{
			return null;
		}

		if (!IsHttps(download))
		{
			reason = $"version {version}'s download is not an https:// address";
			return null;
		}

		if (!HexSha256.IsMatch(sha))
		{
			reason = $"version {version} gives no SHA-256, so it cannot be checked";
			return null;
		}

		return new ModUpdateOffer(mod, installed, version, download, sha.ToLowerInvariant());
	}

	/// <summary>
	/// A GitHub release: its tag, and the package asset (the one named <paramref name="asset"/>, else
	/// the only <c>.f2mod</c>/<c>.f3mod</c>/<c>.zip</c>) with the SHA-256 GitHub states for it
	/// (<c>"digest": "sha256:…"</c>).
	/// </summary>
	private static (string Version, string Download, string Sha) ReadGitHubRelease(JsonElement root, string asset)
	{
		string version = Text(root, "tag_name");
		if (!root.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
		{
			return (version, string.Empty, string.Empty);
		}

		JsonElement? chosen = null;
		int packages = 0;
		foreach (JsonElement item in assets.EnumerateArray())
		{
			string name = Text(item, "name");
			if (asset.Length != 0)
			{
				if (string.Equals(name, asset, StringComparison.OrdinalIgnoreCase))
				{
					chosen = item;
				}
			}
			else if (name.EndsWith(".f2mod", StringComparison.OrdinalIgnoreCase) ||
				name.EndsWith(".f3mod", StringComparison.OrdinalIgnoreCase) ||
				name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
			{
				chosen = item;
				packages++;
			}
		}

		if (chosen is not { } picked || packages > 1)
		{
			return (version, string.Empty, string.Empty);
		}

		string digest = Text(picked, "digest");
		string sha = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..] : string.Empty;
		return (version, Text(picked, "browser_download_url"), sha);
	}

	private static string Text(JsonElement element, string name) =>
		element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
			? value.GetString() ?? string.Empty
			: string.Empty;

	/// <summary>Whether a downloaded file's SHA-256 is <paramref name="expected"/> (hex, any case).</summary>
	public static bool Matches(string path, string expected)
	{
		using FileStream stream = File.OpenRead(path);
		string actual = Refii.Core.Engine_Hash.Sha256Hex(stream);
		return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>The mods that name an update source, each with its installed version.</summary>
	public static List<(string Mod, string Version, ModUpdateSource Source)> Sources(IEnumerable<ModInstall> mods)
	{
		var list = new List<(string, string, ModUpdateSource)>();
		foreach (ModInstall mod in mods)
		{
			if (mod.Metadata.Update is { } source)
			{
				list.Add((mod.Name, mod.Metadata.Version, source));
			}
		}

		return list;
	}
}
