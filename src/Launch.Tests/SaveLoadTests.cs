using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Launch;
using OpenSettlers.MapView.PlayRuns;

namespace OpenSettlers.Tests;

// The load of a save slot at the launch: which saves give a game, and which are refused with the exit code 7. That a loaded game goes on as the saved one
// did is the matter of RestoredGameTests.
[TestClass]
public sealed class SaveLoadTests : IDisposable
{
    const string Seed = "1234567812345678";

    readonly string _folder = Directory.CreateTempSubdirectory("save-load").FullName;

    SaveSlots Slots => new(Path.Combine(_folder, "saves"));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void TheSameContentAtAnotherPathLoadsASaveAndOneChangedRuleRefusesIt()
    {
        var game = SeededOpponentsTests.Started(ComputerOpponentLayoutTests.Basic(), "3:40:40:40", Seed);
        Slots.Write(1, Save.Of(Seed, game.State()), game.Tables).Should().BeNull();
        var copy = CopyOfTheBasicSet();

        Load(1, copy).Should().Be((0, null));

        var rules = Path.Combine(copy, "rules", "world.jsonc");
        var text = File.ReadAllText(rules);
        var changed = text.Replace("\"attackChances\": [450,", "\"attackChances\": [451,", StringComparison.Ordinal);
        changed.Should().NotBe(text);
        File.WriteAllText(rules, changed);

        Load(1, copy).Should().Be((7, "ERROR The save in slot 1 was made with a content set that has other rules."));
    }

    [TestMethod]
    public void AnEmptySlotIsRefusedAndNoFolderIsMade()
    {
        Load(10, PythonTool.InRepo("content", "basic")).Should().Be((7, "ERROR The save slot 10 is empty."));

        Directory.Exists(Path.Combine(_folder, "saves")).Should().BeFalse();
    }

    [TestMethod]
    public void ThePlayScriptsSaveStepKnowsEverySlot() => SaveStep.Slots.Should().Be(SaveSlots.Count);

    // The exit code and the message of the load with the rules of a content folder.
    (int Code, string? Message) Load(int slot, string content)
    {
        var code = SaveLoad.Run(
            Slots,
            slot,
            new OpenSettlersRuleTables(content).Read(),
            out var save,
            out var game,
            out var message
        );
        (game is null).Should().Be(code != 0);
        (save is null).Should().Be(code != 0);

        return (code, message);
    }

    string CopyOfTheBasicSet()
    {
        var from = PythonTool.InRepo("content", "basic");
        var to = Path.Combine(_folder, "another place");
        foreach (var file in Directory.EnumerateFiles(from, "*.json*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        return to;
    }
}
