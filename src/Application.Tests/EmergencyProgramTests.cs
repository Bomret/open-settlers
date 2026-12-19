using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Testing;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// emergency-program.txt holds the output of the emulator verbs warn and makesettlers (tools/GhidraDump/emulate.py, ADR 0008): the player check
// 0x42abac run on four player blocks and the settler pass's countdowns 0x428a75 run on four blocks. A block is written
// BYTE2/FLAGS/OWED/SLOTS/TIMER/STOCK/SET/COUNT, every word in hexadecimal (the header of the recording). The engine's check and countdowns
// must leave each block as the recording does. The posted messages are not ported.
[TestClass]
public sealed class EmergencyProgramTests
{
    const string Recording = "emergency-program.txt";

    public static IEnumerable<object[]> WarnCases => Names("warn-");

    public static IEnumerable<object[]> SettlerCases => Names("settlers-");

    static IEnumerable<object[]> Names(string prefix) =>
        EmulatorFixture
            .Load(Recording)
            .Where(scenario => scenario.Name.StartsWith(prefix, StringComparison.Ordinal))
            .Select(scenario => new object[] { scenario.Name });

    static int Hex(string word) => int.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    static EmulatorFixture.Scenario Scenario(string name) =>
        EmulatorFixture.Load(Recording).Single(scenario => scenario.Name == name);

    // The blocks as the recording writes them: byte 2 0x40 a person in the game, 0xc0 a computer player in the game, anything else (0x00, 0x04)
    // a player outside it. Player 0 is a person in every game of the tests, so a block of player 0 with byte 2 0 is not set up.
    // A recorded block i is engine player i + shift, since the engine's player 0 is always a person.
    static (PlayerBlocks Players, string[][] Specs) Blocks(string blocks, int shift = 0)
    {
        var specs = blocks.Split(';').Select(block => block.Split('/')).ToArray();
        var setups = new List<PlayerSetup>();
        if (shift != 0)
        {
            setups.Add(new PlayerSetup { Player = 0 });
        }

        for (var index = 0; index < specs.Length; index++)
        {
            var player = (index + shift) % Territory.Players;
            if (player == 0 && shift != 0)
            {
                continue;
            }

            var byte2 = Hex(specs[index][0]);
            if (byte2 == 0xc0)
            {
                setups.Add(
                    new PlayerSetup
                    {
                        Player = player,
                        Computer = new ComputerPlayer
                        {
                            Character = new Character { Value = 1 },
                            Intelligence = new Intelligence { Value = 0 },
                        },
                    }
                );
            }
            else if ((byte2 & 0x40) != 0)
            {
                setups.Add(new PlayerSetup { Player = player });
            }
        }

        var players = new PlayerBlocks(
            new Dictionary<MilitarySetting, int>(),
            new GameStart { Players = setups },
            characters: new CharacterTable([.. Enumerable.Range(0, 11).Select(_ => new ushort[CharacterTable.Words])])
        );

        return (players, specs);
    }

    static int[] Pair(string text) => [.. text.Split(',').Select(Hex)];

    static string Format(EmergencyState state, StorageItem castle) =>
        string.Join(
            "/",
            $"{(state.Over ? 1 : 0) | (state.PlankShortage ? 2 : 0) | (state.StoneShortage ? 4 : 0) | (state.WoodcutterReady ? 8 : 0) | (state.SawmillReady ? 0x10 : 0) | (state.StonecutterReady ? 0x20 : 0) | (state.Restricted ? 0x40 : 0):x}",
            $"{state.OwedPlanks:x2},{state.OwedStones:x2}",
            $"{state.FirstWoodcutter:x},{state.FirstSawmill:x},{state.FirstStonecutter:x}",
            $"{state.Timer:x}",
            $"{castle.Planks:x},{castle.Stones:x}"
        );

    // A building item of the recording: the node and the byte 4 (bit 7 under construction, the type bits), the fill bytes 8 and 9, and the
    // needs 16 and 17. The first sites the program names are slots, so the table is filled to the slot.
    static Building Item(string hex)
    {
        var bytes = Convert.FromHexString(hex);

        return new Building(BuildingType.Woodcutter, 1, 1, 1, constructing: (bytes[4] & 0x80) != 0)
        {
            FillLow = bytes[8],
            FillHigh = bytes[9],
            Site = new BuildingSite
            {
                Planks = bytes[16],
                Stones = bytes[17],
                TargetHeight = 1,
            },
        };
    }

    [TestMethod]
    [DynamicData(nameof(WarnCases))]
    public void ThePlayerCheckLeavesEachBlockAsTheOriginalDoes(string name)
    {
        var scenario = Scenario(name);
        var settings = scenario.Command.Split('#');
        var arguments = settings[0].Split(':');
        var (players, specs) = Blocks(arguments[1]);
        var storages = new StorageTable(TestCatalog.Default);
        var buildings = new BuildingTable();
        for (var player = 0; player < specs.Length; player++)
        {
            var spec = specs[player];
            var state = players.Emergency(player);
            var flags = Hex(spec[1]);
            state.Over = (flags & 1) != 0;
            state.PlankShortage = (flags & 2) != 0;
            state.StoneShortage = (flags & 4) != 0;
            state.WoodcutterReady = (flags & 8) != 0;
            state.SawmillReady = (flags & 0x10) != 0;
            state.StonecutterReady = (flags & 0x20) != 0;
            state.Restricted = (flags & 0x40) != 0;
            (state.OwedPlanks, state.OwedStones) = (Pair(spec[2])[0], Pair(spec[2])[1]);
            (state.FirstWoodcutter, state.FirstSawmill, state.FirstStonecutter) = (
                Pair(spec[3])[0],
                Pair(spec[3])[1],
                Pair(spec[3])[2]
            );
            state.Timer = Hex(spec[4]);
            var castle = storages.Allocate(player);
            castle.Place(new Dictionary<Good, int>());
            castle.Add(Good.Plank, Pair(spec[5])[0]);
            castle.Add(Good.Stone, Pair(spec[5])[1]);
        }

        // The scenario setting stores: a storehouse of the player with a stock of planks (entry 7) and stones (entry 9). The check reads the item of the
        // player's castle (the player block's word +0x108), so what a storehouse holds counts for nothing.
        foreach (
            var entry in settings
                .Skip(1)
                .Select(setting => setting["stores=".Length..])
                .SelectMany(text => text.Split(';'))
        )
        {
            var fields = (entry + "///").Split('/');
            var storehouse = storages.Allocate(int.Parse(fields[0].Split(',')[2], CultureInfo.InvariantCulture));
            foreach (
                var stock in fields[1].Split('+', StringSplitOptions.RemoveEmptyEntries).Select(pair => pair.Split('='))
            )
            {
                storehouse.Add(
                    stock[0] == "7" ? Good.Plank : Good.Stone,
                    int.Parse(stock[1], CultureInfo.InvariantCulture)
                );
            }
        }

        if (arguments[2] != "-")
        {
            foreach (var item in arguments[2].Split(';'))
            {
                var parts = item.Split('=');
                while (buildings.Count < Hex(parts[0]))
                {
                    buildings.Add(new Building(BuildingType.Farm, 1, 1, 1));
                }

                buildings.Add(Item(parts[1]));
            }
        }

        new EmergencyCheck(players, storages, buildings).Run();

        var expected = scenario.Lines[0]["blocks"].Split(';').Select(block => block.Split('/')).ToArray();
        for (var player = 0; player < specs.Length; player++)
        {
            var wanted = string.Join(
                "/",
                expected[player][1],
                expected[player][2],
                expected[player][3],
                expected[player][4],
                expected[player][5]
            );
            Normal(Format(players.Emergency(player), storages.Of(player)))
                .Should()
                .Be(Normal(wanted), $"player {player}");
        }
    }

    // The word +0x108 keeps naming the slot of a castle that fell, and the free of the slot clears only its bit (0x42abed reads the item on): the check
    // sees the planks and stones the castle held, and sees a storehouse's once that item takes the slot.
    [TestMethod]
    public void TheCheckOfAFallenCastleReadsTheItemItLeftInItsSlotUntilAnotherTakesTheSlot()
    {
        var (players, _) = Blocks("40");
        var storages = new StorageTable(TestCatalog.Default);
        var castle = storages.Allocate(0);
        castle.Add(Good.Plank, 5);
        castle.Add(Good.Stone, 5);
        var storehouse = storages.Allocate(0);
        BuildingTable buildings = [];
        players.Emergency(0).Over = false;
        players.FreedCastleItem[0] = castle;
        storages.Free(castle.Slot);

        new EmergencyCheck(players, storages, buildings).Run();

        players.Emergency(0).PlankShortage.Should().BeFalse("the freed castle's item still holds the planks");

        var taken = storages.Allocate(0);
        taken.Slot.Should().Be(castle.Slot, "the allocator gives the freed slot out first");
        new EmergencyCheck(players, storages, buildings).Run();

        players.Emergency(0).PlankShortage.Should().BeTrue("the item that took the slot holds none");
        storehouse.Slot.Should().NotBe(castle.Slot);
    }

    // The recording writes each byte with two digits and each count without padding: both sides compare as numbers.
    static string Normal(string text) =>
        string.Join(
            "/",
            text.Split('/')
                .Select(part =>
                    string.Join(",", part.Split(',').Select(word => Hex(word).ToString(CultureInfo.InvariantCulture)))
                )
        );

    [TestMethod]
    [DynamicData(nameof(SettlerCases))]
    public void TheSettlerPassCountsDownAsTheOriginalDoes(string name)
    {
        var scenario = Scenario(name);
        var (players, specs) = Blocks(scenario.Command.Split(':')[1], shift: 1);
        for (var index = 0; index < specs.Length; index++)
        {
            var byte2 = Hex(specs[index][0]);
            var counts = Pair(specs[index][7]);
            var countdowns = players.Countdowns((index + 1) % Territory.Players);
            (countdowns.First, countdowns.Second, countdowns.Surge) = (counts[0], counts[1], counts[2]);
            countdowns.SurgeRuns = (byte2 & 4) != 0;
            countdowns.SurgeEarly = (byte2 & 0x10) != 0;
            countdowns.SurgeLate = (byte2 & 0x20) != 0;
        }

        players.StepCountdowns();

        var expected = scenario.Lines[0]["blocks"].Split(';').Select(block => block.Split('/')).ToArray();
        for (var player = 0; player < specs.Length; player++)
        {
            var countdowns = players.Countdowns((player + 1) % Territory.Players);
            var inGame = (Hex(specs[player][0]) & 0x40) != 0;
            var surge =
                (countdowns.SurgeRuns ? 4 : 0) | (countdowns.SurgeEarly ? 0x10 : 0) | (countdowns.SurgeLate ? 0x20 : 0);
            var wantedByte2 = Hex(expected[player][0]);
            if (inGame)
            {
                (wantedByte2 & 0x34).Should().Be(surge, $"player {player}");
            }

            string.Join(",", countdowns.First, countdowns.Second, countdowns.Surge)
                .Should()
                .Be(
                    string.Join(
                        ",",
                        Pair(expected[player][7]).Select(word => word.ToString(CultureInfo.InvariantCulture))
                    ),
                    $"player {player}"
                );
        }
    }
}
