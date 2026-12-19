using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Import.ContentSet;
using OpenSettlers.Launch;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// layouts/storehouse-game.jsonc as the game view starts it on the basic set (play/basic-storehouse-game.play adds the person's commands and pins the digest of the
// whole run): the layout stands the second party's storehouse with its keeper, and two runs from the seed and the layout alone give one digest (INV-0002).
[TestClass]
public sealed class StorehouseGameLayoutTests
{
    const int Bound = 6000;

    static Game Played()
    {
        var tables = new OpenSettlersRuleTables(PythonTool.InRepo("content", "basic")).Read();
        var read = Layout.ReadFile(System.IO.Path.Combine(PythonTool.RepoRoot(), "layouts", "storehouse-game.jsonc"));
        read.Layout.Should().NotBeNull(because: string.Join("; ", read.Problems));
        LayoutLoad
            .Start(
                read.Layout,
                tables,
                read.Layout.BuildMap(),
                StartStock.LevelOf(read.Layout.Seed),
                StartStock.SettlerRateOf(read.Layout.Seed),
                out var game,
                out var message
            )
            .Should()
            .Be(0, because: message);
        for (var tick = 0; tick < Bound; tick++)
        {
            game!.Tick();
        }

        return game!;
    }

    [TestMethod]
    public void TheSecondPartysStorehouseStandsWithItsKeeperAndTheCastleKeepsItsGoods()
    {
        var game = Played();

        game.Buildings.Count(b => b.Player == 1 && b.Type.Name == "storehouse" && !b.Constructing).Should().Be(1);
        game.Storages.OfPlayer(1).Count().Should().Be(2);
    }

    [TestMethod]
    public void TwoRunsGiveOneDigest()
    {
        Played().Digest().Should().Be(Played().Digest());
    }
}
