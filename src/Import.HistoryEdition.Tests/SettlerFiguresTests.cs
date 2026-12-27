using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static OpenSettlers.Domain.Testing.SettlerCases;
using static OpenSettlers.Testing.GraphicEntries;
using static OpenSettlers.Tests.SettlerTables;

namespace OpenSettlers.Tests;

// The picks of the History Edition's figure tables for the terms of a walking settler, on made-up tables and a made-up walk
// sequence (no install). The shape of the sequences (entry 2 of the graphics archive), the tables, and the use of the timer
// follow docs/rules/settlers.md; the values are made up here, and the rule's own details are marked inferred there. The
// placement of the terms (rows, positions, order) is checked by the class of the same name in src/MapView.Tests; the terms
// here come from SettlerTerms.
[TestClass]
public sealed class SettlerFiguresTests
{
    // The adds of the woodcutter's handler (0x43fb6b): the high byte of the figure word is 0x0b for the walk, 0x10 for the
    // way back with the log, and 0x0f for a figure byte from 0x80.
    static readonly FigureAdds Adds = new()
    {
        Walk = 0x0b00,
        Carrying = 0x1000,
        Cutting = 0x0e80,
    };

    // The adds of the fisher's handler (0x43fed8), with made-up rows: 0x11 for the walk, 0x12 for the way back with a load, 0x13 and
    // 0x14 for a figure byte from 0x80.
    static readonly FisherFigureAdds HutAdds = new()
    {
        Walk = 0x1100,
        Carrying = 0x1200,
        High = 0x1280,
        HighFacing = 0x1380,
    };

    // The adds of the builder's handler (0x43faf4), made up: 0x1500 for the walk and 0x1580 for a figure byte from 0x80.
    static readonly BuilderFigureAdds BuilderAdds = new() { Walk = 0x1500, Work = 0x1580 };

    static readonly StepOffsets Steps = new(Sequences());

    // The woodcutter: the figure base 100 and the second base 50 in the row 0x0b, 200 and none in the row 0x10, 300 and
    // none in the row 0x0f; each figure byte adds its own number and, to the second, 1. The carrier's row 0: 100, none.
    static SettlerFigureTables Tables()
    {
        var bases = new short[256];
        bases[2 * 0x0b] = 100;
        bases[2 * 0x0b + 1] = 50;
        bases[2 * 0x10] = 200;
        bases[2 * 0x10 + 1] = -1;
        bases[2 * 0x0f] = 300;
        bases[2 * 0x0f + 1] = -1;
        var offsets = new short[512];
        for (var b = 0; b < 256; b++)
        {
            offsets[2 * b] = (short)b;
            offsets[2 * b + 1] = 1;
        }

        bases[0] = 100;
        bases[1] = -1;
        var carried = new short[27];
        carried[7] = 0x0a00;
        bases[2 * 0x0a] = 500;
        bases[2 * 0x0a + 1] = -1;

        bases[2 * 0x11] = 600;
        bases[2 * 0x11 + 1] = -1;
        bases[2 * 0x12] = 700;
        bases[2 * 0x12 + 1] = -1;
        bases[2 * 0x13] = 800;
        bases[2 * 0x13 + 1] = -1;
        bases[2 * 0x14] = 900;
        bases[2 * 0x14 + 1] = -1;

        // The row 2 of the waiting carrier's fixed figure word 0x203 (0x44d77e).
        bases[2 * 2] = 400;
        bases[2 * 2 + 1] = -1;

        // The builder's rows (0x43faf4): 0x15 for the walk and 0x16 for a figure byte from 0x80 (made up).
        bases[2 * 0x15] = 1000;
        bases[2 * 0x15 + 1] = -1;
        bases[2 * 0x16] = 1100;
        bases[2 * 0x16 + 1] = -1;

        // The digger's rows (0x43fa87): 0x17 for the walk and the dig and 0x18 for a figure byte from 0x80 (made up).
        bases[2 * 0x17] = 1200;
        bases[2 * 0x17 + 1] = -1;
        bases[2 * 0x18] = 1300;
        bases[2 * 0x18 + 1] = -1;

        // The sawmiller's rows (0x43fc21): 0x19 for the walk, 0x1a for the step that takes the plank out, and 0x1c for a figure byte
        // from 0x80 (made up).
        bases[2 * 0x19] = 1400;
        bases[2 * 0x19 + 1] = -1;
        bases[2 * 0x1a] = 1500;
        bases[2 * 0x1a + 1] = -1;
        bases[2 * 0x1c] = 1600;
        bases[2 * 0x1c + 1] = -1;

        // The miller's rows (0x4400d3): 0x1d for the walk, 0x1e for the step that takes the flour out, and 0x20 for a figure byte from
        // 0x80 (made up).
        bases[2 * 0x1d] = 1700;
        bases[2 * 0x1d + 1] = -1;
        bases[2 * 0x1e] = 1800;
        bases[2 * 0x1e + 1] = -1;
        bases[2 * 0x20] = 2000;
        bases[2 * 0x20 + 1] = -1;

        // The baker's, the butcher's, and the pig farmer's rows (0x440112, 0x43ff90, 0x43ff56): 0x21 for the walk, 0x22 for the step that takes the
        // bread, the meat, or the pig out, and 0x24 for a figure byte from
        // 0x80 (made up).
        bases[2 * 0x21] = 2100;
        bases[2 * 0x21 + 1] = -1;
        bases[2 * 0x22] = 2200;
        bases[2 * 0x22 + 1] = -1;
        bases[2 * 0x24] = 2400;
        bases[2 * 0x24 + 1] = -1;

        // The smelter worker's rows (0x43fe85): 0x25 for the walk and 0x27 for a figure byte from 0x80 (made up).
        bases[2 * 0x25] = 2500;
        bases[2 * 0x25 + 1] = -1;
        bases[2 * 0x27] = 2700;
        bases[2 * 0x27 + 1] = -1;

        // The toolmaker's rows (0x4401e1), made up apart from the miner's and the weaponsmith's: 0x34 for the walk and 0x36 for a figure byte
        // from 0x80.
        bases[2 * 0x34] = 5400;
        bases[2 * 0x34 + 1] = -1;
        bases[2 * 0x36] = 5600;
        bases[2 * 0x36 + 1] = -1;

        // The weaponsmith's rows (0x44034c), made up apart from the miner's: 0x30 for the walk and 0x32 for a figure byte from 0x80.
        bases[2 * 0x30] = 4800;
        bases[2 * 0x30 + 1] = -1;
        bases[2 * 0x32] = 5000;
        bases[2 * 0x32 + 1] = -1;

        // The miner's rows (0x43fdf5), made up: 0x28 for the walk, 0x29, 0x2a, 0x2b, and 0x2c for the step with a stone, an iron ore, a coal,
        // and a gold ore, and 0x2e for a figure byte from 0x80.
        for (var row = 0x28; row <= 0x2c; row++)
        {
            bases[2 * row] = (short)(100 * row);
            bases[2 * row + 1] = -1;
        }

        bases[2 * 0x2e] = 3400;
        bases[2 * 0x2e + 1] = -1;

        // The boatman's rows (0x43f92f), made up: 0x38 on land, 0x39 in the empty boat, and 0x3a in the boat with a log.
        bases[2 * 0x38] = 3800;
        bases[2 * 0x38 + 1] = -1;
        bases[2 * 0x39] = 3900;
        bases[2 * 0x39 + 1] = -1;
        bases[2 * 0x3a] = 4000;
        bases[2 * 0x3a + 1] = -1;

        return TablesOf(
            bases,
            offsets,
            Sequences(),
            carried,
            Adds,
            HutAdds,
            Idle(),
            BuilderAdds,
            digger: DiggerAdds,
            sawmiller: SawmillerAdds,
            miller: MillerAdds,
            baker: BakerAdds,
            butcher: ButcherAdds,
            pigFarmer: PigFarmerAdds,
            smelterWorker: SmelterWorkerAdds,
            toolmaker: ToolmakerAdds,
            weaponsmith: WeaponsmithAdds,
            miner: MinerAdds,
            boatman: BoatmanAdds
        );
    }

    // The adds of the boatman's handler (0x43f92f), made up: 0x3800 on land, 0x3900 in the empty boat, and 0x3a00 for the
    // good 7 in the boat.
    static readonly BoatmanFigureAdds BoatmanAdds = new()
    {
        Land = 0x3800,
        Rows = 0x3900,
        Carried = [0, 0, 0, 0, 0, 0, 0, 0x3a00],
    };

    static Settler Boatman(Activity activity) => new(new Boatman(), 0, 4, 3, 0, activity) { Frame = 7, Timer = 16 };

    // 0x43f92f: states 2 and 0xe are a walker on land, and a good handed over shows in no boat.
    [TestMethod]
    public void ABoatmanOnLandTakesTheLandRowWalkingAndHandingOver()
    {
        var tables = Tables();

        var walking = Entries(tables, [Boatman(Walker(7, 16).Activity)], 8);
        var handing = Entries(tables, [Boatman(Carrier(mode: 7, state: 0xe).Activity)], 8);

        (walking[0], handing[0]).Should().Be((1850 + 3800 + 4, 1850 + 3800 + 4));
    }

    // 0x43f92f: the empty boat on his road (state 3) and on the way ashore (0x1a, 0x1b) take one add.
    [TestMethod]
    public void ABoatmanInAnEmptyBoatTakesTheRowingRowOnHisRoadAndAshore()
    {
        var tables = Tables();
        var ashore = new RowsToShore
        {
            Trip = new Trip { Remaining = new Vector(1, 0), Purpose = new Home() },
        };

        Activity[] rowing = [Carrier(mode: 0).Activity, new SeeksShore(), ashore];
        var entries = rowing.Select(activity => Entries(tables, [Boatman(activity)], 8)[0]);

        entries.Should().Equal(1850 + 3900 + 4, 1850 + 3900 + 4, 1850 + 3900 + 4);
    }

    // 0x43f9be: with a good he takes that good's word of the table at 0x43f4f7.
    [TestMethod]
    public void ABoatmanRowingWithAGoodTakesThatGoodsRow()
    {
        Entries(Tables(), [Boatman(Carrier(mode: 7).Activity)], 8)[0].Should().Be(1850 + 4000 + 4);
    }

    // 0x44d77e picks the fixed word 0x203 by the lake mark. ADR 0026: the engine picks it for a boatman on every node.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AWaitingBoatmanIsDrawnInHisBoatWhereverHeWaits(bool lakeMark)
    {
        var map = MapWithRoad(RoadSet.Of(0).With(3), lakeMark: lakeMark);

        var pick = Picks(Tables(), [Boatman(Carrier(mode: 7, state: 0x42).Activity)], 40, map)[0];

        pick.Entry.Should().Be(1850 + 400 + 3);
        (((int, int))((pick.Dx, pick.Dy))).Should().Be((0, 0));
    }

    // The adds of the sawmiller's handler (0x43fc21), made up: 0x1900 for a figure byte below 0x80, 0x1a00 for the step that takes the
    // plank out, and 0x1b80 from 0x80 on.
    static readonly SawmillerFigureAdds SawmillerAdds = new()
    {
        Walk = 0x1900,
        Carrying = 0x1a00,
        Saw = 0x1b80,
    };

    // The adds of the smelter worker's handler (0x43fe85), made up: 0x2500 for a figure byte below 0x80 and 0x2680 from 0x80 on.
    static readonly WorkerFigureAdds SmelterWorkerAdds = new() { Walk = 0x2500, Work = 0x2680 };

    // The adds of the toolmaker's handler (0x4401e1), made up apart from the miner's and the weaponsmith's: 0x3400 for a figure byte below
    // 0x80 and 0x3580 from 0x80 on.
    static readonly WorkerFigureAdds ToolmakerAdds = new() { Walk = 0x3400, Work = 0x3580 };

    // The adds of the weaponsmith's handler (0x44034c), made up apart from the miner's: 0x3000 for a figure byte below 0x80 and 0x3180 from 0x80 on.
    static readonly WorkerFigureAdds WeaponsmithAdds = new() { Walk = 0x3000, Work = 0x3180 };

    // The adds of the miner's handler (0x43fdf5), made up and all different: the walk 0x2800, the work 0x2d80 (from the figure byte 0x80),
    // and 0x2900, 0x2a00, 0x2b00, and 0x2c00 for the step with a stone, an iron ore, a coal, and a gold ore.
    static readonly MinerFigureAdds MinerAdds = new()
    {
        Walk = 0x2800,
        Work = 0x2d80,
        Stone = 0x2900,
        IronOre = 0x2a00,
        Coal = 0x2b00,
        GoldOre = 0x2c00,
    };

    // The adds of the miller's handler (0x4400d3), made up: 0x1d00 for a figure byte below 0x80, 0x1e00 for the step that takes the flour
    // out, and 0x1f80 from 0x80 on.
    static readonly FoodHutFigureAdds MillerAdds = new()
    {
        Walk = 0x1d00,
        Carrying = 0x1e00,
        Work = 0x1f80,
    };

    // The adds of the baker's handler (0x440112), made up: 0x2100 for a figure byte below 0x80, 0x2200 for the step that takes the bread
    // out, and 0x2380 from 0x80 on.
    static readonly FoodHutFigureAdds BakerAdds = new()
    {
        Walk = 0x2100,
        Carrying = 0x2200,
        Work = 0x2380,
    };

    // The adds of the butcher's handler (0x43ff90), made up: 0x2100 for a figure byte below 0x80, 0x2200 for the step that takes the meat
    // out, and 0x2380 from 0x80 on.
    static readonly FoodHutFigureAdds ButcherAdds = new()
    {
        Walk = 0x2100,
        Carrying = 0x2200,
        Work = 0x2380,
    };

    // The adds of the pig farmer's handler (0x43ff56), made up: 0x2100 for a figure byte below 0x80, 0x2200 for the step that takes the pig
    // out, and 0x2380 from 0x80 on.
    static readonly FoodHutFigureAdds PigFarmerAdds = new()
    {
        Walk = 0x2100,
        Carrying = 0x2200,
        Work = 0x2380,
    };

    // The adds of the digger's handler (0x43fa87), made up: 0x1700 for a figure byte below 0x80 and 0x1780 from there on.
    static readonly FigureAdds DiggerAdds = new()
    {
        Walk = 0x1700,
        Carrying = 0x1700,
        Cutting = 0x1780,
    };

    // The waiting carriers' tables: the phase of the column c is 8 * c, the figure word of the index i is i (row 0), and the
    // road directions 0x09 (east and west) move the figure 3 right and 1 up.
    static (short[] Phases, short[] Figures, sbyte[] Offsets) Idle()
    {
        var offsets = new sbyte[128];
        offsets[2 * 0x09] = 3;
        offsets[2 * 0x09 + 1] = -1;

        return (
            [.. Enumerable.Range(0, 16).Select(c => (short)(8 * c))],
            [.. Enumerable.Range(0, 128).Select(i => (short)i)],
            offsets
        );
    }

    // A blank map whose node of the waiting carriers (4,3) has the roads given, and the lake mark where asked.
    static Map MapWithRoad(RoadSet roads, bool lakeMark = false)
    {
        var map = Blank();
        map.At(4, 3).Roads = roads;
        map.At(4, 3).LakeMark = lakeMark;

        return map;
    }

    static Map Blank() => new(MapSize.Offered[0]);

    // The terms of the settlers at the clock, and the picks the tables make for them.
    static List<SettlerDraw> Terms(IEnumerable<Settler> settlers, ushort clock = 0, Map? map = null) =>
        SettlerTerms.Of(Steps, map ?? Blank(), settlers, clock);

    static List<SettlerPick> Picks(
        SettlerFigureTables tables,
        IEnumerable<Settler> settlers,
        ushort clock = 0,
        Map? map = null
    ) => SettlerTerms.Picks(tables, Terms(settlers, clock, map));

    static int[] Entries(
        SettlerFigureTables tables,
        IEnumerable<Settler> settlers,
        ushort clock = 0,
        Map? map = null
    ) => SettlerTerms.Entries(tables, Terms(settlers, clock, map));

    // A job draws its figure through its handler (0x43f744 plus 8 for each job); a job the engine holds no handler for, such as a
    // settler without a job, draws nothing, even where it walks.
    [TestMethod]
    [DataRow(21)]
    public void ASettlerOfAJobWithoutAFigureHandlerIsNotDrawn(int job)
    {
        var walker = Walker(7, 0);
        var other = new Settler(Job.Of(job), 0, 4, 3, 0, walker.Activity)
        {
            Frame = walker.Frame,
            Timer = walker.Timer,
            Stamp = 0,
        };
        var tables = Tables();

        Picks(tables, [walker]).Should().NotBeEmpty(because: "a woodcutter in the same walk is drawn");
        Picks(tables, [other]).Should().BeEmpty();
    }

    [TestMethod]
    public void AWalkingSettlerIsDrawnAsItsFigureItsColourOverlayAndItsSecondFigure()
    {
        var picks = Picks(Tables(), [Walker(7, 0)]);

        // Figure byte 3 at the end of the step: entry 1850 + 100 + 3, the colour overlay 2500 + 100 + 3, the second 3150 + 50 + 1.
        picks.Select(p => p.Entry).ToArray().Should().Equal([1953, 2603, 3201]);
        picks[0].Colour.Should().Be(-1);
        picks[1].Colour.Should().Be(0x40, because: "the player's colour: 0x40 plus 4 for each player");
    }

    // 0x44fff3 turns the player bits 1 into 2 and 2 into 1 (the record's first word is byte 0 of the settler's item and 3, 0x43f537 and
    // 0x43f8ae) before the colour 0x40 plus 4 for each of them (0x406610). The values are the emulator's: settler-draws-players.txt records the colour
    // overlays 72 (0x48), 68 (0x44), and 76 (0x4c) for the players 1, 2, and 3 (SettlerPlayerColourTests compares them with this method).
    [TestMethod]
    [DataRow(0, 0x40)]
    [DataRow(1, 0x48)]
    [DataRow(2, 0x44)]
    [DataRow(3, 0x4c)]
    public void ThePlayersColourIsTheOverlayIndexOfItsExchangedPlayerBits(int player, int colour)
    {
        SettlerFigureTables.ColourOf(player).Should().Be(colour);
    }

    [TestMethod]
    public void TheSequenceAdvancesOneTripleForEachEightClockUnitsOfTimeLeft()
    {
        var tables = Tables();

        var entries = new[] { 0, 8, 16 }.Select(timer => Entries(tables, [Walker(7, timer)])[0]).ToArray();

        entries.Should().Equal([1953, 1954, 1955]);
    }

    [TestMethod]
    public void TheTimeLeftRunsDownWithTheClockBetweenTheSettlersTurns()
    {
        var drawn = Entries(Tables(), [Walker(7, 16)], 8)[0];

        drawn.Should().Be(1954, because: "16 units left at the settler's turn, 8 gone since: the second triple");
    }

    // Confirmed (the draw runs of the carried goods): the carrier that hands a good over (state 0xe) is drawn as one on its
    // road is, the good's row added to the figure byte (0x43f8ae serves both states).
    [TestMethod]
    public void ACarrierHandingAGoodOverIsDrawnWithTheGoodInItsHands()
    {
        var entries = Entries(Tables(), [Carrier(mode: 7, state: 0xe)]);

        entries.Should().Equal([2353, 3003]);
    }

    // A storage's keeper draws in the carrier's figures (the handler 0x43f8a4 of job 4 goes on in the carrier's): with the row of his good on
    // the step out of the door that lays it down next, and with none on the way back.
    [TestMethod]
    public void AStoragesKeeperIsDrawnWithTheGoodHeCarriesOut()
    {
        static Settler Keeper(Activity activity) => new(new CastleSettler(), 0, 4, 3, 0, activity) { Frame = 7 };
        var tables = Tables();
        var log = Carrier(mode: 7, state: 3).Activity is WalksRoad { Load.Good: var good } ? good : Good.None;

        var carries = Entries(
            tables,
            [
                Keeper(
                    new WaitsOutStep
                    {
                        Then = new PutsDownGood { Good = log, Destination = 2 },
                    }
                ),
            ]
        );
        var back = Entries(tables, [Keeper(new WaitsOutStep { Then = new EntersBuilding() })]);

        carries.Should().Equal([2353, 3003]);
        back[0].Should().Be(1953);
    }

    [TestMethod]
    public void TheFisherIsDrawnInTheRowsOfHisHandler()
    {
        var tables = Tables();

        var walk = Entries(tables, [Hut(7)]);
        var back = Entries(tables, [Hut(7, WayBack(true))]);
        var high = Entries(tables, [Hut(8, Cast(false))]);
        var highFacing = Entries(tables, [Hut(8, Cast(true))]);

        // Figure byte 3 in the row 0x11 (base 600), in the row 0x12 (700) on the way back; byte 0x81 makes the word 0x1301 in the
        // row 0x13 (800), or 0x1401 in the row 0x14 (900), with the offset 1.
        walk.Should().Equal([2453, 3103]);
        back.Should().Equal([2553, 3203]);
        high.Should().Equal([2651, 3301]);
        highFacing.Should().Equal([2751, 3401]);
    }

    [TestMethod]
    public void ACarrierOnItsRoadIsDrawnAsAWalkingSettlerIs()
    {
        Entries(Tables(), [Walker(7, 16, state: 3)], 8)[0].Should().Be(1954);
    }

    // A carrier that waits off its node (states 0x42 to 0x45) leaves a mark on the node (0x43bc52), and the tile pass draws it
    // there (0x44d77e): the figure word of the phase of its node plus the clock, moved by the offsets of the node's road
    // directions.
    [TestMethod]
    [DataRow(0x42)]
    [DataRow(0x43)]
    [DataRow(0x44)]
    [DataRow(0x45)]
    public void AWaitingCarrierIsDrawnByTheTilePassOnItsNode(int state)
    {
        var map = MapWithRoad(RoadSet.Of(0).With(3));

        // The phase of the column 4 is 32; with the clock 40 the index is (32 + 40) >> 3 = 9, the figure word 9.
        var picks = Picks(Tables(), [Carrier(mode: 7, state: state)], 40, map);

        picks.Should().HaveCount(2, because: "the figure and its overlay: the carrier's row 0 has no second figure");
        picks[0].Entry.Should().Be(1850 + 100 + 9);
        picks[1].Entry.Should().Be(2500 + 100 + 9);
        (((int, int))((picks[0].Dx, picks[0].Dy)))
            .Should()
            .Be((3, -1), because: "the offsets of the node's road directions");
    }

    // The phase is the node's column's (stand-in for the address of the node's record): the column 13 has the phase 104, and
    // with the clock 40 the index is (104 + 40) >> 3 = 18.
    [TestMethod]
    public void AWaitingCarriersPhaseIsItsColumns()
    {
        var map = Blank();
        map.At(13, 3).Roads = RoadSet.Of(0).With(3);
        var carrier = Carrier(mode: 7, state: 0x42);
        carrier.X = 13;

        Entries(Tables(), [carrier], 40, map)[0].Should().Be(1850 + 100 + 18);
    }

    // A node with the lake mark draws the fixed figure word 0x203 with no offsets (0x44d77e).
    [TestMethod]
    public void AWaitingCarrierOnANodeWithBitSixDrawsTheFixedFigure()
    {
        var map = MapWithRoad(RoadSet.Of(0).With(3), lakeMark: true);

        var pick = Picks(Tables(), [Carrier(mode: 7, state: 0x42)], 40, map)[0];

        pick.Entry.Should().Be(1850 + 400 + 3);
        (((int, int))((pick.Dx, pick.Dy))).Should().Be((0, 0));
    }

    // 0x43fb6b: the figure byte plus 0x0b00; plus 0x1000 where byte 13 is 0x80, byte 14 is 1, and the state is 0x10 (the way
    // back with the log); plus 0x0e80 for a figure byte from 0x80 (the felling).
    [TestMethod]
    public void AWoodcutterOnTheWayBackWithTheLogIsDrawnInTheRowOfTheLog()
    {
        var home = Walker(7, 0);
        home.Activity = WayBack(true);

        // Figure byte 3 in the row 0x10: 1850 + 200 + 3, the overlay 2500 + 200 + 3, no second figure.
        Entries(Tables(), [home]).Should().Equal([2053, 2703]);
    }

    [TestMethod]
    public void AWoodcutterWhoseTreeIsGoneWalksBackInTheRowOfTheWalk()
    {
        var home = Walker(7, 0);
        home.Activity = WayBack(false);

        Entries(Tables(), [home]).Should().Equal([1953, 2603, 3201]);
    }

    [TestMethod]
    public void AWoodcutterWithTheLogOutsideTheFreeWalkIsDrawnInTheRowOfTheWalk()
    {
        var home = Walker(7, 0, state: 4);

        Entries(Tables(), [home]).Should().Equal([1953, 2603, 3201]);
    }

    [TestMethod]
    public void ABuilderWalkingAndAtWorkIsDrawnInTheRowsOfHisHandler()
    {
        var tables = Tables();
        Settler Builder(int frame, Activity activity) =>
            new(new Builder(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [Builder(7, ActivityOf(2))]);
        var work = Entries(
            tables,
            [
                Builder(
                    8,
                    new Builds
                    {
                        Site = 1,
                        Blowing = true,
                        Materials = 0,
                        SecondFigure = false,
                        Blows = 8,
                    }
                ),
            ]
        );

        // Figure byte 3 in the row 0x15 (base 1000, the walk's constant 0x1500), figure byte 0x81 at work: the word 0x1580 + 0x81 = 0x1601,
        // the row 0x16 (base 1100) and the offset 1; no second figure.
        walk.Should().Equal([2853, 3503]);
        work.Should().Equal([2951, 3601]);
    }

    [TestMethod]
    public void ADiggerWalkingAndAtWorkIsDrawnInTheRowsOfHisHandler()
    {
        var tables = Tables();
        Settler Digger(int frame, Activity activity) =>
            new(new Digger(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [Digger(7, ActivityOf(2))]);
        var work = Entries(
            tables,
            [
                Digger(
                    8,
                    new Digs
                    {
                        Pass = 15,
                        Target = 10,
                        Node = 6,
                        Phase = 1,
                    }
                ),
            ]
        );

        // Figure byte 3 in the row 0x17 (base 1200, the constant 0x1700), figure byte 0x81 in the work state: the word 0x1780 + 0x81 =
        // 0x1801, the row 0x18 (base 1300) and the offset 1; no second figure.
        walk.Should().Equal([3053, 3703]);
        work.Should().Equal([3151, 3801]);
    }

    [TestMethod]
    public void ASawmillerWalkingSawingAndCarryingAPlankOutIsDrawnInTheRowsOfHisHandlerAndNotWhereHeWaitsForALog()
    {
        var tables = Tables();
        Settler Sawmiller(int frame, Activity activity) =>
            new(new Sawmiller(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [Sawmiller(7, ActivityOf(2))]);
        var saws = Entries(tables, [Sawmiller(8, new Saws { Sawing = true })]);
        var carries = Entries(
            tables,
            [Sawmiller(7, new WaitsOutStep { Then = new PutsDownGood { Good = Good.Plank } })]
        );

        // Figure byte 3 in the row 0x19 (base 1400) for the walk and in the row 0x1a (base 1500) for the step with the plank, figure byte
        // 0x81 in the work state: the word 0x1b80 + 0x81 = 0x1c01, the row 0x1c (base 1600) and the offset 1; waiting inside draws nothing
        // (checked on the terms in src/MapView.Tests).
        walk.Should().Equal([3253, 3903]);
        carries.Should().Equal([3353, 4003]);
        saws.Should().Equal([3451, 4101]);
    }

    [TestMethod]
    public void AMillerWalkingGrindingAndCarryingFlourOutIsDrawnInTheRowsOfHisHandlerAndNotWhereHeWaitsOrPauses()
    {
        var tables = Tables();
        Settler Miller(int frame, Activity activity) =>
            new(new Miller(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [Miller(7, ActivityOf(2))]);
        var grinds = Entries(tables, [Miller(8, new Grinds { Phase = 1 })]);
        var carries = Entries(tables, [Miller(7, new WaitsOutStep { Then = new PutsDownGood { Good = Good.Flour } })]);

        // Figure byte 3 in the row 0x1d (base 1700) for the walk and in the row 0x1e (base 1800) for the step with the flour, figure byte
        // 0x81 in the work state: the word 0x1f80 + 0x81 = 0x2001, the row 0x20 (base 2000) and the offset 1. Waiting for grain, or
        // pausing with the node free, he is not drawn (checked on the terms in src/MapView.Tests).
        walk.Should().Equal([3553, 4203]);
        carries.Should().Equal([3653, 4303]);
        grinds.Should().Equal([3851, 4501]);
        Entries(tables, [Miller(8, new Grinds { Phase = 3 })])[0].Should().Be(3851);
    }

    [TestMethod]
    public void ASmelterWorkerWalkingAndWorkingIsDrawnInTheRowsOfHisHandler()
    {
        var tables = Tables();
        Settler Worker(int frame, Activity activity) =>
            new(new SmelterWorker(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [Worker(7, ActivityOf(2))]);
        var works = Entries(tables, [Worker(8, new Smelts { Phase = 1, Remaining = 3 })]);

        // Figure byte 3 in the row 0x25 (base 2500) for the walk; figure byte 0x81 in the work state: the word 0x2680 + 0x81 = 0x2701, the
        // row 0x27 (base 2700) and the offset 1. Waiting for coal and ore, or in the last stretch with the node free, he is not drawn
        // (checked on the terms in src/MapView.Tests).
        walk[0].Should().Be(4353);
        works[0].Should().Be(4551);
    }

    [TestMethod]
    public void AToolmakerWalkingAndWorkingIsDrawnInTheRowsOfHisHandler()
    {
        var tables = Tables();
        Settler Worker(int frame, Activity activity) =>
            new(new Toolmaker(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [Worker(7, ActivityOf(2))]);
        var works = Entries(tables, [Worker(8, new MakesTools { Stroke = 1 })]);

        // Figure byte 3 in the row 0x34 (base 5400) for the walk: 5400 + 3 + 1850; figure byte 0x81 in the work state: the word
        // 0x3580 + 0x81 = 0x3601, the row 0x36 (base 5600) and the offset 1. Waiting for the goods he is not drawn (checked on the terms in
        // src/MapView.Tests).
        walk[0].Should().Be(7253);
        works[0].Should().Be(7451);
    }

    [TestMethod]
    public void AWeaponsmithWalkingAndWorkingIsDrawnInTheRowsOfHisHandler()
    {
        var tables = Tables();
        Settler Worker(int frame, Activity activity) =>
            new(new Weaponsmith(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [Worker(7, ActivityOf(2))]);
        var works = Entries(tables, [Worker(8, new MakesWeapons { Stroke = 3 })]);

        // Figure byte 3 in the row 0x30 (base 4800) for the walk: 4800 + 3 + 1850, the offset the first table adds in the smelter worker's
        // entries too. The made-up sequences give the frame 8 the figure byte 0x81: the word
        // 0x3180 + 0x81 = 0x3201, the row 0x32 (base 5000) and the offset 1.
        walk.Should().NotBeEmpty(because: "the walk is drawn");
        works.Should().NotBeEmpty(because: "the work is drawn");
        walk[0].Should().Be(6653);
        works[0].Should().Be(6851);
    }

    [TestMethod]
    public void AMinerWalkingDiggingAndCarryingEachGoodOutIsDrawnInTheRowOfThatAdd()
    {
        var tables = Tables();
        Settler Miner(int frame, Activity activity) =>
            new(new Miner(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };
        int Carrying(Good good) =>
            Entries(tables, [Miner(7, new WaitsOutStep { Then = new PutsDownGood { Good = good } })])[0];

        var walk = Entries(tables, [Miner(7, ActivityOf(2))])[0];
        var works = Entries(tables, [Miner(8, new Mines { Phase = 2, Held = true })])[0];
        var holds = Entries(
            tables,
            [
                Miner(
                    7,
                    new Mines
                    {
                        Phase = 9,
                        Held = true,
                        Dug = Good.Coal,
                    }
                ),
            ]
        )[0];

        // Figure byte 3 in the row of each add (the base 100 times the row number, the offset 3 and the 1850 the entries add): the walk 0x28, a stone
        // 0x29, an iron ore 0x2a, a coal 0x2b, a gold ore 0x2c. Figure byte 0x81 in the work state: the word 0x2d80 + 0x81 = 0x2e01, the row
        // 0x2e (base 3400) and the offset 1. A miner who holds a coal at the pit head is drawn with it too.
        walk.Should().Be(5853);
        works.Should().Be(5251);
        Carrying(Good.Stone).Should().Be(5953);
        Carrying(Good.IronOre).Should().Be(6053);
        Carrying(Good.Coal).Should().Be(6153);
        Carrying(Good.GoldOre).Should().Be(6253);
        holds.Should().Be(6153);
    }

    [TestMethod]
    public void ABakerWalkingBakingAndCarryingBreadOutIsDrawnInTheRowsOfHisHandlerAndNotWhereHeWaitsOrPauses()
    {
        var tables = Tables();
        Settler Baker(int frame, Activity activity) =>
            new(new Baker(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [Baker(7, ActivityOf(2))]);
        var bakes = Entries(tables, [Baker(8, new Bakes { Phase = 1 })]);
        var carries = Entries(tables, [Baker(7, new WaitsOutStep { Then = new PutsDownGood { Good = Good.Bread } })]);

        // Figure byte 3 in the row 0x21 (base 2100) for the walk and in the row 0x22 (base 2200) for the step with the bread, figure byte
        // 0x81 in the work state: the word 0x2380 + 0x81 = 0x2401, the row 0x24 (base 2400) and the offset 1. Waiting for flour, or
        // pausing with the node free, he is not drawn (checked on the terms in src/MapView.Tests).
        walk.Should().Equal([3953, 4603]);
        carries.Should().Equal([4053, 4703]);
        bakes.Should().Equal([4251, 4901]);
    }

    [TestMethod]
    public void AButcherWalkingWorkingAndCarryingMeatOutIsDrawnInTheRowsOfHisHandlerAndNotWhereHeWaitsForAPig()
    {
        var tables = Tables();
        Settler Butcher(int frame, Activity activity) =>
            new(new Butcher(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [Butcher(7, ActivityOf(2))]);
        var works = Entries(tables, [Butcher(8, new Butchers { Working = true })]);
        var carries = Entries(tables, [Butcher(7, new WaitsOutStep { Then = new PutsDownGood { Good = Good.Meat } })]);

        // The same figure bytes as the miller's, in the butcher's rows: byte 3 in the row 0x21 (base 2100) for the walk and in the row 0x22
        // (base 2200) for the step with the meat, byte 0x81 in the work state: the word 0x2380 + 0x81 = 0x2401, the row 0x24 (base 2400).
        walk.Should().Equal([3953, 4603]);
        carries.Should().Equal([4053, 4703]);
        works.Should().Equal([4251, 4901]);
    }

    [TestMethod]
    public void APigFarmerWalkingWorkingAndCarryingAPigOutIsDrawnInTheRowsOfHisHandlerAndNotWhereHeWaitsOrPauses()
    {
        var tables = Tables();
        Settler PigFarmer(int frame, Activity activity) =>
            new(new PigFarmer(), 0, 4, 3, 0, activity) { Frame = frame, Timer = 0 };

        var walk = Entries(tables, [PigFarmer(7, ActivityOf(2))]);
        var works = Entries(tables, [PigFarmer(8, new TendsPigs { Phase = 1 })]);
        var carries = Entries(tables, [PigFarmer(7, new WaitsOutStep { Then = new PutsDownGood { Good = Good.Pig } })]);

        // Figure byte 3 in the row 0x21 (base 2100) for the walk and in the row 0x22 (base 2200) for the step with the pig, figure byte
        // 0x81 in the work state: the word 0x2380 + 0x81 = 0x2401, the row 0x24 (base 2400) and the offset 1. He is drawn in each
        // stretch that works (1, 3, and 5); the stretches that wait or pause are checked on the terms in src/MapView.Tests.
        walk.Should().Equal([3953, 4603]);
        carries.Should().Equal([4053, 4703]);
        works.Should().Equal([4251, 4901]);
        Entries(tables, [PigFarmer(8, new TendsPigs { Phase = 3 })])[0].Should().Be(4251);
        Entries(tables, [PigFarmer(8, new TendsPigs { Phase = 5 })])[0].Should().Be(4251);
    }

    [TestMethod]
    public void AWoodcutterWhoseSequenceHoldsAFigureByteFrom0x80IsDrawnInTheFellingRow()
    {
        var entries = Entries(Tables(), [Walker(8, 0, state: 0x11)]);

        // Figure byte 0x81: the word 0x0e80 + 0x81 = 0x0f01, so the row 0x0f and the offsets of the byte 1:
        // 1850 + 300 + 1, the overlay 2500 + 300 + 1, no second figure.
        entries.Should().Equal([2151, 2801]);
    }

    [TestMethod]
    public void ASettlerOfAnotherJobDrawsNothing()
    {
        var jobless = new Settler(new Jobless(), 0, 4, 3, 0, ActivityOf(2)) { Frame = 7 };

        Picks(Tables(), [jobless]).Should().BeEmpty();
    }

    [TestMethod]
    public void AFrameWithNoSequenceDrawsNothing()
    {
        // A term of a frame the sequences hold nothing for: the tables pick none, whatever the part.
        var tables = Tables();
        var terms = new[] { SettlerPart.Figure, SettlerPart.Overlay, SettlerPart.SecondFigure }.Select(
            part => new SettlerDraw
            {
                Row = 0,
                X = 0,
                Y = 0,
                Part = part,
                Job = new Woodcutter(),
                Activity = ActivityOf(2),
                Heading = new Heading { Value = 0 },
                Frame = 9,
                Step = 0,
                Player = 0,
                Carried = Good.None,
            }
        );

        SettlerTerms.Picks(tables, terms).Should().BeEmpty();
    }

    // The carried good's figure word is the walking figure byte plus the table's word for the good (0x43f8ae to 0x43f92a):
    // the table starts at 0x43f4b7 and its word holds the row in the high byte. **Inferred:** that the carrier's job (0)
    // with a good in byte 11 in state 3 is the only one drawn so.
    [TestMethod]
    public void ACarrierCarryingALogIsDrawnWithTheFigureByteOfTheLogAdded()
    {
        var entries = Entries(Tables(), [Carrier(mode: 7)]);

        // The word 0x0a00 adds the row 10 to the figure byte 3: entry 1850 + 500 + 3, and the colour overlay 2500 + 500 + 3;
        // the row has no second figure here.
        entries.Should().Equal([2353, 3003]);
    }

    [TestMethod]
    public void ACarrierWithNoGoodIsDrawnAsBefore()
    {
        Entries(Tables(), [Carrier(mode: 0)]).Should().Equal([1953, 2603]);
    }

    // The original draws the overlay of the figure 1850 + i from 2500 + i (0x406610), not from the figure's entry plus 2500.
    [TestMethod]
    public void TheColourOverlayOfTheFigureOneEightFiftyPlusIIsTwentyFiveHundredPlusI()
    {
        var bases = new short[256];
        bases[2 * 0x0b] = 40;
        bases[2 * 0x0b + 1] = -1;
        var offsets = new short[512];
        offsets[2 * 3] = 7;

        var tables = TablesOf(bases, offsets, Sequences(), null, Adds);
        var picks = Picks(tables, [Walker(7, 0)]);

        picks.Select(p => (p.Entry, p.Colour)).ToArray().Should().Equal([(1897, -1), (2547, 0x40)]);
    }

    // The second figure moves by the header bytes 0 and 1 of the figure 1850 + i, read as signed bytes (0x4066d2, 0x4066e4);
    // the figure and the overlay stay where they are. The pick names the figure whose header shifts the second figure.
    [TestMethod]
    public void TheSecondFigureIsShiftedByTheFiguresHeaderBytesAndANegativeByteMovesItBack()
    {
        var picks = Picks(Tables(), [Walker(7, 0)]);
        var shifts = new Dictionary<int, (int X, int Y)> { [1953] = (3, -2) };

        picks[2].ShiftedBy.Should().Be(1953, because: "the figure's entry");
        SettlerFigureShift.Of(picks[0], shifts).Should().Be((0, 0));
        SettlerFigureShift.Of(picks[1], shifts).Should().Be((0, 0));
        SettlerFigureShift.Of(picks[2], shifts).Should().Be((3, -2));
    }

    [TestMethod]
    public void AFigureWithNoHeaderLeavesTheSecondFigureUnshifted()
    {
        var picks = Picks(Tables(), [Walker(7, 0)]);

        SettlerFigureShift.Of(picks[2], new Dictionary<int, (int X, int Y)>()).Should().Be((0, 0));
        SettlerFigureShift.Of(picks[2], null).Should().Be((0, 0));
    }

    [TestMethod]
    public void AShiftsMapThatLacksTheFiguresEntryLeavesTheSecondFigureUnshifted()
    {
        var picks = Picks(Tables(), [Walker(7, 0)]);

        SettlerFigureShift.Of(picks[2], new Dictionary<int, (int X, int Y)> { [1954] = (3, -2) }).Should().Be((0, 0));
        SettlerFigureShift.Of(picks[2], new Dictionary<int, (int X, int Y)> { [1953] = (3, -2) }).Should().Be((3, -2));
    }

    // 0x406610 draws the figure, then the overlay over it, then the second figure over both; the row order of the settlers
    // keeps that order within each settler.
    [TestMethod]
    public void EachSettlerDrawsItsFigureThenItsOverlayThenItsSecondFigureWithSeveralSettlersOnARow()
    {
        var settlers = Enumerable.Range(0, 40).Select(_ => Walker(7, 0)).ToArray();

        var entries = Entries(Tables(), settlers);

        entries.Should().Equal([.. Enumerable.Range(0, 40).SelectMany(_ => new[] { 1953, 2603, 3201 })]);
    }

    [TestMethod]
    public void AJobWithNoSecondFigureDrawsItsFigureAndOverlay()
    {
        var picks = Picks(Tables(), [Carrier(mode: 0)]);

        picks.Select(p => p.Entry).ToArray().Should().Equal([1953, 2603]);
        picks.All(p => p.ShiftedBy == -1).Should().BeTrue();
    }

    [TestMethod]
    public void AFigureByteOutsideTheTablesDrawsNothing()
    {
        var bases = new short[256];
        bases[2 * 0x0b + 1] = -1;

        var tables = TablesOf(bases, new short[4], Sequences(), null, Adds);

        Picks(tables, [Walker(7, 0)]).Should().BeEmpty();
    }

    // A term with no image in the tables draws nothing, and the pick does not throw.
    [TestMethod]
    public void ATermTheTablesHaveNoPickForDrawsNothingAndDoesNotThrow()
    {
        var tables = TablesOf(new short[256], new short[4], Sequences(), null, Adds);
        var term = Terms([Walker(7, 0)])[0];

        tables.Pick(term).Should().BeNull();
    }

    // The jobs the content set must draw (SettlerCases.JobsWithAFigureHandler, which the open settlers source's checks in
    // src/Launch.Tests read) are exactly the jobs the tables hold a figure handler for.
    [TestMethod]
    public void TheJobsTheTablesHoldAFigureHandlerForAreTheJobsTheContentSetIsCheckedAgainst()
    {
        var tables = TablesOf([], [], []);

        var handled = Enumerable.Range(0, 32).Select(Job.Of).Where(tables.HasHandler).ToArray();

        handled.Should().BeEquivalentTo(JobsWithAFigureHandler.ToArray());
    }
}
