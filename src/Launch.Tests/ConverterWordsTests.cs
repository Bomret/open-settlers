using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The words an added converter shares with no other entry (ADR 0022): the state word of its work (`converts`) and the word of its worker's
// job (`converter-worker`) against every codeless word of the catalogs that need no install and every code of the original.
[TestClass]
public sealed class ConverterWordsTests
{
    static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "OpenSettlers.csproj")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("OpenSettlers.csproj not found above the test output");
    }

    static IEnumerable<ContentCatalog> Catalogs() =>
        [
            ConverterTables.Tables().Catalog,
            MadeProgram.Made().Catalog,
            new OpenSettlersRuleTables(Path.Combine(RepositoryRoot(), "content", "basic")).Read().Catalog,
        ];

    // Every word the exporters write for an entry with no original code, whatever its kind.
    static IEnumerable<(string Name, int Word)> CodelessWords(ContentCatalog catalog) =>
        catalog
            .Goods.Where(entry => entry.OriginalCode is null)
            .Select(entry => (entry.Name, GoodWords.Of(catalog, new Good { Name = entry.Name })))
            .Concat(
                catalog
                    .Buildings.Where(entry => entry.OriginalCode is null)
                    .Select(entry => (entry.Name, BuildingWords.Of(catalog, new BuildingType { Name = entry.Name })))
            )
            .Concat(
                catalog
                    .Jobs.Where(entry => entry.OriginalCode is null)
                    .Select(entry => (entry.Name, JobWords.Of(catalog, Job.Named(entry.Name)!)))
            );

    [TestMethod]
    public void TheSharedStateWordEqualsNoCodelessWordOfAnyCatalog()
    {
        foreach (var catalog in Catalogs())
        {
            foreach (var (name, word) in CodelessWords(catalog))
            {
                Assert.AreNotEqual(SettlerEncoder.ConvertsState, word, $"the codeless entry {name}");
            }
        }
    }

    [TestMethod]
    public void TheConverterWorkersJobWordEqualsNoOtherCodelessWordAndNoJobCodeOfTheOriginal()
    {
        var checkedCatalogs = 0;
        foreach (var catalog in Catalogs())
        {
            var job = Job.Named("converter-worker")!;
            var word = JobWords.Of(catalog, job);

            Assert.IsFalse(JobWords.HasCode(catalog, job), "the converter worker has no code of the original");
            foreach (var other in CodelessWords(catalog).Where(entry => entry.Name != "converter-worker"))
            {
                Assert.AreNotEqual(word, other.Word, $"the codeless entry {other.Name}");
            }

            foreach (var entry in catalog.Jobs.Where(entry => entry.OriginalCode is not null))
            {
                Assert.AreNotEqual(word, entry.OriginalCode, $"the job {entry.Name}");
            }

            checkedCatalogs++;
        }

        Assert.AreEqual(3, checkedCatalogs);
    }
}
