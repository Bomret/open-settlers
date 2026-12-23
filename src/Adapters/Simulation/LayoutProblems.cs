using System.Collections.Generic;

namespace OpenSettlers.Adapters.Simulation;

// The problem lines of one file, in the order the readers find them; each is file: entry: reason.
sealed class LayoutProblems(string file)
{
    readonly List<string> _lines = [];

    public IReadOnlyList<string> Lines => _lines;

    public void Fail(string entry, string reason) => _lines.Add($"{file}: {entry}: {reason}");
}
