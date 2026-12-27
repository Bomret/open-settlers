using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Adapters.Testing;
using OpenSettlers.Domain;
using OpenSettlers.Domain.Settlers;
using static OpenSettlers.Adapters.Testing.RemovalGame;
using static OpenSettlers.Testing.EmulatorFixture;

namespace OpenSettlers.Tests;

/// <summary>
/// The replay of a fixture of the emulator verb remove (tools/GhidraDump/emulate.py, ADR 0008): the original's click routines run
/// on a node of a game with a castle, flags, roads, and huts, in the passes of the original's main loop. A scenario starts with a
/// "#" line that names its verb command. The lines after it give, for the click and then for each pass where something changed,
/// the class the check 0x44b6e6 gave the node and the sound the routine asked for, the map bytes (flag, object, and link) that
/// changed, the settlers (s&lt;slot&gt;), the flag items (f&lt;slot&gt;), the building items (b&lt;slot&gt;), the counts of the
/// tables (c=), and the generator (rng=). The verb takes the dummies of the flag table and of the building table that a real
/// game's start takes, so its slot numbers are the engine's plus one. The engine runs the same commands in the same passes and
/// must hold the same bytes after the click and after each pass. It reads the click's command (<see cref="Game.RemovalCommandAt"/>)
/// and lays goods (<see cref="GameSetup.LayGood"/>) through the game's public operations.
/// </summary>
static class RemovalReplay
{
    // The boat's good number in the original, and the word +0x10a of the player block as the program writes it (0x42055e).
    const int BoatCode = 9;

    const int StorageSearchGenerations = 7;

    // The original's flag table as the harness lays it out, and the size of a flag's item.
    const int FlagItems = 0x23000000;

    const int FlagItemSize = 0x46;

    /// <summary>
    /// The command a click of the remove tool asks for on a node of the class the check 0x44b6e6 gives: the classes 2 to 4 (a flag it
    /// takes down, a building, a node of a road) ask for one, and the others (0 and 1, a flag it refuses) ask for none.
    /// </summary>
    public static int? CommandOfClass(int nodeClass) =>
        nodeClass switch
        {
            2 => CommandKind.RemoveFlag,
            3 => CommandKind.RemoveBuilding,
            4 => CommandKind.RemoveRoad,
            _ => null,
        };

    // The bytes of a building's item the engine keeps. The castle's from 14 hold a pointer to its storage; a standing military building's
    // hold the flag pointer a built site leaves (0x43ef82), which the engine does not keep, and the pointer's high word stays in the item
    // after the building is taken down (the word at 14 then holds the clock).
    static int CompareLength(Building building) =>
        building.Type == BuildingType.Castle
        || (building is { IsDemolishing: false, Site: null } && IsMilitary(building))
            ? 28
        : IsMilitary(building) ? 32
        : 36;

    static bool IsMilitary(Building building) =>
        building.Type == BuildingType.GuardHut
        || building.Type == BuildingType.Watchtower
        || building.Type == BuildingType.LargeCastle;

    // The settler's 16 bytes as the original's item holds them (Table16, WorkerBytes.Hex), where the engine keeps the same
    // bytes: the word at 12 holds the flag a settler walks to in the original's numbering (one more than the engine's, the
    // dummy of the flag table) and a pointer to a flag's item in the carriers' waiting states, which the engine keeps in its
    // own numbering and nothing reads; those words are left out, except where the original's walk home sets the target to 0.
    //
    // The walk home (state 2, mode 0xfe) holds the storage's flag there once it picked it: the castle's flag, slot 1 in the
    // original and 0 in the engine, where 0 is also the target before the pick. A settler that was a carrier waiting next to a
    // flag and went home (state 0x19 with the bytes 14 and 15 of the pointer, 0 and 0x23) keeps the pointer there until its
    // search for a flag writes the vector.
    static string Masked(string expected, string actual)
    {
        var state = Convert.ToByte(expected[20..22], 16);
        var mode = Convert.ToByte(expected[22..24], 16);
        var residue = state is 0x19 or 0x1a && expected[28..32] == "0023";
        var flagWord = state switch
        {
            0x42 or 0x43 or 0x44 or 0x45 => true,
            2 or 5 or 7 or 0xf => mode != 0xfe,
            3 => mode == 0,
            _ => false,
        };
        if (state == 2 && mode == 0xfe && expected[24..28] == "0100" && actual[24..28] == "0000")
        {
            return string.Concat(actual[..24], "0100", actual[28..]);
        }

        // A carrier that walked a road when it was dismissed (state 0x19 with mode 0) keeps the flag it walked to in the word at 12, in
        // the original's numbering: one more than the engine's.
        // A boatman dismissed on his road (state 0x1a) keeps it too, with his good's number as the mode where he carried one.
        var kept =
            (state == 0x19 && mode == 0 || state == 0x1a)
            && Convert.ToInt32(expected[26..28] + expected[24..26], 16)
                == Convert.ToInt32(actual[26..28] + actual[24..26], 16) + 1;

        // A geologist searching at his flag (state 0x2a) keeps the flag he was sent to in the byte 12, in the original's numbering: one more
        // than the engine's. The mask covers state 0x2a only.
        var geologist =
            state is 0x2a && Convert.ToInt32(expected[24..26], 16) == Convert.ToInt32(actual[24..26], 16) + 1;
        if (geologist)
        {
            return string.Concat(actual[..24], expected[24..26], actual[26..]);
        }

        return flagWord || residue || kept ? string.Concat(actual[..24], expected[24..32]) : actual;
    }

    // The flag item's fields the engine holds, in the order of the verb's 70 bytes: byte 4 bit 7, the status, the road bytes, the
    // goods and their destination words, and the bytes of the directions (0x3c to 0x41).
    static string FlagFields(Game game, int slot) =>
        Convert.ToHexString([
            FlagEncoder.GoodsByte(game.Flags[slot]),
            FlagEncoder.Status(game.Flags[slot]),
            .. Enumerable.Range(0, 6).Select(direction => FlagEncoder.RoadByte(game.Flags[slot].Side(direction))),
            .. game.Flags[slot].Places.Select(place => (byte)FlagEncoder.GoodWord(place, TestCatalog.Default)),
            .. game.Flags[slot].Places.SelectMany(place => BitConverter.GetBytes(FlagEncoder.DestinationWord(place))),
            .. Enumerable.Range(0, 6).Select(direction => FlagEncoder.DirectionByte(game.Flags[slot].Side(direction))),
        ]);

    static string Fields(string item) =>
        string.Concat(
            (Convert.ToByte(item[8..10], 16) & 0x80).ToString("X2", CultureInfo.InvariantCulture),
            item[10..24],
            item[24..72],
            item[120..132]
        );

    // The map bytes of the flag, object, and link layers that a step changed, as the verb lists them: "x,y:0=old>new/3=old>new/4=old>new".
    static string MapChanges(byte[][] before, Map map)
    {
        var width = map.Size.Width;
        var exported = MapLayerExporter.Export(map);
        var layers = new[] { (0, MapLayer.Flags), (3, MapLayer.Object), (4, MapLayer.Resource) };
        var changed = new List<string>();
        for (var index = 0; index < width * map.Size.Height; index++)
        {
            // The link byte of a flag or a building holds the slot, one less than the verb's (the dummies of the tables).
            static int Link(int value, int code) => code is 1 or 2 or 3 ? value + 1 : value;
            var parts = layers
                .Where(layer =>
                    layer.Item1 == 4
                        // A link of slot 0 and no link are both 0 in the engine; the verb's numbering tells them apart.
                        ? Link(before[4][index], before[3][index] & 0x7f)
                            != Link(
                                exported.Layer(MapLayer.Resource)[index],
                                exported.Layer(MapLayer.Object)[index] & 0x7f
                            )
                        : exported.Layer(layer.Item2)[index] != before[layer.Item1][index]
                )
                .Select(layer =>
                    layer.Item1 == 4
                        ? string.Create(
                            CultureInfo.InvariantCulture,
                            $"4={Link(before[4][index], before[3][index] & 0x7f):X2}>{Link(exported.Layer(MapLayer.Resource)[index], exported.Layer(MapLayer.Object)[index] & 0x7f):X2}"
                        )
                        : string.Create(
                            CultureInfo.InvariantCulture,
                            $"{layer.Item1}={before[layer.Item1][index]:X2}>{exported.Layer(layer.Item2)[index]:X2}"
                        )
                );
            var text = string.Join('/', parts);
            if (text.Length > 0)
            {
                changed.Add($"{index % width},{index / width}:{text}");
            }
        }

        return string.Join(';', changed);
    }

    // The verb also lists the changes of byte 5 of a node, the mark a settler leaves on the node it stands on (0x80); the engine
    // keeps that mark in its settler table (Game.Occupant) and no map layer holds it, so the settlers' bytes check it.
    static string WithoutOccupancy(string changes) =>
        string.Join(
            ';',
            changes
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(entry => entry.Split(':', 2))
                .Select(entry =>
                    (
                        Node: entry[0],
                        Layers: entry[1].Split('/').Where(layer => !layer.StartsWith("5=", StringComparison.Ordinal))
                    )
                )
                .Where(entry => entry.Layers.Any())
                .Select(entry => $"{entry.Node}:{string.Join('/', entry.Layers)}")
        );

    // The owner of each node as the verb lists it: 0 for nobody, 4 to 7 for the players 0 to 3.
    static int[] Owners(Map map) =>
        [
            .. Enumerable
                .Range(0, map.Size.Width * map.Size.Height)
                .Select(index => map.At(index).Owner.IsNobody ? 0 : 4 + map.At(index).Owner.PlayerNumber),
        ];

    // The nodes whose owner a step changed, as the verb lists them: "x,y:old>new".
    static string OwnerChanges(int[] before, Map map)
    {
        var after = Owners(map);
        var width = map.Size.Width;

        return string.Join(
            ';',
            Enumerable
                .Range(0, after.Length)
                .Where(index => after[index] != before[index])
                .Select(index => $"{index % width},{index / width}:{before[index]}>{after[index]}")
        );
    }

    static byte[][] Snapshot(Map map) =>
        [Layers.Of(map, MapLayer.Flags), [], [], Layers.Of(map, MapLayer.Object), Layers.Of(map, MapLayer.Resource)];

    // Replays a scenario of a fixture of the verb remove: the commands each click asks for (from the click's letter and the class
    // the check gave the node) are enqueued at the pass of the click, and the engine must hold the lines' bytes after the click and
    // after each pass. A click the line marks as refused must change nothing; the clicks "c@x,y" only read the class and ask for
    // nothing.
    public static void Replay(
        string fixture,
        string name,
        Func<char, int, int[]> kindsOf,
        Func<Dictionary<string, string>, bool> isRefused,
        Func<Settler, int, string>? hexOf = null,
        bool construct = false,
        ConverterParity? converter = null
    )
    {
        var scenario = Load(fixture).Single(candidate => candidate.Name == name);
        // remove:N:SEED:L:cx,cy:FLAGS:ROADS:HUTS:AT:PASSES:CLICKS[:PUTS[:SETS]][:castle-off@PASS], the last part for the emulator alone
        // (the castle's handler is switched off there, since the engine does not model the pointer it leaves: docs/rules/pig-farming.md)
        var settings = scenario.Command.Split('#');
        var storesStood = RemovalGame.Setting(settings, "stores") is not null;
        var parts = settings[0]
            .Split(':')
            .Where(part => !part.StartsWith("castle-off@", StringComparison.Ordinal))
            .ToArray();
        var map = MapOf(parts);
        var width = map.Size.Width;
        var game = Started(
            parts,
            map,
            handsOutGoods: construct,
            converter: converter,
            settlerDummy: settings.Contains("dummy=settler"),
            settings: settings[1..]
        );
        hexOf ??= converter is null ? null : converter.WorkerHex;
        var at = int.Parse(parts[8], CultureInfo.InvariantCulture);
        var passes = int.Parse(parts[9], CultureInfo.InvariantCulture);
        // A click written N=click is made before the pass N, any other before the pass AT.
        var clicks = parts[10]
            .Split(';')
            .Select(text => text.Split('=', 2))
            .Select(pair =>
                (When: pair.Length > 1 ? int.Parse(pair[0], CultureInfo.InvariantCulture) : at, Text: pair[^1])
            )
            .Where(click => click.Text[0] != 'c')
            .Select(click =>
                (
                    click.When,
                    Kind: click.Text[0],
                    Node: click.Text[2..].Split(',').Select(int.Parse).ToArray(),
                    Third: click.Text[2..].Split(',') is [_, _, var third] ? third : ""
                )
            )
            .ToList();
        var puts =
            parts.Length > 11 && parts[11].Length > 0
                ? parts[11].Split(';').Select(text => text.Split(',').Select(int.Parse).ToArray()).ToList()
                : [];
        // The SETS write an object code (decimal) into a node's object byte before the pass, as the verb does: PASS,X,Y,CODE.
        var sets =
            parts.Length > 12 && parts[12].Length > 0
                ? parts[12]
                    .Split(';')
                    .Where(text => text[2] != '@')
                    .Select(text => text.Split(',').Select(int.Parse).ToArray())
                    .ToList()
                : [];
        // The forms tr@PASS,X0,Y0,X1,Y1,VALUE (the terrain byte of a rectangle, the upper triangle in the high nibble) and ld@ (the deposit
        // byte: the type in bits 5 to 7, the amount in bits 0 to 4) write a rectangle of nodes before the pass (the geologist's mountains).
        var fields =
            parts.Length > 12 && parts[12].Length > 0
                ? parts[12]
                    .Split(';')
                    .Where(text => text[2] == '@')
                    .Select(text => (Form: text[..2], Numbers: text[3..].Split(',').Select(int.Parse).ToArray()))
                    .ToList()
                : [];
        var clickLines = scenario.Lines.Where(line => line.ContainsKey("click")).ToList();
        var passLines = scenario
            .Lines.Where(line => line.ContainsKey("pass"))
            .ToDictionary(line => int.Parse(line["pass"], CultureInfo.InvariantCulture));

        // The lines list changes, so a run's output ends with its last change; a fixture whose output stops well before its pass
        // count (split-nofree-1000, at pass 1195 of 1400) has no expected value for the passes after it.
        passes = Math.Min(passes, passLines.Keys.Max() + 1);

        var settlers = new Dictionary<int, string>();
        var flags = new Dictionary<int, string>();
        var buildings = new Dictionary<int, string>();
        string? rng = null;
        string? counts = null;
        string? own = null;
        string? outstanding = null;
        string? boats = null;
        var owners = Owners(map);

        void Take(Dictionary<string, string> line)
        {
            foreach (var (key, value) in line)
            {
                switch (key[0], key.Length > 1 && char.IsDigit(key[1]))
                {
                    case ('s', true):
                        settlers[int.Parse(key[1..], CultureInfo.InvariantCulture)] = value;
                        break;
                    case ('f', true):
                        flags[int.Parse(key[1..], CultureInfo.InvariantCulture)] = value;
                        break;
                    case ('b', true):
                        buildings[int.Parse(key[1..], CultureInfo.InvariantCulture)] = value;
                        break;
                }
            }

            rng = line.GetValueOrDefault("rng") ?? rng;
            counts = line.GetValueOrDefault("c") ?? counts;
            own = line.GetValueOrDefault("own") ?? own;
            outstanding = line.GetValueOrDefault("out") ?? outstanding;
            boats = line.GetValueOrDefault("boats") ?? boats;
        }

        void Check(string when, Dictionary<string, string> line, byte[][] before)
        {
            MapChanges(before, map)
                .Should()
                .Be(
                    WithoutOccupancy(line.GetValueOrDefault("m") ?? ""),
                    because: $"{name}: the map bytes that changed {when}"
                );
            OwnerChanges(owners, map)
                .Should()
                .Be(line.GetValueOrDefault("o") ?? "", because: $"{name}: the nodes whose owner changed {when}");
            owners = Owners(map);
            if (own is not null)
            {
                game.OwnedNodes(0)
                    .ToString("x", CultureInfo.InvariantCulture)
                    .Should()
                    .Be(own, because: $"{name}: the nodes the player owns {when}");
            }

            foreach (var (slot, expected) in settlers)
            {
                // The keeper the harness stands in a storehouse (stores=) holds bytes of its start that the engine's stood keeper
                // does not: only the castle's own keeper, slot 0, is compared among the keepers then.
                if (
                    slot < game.Settlers.Count
                    && !(storesStood && slot > 0 && game.Settlers[slot].Job is CastleSettler)
                )
                {
                    Masked(expected, (hexOf ?? WorkerBytes.Hex)(game.Settlers[slot], width))
                        .Should()
                        .Be(Masked(expected, expected), because: $"{name}: settler {slot} {when}");
                }
            }

            foreach (var (slot, expected) in flags)
            {
                if (slot - 1 < game.Flags.Count)
                {
                    FlagFields(game, slot - 1).Should().Be(Fields(expected), because: $"{name}: flag {slot} {when}");
                }
            }

            foreach (var (slot, expected) in buildings)
            {
                // Slot 0 is the dummy of the building table, which has no building of the engine's.
                if (slot > 0 && slot - 1 < game.Buildings.Count && !game.Buildings[slot - 1].IsFree)
                {
                    // A building the harness stands finished holds its flag's pointer from 14 on, which the engine does not keep.
                    var flagPointer = Convert.ToHexString(
                        BitConverter.GetBytes(FlagItems + FlagItemSize * (game.Buildings[slot - 1].Flag + 1))
                    );
                    var length = expected[28..] == flagPointer ? 28 : CompareLength(game.Buildings[slot - 1]);
                    // A building taken down keeps the clock at 14, and the high word of that pointer stays at 16.
                    length =
                        game.Buildings[slot - 1].IsDemolishing && expected[32..] == "0023"
                            ? Math.Min(length, 32)
                            : length;
                    BuildingBytes(game.Buildings[slot - 1], width)[..length]
                        .Should()
                        .Be(expected[..length], because: $"{name}: building {slot} {when}");
                }
            }

            if (rng is not null)
            {
                var words = game.RandomState;
                $"{words.W0:X4},{words.W1:X4},{words.W2:X4}".Should().Be(rng, because: $"{name}: the generator {when}");
            }

            if (outstanding is not null)
            {
                Storehouses
                    .OutstandingBytes(game.CastleStock)
                    .Should()
                    .Be(outstanding, because: $"{name}: the castle's outstanding slots {when}");
            }

            if (boats is not null)
            {
                game.CastleStock.Count(TestCatalog.GoodOf(BoatCode))
                    .ToString(CultureInfo.InvariantCulture)
                    .Should()
                    .Be(boats, because: $"{name}: the castle's boats {when}");
            }

            if (counts is not null)
            {
                var items = counts.Split(',');
                $"{items[0]},{items[1]},{items[2]},{items[3]}"
                    .Should()
                    .Be(
                        $"{game.Flags.Count + 1:X4},{game.Buildings.Count + 1:X4},{game.Settlers.Count:X4},{game.Map.Resource1Total:x}",
                        because: $"{name}: the counts of the tables {when}"
                    );
            }
        }

        var clickIndex = 0;
        for (var pass = 0; pass < passes; pass++)
        {
            // A click at pass 0 comes after the setup commands, which are due at the same tick.
            if (pass == at)
            {
                game.ApplyCommands();
            }

            foreach (var (form, n) in fields.Where(candidate => candidate.Numbers[0] == pass))
            {
                for (var y = n[2]; y <= n[4]; y++)
                {
                    for (var x = n[1]; x <= n[3]; x++)
                    {
                        ref var node = ref map.At(x, y);
                        if (form == "tr")
                        {
                            node.Upper = new Terrain { Code = n[5] >> 4 };
                            node.Lower = new Terrain { Code = n[5] & 15 };
                        }
                        else
                        {
                            node.LakeDetail = n[5];
                        }
                    }
                }
            }

            foreach (var set in sets.Where(candidate => candidate[0] == pass))
            {
                map.At(set[1], set[2]).Object = new MapObject { Code = (byte)set[3] };
            }

            var before = Snapshot(map);
            if (clicks.Any(click => click.When == pass))
            {
                foreach (var click in clicks.Where(click => click.When == pass))
                {
                    var line = clickLines[clickIndex++];
                    var node = click.Node;
                    if (click.Kind == 'k')
                    {
                        // A stock written by hand (k@GOOD,N): the castle's stock of the good is taken down to N.
                        var good = TestCatalog.GoodOf(node[0]);
                        while (game.CastleStock.Count(good) > node[1] && game.CastleStock.Take(good)) { }

                        continue;
                    }

                    if (click.Kind == 'w')
                    {
                        // w@O,V writes a word of the player's block that the engine holds as a constant (+0x10a, the generations a search goes on).
                        node.Should().Equal([0x10a, StorageSearchGenerations]);

                        continue;
                    }

                    var expectedClass = int.Parse(line["class"], CultureInfo.InvariantCulture);
                    if (click.Kind == 'h')
                    {
                        // A finished building north-west of the flag, as the setup's HUTS stand: no command gives one.
                        Stand(game, node[0] - 1, node[1] - 1, TestCatalog.BuildingOf(node[2]))
                            .Should()
                            .BeTrue(because: $"{name}: the hut at the flag {node[0]},{node[1]} has its site");
                    }

                    if (click.Kind == 'q')
                    {
                        // q@x,y,L: a knight of player 1 stands on the flag as an attacker does, and the building north-west of the
                        // flag holds no knight. The verb empties the items of the knights it takes out, so no line compares them.
                        var target = game.Buildings.Single(building =>
                            !building.IsFree && building.X == node[0] - 1 && building.Y == node[1] - 1
                        );
                        foreach (var slot in target.Knights)
                        {
                            game.Settlers[slot].Activity = new RawState { StateCode = 0 };
                            line.Remove($"s{slot}");
                            settlers.Remove(slot);
                        }

                        target.Knights.Clear();
                        target.UnderAttack = true;
                        var attacker = game.Settlers[game.StandKnight(node[0], node[1], 1)];
                        attacker.Timer = 0;
                        attacker.Stamp = 0;
                        attacker.Activity = new AtEnemyFlag
                        {
                            Trip = new Trip
                            {
                                Remaining = new Vector(0, 0),
                                Purpose = new Attacks(),
                                Memory = 0x34,
                            },
                        };
                    }

                    if (click.Kind == 'x')
                    {
                        // x@x,y: the take-down of the castle by the capture's routine (0x4617fd), which no command gives.
                        // The verb's settler table holds no dummy, so the castle's first settler is slot 0 there, which the word +0x16e (0) names as nobody.
                        game.Players.CastleSettler[0] = -1;
                        game.TakeCastleDown(0).Should().BeTrue(because: $"{name}: the castle stands");
                    }

                    if (click.Kind is not ('a' or 'd' or 'h' or 'g' or 'x' or 'q'))
                    {
                        game.RemovalCommandAt(node[0], node[1])
                            .Should()
                            .Be(
                                CommandOfClass(expectedClass),
                                because: $"{name}: the class of the click on {node[0]},{node[1]}"
                            );
                    }

                    var digest = game.Digest();
                    foreach (var kind in kindsOf(click.Kind, expectedClass))
                    {
                        // A building click names the type of the building as its third number.
                        BuildingType? type =
                            kind == CommandKind.PlaceBuilding && node.Length > 2
                                ? TestCatalog.BuildingOf(node[2])
                                : null;
                        game.Enqueue(
                            new Command
                            {
                                Tick = game.TickCount,
                                Player = 0,
                                Kind = kind,
                                X = node[0],
                                Y = node[1],
                                Building = type,
                                // The third number of a road's click is its directions, a digit for each step.
                                Directions =
                                    kind == CommandKind.BuildRoad ? [.. click.Third.Select(c => c - '0')] : null,
                            }
                        );
                    }

                    game.ApplyCommands();
                    if (isRefused(line))
                    {
                        game.Digest().Should().Be(digest, because: $"{name}: a refused click changes nothing");
                    }
                    else if (click.Kind is not ('h' or 'x' or 'q'))
                    {
                        game.Digest()
                            .Should()
                            .NotBe(
                                digest,
                                because: $"{name}: the click {click.Kind}@{node[0]},{node[1]} changes the game"
                            );
                    }

                    Take(line);
                    Check($"after the click on {node[0]},{node[1]}", line, before);
                    before = Snapshot(map);
                }
            }

            // The harness also writes a good on a flag a fallen castle took down, whose slot the engine has given up. Only a
            // click x@, which takes the castle down, excuses a missing flag.
            var castleFell = clicks.Any(click => click.Kind == 'x' && click.When <= pass);
            foreach (
                var put in puts.Where(candidate =>
                    candidate[0] == pass && !(castleFell && candidate[1] > game.Flags.Count)
                )
            )
            {
                // The fixture holds the original's good byte (the way plus one in bits 5 to 7) and destination word (the slot plus one).
                game.LayGood(
                    put[1] - 1,
                    put[2],
                    TestCatalog.GoodOf(put[3] & 0x1f),
                    put[4] == 0 ? null : put[4] - 1,
                    put[3] >> 5 == 0 ? null : (put[3] >> 5) - 1
                );
            }

            game.Tick();
            if (pass >= at)
            {
                var line = passLines.GetValueOrDefault(pass) ?? [];
                Take(line);
                Check($"after pass {pass}", line, before);
            }
        }
    }
}
