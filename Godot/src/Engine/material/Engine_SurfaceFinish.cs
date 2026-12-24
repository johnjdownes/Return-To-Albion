using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Refii.Models;

/// <summary>
/// WHICH SURFACES MIRROR UNDER RAY TRACING, by the name of their texture. The game marks no metal: gold and brass show it
/// in the colour of their highlight (<c>fable_metal</c>), but steel's highlight is as grey as that of skin or wood. The
/// artists' texture names often say what a surface is, so a name is asked first, and only a name that says nothing leaves
/// it to the highlight.
/// </summary>
/// <remarks>
/// THE PLAYER HAS THE LAST WORD: <see cref="ListPath"/>, a text file beside the settings file, one <c>name = finish</c>
/// line each, read once per launch. What was decided for each surface seen, and why, goes to <see cref="ReportPath"/>.
/// Asked once per material built, on any thread.
/// </remarks>
public static class Engine_SurfaceFinish
{
	/// <summary>What a surface is taken for. The values are the shader's (<see cref="ShaderParameter"/>).</summary>
	public enum Finish
	{
		/// <summary>The name says nothing; the shader judges the highlight.</summary>
		ByHighlight = 0,

		/// <summary>Never mirrors, however strong its highlight is.</summary>
		Dull = 1,

		/// <summary>Mirrors where its highlight is fairly strong: glass, marble.</summary>
		Polished = 2,

		/// <summary>Mirrors wherever it has a highlight at all, so a sword's wooden grip still does not.</summary>
		Metal = 3,
	}

	/// <summary>The shader parameter a sorted material carries.</summary>
	public const string ShaderParameter = "traced_finish";

	// A word of five letters or more is found inside a longer one ("steelsword"). A shorter one must stand alone:
	// "iron" is also in "environment".
	private static readonly string[] MetalWords =
	{
		"iron", "steel", "metal", "gold", "golden", "silver", "bronze", "brass", "copper", "pewter", "chrome", "tin", "chainmail",
		"sword", "katana", "cutlass", "cleaver", "blade", "helmet", "axe", "mace", "armour", "armor", "coin", "anvil",
	};

	private static readonly string[] PolishedWords =
	{
		"glass", "mirror", "marble", "polished", "porcelain", "ceramic", "crystal", "gem", "jewel", "lacquer", "varnish", "ice",
	};

	private static readonly string[] DullWords =
	{
		"skin", "hair", "beard", "fur", "cloth", "fabric", "linen", "wool", "carpet", "canvas", "rope", "straw", "hay", "thatch",
		"grass", "leaf", "leaves", "foliage", "bark", "moss", "dirt", "mud", "soil", "sand", "plaster",
	};

	private static readonly ConcurrentDictionary<string, (Finish Finish, string Why)> Seen = new(StringComparer.OrdinalIgnoreCase);
	private static readonly Lazy<List<KeyValuePair<string, Finish>>> List = new(ReadList);
	private static int _reportWaits;
	private static int _subscribed;

	/// <summary>The player's own list, <c>refii.surfaces.txt</c> beside <c>refii.toml</c> (<c>refiii</c> for Fable 3).</summary>
	public static string ListPath => Path.ChangeExtension(Refii.Launcher.Core.Installer.GetRuntimeConfigPath(Refii.Core.Engine_Title.Active), ".surfaces.txt");

	/// <summary>What each surface seen was taken for, in the title's log folder.</summary>
	public static string ReportPath => Path.Combine(Refii.Core.Engine_Title.Active.LogsDirectory, "surfaces.txt");

	/// <summary>
	/// A material's finish, noted for the report. Always <see cref="Finish.ByHighlight"/> on an engine without ray tracing,
	/// where nothing reads it.
	/// </summary>
	/// <param name="diffuse">The surface's colour texture.</param>
	/// <param name="paintedReflection">Whether the original gave it an environment map, so it is a mirror whatever its name.</param>
	public static Finish Of(string diffuse, bool paintedReflection)
	{
		if (!Refii.Core.Engine_Rtx.RayTracingBuilt || string.IsNullOrEmpty(diffuse))
		{
			return Finish.ByHighlight;
		}

		if (Interlocked.Exchange(ref _subscribed, 1) == 0)
		{
			Refii.Core.Engine_Rtx.TracedChanged += ScheduleReportIfTraced;
		}

		(Finish Finish, string Why) found = Sort(diffuse, paintedReflection, List.Value);
		if (Seen.TryAdd(diffuse, found))
		{
			ScheduleReportIfTraced();
		}

		return found.Finish;
	}

	private static void ScheduleReportIfTraced()
	{
		if (Refii.Core.Engine_Rtx.ReflectionsTraced && !Seen.IsEmpty && Interlocked.Exchange(ref _reportWaits, 1) == 0)
		{
			// A level builds its materials in one burst: one report for all of them.
			_ = Task.Delay(TimeSpan.FromSeconds(10)).ContinueWith(_ => WriteReport(), TaskScheduler.Default);
		}
	}

	/// <summary>
	/// The finish of the texture at <paramref name="path"/>, and what decided it: the first matching line of
	/// <paramref name="list"/>, a painted reflection, or a word in the file name. A name that is both
	/// a mirror and dull ("steel_cloth") says nothing. Pure.
	/// </summary>
	internal static (Finish Finish, string Why) Sort(string path, bool paintedReflection, IReadOnlyList<KeyValuePair<string, Finish>> list)
	{
		string whole = path.Replace('\\', '/');
		string name = Path.GetFileNameWithoutExtension(whole);
		foreach ((string pattern, Finish finish) in list)
		{
			if (FileSystemName.MatchesSimpleExpression(pattern, name) || FileSystemName.MatchesSimpleExpression(pattern, whole))
			{
				return (finish, $"your list, \"{pattern}\"");
			}
		}

		if (paintedReflection)
		{
			return (Finish.ByHighlight, "the game painted a reflection on it");
		}

		if (Refii.Hero.Engine_SkinSurfaces.IsSkin(path))
		{
			return (Finish.Dull, "human skin");
		}

		List<string> words = Words(name);
		(Finish, string[])[] kinds = { (Finish.Metal, MetalWords), (Finish.Polished, PolishedWords), (Finish.Dull, DullWords) };
		(Finish Finish, string Why) found = (Finish.ByHighlight, "the name says nothing, its highlight decides");
		foreach ((Finish finish, string[] known) in kinds)
		{
			string? word = known.FirstOrDefault(one => words.Exists(has => has == one || (one.Length >= 5 && has.Contains(one, StringComparison.Ordinal))));
			if (word is null)
			{
				continue;
			}

			if (found.Finish == Finish.Metal && finish == Finish.Polished)
			{
				continue; // "polished_steel": both mirror, and steel is what it is made of.
			}

			if (found.Finish != Finish.ByHighlight)
			{
				return (Finish.ByHighlight, $"the name says both {found.Finish} and {finish}, its highlight decides");
			}

			found = (finish, $"\"{word}\" in the name");
		}

		return found;
	}

	/// <summary>
	/// The lines of a player's list: <c>name = metal</c>, <c>polished</c>, <c>dull</c> or <c>auto</c>. The name is the
	/// texture's file name or whole path, <c>*</c> standing for anything. <c>#</c> starts a comment; other lines are skipped. Pure.
	/// </summary>
	internal static List<KeyValuePair<string, Finish>> ParseList(IEnumerable<string> lines)
	{
		var list = new List<KeyValuePair<string, Finish>>();
		foreach (string line in lines)
		{
			string[] parts = line.Split('#')[0].Split('=', 2, StringSplitOptions.TrimEntries);
			Finish? finish = parts.Length != 2 ? null : parts[1].ToLowerInvariant() switch
			{
				"metal" => Finish.Metal,
				"polished" => Finish.Polished,
				"dull" => Finish.Dull,
				"auto" => Finish.ByHighlight,
				_ => null,
			};
			if (finish is { } known && parts[0].Length != 0)
			{
				list.Add(new(parts[0].Replace('\\', '/'), known));
			}
		}

		return list;
	}

	/// <summary>The report's text: how to change a line, then every surface under its finish, by name. Pure.</summary>
	internal static string Report(IEnumerable<KeyValuePair<string, (Finish Finish, string Why)>> seen, string listPath)
	{
		var text = new StringBuilder("What ray-traced reflections take each surface for, and why.\n")
			.Append("To change one, write a line like these in ").Append(listPath).Append(" and start the game again:\n")
			.Append("    some_texture_name = metal\n    *_floor_* = polished\n    other_texture = dull\n    third_texture = auto\n");
		foreach (var group in seen.GroupBy(one => one.Value.Finish).OrderByDescending(group => group.Key))
		{
			text.Append('\n').Append(group.Key == Finish.ByHighlight ? "Auto" : group.Key.ToString()).Append(" (").Append(group.Count()).Append(")\n");
			foreach ((string path, (Finish _, string why)) in group.OrderBy(one => one.Key, StringComparer.OrdinalIgnoreCase))
			{
				text.Append("    ").Append(path).Append("    ").Append(why).Append('\n');
			}
		}

		return text.ToString();
	}

	/// <summary>A name's words, lower case: split at anything but letters and before a capital ("SteelSword_01").</summary>
	private static List<string> Words(string name)
	{
		var words = new List<string>();
		var word = new StringBuilder();
		for (int i = 0; i <= name.Length; ++i)
		{
			bool letter = i < name.Length && char.IsLetter(name[i]);
			if (word.Length != 0 && (!letter || (char.IsUpper(name[i]) && char.IsLower(name[i - 1]))))
			{
				words.Add(word.ToString());
				word.Clear();
			}

			if (letter)
			{
				word.Append(char.ToLowerInvariant(name[i]));
			}
		}

		return words;
	}

	private static List<KeyValuePair<string, Finish>> ReadList()
	{
		try
		{
			return File.Exists(ListPath) ? ParseList(File.ReadLines(ListPath)) : new();
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			Godot.GD.PushWarning($"[rtx] {ListPath} could not be read: {ex.Message}");
			return new();
		}
	}

	private static void WriteReport()
	{
		Volatile.Write(ref _reportWaits, 0);
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)!);
			File.WriteAllText(ReportPath, Report(Seen.ToArray(), ListPath));
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			Godot.GD.PushWarning($"[rtx] {ReportPath} could not be written: {ex.Message}");
		}
	}
}
