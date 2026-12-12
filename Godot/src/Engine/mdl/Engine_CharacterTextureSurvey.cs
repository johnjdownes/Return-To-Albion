using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Refii.Bnk;
using Refii.Entities;
using Refii.Level;

namespace Refii.Models;

/// <summary>
/// Lists the textures every character model uses, as a tab-separated report a player can send in.
/// The shipped material record carries no skin flag (the shader type is 0 everywhere), so a rule that
/// tells skin from clothing, armour and hair has to come from the texture paths; this is the survey
/// that gathers them. The parts that need no game data (the character test, the row format, the
/// ordering and the tally) are pure so they can be tested on small fake inputs.
/// </summary>
public static class Engine_CharacterTextureSurvey
{
    /// <summary>The report's file name, written to the logs folder.</summary>
    public const string FileName = "character-textures.tsv";

    /// <summary>One mesh/material row of a character model.</summary>
    public sealed record Row(
        string Model, string Mesh, int MaterialIndex, int Bones, bool Skinned, bool PathOnly,
        string Diffuse, string Normal, string Specular, string SelfIllum, string SecondaryDiffuse,
        string EnvironmentMap, string Note);

    /// <summary>A model that counted as a character, with its rows.</summary>
    public sealed record CharacterModel(string Path, bool ByPathOnly, IReadOnlyList<Row> Rows);

    /// <summary>The counts the header states.</summary>
    public sealed record Counts(
        int Surveyed, int Characters, int Unreadable, int Stubs = 0, int MountFailures = 0,
        IReadOnlyList<string>? FailedBanks = null);

    /// <summary>
    /// Whether a model is a character: skinned meshes on a rig of at least
    /// <see cref="Engine_CharacterCensus.CharacterBones"/> bones, or a model the game's own path rule
    /// (<see cref="Engine_LevelProps.IsCharacterModel"/>: characters, heroes, creatures) names.
    /// <paramref name="byPathOnly"/> is true when only the folder admitted it.
    /// </summary>
    public static bool IsCharacter(string virtualPath, int boneCount, bool hasSkinnedMeshes, out bool byPathOnly)
    {
        bool byBones = hasSkinnedMeshes && boneCount >= Engine_CharacterCensus.CharacterBones;
        bool byPath = IsCharacterPath(virtualPath);
        byPathOnly = byPath && !byBones;
        return byBones || byPath;
    }

    /// <summary>The game's path rule for character models.</summary>
    public static bool IsCharacterPath(string virtualPath) =>
        Engine_LevelProps.IsCharacterModel(virtualPath ?? string.Empty);

    /// <summary>The model's rows when it is a character, otherwise null.</summary>
    public static CharacterModel? Classify(string virtualPath, MdlInfo info)
    {
        bool skinned = info.SkinnedCount > 0 || info.MeshBuffers.Any(b => b.IsEngineSkinned);
        int bones = info.Bones.Count;
        if (!IsCharacter(virtualPath, bones, skinned, out bool byPathOnly))
        {
            return null;
        }

        var skinnedMeshes = new HashSet<uint>(info.MeshBuffers.Where(b => b.IsEngineSkinned).Select(b => b.MeshIndex));
        var rows = new List<Row>();
        for (int i = 0; i < info.Meshes.Count; ++i)
        {
            MdlMesh mesh = info.Meshes[i];
            bool meshSkinned = skinnedMeshes.Contains((uint)i);
            if (mesh.Materials.Count == 0)
            {
                rows.Add(new Row(
                    virtualPath, mesh.Name, -1, bones, meshSkinned, byPathOnly,
                    "", "", "", "", "", "", mesh.Fur is not null ? "fur" : "no materials"));
            }

            for (int j = 0; j < mesh.Materials.Count; ++j)
            {
                MdlMaterial m = mesh.Materials[j];
                rows.Add(new Row(
                    virtualPath, mesh.Name, j, bones, meshSkinned, byPathOnly,
                    m.Diffuse, m.Normal, m.Specular, m.SelfIllumination,
                    m.ShaderParams.Length > 0 ? m.ShaderParams[0] : string.Empty,
                    m.EnvironmentMap, ""));
            }
        }

        return new CharacterModel(virtualPath, byPathOnly, rows);
    }

    /// <summary>Makes a value safe for one TSV cell: tabs, newlines and carriage returns become spaces.</summary>
    public static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            builder.Append(c is '\t' or '\r' or '\n' ? ' ' : c);
        }

        return builder.ToString();
    }

    /// <summary>One row as a TSV line (no newline).</summary>
    public static string FormatRow(Row row) => string.Join('\t', new[]
    {
        Cell(row.Model), Cell(row.Mesh),
        row.MaterialIndex < 0 ? string.Empty : row.MaterialIndex.ToString(CultureInfo.InvariantCulture),
        row.Bones.ToString(CultureInfo.InvariantCulture),
        row.Skinned ? "yes" : "no", row.PathOnly ? "yes" : "no",
        Cell(row.Diffuse), Cell(row.Normal), Cell(row.Specular), Cell(row.SelfIllum), Cell(row.SecondaryDiffuse),
        Cell(row.EnvironmentMap), Cell(row.Note),
    });

    /// <summary>The last folder name of a path, never the path itself (it can hold a user name).</summary>
    public static string FolderNameOnly(string? path)
    {
        string trimmed = (path ?? string.Empty).Replace('\\', '/').TrimEnd('/');
        int slash = trimmed.LastIndexOf('/');
        string name = slash >= 0 ? trimmed[(slash + 1)..] : trimmed;
        // A bare drive ("C:") names nothing about the player.
        return name.EndsWith(':') ? string.Empty : name;
    }

    /// <summary>Every distinct non-empty diffuse path among the rows and how many models use it, sorted by path.</summary>
    public static List<KeyValuePair<string, int>> TallyDiffuse(IEnumerable<CharacterModel> models)
    {
        var users = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (CharacterModel model in models)
        {
            foreach (Row row in model.Rows)
            {
                string diffuse = Cell(row.Diffuse);
                if (diffuse.Length == 0)
                {
                    continue;
                }

                if (!users.TryGetValue(diffuse, out HashSet<string>? set))
                {
                    users[diffuse] = set = new HashSet<string>(StringComparer.Ordinal);
                }

                set.Add(model.Path);
            }
        }

        return users.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new KeyValuePair<string, int>(p.Key, p.Value.Count))
            .ToList();
    }

    /// <summary>The whole report. Deterministic: models and rows are sorted, so two runs diff cleanly.</summary>
    public static string BuildReport(
        string version, DateTime date, string dataRootName, Counts counts, IEnumerable<CharacterModel> models)
    {
        List<CharacterModel> sorted = models.OrderBy(m => m.Path, StringComparer.Ordinal).ToList();
        var text = new StringBuilder();
        text.Append("# Character texture survey\n");
        text.Append("# build (executable timestamp): ").Append(Cell(version)).Append('\n');
        text.Append("# date: ").Append(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append('\n');
        text.Append("# data root folder: ").Append(Cell(FolderNameOnly(dataRootName))).Append('\n');
        text.Append("# models surveyed: ").Append(counts.Surveyed.ToString(CultureInfo.InvariantCulture)).Append('\n');
        text.Append("# character models: ").Append(counts.Characters.ToString(CultureInfo.InvariantCulture)).Append('\n');
        text.Append("# unreadable models: ").Append(counts.Unreadable.ToString(CultureInfo.InvariantCulture)).Append('\n');
        text.Append("# stub models (header only, no body in the data): ").Append(counts.Stubs.ToString(CultureInfo.InvariantCulture)).Append('\n');
        text.Append("# mount failures: ").Append(counts.MountFailures.ToString(CultureInfo.InvariantCulture)).Append('\n');
        if (counts.FailedBanks is { Count: > 0 })
        {
            text.Append("# failed bank files: ").Append(Cell(string.Join(", ", counts.FailedBanks))).Append('\n');
        }

        text.Append("# models listed only by the character path rule: ")
            .Append(sorted.Count(m => m.ByPathOnly).ToString(CultureInfo.InvariantCulture)).Append('\n');
        text.Append("# section 1: one row per model, mesh and material\n");
        text.Append("model\tmesh\tmaterial_index\tbones\tskinned\tlisted_by_path_only\tdiffuse\tnormal\tspecular\tselfillum\tsecondary_diffuse\tenvironment_map\tnote\n");
        foreach (CharacterModel model in sorted)
        {
            foreach (Row row in model.Rows)
            {
                text.Append(FormatRow(row)).Append('\n');
            }
        }

        text.Append("# section 2: each distinct diffuse texture among character materials, and how many models use it\n");
        text.Append("diffuse\tmodels\n");
        foreach (KeyValuePair<string, int> pair in TallyDiffuse(sorted))
        {
            text.Append(pair.Key).Append('\t').Append(pair.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>The bank file names (never a folder) named in the mount's failure lines, sorted and distinct.</summary>
    public static List<string> FailedBankNames(IEnumerable<string> failures) =>
        failures.SelectMany(f => Regex.Matches(f, @"[\w\-.]+\.bnk", RegexOptions.IgnoreCase).Select(m => m.Value))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>
    /// Walks every .mdl in the mounted data and returns the report text. Throws <see cref="InvalidOperationException"/> when the mount holds no models (nothing mounted). An unreadable or unparsable model is
    /// counted, never fatal. <paramref name="progress"/> gets a short status line now and then.
    /// </summary>
    public static string Run(
        BnkFileSystem filesystem, string dataRoot, string version, Action<string>? progress, CancellationToken cancel = default)
    {
        List<BnkFile> files = filesystem.EnumerateAllFiles()
            .Where(f => f.VirtualPath.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.VirtualPath, StringComparer.Ordinal)
            .ToList();

        if (files.Count == 0)
        {
            throw new InvalidOperationException(
                "The game data mounted but holds no models (" + filesystem.Failures.Count + " files failed to mount).");
        }

        var characters = new List<CharacterModel>();
        int unreadable = 0;
        int stubs = 0;
        for (int i = 0; i < files.Count; ++i)
        {
            cancel.ThrowIfCancellationRequested();
            if (i % 1000 == 0)
            {
                progress?.Invoke(string.Create(CultureInfo.InvariantCulture, $"{i:N0} / {files.Count:N0}"));
            }

            try
            {
                byte[] bytes = files[i].ReadAllBytes();
                if (!Engine_MdlData.TryParseInfo(bytes, files[i].VirtualPath, out MdlInfo info, out _))
                {
                    ++unreadable;
                    continue;
                }

                if (info.IsStub)
                {
                    ++stubs;
                }

                CharacterModel? model = Classify(files[i].VirtualPath, info);
                if (model is not null)
                {
                    characters.Add(model);
                }
            }
            catch (Exception)
            {
                ++unreadable;
            }
        }

        return BuildReport(
            version, DateTime.Now, FolderNameOnly(dataRoot),
            new Counts(files.Count, characters.Count, unreadable, stubs,
                filesystem.Failures.Count, FailedBankNames(filesystem.Failures)),
            characters);
    }
}
