using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenSettlers.Testing;

/// <summary>
/// The lines of a checked-in emulator recording that a reader looks at (docs/agents/verification.md, "Emulator recordings"): the
/// readers share the rule that skips the comment lines.
/// </summary>
public static class RecordingLines
{
    /// <summary>The lines of the file at <paramref name="path"/> that do not start with <c>#</c>.</summary>
    public static IEnumerable<string> WithoutHashComments(string path) =>
        File.ReadAllLines(path).Where(line => !line.StartsWith('#'));

    /// <summary>
    /// The lines of the file at <paramref name="path"/> that do not start with <c>//</c>: the lines of a recording whose preamble is
    /// made of <c>//</c> lines and whose <c># name command</c> lines are scenario headers the reader keeps.
    /// </summary>
    public static IEnumerable<string> WithoutSlashComments(string path) =>
        File.ReadAllLines(path).Where(line => !line.StartsWith("//", StringComparison.Ordinal));
}
