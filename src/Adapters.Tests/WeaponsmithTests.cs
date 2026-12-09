using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The weaponsmith's rules on made-up tables (no install), in the world of SmelterTests: a finished weaponsmith at 14,8 with its flag at 15,9
// (slot 4), which a road joins to the castle's flag at 16,6 (slot 0). The castle holds a settler of his job, so no tool is taken. The
// values the original gives are in WeaponsmithWalkTests.
[TestClass]
public sealed class WeaponsmithTests
{
    const int SmithX = 14;
    const int SmithY = 8;
    const int CastleFlag = 0;
    const int SmithFlag = 4;

    // Bit 3 of the building's status: the alternation (0x4330be, docs/rules/weaponsmithing.md).
    const int AlternationBit = 0x8;

    // The made-up rank the iron's request would start from: the settings' (ConstructionTables.WeaponIronRankBase).
    internal static (Game Game, Building Smith) World(
        bool handsOutGoods = false,
        byte[]? goodKinds = null,
        params Job[] without
    )
    {
        var tables = ConstructionTables.Tables(
            distribution: ConstructionTables.WeaponOrders(),
            largeBuildingClass: 5,
            goodKinds: goodKinds
        );
        var game = ConstructionWorld.Create(
            tables,
            handsOutGoods,
            castleSettlers: [.. ConstructionWorld.CastleJobsWithout(without), new Weaponsmith()]
        );
        ConstructionWorld.Do(game, CommandKind.PlaceFlag, 15, 9);
        ConstructionWorld.Do(game, CommandKind.BuildRoad, 16, 6, [2, 2, 2, 3]);
        Huts.PlaceAndTick(game, SmithX, SmithY, BuildingType.Weaponsmith)
            .Should()
            .BeTrue(because: "the weaponsmith stands");
        var smith = game.Buildings.Single(building => building.Type == BuildingType.Weaponsmith);
        smith.Flag.Should().Be(SmithFlag, because: "the weaponsmith's flag is the flag at 15,9");

        return (game, smith);
    }

    // Runs until the worker waits inside, with the flag asking for coal and iron.
    static Settler WorkerInside(Game game)
    {
        ConstructionWorld.Run(game, 1500);

        return ConstructionWorld.OfJob(game, new Weaponsmith()).Single();
    }

    static Request CoalRequest(Game game) => game.Flags[SmithFlag].RequestOf(ConstructionTables.CoalClass.Word);

    static Request IronRequest(Game game) => game.Flags[SmithFlag].RequestOf(ConstructionTables.IronClass.Word);

    static void Lay(Game game, params Good[] goods)
    {
        for (var place = 0; place < goods.Length; place++)
        {
            game.LayGood(CastleFlag, place, goods[place]);
        }
    }

    [TestMethod]
    public void TheWeaponsmithWalksInAndAsksForCoalAndIronEachFromItsOwnRank()
    {
        var (game, smith) = World();

        var worker = WorkerInside(game);

        ((MakesWeapons)worker.Activity).Stroke.Should().Be(0, because: "neither is on site: he waits");
        smith.WorkerInside.Should().BeTrue();
        CoalRequest(game).Asks.Should().Be(ConstructionTables.CoalClass, because: "the first word asks for coal");
        CoalRequest(game)
            .Rank.Should()
            .Be(
                ConstructionTables.WeaponCoalRankBase,
                because: "the coal starts from the player's rank for the weaponsmith's coal"
            );
        IronRequest(game).Asks.Should().Be(ConstructionTables.IronClass, because: "the second word asks for iron");
        IronRequest(game)
            .Rank.Should()
            .Be(
                ConstructionTables.WeaponIronRankBase,
                because: "the iron starts from the player's rank for the weaponsmith's iron"
            );
    }

    [TestMethod]
    public void ACoalAndAnIronMakeASwordAndThenAShieldWithTheAlternationFlippingEachTime()
    {
        var (game, smith) = World();
        var worker = WorkerInside(game);
        var swords = game.CastleStock.Count(Good.Sword);
        var shields = game.CastleStock.Count(Good.Shield);
        Lay(game, Good.Coal, Good.Iron);
        var madeSword = false;
        var madeShield = false;
        var alternation = new List<bool>();
        for (var tick = 0; tick < 12000; tick++)
        {
            game.Tick();
            if (alternation.LastOrDefault() != smith.SecondOfPair || alternation.Count == 0)
            {
                alternation.Add(smith.SecondOfPair);
            }

            madeSword |=
                game.CastleStock.Count(Good.Sword) == swords + 1 && game.CastleStock.Count(Good.Shield) == shields;
            madeShield |= game.CastleStock.Count(Good.Shield) == shields + 1;
        }

        madeSword.Should().BeTrue(because: "the sword reached the castle first");
        madeShield.Should().BeTrue(because: "then the shield");
        game.CastleStock.Count(Good.Sword).Should().Be(swords + 1, because: "one sword");
        game.CastleStock.Count(Good.Shield).Should().Be(shields + 1, because: "one shield");
        alternation.Should().Equal(new[] { false, true, false }, because: "the alternation flips after each weapon");
        smith.FillLow.Should().Be(0, because: "the coal went into the work");
        smith.FillHigh.Should().Be(0, because: "so did the iron");
        smith.AtWork.Should().BeFalse();
        ((MakesWeapons)worker.Activity).Stroke.Should().Be(0, because: "he waits again");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WithOnlyOneInputTheWeaponsmithHoldsItAndDoesNotWork(bool coal)
    {
        var (game, smith) = World();
        var worker = WorkerInside(game);
        var swords = game.CastleStock.Count(Good.Sword);
        Lay(game, coal ? Good.Coal : Good.Iron);

        ConstructionWorld.Run(game, 6000);

        smith.FillLow.Should().Be(coal ? 0x10 : 0, because: "the coal is on site, or none is");
        smith.FillHigh.Should().Be(coal ? 0 : 0x10, because: "the iron is on site, or none is");
        ((MakesWeapons)worker.Activity).Stroke.Should().Be(0, because: "he waits");
        smith.AtWork.Should().BeFalse();
        game.CastleStock.Count(Good.Sword).Should().Be(swords, because: "no sword");
    }

    [TestMethod]
    public void TheAlternationIsPartOfTheGameStateTheDigestAndTheStatusByteShow()
    {
        var (first, firstSmith) = World();
        var (second, secondSmith) = World();
        second.Digest().Should().Be(first.Digest(), because: "the worlds are alike");

        secondSmith.SecondOfPair = true;

        second.Digest().Should().NotBe(first.Digest(), because: "the alternation is in the digest");
        BuildingEncoder
            .Status(secondSmith)
            .Should()
            .Be(BuildingEncoder.Status(firstSmith) | AlternationBit, because: "and it is bit 3 of the status byte");
    }

    [TestMethod]
    public void TheCoalAndIronRanksFollowTheSettingsAndTheGoodsHeld()
    {
        var (game, _) = World();
        WorkerInside(game);
        game.Settings.TrySet(DistributionSetting.WeaponsmithCoal, 20).Should().BeTrue();
        game.Settings.TrySet(DistributionSetting.WeaponsmithIron, 30).Should().BeTrue();
        game.LayGood(CastleFlag, 0, Good.Coal);

        ConstructionWorld.Run(game, 80);

        ((int)CoalRequest(game).Rank)
            .Should()
            .Be(
                game.Settings.Rank(DistributionSetting.WeaponsmithCoal) >> 1,
                because: "the coal rank is the setting's, shifted by the coal held"
            );
        IronRequest(game)
            .Rank.Should()
            .Be(
                game.Settings.Rank(DistributionSetting.WeaponsmithIron),
                because: "the iron rank is the setting's, no iron held"
            );
    }

    [TestMethod]
    public void TheCoalAndIronRanksOfASmithOfPlayer1FollowPlayer1sSettingsAndNotPlayer0s()
    {
        var (game, smith) = World();
        WorkerInside(game);
        smith.Player = 1;
        game.SettingsOf(1).TrySet(DistributionSetting.WeaponsmithCoal, 20).Should().BeTrue();
        game.SettingsOf(1).TrySet(DistributionSetting.WeaponsmithIron, 30).Should().BeTrue();

        ConstructionWorld.Run(game, 80);

        CoalRequest(game).Rank.Should().Be((byte)(DistributionSetting.WordOfStep(20) >> 8));
        IronRequest(game).Rank.Should().Be((byte)(DistributionSetting.WordOfStep(30) >> 8));
    }

    [TestMethod]
    public void AGuardHutWaitingForAKnightWithNoWeaponsInTheCastleGetsOneOnceTheWeaponsmithsPairReachesIt()
    {
        var (game, _) = World(false, null, new Knight(0));
        while (game.CastleStock.Take(Good.Sword)) { }

        while (game.CastleStock.Take(Good.Shield)) { }

        game.PlaceFinishedBuilding(BuildingType.GuardHut, 17, 5).Should().BeTrue(because: "the guard hut stands");
        var hut = game.Buildings.Single(building => building.Type == BuildingType.GuardHut);
        WorkerInside(game);
        hut.Occupied.Should().BeFalse(because: "no knight and no weapons: it waits");

        Lay(game, Good.Coal, Good.Iron);
        for (var tick = 0; tick < 20000 && !hut.Occupied; tick++)
        {
            game.Tick();
        }

        hut.Occupied.Should().BeTrue(because: "the sword and the shield became its knight");
        game.CastleStock.Count(Good.Sword).Should().Be(0, because: "the knight took the sword");
        game.CastleStock.Count(Good.Shield).Should().Be(0, because: "and the shield");
    }

    [TestMethod]
    public void RemovingTheWeaponsmithTakesBackWhatIsOnItsWayAndKeepsWhatItHeld()
    {
        var (game, smith) = World();
        var worker = WorkerInside(game);
        game.LayGood(CastleFlag, 0, Good.Coal);
        for (var tick = 0; tick < 4000 && smith.FillLow != 0x10; tick++)
        {
            game.Tick();
        }

        smith.FillLow.Should().Be(0x10, because: "the coal is held on site");
        game.LayGood(CastleFlag, 1, Good.Iron);
        for (var tick = 0; tick < 4000 && smith.FillHigh != 0x01; tick++)
        {
            game.Tick();
        }

        smith.FillHigh.Should().Be(0x01, because: "the iron is on its way");
        var coal = game.CastleStock.Count(Good.Coal);
        var iron = game.CastleStock.Count(Good.Iron);

        ConstructionWorld.Do(game, CommandKind.RemoveBuilding, SmithX, SmithY);
        ConstructionWorld.Run(game, 6000);

        smith.IsDemolishing.Should().BeTrue();
        game.CastleStock.Count(Good.Iron).Should().Be(iron + 1, because: "the iron on its way came back to the castle");
        game.CastleStock.Count(Good.Coal).Should().Be(coal, because: "the coal the building held went with it");
        worker.Activity.Should().BeAssignableTo<WaitsInCastle>(because: "the worker is home");
    }
}
