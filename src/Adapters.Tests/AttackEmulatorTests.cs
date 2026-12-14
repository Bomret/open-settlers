using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The lines of attack-launches.txt are the output of the emulator verb attack (tools/GhidraDump/emulate.py, ADR 0008): a game with the castle of
// player 0, the second party's building as the target, player 0's own military buildings with chosen knight levels, the click on the target
// (the window's words), the window's count changed, and the Attack button (the launch). The engine builds the same world from the same map and
// must offer the same count, send the same knights (the ones the recording names by their place in the building's list), give them the same
// 16 bytes, and keep the same knights inside (docs/rules/military-attack.md). The numbers are the program's own, with the real catalog of the
// install (INV-0001); a stand-in table plays no part here.
[TestClass]
[TestCategory(Needs.Install)]
public sealed class AttackEmulatorTests
{
    const string Recording = "attack-launches.txt";

    static readonly Dictionary<int, BuildingType> Types = new()
    {
        [11] = BuildingType.GuardHut,
        [21] = BuildingType.Watchtower,
        [22] = BuildingType.LargeCastle,
    };

    public static IEnumerable<object[]> Scenarios => Load().Select(scenario => new object[] { scenario.Name });

    public static IEnumerable<object[]> WalkScenarios =>
        Load()
            .Where(scenario => scenario.Name.StartsWith("walk-", StringComparison.Ordinal))
            .Select(scenario => new object[] { scenario.Name });

    static List<EmulatorFixture.Scenario> Load() => EmulatorFixture.Load(Recording);

    // One own building of the recording: the engine's slots of its knights from the head of its list, and the emulator's.
    sealed record Own
    {
        public required Building Building { get; init; }

        public required List<int> EngineSlots { get; init; }

        public required List<int> EmulatorSlots { get; init; }
    }

    sealed record World
    {
        public required Game Game { get; init; }

        public required List<Own> Own { get; init; }

        public required EmulatorFixture.Scenario Scenario { get; init; }
    }

    // attack:N:SEED:L:cx,cy:ENEMY:OWN:CLICK:COUNT:PASSES[:SETS], as the verb takes it.
    static World Build(string name)
    {
        var scenario = Load().Single(candidate => candidate.Name == name);
        var command = scenario.Command.Split(':');
        MapSize.TryFromValue(int.Parse(command[1], CultureInfo.InvariantCulture), out var size, out _);
        var seed = command[2].Split(',').Select(word => Convert.ToUInt16(word, 16)).ToArray();
        var tables = TestProgram.Tables();
        var map = MapGenerator.Generate(
            tables,
            new MapSeed
            {
                W0 = seed[0],
                W1 = seed[1],
                W2 = seed[2],
            },
            size!
        );
        var game = GameFactory.Create(
            tables,
            map,
            int.Parse(command[3], CultureInfo.InvariantCulture),
            setup: Setups.ReplayWithSecondParty()
        );
        var castle = command[4].Split(',').Select(int.Parse).ToArray();
        // The engine judges the site of each building, where the emulator's start placement does not: the target stands first, so that a castle
        // near it still has its land.
        foreach (var at in command[5].Split(';').Select(text => text.Split(',').Select(int.Parse).ToArray()))
        {
            game.PlaceFinishedBuilding(Types[at[2]], at[0], at[1], 1).Should().BeTrue();
            game.StandKnightsInBuilding(at[0], at[1], null).Should().BeNull();
        }

        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = castle[0],
                Y = castle[1],
            }
        );
        game.ApplyCommands();

        var recorded = scenario.Lines.Where(line => line.ContainsKey("own")).ToList();
        // The castle holds 3 knights; the original's placement gives each recorded building its knights from a store that holds enough, so the
        // castle waits with the knights the recording needs above its 3.
        var needed = recorded.Sum(line => line["knights"].Length == 0 ? 0 : line["knights"].Split(',').Length);
        for (var extra = 3; extra < needed; extra++)
        {
            game.StandKnight(castle[0], castle[1], 0);
        }

        var own = new List<Own>();
        foreach (var (text, line) in (command[6].Length == 0 ? [] : command[6].Split(';')).Zip(recorded))
        {
            var fields = text.Split(',');
            var (x, y) = (int.Parse(fields[0]), int.Parse(fields[1]));
            // The knights the original's placement gave the building, from the head of its list: the job byte (0x58 plus 4 for each level) and
            // the settler's slot.
            var knights =
                line["knights"].Length == 0
                    ? []
                    : line["knights"].Split(',').Select(knight => knight.Split('@')).ToList();
            game.PlaceFinishedBuilding(Types[int.Parse(fields[2])], x, y, 0)
                .Should()
                .BeTrue(because: $"{name}: the own building {text}");
            game.StandKnightsInBuilding(x, y, [.. knights.Select(_ => (Job)new Knight(0))]).Should().BeNull();
            var building = game.Buildings.Single(candidate => candidate.X == x && candidate.Y == y);
            // The head of the building's list is the engine's last knight, the emulator's first.
            var slots = Enumerable.Range(0, knights.Count).Select(at => building.Knights[^(at + 1)]).ToList();
            for (var at = 0; at < knights.Count; at++)
            {
                game.Settlers[slots[at]].TakeUp(new Knight((Convert.ToInt32(knights[at][0], 16) - 0x58) / 4));
            }

            own.Add(
                new Own
                {
                    Building = building,
                    EngineSlots = slots,
                    EmulatorSlots = [.. knights.Select(knight => int.Parse(knight[1]))],
                }
            );
        }

        // The verb's player block holds zero in the line bytes of the player's setup (0x42055e does not run), so the front line, which the own
        // buildings next to the target read, starts at occupation 0 and kept 0; the SETs change it.
        game.Players.Military[0].TrySet(MilitarySetting.Kept(3), 0).Should().BeTrue();
        game.Players.Military[0].TrySet(MilitarySetting.Occupation(3), 0).Should().BeTrue();
        foreach (var set in command.Length > 10 ? command[10].Split(';') : [])
        {
            Apply(game, own, set);
        }

        return new World
        {
            Game = game,
            Own = own,
            Scenario = scenario,
        };
    }

    // A SET of the verb (see its header): p0b@-1,V the occupation and kept bytes of the front line, p0o@2,2 the strong attackers, p0w@394,N the
    // castle's defenders, bo@I,5,32 the mark of a building taken down (bit 5) on own building I, foe@I a knight of player 1 on the flag of own building I.
    static void Apply(Game game, List<Own> own, string set)
    {
        var settings = game.Players.Military[0];
        var values = set.Contains('@') ? set[(set.IndexOf('@') + 1)..].Split(',').Select(int.Parse).ToArray() : [];
        if (set.StartsWith("p0b@-1,", StringComparison.Ordinal))
        {
            // The occupation first: the setting refuses a kept step above the line's occupation.
            settings.TrySet(MilitarySetting.Occupation(3), values[1] >> 4).Should().BeTrue();
            settings.TrySet(MilitarySetting.Kept(3), values[1] & 0xf).Should().BeTrue();
        }
        else if (set.StartsWith("p0o@2,2", StringComparison.Ordinal))
        {
            settings.TrySet(MilitarySetting.Attackers, 1).Should().BeTrue();
        }
        else if (set.StartsWith("p0w@394,", StringComparison.Ordinal))
        {
            settings.TrySet(MilitarySetting.CastleDefenders, values[1]).Should().BeTrue();
        }
        else if (set.StartsWith("bo@", StringComparison.Ordinal))
        {
            values[2].Should().Be(32, "the verb sets bit 5, the mark of a building taken down");
            own[values[0]].Building.IsDemolishing = true;
        }
        else if (set.StartsWith("foe@", StringComparison.Ordinal))
        {
            var flag = game.Flags[own[values[0]].Building.Flag];
            game.StandKnight(flag.X, flag.Y, 1);
        }
    }

    static int[] Click(World world) => [.. world.Scenario.Command.Split(':')[7].Split(',').Select(int.Parse)];

    // The count the verb gives the window before the button: the offer left, a number, or the quick button of all knights.
    static int CountOf(World world, AttackOffer offer) =>
        world.Scenario.Command.Split(':')[8] switch
        {
            "offer" => offer.Offered,
            "all" => offer.Total,
            var number => int.Parse(number, CultureInfo.InvariantCulture),
        };

    static string[] Fields(World world, string key) =>
        world.Scenario.Lines.Single(line => line.ContainsKey(key))[key].Split(',');

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheWindowOffersTheCountOfTheEmulatorsWindow(string name)
    {
        var world = Build(name);
        var click = Click(world);
        var window = Fields(world, "window").Select(int.Parse).ToArray();
        var screen = window[1];

        var offer = world.Game.AttackOffer(click[0], click[1]);

        // The window's words: the sound, the screen (0x14 where the window opened), the target, the offer, the buildings listed, the four
        // groups, and the total.
        (offer is not null)
            .Should()
            .Be(screen == 0x14, because: $"{name}: the window opens on a target only");
        if (offer is not null)
        {
            (offer.Offered, offer.Total)
                .Should()
                .Be((window[3], window[9]), because: $"{name}: the window's offer and total");
        }
    }

    [TestMethod]
    [DynamicData(nameof(Scenarios))]
    public void TheLaunchSendsTheKnightsTheEmulatorSendsWithTheEmulatorsBytes(string name)
    {
        var world = Build(name);
        var click = Click(world);
        var launch = world.Scenario.Lines.Single(line => line.ContainsKey("launch"));
        var left = launch["kn"].Length == 0 ? [] : launch["kn"].Split(',');
        var offer = world.Game.AttackOffer(click[0], click[1]);
        if (offer is null)
        {
            left.Should().BeEmpty(because: $"{name}: no window, no launch");

            return;
        }

        var sent = offer.Total > 0 && CountOf(world, offer) > 0 && Send(world, click, CountOf(world, offer));

        var engine = world
            .Own.SelectMany(own => own.EngineSlots.Select((slot, at) => (Own: own, Slot: slot, At: at)))
            .Where(knight => world.Game.Settlers[knight.Slot].Activity is LeavesToAttack)
            .ToDictionary(knight => (world.Own.IndexOf(knight.Own), knight.At), knight => knight.Slot);
        var emulator = left.Select(knight => knight.Split('@'))
            .ToDictionary(
                knight =>
                {
                    var slot = int.Parse(knight[1]);
                    var own = world.Own.FindIndex(candidate => candidate.EmulatorSlots.Contains(slot));

                    return (own, world.Own[own].EmulatorSlots.IndexOf(slot));
                },
                knight => knight[0]
            );

        sent.Should().Be(left.Length > 0, because: $"{name}: the launch refuses where it sends nobody");
        engine
            .Keys.OrderBy(key => key)
            .Should()
            .Equal(emulator.Keys.OrderBy(key => key), because: $"{name}: the knights that left");
        var width = world.Game.Map.Size.Width;
        foreach (var (key, bytes) in emulator)
        {
            WorkerBytes
                .Hex(world.Game.Settlers[engine[key]], width)
                .Should()
                .Be(bytes, because: $"{name}: the bytes of the knight {key}");
        }

        var inside = launch["b8"]
            .Split(',')
            .Where(item => item.Length > 0)
            .Select(item => Convert.ToInt32(item, 16) >> 4)
            .ToList();
        world
            .Own.Select(own => own.Building.Knights.Count)
            .Should()
            .Equal(inside, because: $"{name}: the knights left inside");
    }

    static bool Send(World world, int[] click, int count)
    {
        var game = world.Game;
        var before = game.AppliedCommands.Count;
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.Attack,
                X = click[0],
                Y = click[1],
                Value = count,
            }
        );
        game.ApplyCommands();

        return game.AppliedCommands.Count > before;
    }

    // The passes after the launch: the recording lists the state byte of the knight on its way at sampled passes (pass 0 is the launch, and a
    // later sample is taken after pass + 1 passes). A settler takes its turn at the pass of its slot modulo 16, and the engine's knight stands in
    // another slot than the emulator's, so the engine's knight is that many passes ahead or behind; the engine's knight holds the recorded state
    // after the same number of passes plus that difference.
    [TestMethod]
    [DynamicData(nameof(WalkScenarios))]
    public void TheAttackerTakesTheStatesOfTheEmulatorAtTheSamePasses(string name)
    {
        var world = Build(name);
        var click = Click(world);
        var offer = world.Game.AttackOffer(click[0], click[1])!;
        Send(world, click, CountOf(world, offer)).Should().BeTrue();
        var slot = world
            .Own.SelectMany(own => own.EngineSlots)
            .Single(candidate => world.Game.Settlers[candidate].Activity is LeavesToAttack);
        var passes = int.Parse(world.Scenario.Command.Split(':')[9], CultureInfo.InvariantCulture);
        var recorded = world
            .Scenario.Lines.Where(line => line.ContainsKey("pass"))
            .ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture), line => line["state"]);
        var width = world.Game.Map.Size.Width;
        var owner = world.Own.Single(own => own.EngineSlots.Contains(slot));
        var emulatorSlot = owner.EmulatorSlots[owner.EngineSlots.IndexOf(slot)];
        var turnShift = slot % 16 - emulatorSlot % 16;
        var expectedAfter = recorded.ToDictionary(
            sample => sample.Key == 0 ? 0 : sample.Key + 1 + turnShift,
            sample => sample.Value
        );

        for (var ticks = 0; ticks < passes + 20; ticks++)
        {
            if (expectedAfter.TryGetValue(ticks, out var expected))
            {
                WorkerBytes
                    .Hex(world.Game.Settlers[slot], width)[20..22]
                    .Should()
                    .Be(expected, because: $"{name}: the state after {ticks} passes");
            }

            world.Game.Tick();
        }

        recorded.Values.Should().Contain("34", because: $"{name}: the knight stands on the target's flag");
    }
}
