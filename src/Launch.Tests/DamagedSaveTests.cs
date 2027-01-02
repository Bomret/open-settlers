using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

// The saves of real games, damaged in many places. None of them stops the program, at the load or at a later tick.
[TestClass]
public sealed partial class DamagedSaveTests : IDisposable
{
    const int HeadSize = 84;
    const int Ticks = 300;

    static readonly RuleTables Tables = ComputerOpponentLayoutTests.Basic();

    // A number that no table and no map has, a slot and a column outside most of them, and the number that stands for nothing.
    static readonly long[] Values = [-2000000000, -1, 200, 2000000000];

    readonly string _folder = Directory.CreateTempSubdirectory("damaged-save").FullName;

    SaveSlots Slots => new(_folder);

    string FileOfSlot1 => Path.Combine(_folder, "slot-01.save");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void AGameWithABrokenByteOrACutIsRefused()
    {
        var whole = SaveOf("computer-opponent", 3000);

        for (var part = 0; part < 250; part++)
        {
            var at = (int)((long)whole.Length * part / 250);
            byte[] changed = [.. whole];
            changed[at] ^= (byte)(1 << (part % 8));

            Load(changed, out _).Should().Be(SaveLoad.RefusedExitCode, because: $"the byte {at} changed");
            Load(whole[..at], out _).Should().Be(SaveLoad.RefusedExitCode, because: $"{at} bytes are left");
        }
    }

    // A file with right checksums that holds a wrong number, for each number member of a state in turn.
    [TestMethod]
    [DataRow("computer-opponent", 3000)]
    [DataRow("war", 400)]
    public void AGameWithAWrongNumberIsRefusedOrGoesOn(string layout, int ticks)
    {
        var save = SaveOf(layout, ticks);
        var state = Opened(save, out var front);
        var members = new Dictionary<string, JsonNode>();
        CollectNumbers(state, "", members);

        List<string> stopped = [];
        foreach (var (member, number) in members)
        {
            foreach (var value in Values)
            {
                // The value stands in the tree for the time of one save.
                var wrong = JsonValue.Create(value);
                number.ReplaceWith(wrong);
                var file = Closed(front, state);
                wrong.ReplaceWith(number);
                if (Failure(file) is { } failure)
                {
                    stopped.Add($"{member} = {value}: {failure}");
                }
            }
        }

        members.Should().HaveCountGreaterThan(100);
        stopped.Should().BeEmpty();
    }

    // The slots the game keeps of things that can be gone, and the destination of every good. No rule finds a thing by one of them unchecked, so any slot the
    // table can ever hold stops no game.
    [TestMethod]
    [DataRow(200, false)]
    [DataRow(200, true)]
    [DataRow(int.MaxValue, false)]
    [DataRow(int.MaxValue, true)]
    public void AGameWhoseKeptSlotsLieFarPastTheirTablesGoesOn(int slot, bool fallen)
    {
        var state = Opened(SaveOf("computer-opponent", 3000, fallen), out var front);
        var flag = Math.Min(slot, FlagTable.Capacity - 1);
        var place = Math.Min(slot, (32 * 32) - 1);

        state["PassScanCursor"] = place;
        state["CarrierFlagCursor"] = flag;
        var bound = Records(state).Where(record => record["Destination"] is not null).ToList();
        bound.ForEach(record => record["Destination"] = flag);
        var burning = state["Buildings"]!.AsArray().Where(building => (bool)building!["IsDemolishing"]!).ToList();
        burning.ForEach(building => building!["Flag"] = flag);
        var freed = state["Players"]!["Blocks"]!
            .AsArray()
            .Select(block => block!["FreedCastleItem"])
            .OfType<JsonNode>();
        foreach (var item in freed)
        {
            item["Slot"] = place;
            item["BuildingSlot"] = place;
            item["FlagSlot"] = flag;
        }

        bound.Should().Contain(record => record["Good"] != null, because: "goods are on their way");
        burning.Any().Should().Be(fallen);
        freed.Any().Should().Be(fallen);
        Load(Closed(front, state), out var game).Should().Be(0);
        for (var tick = 0; tick < 3000; tick++)
        {
            game!.Tick();
        }
    }

    // A rule takes the settler a storage lists from the table unchecked.
    [TestMethod]
    public void AGameWhoseStoragesListASettlerPastTheTableIsRefused()
    {
        var state = Opened(SaveOf("computer-opponent", 3000), out var front);
        var settlers = state["Settlers"]!.AsArray().Count;
        var lists = state["Storages"]!["Items"]!
            .AsArray()
            .OfType<JsonObject>()
            .Select(item => item["Waiting"]!.AsObject());
        foreach (var list in lists)
        {
            foreach (var job in list.Select(entry => entry.Key).ToList())
            {
                list[job] = settlers;
            }
        }

        lists.Should().Contain(list => list.Count > 0);
        Load(Closed(front, state), out _).Should().Be(SaveLoad.RefusedExitCode);
    }

    // An activity, an errand, and a purpose each stand with the name of their kind.
    [TestMethod]
    [DataRow("Activity", 1000)]
    [DataRow("Errand", 1000)]
    [DataRow("Purpose", 3000)]
    public void AGameWithAMemberThatLacksItsKindIsRefused(string member, int ticks)
    {
        var state = Opened(SaveOf("computer-opponent", ticks), out var front);
        Records(state).Select(record => record[member]).OfType<JsonObject>().First().Remove("kind").Should().BeTrue();

        Load(Closed(front, state), out _).Should().Be(SaveLoad.RefusedExitCode);
    }

    string? Failure(byte[] file)
    {
        try
        {
            if (Load(file, out var game) == 0)
            {
                for (var tick = 0; tick < Ticks; tick++)
                {
                    game!.Tick();
                }
            }

            return null;
        }
        catch (Exception failure)
        {
            return $"{failure.GetType().Name} {failure.Message}";
        }
    }

    int Load(byte[] file, out Game? game)
    {
        File.WriteAllBytes(FileOfSlot1, file);

        return SaveLoad.Run(Slots, 1, Tables, out _, out game, out _);
    }

    byte[] SaveOf(string layout, int ticks, bool fallen = false)
    {
        var game = ComputerOpponentLayoutTests.Started(
            Tables,
            Layout.ReadFile(Path.Combine(LayoutFiles.Folder(), $"{layout}.jsonc"))
        );
        while (game.TickCount < ticks)
        {
            game.Tick();
        }

        if (fallen)
        {
            game.TakeCastleDown(1).Should().BeTrue();
        }

        Slots.Write(1, Save.Of("1234567812345678", game.State()), Tables).Should().BeNull();

        return File.ReadAllBytes(FileOfSlot1);
    }

    // The state of a save's file, and the bytes between the head and the state: three texts, each with its length in front.
    internal static JsonNode Opened(byte[] file, out byte[] front)
    {
        using var content = new MemoryStream(file[HeadSize..]);
        using var reader = new BinaryReader(content, Encoding.UTF8);
        for (var text = 0; text < 3; text++)
        {
            reader.ReadString();
        }

        front = content.ToArray()[..(int)content.Position];
        using var state = new GZipStream(content, CompressionMode.Decompress);

        return JsonNode.Parse(state)!;
    }

    // The file with the state and right checksums.
    static byte[] Closed(byte[] front, JsonNode state)
    {
        using var content = new MemoryStream();
        content.Write(front);
        using (var packed = new GZipStream(content, CompressionLevel.NoCompression, leaveOpen: true))
        {
            JsonSerializer.Serialize(packed, state);
        }

        var head = new byte[HeadSize];
        "OSETSAVE"u8.CopyTo(head);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(8), 1);
        BinaryPrimitives.WriteInt64LittleEndian(head.AsSpan(12), content.Length);
        SHA256.HashData(content.ToArray(), head.AsSpan(20));
        SHA256.HashData(head.AsSpan(0, 52), head.AsSpan(52));

        return [.. head, .. content.ToArray()];
    }

    static IEnumerable<JsonObject> Records(JsonNode? node) =>
        node switch
        {
            JsonObject record => record.SelectMany(member => Records(member.Value)).Prepend(record),
            JsonArray entries => entries.SelectMany(Records),
            _ => [],
        };

    // The first number of each member, by the path with the names of the kinds and without the places in the lists.
    static void CollectNumbers(JsonNode? node, string path, Dictionary<string, JsonNode> members)
    {
        switch (node)
        {
            case JsonObject record:
                var kind = record["kind"] is { } named ? $"<{named}>" : "";
                foreach (var (name, value) in record)
                {
                    CollectNumbers(value, $"{path}{kind}.{name}", members);
                }

                break;
            case JsonArray entries:
                foreach (var entry in entries)
                {
                    CollectNumbers(entry, $"{path}[]", members);
                }

                break;
            case JsonValue value when value.GetValueKind() == JsonValueKind.Number:
                // An activity is the same wherever it stands, and so is each entry of a list by name.
                members.TryAdd(NamedEntry().Replace(OuterKind().Replace(path, "$1"), ".$1.*"), value);
                break;
            default:
                break;
        }
    }

    [GeneratedRegex(@"^.*(<\w+>\.)")]
    private static partial Regex OuterKind();

    [GeneratedRegex(@"\.(Stock|Waiting|Military|Distribution|Made|Production)\.[\w-]+")]
    private static partial Regex NamedEntry();
}
