using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Refii.Launcher.Core;

namespace Refii.Launcher.Updates;

/// <summary>Where an update stands, written by the worker and read by the launcher's frame.</summary>
public sealed class ManagedDownloadProgress
{
	private readonly object _mutex = new();
	private string _errorMessage = string.Empty;
	private string _note = string.Empty;

	public long BytesDownloaded;
	public long TotalBytes;
	public int FilesExtracted;
	public int TotalFiles;
	private int _isComplete;
	private int _hasError;
	private int _extracting;

	public bool IsComplete
	{
		get => Volatile.Read(ref _isComplete) != 0;
		set => Volatile.Write(ref _isComplete, value ? 1 : 0);
	}

	public bool HasError
	{
		get => Volatile.Read(ref _hasError) != 0;
		set => Volatile.Write(ref _hasError, value ? 1 : 0);
	}

	/// <summary>The package is down and its files are being put in place.</summary>
	public bool Extracting
	{
		get => Volatile.Read(ref _extracting) != 0;
		set => Volatile.Write(ref _extracting, value ? 1 : 0);
	}

	public float GetPercentage()
	{
		long total = Interlocked.Read(ref TotalBytes);
		return total == 0 ? 0.0f : (float)Interlocked.Read(ref BytesDownloaded) / total * 100.0f;
	}

	public void SetErrorMessage(string message)
	{
		lock (_mutex)
		{
			_errorMessage = message;
		}
	}

	public string GetErrorMessage()
	{
		lock (_mutex)
		{
			return _errorMessage;
		}
	}

	/// <summary>Sets the one English line for the launcher log saying how the update was fetched.</summary>
	public void SetNote(string note)
	{
		lock (_mutex)
		{
			_note = note;
		}
	}

	/// <summary>The line <see cref="SetNote"/> last set; empty when none.</summary>
	public string GetNote()
	{
		lock (_mutex)
		{
			return _note;
		}
	}
}

/// <summary>
/// Downloads a published build's package and installs it over the app, all of it or none of it.
/// </summary>
/// <remarks>
/// <para>THE PACKAGE IS THE APP, NOT THE PLAYER'S DATA. It holds the executable, <c>bin/</c>,
/// <c>sdk/</c> and the bundled files under one top folder; the game data, saves, caches and
/// settings a player has are not in it, so installing it writes none of them.</para>
/// <para>STAGED, THEN APPLIED. The whole package is first extracted to
/// <c>cache/update/staged</c>; until that has succeeded the app is untouched, so a damaged
/// package, a full disk or a dropped connection costs nothing. Applying is renames only: each
/// file being replaced or dropped moves into a backup folder and the staged file moves into its
/// place. A file the system holds (the running launcher, on Windows) can still be renamed, so
/// nothing is overwritten in place.</para>
/// <para>ANY FAILURE PUTS THE OLD BUILD BACK. The plan is written before the first rename
/// (<see cref="PlanName"/>): the backup folder, and for every file whether it replaces one or is
/// new. Rolling back deletes the new files and returns the backup, and is safe to repeat. A plan
/// still present at start means the apply was cut short, and <see cref="Recover"/> rolls it back
/// then.</para>
/// <para>ONLY WHAT A PACKAGE PUT THERE IS EVER REMOVED. The files a package installs are recorded
/// (<see cref="ManifestName"/>); the next update drops the recorded files its own package no
/// longer has. An install with no record yet (unpacked by hand) loses <c>bin/recompile</c>, whose
/// include folders are numbered by order and must not be mixed across builds. The one thing
/// removed that no package recorded is another build configuration of a native library the
/// package installs (<see cref="PackageIntegrity.OtherConfigurations"/>).</para>
/// <para>A PACKAGE IS CHECKED BEFORE IT IS APPLIED. One that ships its hash list
/// (<see cref="PackageIntegrity.HashesName"/>) has every staged file compared with it, and a
/// mismatch stops the update with the install untouched.</para>
/// <para>ONLY WHAT CHANGED, WHEN IT CAN BE TRUSTED. First <see cref="InstallDeltaAsync"/> reads the
/// new package's directory and hash list by byte ranges and downloads just the files that differ
/// from the install's own hash list (<see cref="DeltaUpdate"/>); it applies exactly as a full update
/// does, with only those files moved in. When the install cannot vouch for itself (no list, not yet
/// checked, not put there by the launcher), the server cannot serve ranges, or a fetched file does
/// not match its list, it gives a reason and the whole package is downloaded as before. A delta
/// problem is never a failed update.</para>
/// <para>A FINISHED UPDATE IS A CHECKED INSTALL. Every file then matches the list: staged files were
/// just checked and a delta's untouched files matched an install that had passed. The install is
/// marked checked (<see cref="PackageIntegrity.MarkVerified"/>) so the next start does not hash
/// all of it again.</para>
/// </remarks>
public static class ReleaseInstaller
{
	/// <summary>The record of the files the last package installed, one relative path a line.</summary>
	public const string ManifestName = "package-files.txt";

	/// <summary>
	/// The apply in progress: the backup folder's name, then one line per staged file,
	/// <c>+path</c> for a file the install did not have and <c>=path</c> for one it replaces. Only
	/// the STAGED files are listed (all of them for a full update, the changed ones for a delta).
	/// </summary>
	public const string PlanName = "applying.txt";

	/// <summary>Free space an update leaves on the disk beyond what it writes.</summary>
	public const long SpaceMargin = 64L << 20;

	private const string PendingManifestName = ManifestName + ".new";
	private const string StagedName = "staged";
	private const string BackupPrefix = "backup-";

	/// <summary>The one client for the package download and its range reads (no timeout: the package is large).</summary>
	internal static readonly HttpClient Client = CreateClient();

	private static HttpClient CreateClient()
	{
		var client = new HttpClient();
		client.DefaultRequestHeaders.UserAgent.ParseAdd("refii-launcher");
		client.Timeout = Timeout.InfiniteTimeSpan;
		return client;
	}

	/// <summary>Where the download, the staged files, the backup and the install's record are kept: <c>&lt;install&gt;/cache/update</c>.</summary>
	public static string WorkDirectory(string installRoot) => Path.Combine(installRoot, "cache", "update");

	public static string BuildProgressButtonLabel(ManagedDownloadProgress progress)
	{
		if (progress.Extracting)
		{
			int total = Volatile.Read(ref progress.TotalFiles);
			return "Installing update...\n" + (total > 0
				? Volatile.Read(ref progress.FilesExtracted) + " of " + total + " files"
				: "Preparing...");
		}

		return "Downloading update...\n" + (Interlocked.Read(ref progress.TotalBytes) > 0
			? progress.GetPercentage().ToString("0.0") + "% downloaded"
			: "Connecting...");
	}

	/// <summary>
	/// Downloads <paramref name="build"/>'s package and installs it over <paramref name="installRoot"/>
	/// on a worker; <paramref name="onSuccess"/> runs once every file is in place.
	/// </summary>
	public static void InstallAsync(
		ReleaseBuild build, string installRoot, ManagedDownloadProgress progress, Action? onSuccess)
	{
		_ = Task.Run(async () =>
		{
			string work = WorkDirectory(installRoot);
			string package = Path.Combine(work, build.AssetName + ".download");
			try
			{
				// What would stop the install is found before the download, not after it.
				string error = WriteError(installRoot);
				if (error.Length == 0)
				{
					// The changed files alone, when the install and the server allow it.
					string? delta = await InstallDeltaAsync(
						new HttpRangeSource(Client, build.AssetUrl, build.AssetSize), installRoot, progress).ConfigureAwait(false);
					if (delta is not null)
					{
						if (delta.Length != 0)
						{
							Fail(progress, delta);
							return;
						}

						progress.IsComplete = true;
						onSuccess?.Invoke();
						return;
					}

					Interlocked.Exchange(ref progress.BytesDownloaded, 0);
					Interlocked.Exchange(ref progress.TotalBytes, build.AssetSize);
					progress.Extracting = false;
					Volatile.Write(ref progress.FilesExtracted, 0);
					Volatile.Write(ref progress.TotalFiles, 0);
					error = SpaceError(build.AssetSize + SpaceMargin, FreeBytes(installRoot));
				}

				if (error.Length == 0)
				{
					error = await DownloadAsync(build, package, progress).ConfigureAwait(false);
				}

				if (error.Length == 0)
				{
					progress.Extracting = true;
					error = Extract(package, installRoot, progress);
				}

				TryDelete(package);
				if (error.Length != 0)
				{
					Fail(progress, error);
					return;
				}
			}
			catch (Exception exception)
			{
				TryDelete(package);
				Fail(progress, Explain(exception));
				return;
			}

			progress.IsComplete = true;
			onSuccess?.Invoke();
		});
	}

	private static void Fail(ManagedDownloadProgress progress, string error)
	{
		progress.HasError = true;
		progress.SetErrorMessage(error.Length == 0 ? "The update failed." : error);
		progress.IsComplete = true;
	}

	private static async Task<string> DownloadAsync(ReleaseBuild build, string path, ManagedDownloadProgress progress)
	{
		using HttpResponseMessage response = await Client.GetAsync(
			build.AssetUrl, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
		if (!response.IsSuccessStatusCode)
		{
			return "The download was refused (HTTP " + (int)response.StatusCode + ").";
		}

		if (response.Content.Headers.ContentLength is { } length && length > 0)
		{
			Interlocked.Exchange(ref progress.TotalBytes, length);
		}

		long downloaded = 0;
		await using (Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
		await using (var destination = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
		{
			var buffer = new byte[1 << 16];
			while (true)
			{
				int read = await source.ReadAsync(buffer).ConfigureAwait(false);
				if (read <= 0)
				{
					break;
				}

				await destination.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
				downloaded += read;
				Interlocked.Exchange(ref progress.BytesDownloaded, downloaded);
			}
		}

		return build.AssetSize > 0 && downloaded != build.AssetSize
			? "The download ended early (" + Size(downloaded) + " of " + Size(build.AssetSize) + "). Try again."
			: string.Empty;
	}

	/// <summary>
	/// A package entry's path inside the install: the entry's path without its top folder, with
	/// forward slashes. Empty for the top folder itself, a directory entry, or a path that would
	/// leave the install.
	/// </summary>
	public static string InstallPath(string entryName)
	{
		string name = entryName.Replace('\\', '/');
		int slash = name.IndexOf('/');
		if (slash < 0 || name.EndsWith('/'))
		{
			return string.Empty;
		}

		string relative = name[(slash + 1)..];
		return relative.Length != 0 && SafePath.IsSafeRelativePath(relative, out _) ? relative : string.Empty;
	}

	/// <summary>Why <paramref name="installRoot"/> cannot take an update, or empty when it can be written.</summary>
	public static string WriteError(string installRoot)
	{
		try
		{
			Directory.CreateDirectory(WorkDirectory(installRoot));
			string probe = Path.Combine(installRoot, ".write-check-" + Guid.NewGuid().ToString("N"));
			File.WriteAllBytes(probe, Array.Empty<byte>());
			File.Delete(probe);
			return string.Empty;
		}
		catch (Exception)
		{
			return "The app's folder cannot be written to (" + installRoot + "). " +
				"Move the app to a folder you own, or give yourself write access to it.";
		}
	}

	/// <summary>The space free for <paramref name="path"/>'s disk, whether or not the path is there yet; null when the system does not say.</summary>
	public static long? FreeBytes(string path)
	{
		try
		{
			string full = Path.GetFullPath(path);
			while (!OperatingSystem.IsWindows() && !Directory.Exists(full) && Path.GetDirectoryName(full) is { Length: > 0 } parent)
			{
				full = parent; // Only a folder that exists has a disk there.
			}

			string name = OperatingSystem.IsWindows() ? Path.GetPathRoot(full) ?? full : full;
			return new DriveInfo(name).AvailableFreeSpace;
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>The refusal when <paramref name="free"/> is known and under what <paramref name="what"/> needs; empty otherwise.</summary>
	public static string SpaceError(long needed, long? free, string what = "the update") =>
		free is { } available && available < needed
			? "Not enough free disk space: " + what + " needs " + Size(needed) + " and " + Size(available) + " is free."
			: string.Empty;

	private static string Size(long bytes) =>
		bytes >= 1L << 30 ? (bytes / (double)(1L << 30)).ToString("0.0") + " GB"
		: bytes >= 1L << 20 ? (bytes / (double)(1L << 20)).ToString("0") + " MB"
		: (bytes / 1024) + " KB";

	private static string Explain(Exception exception) => exception switch
	{
		InvalidDataException => "The update package is damaged. Try again.",
		UnauthorizedAccessException => "A file in the app's folder could not be written: " + exception.Message,
		_ => exception.Message,
	};

	/// <summary>
	/// Settles what an earlier update left and refuses when one could not be undone. Both install
	/// paths run it before they stage anything. Returns an error, or empty.
	/// </summary>
	private static string Prepare(string root)
	{
		string blocked = WriteError(root);
		if (blocked.Length != 0)
		{
			return blocked;
		}

		Recover(root, removeDownloads: false);
		return File.Exists(Path.Combine(WorkDirectory(root), PlanName))
			? "An earlier update could not be undone yet. Restart the launcher, then update again."
			: string.Empty;
	}

	/// <summary>
	/// Installs only the files of the package behind <paramref name="source"/> that differ from the
	/// install (see <see cref="DeltaUpdate"/>). Null when it was not used, with the reason in the
	/// note, so the caller downloads the whole package; otherwise the final result: empty when
	/// installed, or the error (the previous build was put back).
	/// </summary>
	/// <param name="source">The new package, read in ranges.</param>
	/// <param name="installRoot">The install to update.</param>
	/// <param name="progress">Receives byte and file counts and the log note; may be null.</param>
	/// <returns>Null to download the whole package; empty when installed; otherwise a final error, including one from preparing the install.</returns>
	public static async Task<string?> InstallDeltaAsync(
		IRangeSource source, string installRoot, ManagedDownloadProgress? progress)
	{
		string root = Path.GetFullPath(installRoot);
		// A refusal here (an earlier apply still not undone, a folder that cannot be written) is
		// final. The full path runs the same Prepare once its download is done, and Recover has just
		// had its try; failing now spares downloading the whole package to meet the same refusal.
		string prepared = Prepare(root);
		if (prepared.Length != 0)
		{
			return prepared;
		}

		DeltaUpdate.Result result = await DeltaUpdate.StageAsync(source, root, progress).ConfigureAwait(false);
		if (result.Staged is not { } staging)
		{
			progress?.SetNote("Downloading the whole package: " + result.NotUsed);
			return null;
		}

		if (progress is not null)
		{
			progress.Extracting = true;
			Volatile.Write(ref progress.TotalFiles, staging.StagedFiles.Count);
			Volatile.Write(ref progress.FilesExtracted, staging.StagedFiles.Count);
		}

		string error = Apply(root, staging.PackageFiles, staging.StagedFiles);
		if (error.Length != 0)
		{
			progress?.SetNote("The update that downloads only the changed files could not be applied.");
		}
		else
		{
			// The hash list is always fetched; it is not a changed file a player would count.
			int changed = staging.StagedFiles.Count(file => file != PackageIntegrity.HashesName);
			progress?.SetNote("Downloaded " + changed + " changed files (" + Size(staging.FetchedBytes)
				+ ") instead of the whole " + Size(staging.PackageBytes) + " package.");
		}

		return error;
	}

	/// <summary>
	/// Installs the package at <paramref name="packagePath"/> over <paramref name="installRoot"/>:
	/// stages every file, then swaps them in, dropping what the previous package installed and
	/// this one does not have. Returns an error, or empty; after an error the install holds the
	/// build it held before.
	/// </summary>
	public static string Extract(string packagePath, string installRoot, ManagedDownloadProgress? progress = null)
	{
		string root = Path.GetFullPath(installRoot);
		string work = WorkDirectory(root);
		string prepared = Prepare(root);
		if (prepared.Length != 0)
		{
			return prepared;
		}

		string staged = Path.Combine(work, StagedName);
		var installed = new List<string>();
		try
		{
			var entries = new List<(int Index, string Relative)>();
			long size = 0;
			using (ZipArchive archive = ZipFile.OpenRead(packagePath))
			{
				var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				for (int index = 0; index < archive.Entries.Count; index++)
				{
					ZipArchiveEntry entry = archive.Entries[index];
					string relative = InstallPath(entry.FullName);
					if (relative.Length == 0 || !seen.Add(relative))
					{
						continue;
					}

					string destination = Path.GetFullPath(Path.Combine(root, relative));
					if (!SafePath.IsSafeDestinationUnderBase(destination, root, out string unsafeReason))
					{
						return unsafeReason;
					}

					entries.Add((index, relative));
					size += entry.Length;
				}
			}

			if (entries.Count == 0)
			{
				return "The update package holds no files.";
			}

			string space = SpaceError(size + SpaceMargin, FreeBytes(root));
			if (space.Length != 0)
			{
				return space;
			}

			if (progress is not null)
			{
				Volatile.Write(ref progress.TotalFiles, entries.Count);
			}

			// Unpacking is the long part (a deflate per file), so shares of the entries run side by
			// side. A ZipArchive is not thread-safe: each worker opens its own over the same file,
			// and entry order is the same in every open, so an index names the same entry.
			int workers = Math.Max(1, Math.Min(4, Environment.ProcessorCount));
			// A failed worker stops the others at their next entry, so a damaged early entry
			// does not unpack the rest of the package first.
			int failed = 0;
			Parallel.For(0, workers, new ParallelOptions { MaxDegreeOfParallelism = workers }, worker =>
			{
				try
				{
					using ZipArchive own = ZipFile.OpenRead(packagePath);
					for (int i = worker; i < entries.Count && Volatile.Read(ref failed) == 0; i += workers)
					{
						(int index, string relative) = entries[i];
						string target = Path.Combine(staged, relative);
						Directory.CreateDirectory(Path.GetDirectoryName(target)!);
						own.Entries[index].ExtractToFile(target, overwrite: true);
						if (progress is not null)
						{
							Interlocked.Increment(ref progress.FilesExtracted);
						}
					}
				}
				catch (Exception)
				{
					Volatile.Write(ref failed, 1);
					throw;
				}
			});

			foreach ((int _, string relative) in entries)
			{
				installed.Add(relative);
			}
		}
		catch (Exception exception)
		{
			TryDeleteDirectory(staged);
			// A worker's exception arrives wrapped; the cause is what a player can act on.
			return Explain(exception is AggregateException { InnerException: { } inner } ? inner : exception)
				+ " The app was not changed.";
		}

		// A package that ships its hash list is checked while it is still only staged.
		PackageIntegrity.Report? report =
			PackageIntegrity.Verify(staged, Path.Combine(staged, PackageIntegrity.HashesName), checkEditable: true);
		if (report is { Passed: false })
		{
			TryDeleteDirectory(staged);
			return "The update package is damaged: " + (report.Missing.Count + report.Changed.Count)
				+ " of its files do not match its own hash list. Try again. The app was not changed.";
		}

		return Apply(root, installed, installed);
	}

	/// <summary>
	/// Swaps the staged files in. Returns an error after putting the old build back, or empty.
	/// <paramref name="packageFiles"/> is every file the new package holds; <paramref name="stagedFiles"/>
	/// the subset staged to move in (all of them for a full update). Dropping and the kept set use
	/// the whole package, so a file a delta leaves in place is neither dropped nor swept.
	/// </summary>
	private static string Apply(string root, IReadOnlyList<string> packageFiles, IReadOnlyList<string> stagedFiles)
	{
		string work = WorkDirectory(root);
		string staged = Path.Combine(work, StagedName);
		string manifestPath = Path.Combine(work, ManifestName);
		string planPath = Path.Combine(work, PlanName);
		string backupName = BackupPrefix + Guid.NewGuid().ToString("N")[..8];
		string backup = Path.Combine(work, backupName);
		// The files that leave for good, whose folders may be left empty.
		var removed = new List<string>();
		try
		{
			// Rolling back must touch only what moves in, so the plan names just the staged files.
			var plan = new List<string>(stagedFiles.Count + 1) { backupName };
			foreach (string relative in stagedFiles)
			{
				plan.Add((File.Exists(Path.Combine(root, relative)) ? "=" : "+") + relative);
			}

			List<string> dropped = Dropped(root, manifestPath, packageFiles);
			bool unrecorded = !File.Exists(manifestPath);
			File.WriteAllLines(planPath, plan);

			if (unrecorded)
			{
				// No record of what the last package installed: the one folder that must not
				// carry files across builds leaves whole.
				string recompile = Path.Combine(root, "bin", "recompile");
				if (Directory.Exists(recompile))
				{
					string aside = Path.Combine(backup, "bin", "recompile");
					Directory.CreateDirectory(Path.GetDirectoryName(aside)!);
					Directory.Move(recompile, aside);
				}
			}

			foreach (string relative in dropped)
			{
				MoveAside(root, backup, relative);
				removed.Add(relative);
			}

			// Another build configuration of a library this package installs (librexruntimerd.so
			// beside librexruntime.so) is a second copy of it for the game to load.
			var kept = new HashSet<string>(packageFiles, StringComparer.OrdinalIgnoreCase);
			foreach (string relative in packageFiles)
			{
				foreach (string other in PackageIntegrity.OtherConfigurations(relative))
				{
					if (!kept.Contains(other))
					{
						MoveAside(root, backup, other);
						removed.Add(other);
					}
				}
			}

			foreach (string relative in stagedFiles)
			{
				string destination = Path.Combine(root, relative);
				MoveAside(root, backup, relative);
				Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
				File.Move(Path.Combine(staged, relative), destination);
			}

			File.WriteAllLines(Path.Combine(work, PendingManifestName), packageFiles);
			// The commit: without the plan, a start finishes the update instead of undoing it.
			File.Delete(planPath);
		}
		catch (Exception exception)
		{
			return Explain(exception) + " " + (RollBack(root)
				? "The previous build was put back."
				: "The previous build could not be fully put back; restart the launcher to finish undoing the update.");
		}

		// Only after the commit: a folder still holding a staged file is not empty, and a rollback
		// never has to reckon with a pruned one.
		PruneEmptyParents(root, removed);
		Recover(root, removeDownloads: false);
		// Every file now matches the list (staged ones were just checked, a delta's others matched
		// an install that had passed), so the next start need not hash the install again.
		// Only when this package brought a list: an old list left by a package without one says nothing.
		if (packageFiles.Contains(PackageIntegrity.HashesName))
		{
			PackageIntegrity.MarkVerified(root);
		}

		return string.Empty;
	}

	/// <summary>Moves the install's file at <paramref name="relative"/> into the backup, when there is one.</summary>
	private static void MoveAside(string root, string backup, string relative)
	{
		string path = Path.Combine(root, relative);
		if (!File.Exists(path))
		{
			return;
		}

		string aside = Path.Combine(backup, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(aside)!);
		File.Move(path, aside, overwrite: true);
	}

	/// <summary>
	/// Removes the folders that taking <paramref name="relativePaths"/> out of <paramref name="root"/>
	/// left empty: each path's parents, nearest first, up to the first that holds something. Never
	/// <paramref name="root"/> itself or anything outside it. A folder that cannot be removed stays.
	/// </summary>
	internal static void PruneEmptyParents(string root, IEnumerable<string> relativePaths)
	{
		foreach (string relative in relativePaths)
		{
			try
			{
				string? folder = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(root, relative)));
				while (folder is not null && SafePath.IsSafeDestinationUnderBase(folder, root, out _))
				{
					// An absent folder went with an earlier path; its parents may still be empty.
					if (Directory.Exists(folder))
					{
						if (Directory.EnumerateFileSystemEntries(folder).Any())
						{
							break;
						}

						Directory.Delete(folder);
					}

					folder = Path.GetDirectoryName(folder);
				}
			}
			catch (Exception)
			{
			}
		}
	}

	/// <summary>The files the previous package installed that <paramref name="packageFiles"/> no longer names.</summary>
	private static List<string> Dropped(string root, string manifestPath, IReadOnlyList<string> packageFiles)
	{
		var dropped = new List<string>();
		if (!File.Exists(manifestPath))
		{
			return dropped;
		}

		var kept = new HashSet<string>(packageFiles, StringComparer.OrdinalIgnoreCase);
		foreach (string line in File.ReadAllLines(manifestPath))
		{
			string relative = line.Trim();
			if (relative.Length == 0 || kept.Contains(relative) || !SafePath.IsSafeRelativePath(relative, out _))
			{
				continue;
			}

			string path = Path.GetFullPath(Path.Combine(root, relative));
			if (SafePath.IsSafeDestinationUnderBase(path, root, out _))
			{
				dropped.Add(relative);
			}
		}

		return dropped;
	}

	/// <summary>
	/// Undoes the apply the plan describes: deletes the files it added and returns every file in
	/// its backup. Repeatable. False when a file could not be returned; the plan then stays for
	/// the next start.
	/// </summary>
	private static bool RollBack(string root)
	{
		string work = WorkDirectory(root);
		string planPath = Path.Combine(work, PlanName);
		string staged = Path.Combine(work, StagedName);
		try
		{
			string[] plan = File.ReadAllLines(planPath);
			string backupName = plan.Length != 0 ? plan[0].Trim() : string.Empty;
			bool named = backupName.StartsWith(BackupPrefix, StringComparison.Ordinal) &&
				backupName.IndexOfAny(new[] { '/', '\\', '.' }) < 0;
			string backup = Path.Combine(work, named ? backupName : BackupPrefix + "none");

			for (int i = 1; i < plan.Length; i++)
			{
				string line = plan[i];
				if (line.Length < 2 || line[0] != '+' || !SafePath.IsSafeRelativePath(line[1..], out _))
				{
					continue;
				}

				string relative = line[1..];
				string target = Path.GetFullPath(Path.Combine(root, relative));
				if (!SafePath.IsSafeDestinationUnderBase(target, root, out _))
				{
					continue;
				}

				// A file the install did not have: gone again, unless it never left the staging.
				if (!File.Exists(Path.Combine(staged, relative)))
				{
					File.Delete(target);
				}
			}

			if (Directory.Exists(backup))
			{
				foreach (string path in Directory.GetFiles(backup, "*", SearchOption.AllDirectories))
				{
					string destination = Path.Combine(root, Path.GetRelativePath(backup, path));
					Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
					File.Move(path, destination, overwrite: true);
				}
			}

			File.Delete(Path.Combine(work, PendingManifestName));
			File.Delete(planPath);
			TryDeleteDirectory(staged);
			TryDeleteDirectory(backup);
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>
	/// Settles whatever an earlier update left: rolls back an apply that was cut short, finishes
	/// the record of one that committed, and deletes the staging and the backups (a backed-up
	/// file the system still held when its update finished is free by the next start). Called at
	/// start and before every install. Returns a line for the log when an update was undone.
	/// </summary>
	public static string Recover(string installRoot, bool removeDownloads = true)
	{
		try
		{
			string root = Path.GetFullPath(installRoot);
			string work = WorkDirectory(root);
			if (!Directory.Exists(work))
			{
				return string.Empty;
			}

			if (removeDownloads)
			{
				foreach (string path in Directory.EnumerateFiles(work, "*.download"))
				{
					TryDelete(path);
				}
			}

			if (File.Exists(Path.Combine(work, PlanName)))
			{
				return RollBack(root)
					? "An update was interrupted; the previous build was put back."
					: "An update was interrupted and could not be fully undone. Restart the launcher to try again.";
			}

			string pending = Path.Combine(work, PendingManifestName);
			if (File.Exists(pending))
			{
				File.Move(pending, Path.Combine(work, ManifestName), overwrite: true);
			}

			TryDeleteDirectory(Path.Combine(work, StagedName));
			foreach (string backup in Directory.GetDirectories(work, BackupPrefix + "*"))
			{
				TryDeleteDirectory(backup);
			}
		}
		catch (Exception)
		{
		}

		return string.Empty;
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception)
		{
		}
	}

	private static void TryDeleteDirectory(string path)
	{
		try
		{
			if (Directory.Exists(path))
			{
				Directory.Delete(path, recursive: true);
			}
		}
		catch (Exception)
		{
		}
	}
}
