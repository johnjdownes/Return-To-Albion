using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Refii.Mods;

/// <summary>
/// NAMED MOD LOADOUTS (AAA-18): a saved set of which mods are on, in what order, with their pins
/// (<see cref="ModLoadOrder"/>), kept as <c>mods/loadouts.json</c> and put back by name. Applying a
/// loadout keeps every installed mod it does not name, off and at the bottom, and skips a mod it
/// names that is no longer installed (<see cref="Apply"/> says which).
/// </summary>
public static class ModLoadouts
{
	public const string Filename = "loadouts.json";

	/// <summary>One loadout: its name, every mod in order (highest priority first), the ones on, and the pins.</summary>
	public sealed record Loadout(string Name, List<string> Order, List<string> Enabled, Dictionary<string, string> Pins);

	private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

	/// <summary>The loadouts in a mods folder, by name; empty when there are none or the file is unreadable.</summary>
	public static List<Loadout> Read(string modsRoot)
	{
		string path = Path.Combine(modsRoot, Filename);
		try
		{
			return File.Exists(path)
				? JsonSerializer.Deserialize<List<Loadout>>(File.ReadAllText(path), Json)?
					.Where(l => !string.IsNullOrWhiteSpace(l.Name))
					.Select(l => l with
					{
						Order = l.Order ?? new List<string>(),
						Enabled = l.Enabled ?? new List<string>(),
						Pins = new Dictionary<string, string>(l.Pins ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase),
					})
					.ToList() ?? new List<Loadout>()
				: new List<Loadout>();
		}
		catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
		{
			Godot.GD.PushWarning($"[mods] {path} could not be read: {exception.Message}");
			return new List<Loadout>();
		}
	}

	/// <summary>Writes the loadouts, whole or not at all (AtomicFile).</summary>
	public static void Write(string modsRoot, IReadOnlyList<Loadout> loadouts)
	{
		Directory.CreateDirectory(modsRoot);
		Refii.Launcher.Core.AtomicFile.WriteAllText(Path.Combine(modsRoot, Filename),
			JsonSerializer.Serialize(loadouts, Json), new System.Text.UTF8Encoding(false));
	}

	/// <summary>Saves the order as it stands under <paramref name="name"/>, replacing one of that name.</summary>
	public static Loadout Save(string modsRoot, string name, ModLoadOrder order)
	{
		var loadout = new Loadout(name.Trim(), order.Order.ToList(), order.Enabled.ToList(),
			new Dictionary<string, string>(order.Pins, StringComparer.OrdinalIgnoreCase));
		List<Loadout> all = Read(modsRoot);
		all.RemoveAll(l => string.Equals(l.Name, loadout.Name, StringComparison.OrdinalIgnoreCase));
		all.Add(loadout);
		all.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
		Write(modsRoot, all);
		return loadout;
	}

	/// <summary>Removes a loadout by name; false when there was none.</summary>
	public static bool Delete(string modsRoot, string name)
	{
		List<Loadout> all = Read(modsRoot);
		if (all.RemoveAll(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) == 0)
		{
			return false;
		}

		Write(modsRoot, all);
		return true;
	}

	/// <summary>
	/// The order a loadout makes of the mods installed now (<paramref name="installed"/>): its own order
	/// first, then every installed mod it does not name, off. <paramref name="missing"/> lists the mods
	/// it names that are not installed, which it leaves out.
	/// </summary>
	public static ModLoadOrder Apply(Loadout loadout, IReadOnlyCollection<string> installed, out List<string> missing)
	{
		var have = new HashSet<string>(installed, StringComparer.OrdinalIgnoreCase);
		var order = new ModLoadOrder();
		missing = new List<string>();
		foreach (string name in loadout.Order.Concat(loadout.Enabled))
		{
			if (!have.Contains(name))
			{
				if (!missing.Contains(name, StringComparer.OrdinalIgnoreCase))
				{
					missing.Add(name);
				}

				continue;
			}

			if (!order.Order.Contains(name, StringComparer.OrdinalIgnoreCase))
			{
				order.Order.Add(name);
			}
		}

		foreach (string name in installed)
		{
			if (!order.Order.Contains(name, StringComparer.OrdinalIgnoreCase))
			{
				order.Order.Add(name);
			}
		}

		foreach (string name in loadout.Enabled)
		{
			if (have.Contains(name) && !order.Enabled.Contains(name, StringComparer.OrdinalIgnoreCase))
			{
				order.Enabled.Add(name);
			}
		}

		foreach ((string path, string owner) in loadout.Pins)
		{
			if (have.Contains(owner))
			{
				order.Pins[path] = owner;
			}
		}

		order.SyncEnabledWithOrder();
		return order;
	}
}

/// <summary>
/// THE CONFLICT ORDER AT A GLANCE (AAA-18): from the mount's prediction
/// (<see cref="ModIndex.Predict"/>), each pair of enabled mods that touch the same files, which one
/// wins and on how many. The Modding tab draws it as "winner ▶ loser · N files".
/// </summary>
public static class ModConflictOrder
{
	/// <summary>One pair: the mod whose files are used, the mod it overrides, and how many paths they share.</summary>
	public sealed record Pair(string Winner, string Loser, int Paths);

	/// <summary>Every winner/loser pair among the resolved paths, most shared paths first; the game's own data is not a mod.</summary>
	public static List<Pair> Pairs(IEnumerable<ResolvedEntry> resolved)
	{
		var counts = new Dictionary<(string, string), int>();
		foreach (ResolvedEntry entry in resolved)
		{
			if (entry.Owner.Length == 0)
			{
				continue;
			}

			foreach (string shadowed in entry.Shadowed)
			{
				if (shadowed.Length == 0 || shadowed == "game" ||
					string.Equals(shadowed, entry.Owner, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				(string, string) key = (entry.Owner, shadowed);
				counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
			}
		}

		return counts.Select(pair => new Pair(pair.Key.Item1, pair.Key.Item2, pair.Value))
			.OrderByDescending(p => p.Paths)
			.ThenBy(p => p.Winner, StringComparer.OrdinalIgnoreCase)
			.ThenBy(p => p.Loser, StringComparer.OrdinalIgnoreCase)
			.ToList();
	}

	/// <summary>The pairs as the Modding tab's lines.</summary>
	public static List<string> Lines(IEnumerable<Pair> pairs) =>
		pairs.Select(p => $"{p.Winner}  ▶  {p.Loser}  ·  {p.Paths} file{(p.Paths == 1 ? string.Empty : "s")}").ToList();
}
