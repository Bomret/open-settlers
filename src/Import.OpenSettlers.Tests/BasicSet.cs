using System;
using System.IO;

namespace OpenSettlers.Tests;

// The checked-in basic content set, as the tests of its rule tables read it.
static class BasicSet
{
    internal static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "OpenSettlers.csproj")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("OpenSettlers.csproj not found above the test output");
    }

    internal static string BasicFolder() => Path.Combine(RepositoryRoot(), "content", "basic");

    internal static RuleTables Checked() => new OpenSettlersRuleTables(BasicFolder()).Read();
}
