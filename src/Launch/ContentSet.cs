using OpenSettlers.Import.ContentSet;
using OpenSettlers.Import.HistoryEdition;

namespace OpenSettlers.Launch;

/// <summary>
/// The content set a launch opened from the folder <c>--content</c> names (ADR 0025): the folder's marker picked the one
/// source that reads it. <see cref="LaunchInstall.TryOpen(string, out ContentSet, out string)"/> opens one.
/// </summary>
public abstract record ContentSet
{
    /// <summary>The content folder, resolved to an absolute path.</summary>
    public required string Folder { get; init; }

    /// <summary>The History Edition install, marked by its program <see cref="Install.Program"/>.</summary>
    public sealed record HistoryEdition : ContentSet
    {
        /// <summary>The opened install.</summary>
        public required Install Install { get; init; }
    }

    /// <summary>A content set in the content format, marked by its content descriptor <see cref="ContentDescriptor.File"/>.</summary>
    public sealed record ContentFormat : ContentSet
    {
        /// <summary>The set's content descriptor.</summary>
        public required ContentDescriptor Descriptor { get; init; }
    }
}
