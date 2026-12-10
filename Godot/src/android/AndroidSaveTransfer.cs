using Godot;
using System;
using System.IO;
using System.Threading.Tasks;

namespace Refii.AndroidRuntime;

/// <summary>
/// Import save: restores the active save profile from an export that holds saves (<see cref="AndroidLogBundle"/>),
/// picked in Android's document picker, after writing the current profile to Download as a backup export.
/// </summary>
/// <remarks>
/// <para>Only from the launcher, before the game has started in this process
/// (<see cref="GameStarted"/>): the running game holds the save folder and would write over an
/// import, or read half of one.</para>
/// <para>Two layouts import. An export of the save profiles has its entries under
/// <c>files/runtime/assets/saves/&lt;profile&gt;/</c> and replaces the profile's games whole. One made
/// before them has a single content root under <c>files/runtime/assets/save/</c>; it is migrated into a
/// fresh profile (<see cref="Refii.Save.Engine_SaveMigration.MigrateInto"/>) first, so its saves land in
/// the title folders and past-the-slot-limit saves go to Older saves.</para>
/// <para>The zip format, its checks and the swap are <see cref="Refii.Save.Engine_SaveArchive"/>'s, shared with
/// the desktop launcher's export and import (9B-5a): every entry is checked before anything changes: only paths under the export's save root,
/// no empty, <c>.</c> or <c>..</c> segment, no absolute or backslashed path, no duplicate, sizes within
/// <see cref="MaxFileBytes"/> and <see cref="MaxTotalBytes"/>, and at least one hero's save header. The
/// zip's other entries (device.txt, logs, the manifest) are left out, and so are any <c>rexnet/</c> and
/// <c>.profile</c>: the phone keeps its own RexNet identity, friends and profile id, which an export
/// never carries.</para>
/// <para>The save is extracted into a fresh staging folder in the save root, then swapped in;
/// a failure before the swap leaves the current profile untouched, and one during it puts it back.</para>
/// </remarks>
public static class AndroidSaveTransfer
{
    /// <summary>Where an export's save entries are: <c>files/runtime/assets/saves/&lt;profile&gt;/</c>.</summary>
    public const string SaveRoot = Refii.Save.Engine_SaveArchive.EntryRoot;

    /// <summary>The save root of an export made before the save profiles: one content root, still imported.</summary>
    public const string LegacySaveRoot = Refii.Save.Engine_SaveArchive.LegacyEntryRoot;

    /// <summary>The label of the export written before an import replaces the save.</summary>
    public const string BackupLabel = "saves-before-import";

    /// <summary>Set once the game starts in this process: an import is refused from then on.</summary>
    public static volatile bool GameStarted;

    /// <summary>
    /// Restores the active save profile under <paramref name="userDirectory"/> from the export at <paramref name="zipPath"/>,
    /// calling <paramref name="backup"/> first when there is a save to replace.
    /// </summary>
    /// <exception cref="InvalidOperationException">The game has started in this process.</exception>
    /// <exception cref="InvalidDataException">The export is not one that can be imported.</exception>
    public static Refii.Save.Engine_SaveArchive.Result Import(string zipPath, string userDirectory, Func<string> backup)
    {
        if (GameStarted)
            throw new InvalidOperationException("The game has already started. Close the app, open it again and import from the launcher.");
        string root = AndroidLogBundle.SavesRoot(userDirectory);
        string profile = Refii.Save.Engine_SaveProfiles.Ensure(root);
        return Refii.Save.Engine_SaveArchive.Import(zipPath, profile, backup);
    }

    /// <summary>
    /// Copies the picked document into the app's cache, imports it on a worker and returns the line
    /// to show: what was imported and where the backup is, or why not. Never throws.
    /// </summary>
    /// <param name="uri">The document picker's content URI.</param>
    public static async Task<string> ImportAsync(string uri)
    {
        string user = OS.GetUserDataDir();
        string copy = Path.Combine(user, "cache", "import-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            if (GameStarted)
                return "Save not imported: the game has already started. Close the app, open it again and import from the launcher.";
            string downloads = OS.GetSystemDir(OS.SystemDir.Downloads);
            if (string.IsNullOrWhiteSpace(downloads)) return "Save not imported: this phone has no Download folder for the backup.";
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            AndroidInstallState.CopyDocument(uri, copy, (ulong)(Refii.Save.Engine_SaveArchive.MaxTotalBytes + 1024L * 1024 * 1024),
                "The picked file has an unsupported size");
            DateTime now = AndroidLogBundle.LocalNow();
            string device = AndroidLogBundle.DescribeDevice();
            GD.Print("[export] importing a save from " + uri);
            Refii.Save.Engine_SaveArchive.Result result = await Task.Run(() => Import(copy, user, () => AndroidLogBundle.Write(
                downloads, user, device, now, contents: AndroidLogBundle.Contents.Saves, label: BackupLabel)));
            GD.Print($"[export] imported {result.Imported.Files} save files ({result.Imported.Heroes} heroes); backup {result.Backup ?? "none"}");
            string heroes = result.Imported.Heroes == 1 ? "1 hero" : result.Imported.Heroes + " heroes";
            return result.Backup is { } backup
                ? $"Save imported ({heroes}). Your previous save is in Download/{Path.GetFileName(backup)}."
                : $"Save imported ({heroes}).";
        }
        catch (Exception error)
        {
            GD.PushWarning("[export] save not imported: " + error.Message);
            return "Save not imported: " + error.Message;
        }
        finally
        {
            try { if (File.Exists(copy)) File.Delete(copy); } catch (Exception) { }
        }
    }
}
