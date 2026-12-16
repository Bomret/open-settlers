using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Application.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A military type a content set adds, neither the guard hut nor the watchtower, gives its knights the large castle's post (state 0x48),
// as the compare chain of 0x43d6e9 gives every such type (docs/rules/military-buildings.md, "The knight's arrival"). The outpost here has
// the guard hut's made-up facts under a name of its own.
[TestClass]
public sealed class KnightPostTests
{
    static readonly BuildingType Outpost = new() { Name = "outpost" };
    static readonly MapSize Size = MapSize.Offered[2];
    const int South = 32;

    static RuleTables Tables(RuleTables tables) =>
        tables.WithCatalog(TestCatalog.WithAdded(tables.Catalog, BuildingType.GuardHut, Outpost.Name));

    // A layout's knights come out of player 0's castle into a outpost on its land; a second party's are made inside its outpost, as the mission
    // start makes them (0x41f2d2).
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AKnightALayoutStandsInAnAddedMilitaryTypeTakesTheLargeCastlesPost(bool secondParty)
    {
        var game = GameBench.Create(
            Tables(ConstructionTables.Tables()),
            GameBench.Flat(Size),
            setup: secondParty ? Setups.WithSecondParty() : null
        );
        GameBench.Apply(game, CommandKind.PlaceCastle, 15, 5).Should().BeTrue();
        var (x, y) = secondParty ? (15, 5 + South) : (18, 5);
        game.PlaceFinishedBuilding(Outpost, x, y, player: secondParty ? 1 : 0).Should().BeTrue();

        game.StandKnightsInBuilding(x, y, [new Knight(0)]).Should().BeNull();

        var outpost = game.Buildings.Single(building => building.Type == Outpost);
        var inside = game.Settlers[outpost.Knights.Single()].Activity.Should().BeOfType<KnightInside>().Subject;
        (inside.Post, inside.Code).Should().Be((KnightPost.LargeCastle, 0x48));
    }

    // The limit of a knight of level 0 is the second dword at 0x439569, 2000, for the large castle's post, and the fifth, 250, for the
    // guard hut's: the draw 1500 promotes the outpost's knight at its first draw.
    [TestMethod]
    public void AKnightInsideAnAddedMilitaryTypeDrawsAgainstTheLargeCastlesLimits()
    {
        var (bench, _, _, _, parts) = HutBench.Hut(Tables(MadeProgram.MadeTables()), 1500);
        var registry = new ActivityRegistry();
        new KnightRules(parts).Register(registry);
        var knight = new Settler(
            new Knight(0),
            0,
            HutBench.HutX,
            HutBench.HutY,
            0,
            new KnightInside { Post = KnightRules.StateOf(Outpost) }
        )
        {
            Timer = 6000,
        };
        var slot = bench.Settlers.Add(knight);
        bench.Clock = 7000;

        registry.Handle(slot, knight);

        knight.Job.Should().Be(new Knight(1), because: "the draw 1500 is below the large castle's limit 2000");
        bench.Draws.Taken.Should().Be(1);
    }
}
