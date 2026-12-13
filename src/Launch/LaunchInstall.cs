using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using OpenSettlers.Import.ContentSet;
using OpenSettlers.Import.HistoryEdition;

namespace OpenSettlers.Launch;

/// <summary>
/// Opens the content folder the launch arguments name: the composition root's one use of the sources' markers for a launch
/// (ADR 0025, INV-0022).
/// </summary>
public static class LaunchInstall
{
    /// <summary>What every problem text ends with: the one way to name the content.</summary>
    public const string HowToGive =
        "pass --content <folder>, the folder of an install or of a content set in the content format";

    /// <summary>
    /// Opens the content folder <paramref name="folder"/>, a relative path resolved against the working directory. The
    /// History Edition source opens a folder that holds <see cref="Install.Program"/> in any letter case, the Open Settlers
    /// source one that holds a <see cref="ContentDescriptor"/>. Returns false with a <c>problem</c> that names the folder,
    /// the reason, and <see cref="HowToGive"/> when the folder is missing, is a file, cannot be read, holds neither marker,
    /// holds both (whether or not the descriptor parses), or holds a descriptor the Open Settlers source refuses. Nothing falls back
    /// to another set.
    /// </summary>
    public static bool TryOpen(
        string folder,
        [NotNullWhen(true)] out ContentSet? content,
        [NotNullWhen(false)] out string? problem
    )
    {
        content = null;
        var full = Path.GetFullPath(folder);
        var reason = Open(full, ref content);
        problem = reason == null ? null : $"{reason} ({HowToGive})";

        return content != null;
    }

    /// <summary>
    /// Opens the content folder the launch arguments name (<see cref="LaunchArgs.Content"/>). Returns false with a
    /// <c>problem</c> when a launch argument is a problem, and otherwise as <see cref="TryOpen(string, out ContentSet, out string)"/>.
    /// </summary>
    public static bool TryOpen(
        LaunchArgs args,
        [NotNullWhen(true)] out ContentSet? content,
        [NotNullWhen(false)] out string? problem
    )
    {
        content = null;
        if (args.Problems.Count > 0)
        {
            problem = $"{string.Join("; ", args.Problems)}: {HowToGive}";

            return false;
        }

        // LaunchArgs.Parse records a problem for a missing or empty --content, so Content is set here.
        return TryOpen(args.Content!, out content, out problem);
    }

    /// <summary>
    /// The rule tables port of the content set the launch arguments name: the install's tables or the rule files of a
    /// content set in the content format. Reading it fails with the problem <see cref="TryOpen(LaunchArgs, out ContentSet, out string)"/>
    /// returns where the launch names no usable content.
    /// </summary>
    public static IRuleTablesSource RuleTables(LaunchArgs args) =>
        !TryOpen(args, out var content, out var problem) ? new UnusableContent(problem)
        : content is ContentSet.HistoryEdition edition ? new HistoryEditionRuleTables(edition.Install)
        : new OpenSettlersRuleTables(content.Folder);

    /// <summary>
    /// The assets port of the install the launch arguments name. Listing its kinds fails with the problem
    /// <see cref="TryOpen(LaunchArgs, out ContentSet, out string)"/> returns where the launch names no usable content, and
    /// with <see cref="KindRefusal(LaunchArgs)"/>'s text on a content set in the content format, which a caller refuses first.
    /// </summary>
    public static IAssetsSource Assets(LaunchArgs args) => Assets(args, out _);

    /// <summary>
    /// As <see cref="Assets(LaunchArgs)"/>, and hands over the content set the one open produced (null where the launch names
    /// no usable content), for <see cref="KindRefusal(LaunchArgs, ContentSet)"/>, whose text the asset check takes from the caller without opening again.
    /// </summary>
    public static IAssetsSource Assets(LaunchArgs args, out ContentSet? content) =>
        !TryOpen(args, out content, out var problem) ? new UnusableContent(problem)
        : content is ContentSet.HistoryEdition edition ? new HistoryEditionAssets(edition.Install)
        : new UnusableContent(ReadsOnlyAnInstall(args.Mode, content.Folder));

    /// <summary>
    /// The refusal of the asset check (<see cref="LaunchMode.Check"/>) or the asset browser (<see cref="LaunchMode.Browser"/>)
    /// on a content set in the content format: both read only an install, so the launch exits with
    /// <see cref="LaunchArgs.BadArgumentExitCode"/> and the browser opens no window. Null for every other mode, for an
    /// install, and for a folder that is no usable content, whose own exit comes first.
    /// </summary>
    public static string? KindRefusal(LaunchArgs args) =>
        args.Mode is LaunchMode.Check or LaunchMode.Browser && TryOpen(args, out var content, out _)
            ? KindRefusal(args, content)
            : null;

    /// <summary>
    /// <see cref="KindRefusal(LaunchArgs)"/> over a content set already opened (null where it did not open), with no open of its own.
    /// </summary>
    public static string? KindRefusal(LaunchArgs args, ContentSet? opened) =>
        args.Mode is LaunchMode.Check or LaunchMode.Browser && opened is ContentSet.ContentFormat
            ? ReadsOnlyAnInstall(args.Mode, opened.Folder)
            : null;

    static string ReadsOnlyAnInstall(LaunchMode mode, string folder) =>
        $"{(mode == LaunchMode.Check ? "the asset check (--check)" : "the asset browser")} reads only an install, and {folder} is a content set in the content format";

    // The reason the folder is no usable content, or null with the content opened.
    static string? Open(string folder, ref ContentSet? content)
    {
        if (File.Exists(folder))
        {
            return $"not a folder: {folder}";
        }

        if (!Directory.Exists(folder))
        {
            return $"content folder not found: {folder}";
        }

        bool described;
        try
        {
            described = ContentDescriptor.IsPresent(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"cannot read the content folder {folder}: {e.Message}";
        }

        if (Install.TryOpen(folder, out var install, out _))
        {
            if (described)
            {
                return $"{folder} holds both {Install.Program} and {ContentDescriptor.File}, so it is no usable content: a content folder holds one marker";
            }

            content = new ContentSet.HistoryEdition { Folder = folder, Install = install };

            return null;
        }

        if (!described)
        {
            return $"{folder} holds neither {Install.Program} nor {ContentDescriptor.File}, so it is no content set";
        }

        if (!ContentDescriptor.TryOpen(folder, out _, out var refusal))
        {
            return refusal;
        }

        content = new ContentSet.ContentFormat { Folder = folder };

        return null;
    }
}
