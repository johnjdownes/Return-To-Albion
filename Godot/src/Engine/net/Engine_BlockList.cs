using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Refii.Net;

/// <summary>
/// Players this player has blocked: their friend requests, invitations and games are not shown,
/// and their co-op chat is not displayed. Kept as a small text file in the profile, one
/// <c>peerId TAB name</c> per line, written atomically.
/// </summary>
/// <remarks>
/// LOCAL ONLY. Nothing is sent to the blocked player or to the network; the node still hears them,
/// this machine just stops showing them. That is what a block can honestly promise without a
/// change to every peer's node, and it is the part that matters: no more requests, invites or
/// messages from them on this screen.
///
/// A corrupt or missing file reads as an empty list; a line without a peer id is skipped.
/// </remarks>
public sealed class Engine_BlockList
{
	public const string FileName = "blocked_players.txt";

	/// <summary>The list the running game uses; its path is set when the profile is known.</summary>
	public static Engine_BlockList Shared { get; set; } = new(string.Empty);

	private readonly string _path;
	private readonly Dictionary<string, string> _blocked = new(StringComparer.Ordinal);

	public Engine_BlockList(string path)
	{
		_path = path;
		if (path.Length == 0 || !File.Exists(path))
		{
			return;
		}

		try
		{
			foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
			{
				string[] fields = line.Split('\t');
				string peer = fields[0].Trim();
				if (peer.Length != 0 && !peer.StartsWith('#'))
				{
					_blocked[peer] = fields.Length > 1 ? fields[1].Trim() : string.Empty;
				}
			}
		}
		catch (IOException)
		{
			_blocked.Clear();
		}
		catch (UnauthorizedAccessException)
		{
			_blocked.Clear();
		}
	}

	/// <summary>Opens the list at <paramref name="saveDirectory"/>/<see cref="FileName"/>.</summary>
	public static Engine_BlockList At(string saveDirectory) =>
		new(saveDirectory.Length == 0 ? string.Empty : Path.Combine(saveDirectory, FileName));

	public int Count => _blocked.Count;

	public bool IsBlocked(string? peerId) => !string.IsNullOrEmpty(peerId) && _blocked.ContainsKey(peerId);

	/// <summary>The blocked players, ordered by name, for the unblock rows.</summary>
	public List<(string PeerId, string Name)> Entries()
	{
		var list = new List<(string PeerId, string Name)>(_blocked.Count);
		foreach (KeyValuePair<string, string> entry in _blocked)
		{
			list.Add((entry.Key, entry.Value));
		}

		list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase) is var byName && byName != 0
			? byName
			: string.CompareOrdinal(a.PeerId, b.PeerId));
		return list;
	}

	/// <summary>Blocks a player. True when the list changed (and was saved).</summary>
	public bool Block(string peerId, string name)
	{
		if (string.IsNullOrWhiteSpace(peerId) || peerId.Contains('\t') || peerId.Contains('\n'))
		{
			return false;
		}

		string clean = (name ?? string.Empty).Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ').Trim();
		if (_blocked.TryGetValue(peerId, out string? had) && had == clean)
		{
			return false;
		}

		_blocked[peerId] = clean;
		Save();
		return true;
	}

	/// <summary>Unblocks a player. True when they were blocked.</summary>
	public bool Unblock(string peerId)
	{
		if (!_blocked.Remove(peerId))
		{
			return false;
		}

		Save();
		return true;
	}

	private void Save()
	{
		if (_path.Length == 0)
		{
			return;
		}

		var text = new StringBuilder();
		foreach ((string peer, string name) in Entries())
		{
			text.Append(peer).Append('\t').Append(name).Append('\n');
		}

		try
		{
			string? directory = Path.GetDirectoryName(_path);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			Refii.Launcher.Core.AtomicFile.WriteAllText(_path, text.ToString(), new UTF8Encoding(false));
		}
		catch (IOException)
		{
			// The list stays in force for this run; the next block or unblock tries again.
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
