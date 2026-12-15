using System;
using System.Collections.Generic;
using Godot;
using Refii.Bnk;
using Refii.Textures;

using Refii.Core;

using Refii.Text;

namespace Refii.Ui;

/// <summary>
/// Serves UI textures by engine path, through the one loader everything else uses.
///
/// It owns no reading, no decoding and no cache of its own: it points
/// <see cref="Engine_BnkTextureLoader"/> at the banks it was given and then asks for
/// <c>game://…</c>, which is exactly what the editor's asset browser and the running game
/// do. Godot's own resource cache does the caching.
///
/// That matters beyond tidiness. This class used to read the bank and call the decoder
/// itself, so a UI texture reached the screen by a different route than the same file
/// opened in the editor — two paths to keep in agreement, and a place for them to drift.
/// The decode was already shared; this makes the routing shared too.
///
/// A <c>.tex</c> arrives as ONE byte range: the bank filesystem stitches the header and
/// payload entries the format splits across two banks, so nothing here pairs them.
/// </summary>
public sealed class Engine_UiTextureCache
{
	internal const int MaxStrongEntries = 128;

	private readonly Dictionary<string, string> _failures = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, LinkedListNode<(string Key, Texture2D Texture)>> _strong = new(StringComparer.OrdinalIgnoreCase);
	private readonly LinkedList<(string Key, Texture2D Texture)> _strongLru = new();
	private readonly Dictionary<string, WeakReference<Texture2D>> _weak = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _missing = new(StringComparer.OrdinalIgnoreCase);
	private int _mountGeneration = -1;

	/// <summary>Paths that could not be loaded, and why.</summary>
	public IReadOnlyDictionary<string, string> Failures => _failures;

	/// <summary>How many distinct textures resolved.</summary>
	public int Loaded { get; private set; }

	internal int StrongCount => _strong.Count;
	internal int WeakCount => _weak.Count;

	/// <summary>
	/// Points the shared loader at these banks.
	///
	/// The resolver is process-wide because the loader is registered with Godot's
	/// ResourceLoader, which is process-wide. Callers that mount their own banks — the
	/// screen viewer, the scene exporter — set it here; the running game sets the same
	/// thing from Engine_GameAssets over the same mount.
	/// </summary>
	private BnkFileSystem _banks;

	public Engine_UiTextureCache(BnkFileSystem banks)
	{
		_banks = banks;
		Engine_BnkTextureLoader.EnsureRegistered();
		Repoint(banks);
	}

	/// <summary>Serves from another mount from here on, as when the game's has been built again.</summary>
	public void Repoint(BnkFileSystem banks)
	{
		_banks = banks;
		Engine_BnkTextureLoader.SetFallbackResolver(
			path => banks.TryGetFile(path, out BnkFile file) ? file.ReadAllBytes() : null);
	}

	/// <summary>
	/// Demotes all strongly held textures to weak references so closed UI screens can be reclaimed
	/// on GC/region changes while preserving O(1) hits for currently displayed textures.
	/// </summary>
	public void TrimStrong()
	{
		while (_strongLru.Last is { } node)
		{
			_strongLru.RemoveLast();
			_strong.Remove(node.Value.Key);
			if (GodotObject.IsInstanceValid(node.Value.Texture))
			{
				_weak[node.Value.Key] = new WeakReference<Texture2D>(node.Value.Texture);
			}
		}

		PruneDeadWeak();
	}

	private void PruneDeadWeak()
	{
		if (_weak.Count == 0)
		{
			return;
		}

		List<string>? dead = null;
		foreach ((string key, WeakReference<Texture2D> weak) in _weak)
		{
			if (!weak.TryGetTarget(out Texture2D? tex) || !GodotObject.IsInstanceValid(tex))
			{
				dead ??= new List<string>();
				dead.Add(key);
			}
		}

		if (dead is not null)
		{
			for (int i = 0; i < dead.Count; i++)
			{
				_weak.Remove(dead[i]);
			}
		}
	}

	private void SyncMountGeneration()
	{
		int currentMountGen = Refii.Assets.Engine_GameAssets.Instance is { IsMounted: true } mounted
			? mounted.MountGeneration
			: 0;
		if (currentMountGen != _mountGeneration)
		{
			_mountGeneration = currentMountGen;
			_strong.Clear();
			_strongLru.Clear();
			_weak.Clear();
			_missing.Clear();
		}
	}

	private bool TryGetResolved(string virtualPath, bool promote, out Texture2D? resolved, out bool isKnownMissing)
	{
		if (_strong.TryGetValue(virtualPath, out LinkedListNode<(string Key, Texture2D Texture)>? node))
		{
			if (GodotObject.IsInstanceValid(node.Value.Texture))
			{
				if (promote && !ReferenceEquals(node, _strongLru.First))
				{
					_strongLru.Remove(node);
					_strongLru.AddFirst(node);
				}

				resolved = node.Value.Texture;
				isKnownMissing = false;
				return true;
			}

			_strongLru.Remove(node);
			_strong.Remove(virtualPath);
		}

		if (_weak.TryGetValue(virtualPath, out WeakReference<Texture2D>? weak))
		{
			if (weak.TryGetTarget(out Texture2D? live) && GodotObject.IsInstanceValid(live))
			{
				if (promote)
				{
					_weak.Remove(virtualPath);
					RememberStrong(virtualPath, live);
				}

				resolved = live;
				isKnownMissing = false;
				return true;
			}

			_weak.Remove(virtualPath);
		}

		if (_missing.Contains(virtualPath))
		{
			resolved = null;
			isKnownMissing = true;
			return true;
		}

		resolved = null;
		isKnownMissing = false;
		return false;
	}

	private void RememberStrong(string virtualPath, Texture2D texture)
	{
		_missing.Remove(virtualPath);
		_weak.Remove(virtualPath);
		if (_strong.TryGetValue(virtualPath, out LinkedListNode<(string Key, Texture2D Texture)>? existing))
		{
			existing.Value = (virtualPath, texture);
			_strongLru.Remove(existing);
			_strongLru.AddFirst(existing);
			return;
		}

		while (_strong.Count >= MaxStrongEntries && _strongLru.Last is { } evicted)
		{
			_strongLru.RemoveLast();
			_strong.Remove(evicted.Value.Key);
			if (GodotObject.IsInstanceValid(evicted.Value.Texture))
			{
				_weak[evicted.Value.Key] = new WeakReference<Texture2D>(evicted.Value.Texture);
			}
		}

		var added = new LinkedListNode<(string Key, Texture2D Texture)>((virtualPath, texture));
		_strongLru.AddFirst(added);
		_strong[virtualPath] = added;
	}

	/// <summary>
	/// Pre-warms one UI texture when not already resolved, returning true if a decode/GPU upload ran
	/// or false if it was already cached/empty/unavailable.
	/// </summary>
	public bool TryWarmOne(string relativePath)
	{
		if (relativePath.Length == 0 || Engine_RdHealth.IsDeviceLost)
		{
			return false;
		}

		SyncMountGeneration();
		string virtualPath = relativePath.Replace('\\', '/');
		if (TryGetResolved(virtualPath, promote: false, out _, out _))
		{
			return false;
		}

		_ = Load(relativePath);
		return true;
	}

	/// <summary>Non-blocking check for whether <paramref name="relativePath"/> is already resolved in memory.</summary>
	public bool IsCached(string relativePath)
	{
		if (relativePath.Length == 0)
		{
			return false;
		}

		int currentMountGen = Refii.Assets.Engine_GameAssets.Instance is { IsMounted: true } mounted
			? mounted.MountGeneration
			: 0;
		if (currentMountGen != _mountGeneration)
		{
			return false;
		}

		string virtualPath = relativePath.Replace('\\', '/');
		return TryGetResolved(virtualPath, promote: false, out _, out _);
	}

	/// <summary>
	/// Resolves a path such as <c>art\gui\frames\frames_04.tex</c>, or null when the
	/// asset is missing or its codec is not supported; the reason lands in
	/// <see cref="Failures"/>.
	/// </summary>
	public Texture2D? Load(string relativePath)
	{
		if (relativePath.Length == 0 || Engine_RdHealth.IsDeviceLost)
		{
			return null;
		}

		SyncMountGeneration();

		// Separators are normalised because the same texture is named with backslashes in
		// the .fac sidecar and forward slashes in the bank index; a cache keyed on the raw
		// string would hold both and a loader keyed on one would miss the other.
		string virtualPath = relativePath.Replace('\\', '/');

		if (TryGetResolved(virtualPath, promote: true, out Texture2D? cached, out bool isKnownMissing))
		{
			return isKnownMissing ? null : Engine_UiKeyGlyphs.ForSurface(cached);
		}

		// ASKED OF THE BANK BEFORE ResourceLoader, not after. A path the bank does not hold
		// still walks Godot's whole loader chain, and ResourceFormatLoaderBinary answers it by
		// running FileAccess::open and logging `Cannot open file '…'`. Callers that probe two
		// spellings — GameLoadingScreen.Resolve tries the bare path then the prefixed one —
		// therefore logged an error for every probe, every frame, for art that was present all
		// along. Same lookup Engine_BnkTextureLoader's own resolver uses, so the two cannot
		// disagree about what "the bank has it" means. The game's mount is asked first: it holds the
		// enabled mods' layers, and the loader's primary resolver reads through it, so a texture a
		// mod ADDS is "in the bank" too.
		if (!(Refii.Assets.Engine_GameAssets.Instance is { IsMounted: true } assets &&
				assets.TryGetFile(virtualPath, out BnkFile probe)) &&
			!_banks.TryGetFile(virtualPath, out probe))
		{
			_failures[relativePath] = "not in the bank under this path";
			_missing.Add(virtualPath);
			return null;
		}

		var texture = ResourceLoader.Load<Texture2D>(
			Engine_BnkTextureLoader.PathPrefix + virtualPath);
		if (texture is null || !GodotObject.IsInstanceValid(texture) ||
			!Engine_RdHealth.CheckTextureValid(
				texture.GetRid(),
				$"Engine_UiTextureCache.Load({virtualPath})",
				verifyRdBacking: Refii.Textures.Engine_TextureUpload.VerifyRdBackingOnCallerThread))
		{
			// The bank HAS the bytes and the load still failed, so the fault is the loader
			// route or the decode — not a missing asset.
			_failures[relativePath] =
				$"bank has it ({probe.Size} bytes) but the loader returned null";
			_missing.Add(virtualPath);
			return null;
		}

		++Loaded;

		// A controller button's art becomes the keycap proxy the device switch redraws; the cache keeps
		// the shared proxy, and a player-two surface is handed player two's twin (Engine_UiKeyGlyphs.ForSurface).
		Texture2D wrapped = Engine_UiKeyGlyphs.Wrap(virtualPath, texture);
		RememberStrong(virtualPath, wrapped);
		return Engine_UiKeyGlyphs.ForSurface(wrapped);
	}
}
