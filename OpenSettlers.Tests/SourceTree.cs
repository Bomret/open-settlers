using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenSettlers.Tests;

// The C# files and projects of the repository, for the tests that parse them.
static class SourceTree
{
    // The tracked C# files that exist on disk, with their text: git ls-files still lists a tracked file that is deleted or
    // moved on disk and not staged.
    public static List<(string File, string Source)> Sources(string root, IEnumerable<string> tracked) =>
        [
            .. tracked
                .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) && File.Exists(Path.Combine(root, file)))
                .Select(file => (File: file, Source: File.ReadAllText(Path.Combine(root, file)))),
        ];

    public static List<string> Projects(IEnumerable<string> tracked) =>
        [.. tracked.Where(file => file.EndsWith(".csproj", StringComparison.Ordinal))];

    // The folder of a repository-relative path, empty at the root.
    public static string FolderOf(string path) => path[..Math.Max(path.LastIndexOf('/'), 0)];

    // The folder of the project a source file belongs to: the nearest of the project folders above it.
    public static string ProjectFolderOf(IReadOnlySet<string> projectFolders, string file)
    {
        var folder = FolderOf(file);
        while (folder.Length > 0 && !projectFolders.Contains(folder))
        {
            folder = FolderOf(folder);
        }

        return folder;
    }
}
