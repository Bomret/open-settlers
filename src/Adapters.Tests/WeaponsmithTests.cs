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
        Assert.IsTrue(Huts.PlaceAndTick(game, SmithX, SmithY, BuildingType.Weaponsmith), "the weaponsmith stands");
        var smith = game.Buildings.Single(building => building.Type == BuildingType.Weaponsmith);
        Assert.AreEqual(SmithFlag, smith.Flag, "the weaponsmith's flag is the flag at 15,9");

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

        Assert.AreEqual(0, ((MakesWeapons)worker.Activity).Stroke, "neither is on site: he waits");
        Assert.IsTrue(smith.WorkerInside);
        Assert.AreEqual(ConstructionTables.CoalClass, CoalRequest(game).Asks, "the first word asks for coal");
        Assert.AreEqual(
            ConstructionTables.WeaponCoalRankBase,
            CoalRequest(game).Rank,
            "the coal starts from the player's rank for the weaponsmith's coal"
        );
        Assert.AreEqual(ConstructionTables.IronClass, IronRequest(game).Asks, "the second word asks for iron");
        Assert.AreEqual(
            ConstructionTables.WeaponIronRankBase,
            IronRequest(game).Rank,
            "the iron starts from the player's rank for the weaponsmith's iron"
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

        Assert.IsTrue(madeSword, "the sword reached the castle first");
        Assert.IsTrue(madeShield, "then the shield");
        Assert.AreEqual(swords + 1, game.CastleStock.Count(Good.Sword), "one sword");
        Assert.AreEqual(shields + 1, game.CastleStock.Count(Good.Shield), "one shield");
        CollectionAssert.AreEqual(new[] { false, true, false }, alternation, "the alternation flips after each weapon");
        Assert.AreEqual(0, smith.FillLow, "the coal went into the work");
        Assert.AreEqual(0, smith.FillHigh, "so did the iron");
        Assert.IsFalse(smith.AtWork);
        Assert.AreEqual(0, ((MakesWeapons)worker.Activity).Stroke, "he waits again");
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

        Assert.AreEqual(coal ? 0x10 : 0, smith.FillLow, "the coal is on site, or none is");
        Assert.AreEqual(coal ? 0 : 0x10, smith.FillHigh, "the iron is on site, or none is");
        Assert.AreEqual(0, ((MakesWeapons)worker.Activity).Stroke, "he waits");
        Assert.IsFalse(smith.AtWork);
        Assert.AreEqual(swords, game.CastleStock.Count(Good.Sword), "no sword");
    }

    [TestMethod]
    public void TheAlternationIsPartOfTheGameStateTheDigestAndTheStatusByteShow()
    {
        var (first, firstSmith) = World();
        var (second, secondSmith) = World();
        Assert.AreEqual(first.Digest(), second.Digest(), "the worlds are alike");

        secondSmith.SecondOfPair = true;

        Assert.AreNotEqual(first.Digest(), second.Digest(), "the alternation is in the digest");
        Assert.AreEqual(
            BuildingEncoder.Status(firstSmith) | AlternationBit,
            BuildingEncoder.Status(secondSmith),
            "and it is bit 3 of the status byte"
        );
    }

    [TestMethod]
    public void TheCoalAndIronRanksFollowTheSettingsAndTheGoodsHeld()
    {
        var (game, _) = World();
        WorkerInside(game);
        Assert.IsTrue(game.Settings.TrySet(DistributionSetting.WeaponsmithCoal, 20));
        Assert.IsTrue(game.Settings.TrySet(DistributionSetting.WeaponsmithIron, 30));
        game.LayGood(CastleFlag, 0, Good.Coal);

        ConstructionWorld.Run(game, 80);

        Assert.AreEqual(
            game.Settings.Rank(DistributionSetting.WeaponsmithCoal) >> 1,
            CoalRequest(game).Rank,
            "the coal rank is the setting's, shifted by the coal held"
        );
        Assert.AreEqual(
            game.Settings.Rank(DistributionSetting.WeaponsmithIron),
            IronRequest(game).Rank,
            "the iron rank is the setting's, no iron held"
        );
    }

    [TestMethod]
    public void AGuardHutWaitingForAKnightWithNoWeaponsInTheCastleGetsOneOnceTheWeaponsmithsPairReachesIt()
    {
        var (game, _) = World(false, null, new Knight(0));
        while (game.CastleStock.Take(Good.Sword)) { }

        while (game.CastleStock.Take(Good.Shield)) { }

        Assert.IsTrue(game.PlaceFinishedBuilding(BuildingType.GuardHut, 17, 5), "the guard hut stands");
        var hut = game.Buildings.Single(building => building.Type == BuildingType.GuardHut);
        WorkerInside(game);
        Assert.IsFalse(hut.Occupied, "no knight and no weapons: it waits");

        Lay(game, Good.Coal, Good.Iron);
        for (var tick = 0; tick < 20000 && !hut.Occupied; tick++)
        {
            game.Tick();
        }

        Assert.IsTrue(hut.Occupied, "the sword and the shield became its knight");
        Assert.AreEqual(0, game.CastleStock.Count(Good.Sword), "the knight took the sword");
        Assert.AreEqual(0, game.CastleStock.Count(Good.Shield), "and the shield");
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

        Assert.AreEqual(0x10, smith.FillLow, "the coal is held on site");
        game.LayGood(CastleFlag, 1, Good.Iron);
        for (var tick = 0; tick < 4000 && smith.FillHigh != 0x01; tick++)
        {
            game.Tick();
        }

        Assert.AreEqual(0x01, smith.FillHigh, "the iron is on its way");
        var coal = game.CastleStock.Count(Good.Coal);
        var iron = game.CastleStock.Count(Good.Iron);

        ConstructionWorld.Do(game, CommandKind.RemoveBuilding, SmithX, SmithY);
        ConstructionWorld.Run(game, 6000);

        Assert.IsTrue(smith.IsDemolishing);
        Assert.AreEqual(iron + 1, game.CastleStock.Count(Good.Iron), "the iron on its way came back to the castle");
        Assert.AreEqual(coal, game.CastleStock.Count(Good.Coal), "the coal the building held went with it");
        Assert.IsInstanceOfType<WaitsInCastle>(worker.Activity, "the worker is home");
    }
}
