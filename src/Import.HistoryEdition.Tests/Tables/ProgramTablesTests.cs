using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.Tables;

// The tables are found by address through the section headers of the executable. The synthetic executables are
// built here (INV-0001). The digests of the real tables are those of the emulator harness (ADR 0008):
// stockrows:x (the 5 rows of 26 bytes at 0x442e8a) and peek:41e640:128 (the class table), as the FNV-1a 64-bit
// digest of the bytes in order.
[TestClass]
public sealed class ProgramTablesTests
{
    const ulong FnvOffset = 0xcbf29ce484222325;
    const ulong FnvPrime = 0x100000001b3;
    const int ImageBase = 0x400000;
    const int SectionStart = 0x1e000;
    const int SectionSize = 0x260000;
    const int RawStart = 0x200;

    // A PE32 file with one section that holds the addresses 0x41e000 to 0x67e000 (the waiting carriers' offsets lie at 0x674923) at the file offset 0x200, with a made-up
    // default transport priority order: the routine's instructions give good g the rank 27 - g.
    static byte[] Executable(Action<byte[]> fill, int sectionAt = SectionStart)
    {
        var exe = new byte[RawStart + SectionSize];
        exe[0] = (byte)'M';
        exe[1] = (byte)'Z';
        BitConverter.GetBytes(0x40).CopyTo(exe, 0x3c);
        BitConverter.GetBytes(0x4550).CopyTo(exe, 0x40);
        BitConverter.GetBytes((ushort)1).CopyTo(exe, 0x40 + 6);
        BitConverter.GetBytes((ushort)0xe0).CopyTo(exe, 0x40 + 20);
        BitConverter.GetBytes(ImageBase).CopyTo(exe, 0x40 + 24 + 28);
        var header = 0x40 + 24 + 0xe0;
        BitConverter.GetBytes(sectionAt).CopyTo(exe, header + 12);
        BitConverter.GetBytes(SectionSize).CopyTo(exe, header + 16);
        BitConverter.GetBytes(RawStart).CopyTo(exe, header + 20);
        for (var good = 1; good <= TestCatalog.Names.Length; good++)
        {
            var at =
                FileOffset(ProgramTablesImporter.TransportPriorityAddress)
                + ProgramTablesImporter.TransportPriorityStep * (good - 1);
            exe[at] = ProgramTablesImporter.MovAlOpcode;
            exe[at + 1] = (byte)(TestCatalog.Names.Length + 1 - good);
            var orderAt =
                FileOffset(ProgramTablesImporter.GoodsOrderAddress)
                + ProgramTablesImporter.TransportPriorityStep * (good - 1);
            exe[orderAt] = ProgramTablesImporter.MovAlOpcode;
            exe[orderAt + 1] = (byte)good;
        }

        WriteFigureRoutines(exe);
        WriteConstructionTables(exe);
        WriteWorkerTables(exe);
        WriteKnightRoomTables(exe);
        WriteAttackWindow(exe);
        WriteClaimTables(exe);
        WriteEnemyScan(exe);
        WriteFightBlows(exe);
        WriteCharacterTables(exe);
        WriteRoadAvoidance(exe);
        WriteObjectCounters(exe);
        WriteAttackChances(exe);
        fill(exe);

        return exe;
    }

    // The tables of the materials that reach a building site, made up: the good class table (only the good 8 has a class), three orders
    // of the storage's hand-out of one step each that a word of -1 ends, and the player setup's routine that loads the word 0x9234 and
    // stores it at +0x148 of the player block.
    static void WriteConstructionTables(byte[] exe)
    {
        void Write(int address, params byte[] code) => code.CopyTo(exe, FileOffset(address));

        var classes = new byte[2 * ProgramTablesImporter.GoodSlots];
        Array.Fill(classes, (byte)0xff);
        classes[16] = 1;
        classes[17] = 0x42;
        Write(ProgramTablesImporter.GoodClassAddress, classes);
        for (var order = 0; order < ProgramTablesImporter.DistributionAddresses.Length; order++)
        {
            Write(
                ProgramTablesImporter.DistributionAddresses[order],
                [(byte)(order == 1 ? 0x44 : 0x42), 0, (byte)(order + 1), 0, (byte)(14 + 4 * order), 0, 0xff, 0xff]
            );
        }

        // The player setup's 23 words: each a mov ax, imm16 and a store at the offset of one setting; the plank, mill, and pig farm words
        // keep their own values.
        var index = 0;
        foreach (var (address, words, wide) in ProgramTablesImporter.DistributionRoutines)
        {
            for (var word = 0; word < words; word++)
            {
                var offset = wide ? BitConverter.GetBytes(AllSettingOffsets[index]) : [(byte)AllSettingOffsets[index]];
                var value = AllSettingOffsets[index] switch
                {
                    0x148 => (ushort)0x9234,
                    0x15a => (ushort)0x6d56,
                    0x158 => (ushort)0x6e57,
                    _ => (ushort)(0x1100 + index),
                };
                Write(
                    address + (wide ? 14 : 11) * word,
                    [
                        0x66,
                        0xb8,
                        (byte)value,
                        (byte)(value >> 8),
                        0x8b,
                        0x5f,
                        0x30,
                        0x66,
                        0x89,
                        wide ? (byte)0x83 : (byte)0x43,
                        .. offset,
                    ]
                );
                index++;
            }
        }

        // The player setup's military stores: the four occupation bytes (the ideal occupation in the high nibble, the kept minimum in the
        // low one) and the castle's wanted defenders.
        for (var line = 0; line < MilitarySetting.Lines; line++)
        {
            Write(
                ProgramTablesImporter.OccupationStoreAddress + 8 * line,
                [0xb0, (byte)(16 * (line + 1) + line), 0x8b, 0x5f, 0x30, 0x88, 0x43, (byte)(0xfc + line)]
            );
        }

        Write(
            ProgramTablesImporter.DefendersStoreAddress,
            [0x66, 0xb8, 3, 0, 0x8b, 0x5f, 0x30, 0x66, 0x89, 0x83, 0x8a, 1, 0, 0]
        );
    }

    // The job a made-up handler asks for: a job the jobs' tables modules name, as the importer requires, a different one for each type.
    static int MadeJob(BuildingType type) =>
        type.Name switch
        {
            "woodcutter-hut" => 5,
            "stonecutter-hut" => 7,
            "forester-hut" => 8,
            "sawmill" => 6,
            "fisher-hut" => 11,
            "pig-farm" => 12,
            "butcher" => 13,
            "farm" => 14,
            "mill" => 15,
            "baker" => 16,
            "granite-mine" or "coal-mine" or "iron-mine" or "gold-mine" => 9,
            "iron-smelter" or "gold-smelter" => 10,
            "toolmaker" => 18,
            "boat-builder" => 17,
            "weaponsmith" => 19,
            _ => throw new ArgumentException($"{type.Name} asks for no worker"),
        };

    // The handlers that ask for a worker, made up: each loads a job into [edi] and a tool word into [edi+0x18]; the builder's asks for
    // the job 7 and the tool word 0x30, the building of the type t for its MadeJob and the tool word 2 * (t + 3) (none for the
    // forester). The builder's order of materials and steps of blows are made up: the order word of the type t has the bit t % 5 set,
    // and its steps are 0x100 * (2t + 1) and one more.
    // The handlers of the military types load their room tables (lea esi, table); each table is made up: the counts 1 to 4 are 1 to 4 and
    // the count 4 holds 5 for the first type, 6 for the second, and 7 for the third.
    static void WriteKnightRoomTables(byte[] exe)
    {
        for (var at = 0; at < ProgramTablesImporter.KnightRoomTables.Length; at++)
        {
            var (_, load, table) = ProgramTablesImporter.KnightRoomTables[at];
            byte[] lea = [0x8d, 0x35, .. BitConverter.GetBytes(table)];
            lea.CopyTo(exe, FileOffset(load));
            new byte[] { 1, 1, 2, 3, (byte)(5 + at), 1, 1, 1, 1, 2 }.CopyTo(exe, FileOffset(table));
            byte[] moveGoldRoom = [0xb8, (byte)(2 << at), 0, 0, 0];
            moveGoldRoom.CopyTo(exe, FileOffset(load + ProgramTablesImporter.GoldRoomOffset));
        }
    }

    // The attack window's count ends after a made-up 30 rings (cmp word ptr [edi+8], 30), and the click's offer moves a made-up cap into a
    // register for each of the four types: 4, 7, 13, and 21.
    static void WriteAttackWindow(byte[] exe)
    {
        byte[] ring = [0x66, 0x83, 0x7f, 0x08, 30];
        ring.CopyTo(exe, FileOffset(ProgramTablesImporter.AttackReachAddress));
        for (var at = 0; at < ProgramTablesImporter.AttackOffers.Length; at++)
        {
            byte[] move = [0xb8, (byte)(new[] { 4, 7, 13, 21 }[at]), 0, 0, 0];
            move.CopyTo(exe, FileOffset(ProgramTablesImporter.AttackOffers[at].MoveAddress));
        }
    }

    // The influence scan loads the weight rows and the radius mask (lea esi, table). The rows are made up: 0xff for the two inner values and
    // the value itself times the row's number plus 1 for the others (a row holds 0, then 1 to 7 times that, then 0xff twice). The mask is
    // 9 less the distance from the middle, which the importer checks: its shape is the one the engine's distance makes.
    static void WriteClaimTables(byte[] exe)
    {
        foreach (var (_, load, row) in ProgramTablesImporter.ClaimRows)
        {
            byte[] lea = [0x8d, 0x35, .. BitConverter.GetBytes(row)];
            lea.CopyTo(exe, FileOffset(load));
            new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 0xff, 0xff }.CopyTo(exe, FileOffset(row));
        }

        var mask = new byte[17 * 17];
        for (var r = 0; r < 17; r++)
        {
            for (var c = 0; c < 17; c++)
            {
                var (dx, dy) = (c - 8, r - 8);
                var distance = dx * dy >= 0 ? Math.Max(Math.Abs(dx), Math.Abs(dy)) : Math.Abs(dx) + Math.Abs(dy);
                mask[r * 17 + c] = (byte)Math.Max(0, 9 - distance);
            }
        }

        byte[] load2 = [0x8d, 0x35, .. BitConverter.GetBytes(ProgramTablesImporter.ClaimMaskAddress)];
        load2.CopyTo(exe, FileOffset(ProgramTablesImporter.ClaimMaskLoadAddress));
        mask.CopyTo(exe, FileOffset(ProgramTablesImporter.ClaimMaskAddress));
    }

    // The scan of the enemy distance, made up: three groups of two, one, and two words (the entries 1 and 2, 3, and 7 and 8, times 4) each closed by -1,
    // over seeds (g + 1, 0) for the 49 groups of the spiral table.
    static void WriteEnemyScan(byte[] exe)
    {
        short[] words = [4, 8, -1, 12, -1, 28, 32, -1];
        for (var i = 0; i < words.Length; i++)
        {
            BitConverter.GetBytes(words[i]).CopyTo(exe, FileOffset(ProgramTablesImporter.EnemyScanAddress) + (2 * i));
        }

        for (var group = 0; group < 49; group++)
        {
            exe[FileOffset(ProgramTablesImporter.SpiralSeedAddress) + (12 * group)] = (byte)(group + 1);
        }
    }

    // The avoidance shapes of the road search, made up: the cost of the farm's shape at index i is i % 64 and the forester's is (i + 1) % 64,
    // so a read from the wrong address or a swap of the two shows.
    static void WriteRoadAvoidance(byte[] exe)
    {
        for (var i = 0; i < RoadAvoidance.FarmSide * RoadAvoidance.FarmSide; i++)
        {
            exe[FileOffset(ProgramTablesImporter.FarmAvoidanceAddress) + i] = (byte)(i % 64);
        }

        for (var i = 0; i < RoadAvoidance.ForesterSide * RoadAvoidance.ForesterSide; i++)
        {
            exe[FileOffset(ProgramTablesImporter.ForesterAvoidanceAddress) + i] = (byte)((i + 1) % 64);
        }
    }

    // The tables of the blows of a fight, made up: eight sequences that start with their own number and end with 0xff after it, the
    // numbers of poses 1 to 5, and in each row of poses the first pose the value itself in both nibbles.
    static void WriteFightBlows(byte[] exe)
    {
        for (var sequence = 0; sequence < FightBlows.Sequences; sequence++)
        {
            var at = FileOffset(ProgramTablesImporter.FightSequenceAddress) + (FightBlows.RowSize * sequence);
            exe[at] = (byte)(sequence % FightBlows.Values);
            exe[at + 1] = 0xff;
        }

        for (var value = 0; value < FightBlows.Values; value++)
        {
            exe[FileOffset(ProgramTablesImporter.FightChoiceAddress) + value] = (byte)(value + 1);
            exe[FileOffset(ProgramTablesImporter.FightPoseAddress) + (FightBlows.RowSize * value)] = (byte)(
                (value << 4) | value
            );
        }
    }

    // The load of the object counter table in the ring searches (0x479053) and the table, made up: the entry of code c is 2 * c.
    static void WriteObjectCounters(byte[] exe)
    {
        byte[] load = [0x8d, 0x35, .. BitConverter.GetBytes(ProgramTablesImporter.ObjectCounterAddress)];
        load.CopyTo(exe, FileOffset(ProgramTablesImporter.ObjectCounterLoadAddress));
        for (var code = 0; code < ObjectCounterTable.Count; code++)
        {
            exe[FileOffset(ProgramTablesImporter.ObjectCounterAddress) + code] = (byte)(2 * code);
        }
    }

    // The load of the attack task's table of chances (0x46c2b6) and the table, made up: the word of level l is 100 * l + 7.
    static void WriteAttackChances(byte[] exe)
    {
        byte[] load = [0x8d, 0x35, .. BitConverter.GetBytes(ProgramTablesImporter.AttackChanceAddress)];
        load.CopyTo(exe, FileOffset(ProgramTablesImporter.AttackChanceLoadAddress));
        for (var level = 0; level < AttackChanceTable.Count; level++)
        {
            BitConverter
                .GetBytes((ushort)((100 * level) + 7))
                .CopyTo(exe, FileOffset(ProgramTablesImporter.AttackChanceAddress) + (2 * level));
        }
    }

    [TestMethod]
    public void TheAttackChanceTableIsTheWordsAtItsAddressOneForEachMilitaryLevel()
    {
        var table = ProgramTablesImporter.Import(Executable(_ => { })).AttackChances!;

        table.Words.Should().HaveCount(AttackChanceTable.Count);
        table.Words[0].Should().Be(7);
        table.Words[16].Should().Be(1607);
    }

    // attack-chances.txt holds the output of the emulator verb peek: the table at 0x46c240 and the load of its address at 0x46c2b6.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheAttackChanceTableOfTheInstallIsTheOneTheOriginalsAttackTaskReads()
    {
        var table = TestProgram.Tables().AttackChances!;
        var scenarios = EmulatorFixture.Load("attack-chances.txt");

        Convert
            .ToHexString([.. table.Words.SelectMany(word => BitConverter.GetBytes(word))])
            .Should()
            .Be(scenarios.Single(s => s.Name == "attack-table").Lines[0]["bytes"]);
        scenarios
            .Single(s => s.Name == "attack-table-load")
            .Lines[0]["bytes"]
            .Should()
            .Be(Convert.ToHexString([0x8d, 0x35, .. BitConverter.GetBytes(ProgramTablesImporter.AttackChanceAddress)]));
    }

    [TestMethod]
    public void ARoutineThatLoadsAnotherAttackChanceTableRefusesTheProgram()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.AttackChanceLoadAddress) + 2] = 0x14);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void TheObjectCounterTableIsTheBytesAtItsAddressOneForEachObjectCode()
    {
        var table = ProgramTablesImporter.Import(Executable(_ => { })).ObjectCounters!;

        table[0].Should().Be(0);
        table[5].Should().Be(10);
        table[127].Should().Be(254);
    }

    // ring-searches.txt holds the output of the emulator verb search; each line prints the table at 0x479213 as the original holds it.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheObjectCounterTableOfTheInstallIsTheOneTheOriginalsSearchesRead()
    {
        var table = TestProgram.Tables().ObjectCounters!;

        foreach (var scenario in EmulatorFixture.Load("ring-searches.txt"))
        {
            Convert.ToHexString([.. table.Entries]).Should().Be(scenario.Lines[0]["table"], because: scenario.Name);
        }
    }

    [TestMethod]
    public void ARoutineThatLoadsAnotherTableRefusesTheProgram()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.ObjectCounterLoadAddress) + 2] = 0x14);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    // The routine that copies a character's six words (0x420ba0) and its six tables of eleven words, made up: the word of character c in
    // table t is 1000 * c + t. The routine's six blocks each load a table's address and store at the next of the offsets +0x18e to +0x198.
    static void WriteCharacterTables(byte[] exe)
    {
        var routine = new List<byte> { 0x66, 0x83, 0x6f, 0x08, 0x01, 0x66, 0x8b, 0x47, 0x08, 0x66, 0x01, 0x47, 0x08 };
        for (var table = 0; table < CharacterTable.Words; table++)
        {
            routine.AddRange([0x8d, 0x35]);
            routine.AddRange(BitConverter.GetBytes(ProgramTablesImporter.CharacterTablesAddress + (22 * table)));
            routine.AddRange([0x0f, 0xbf, 0x5f, 0x08, 0x66, 0x8b, 0x04, 0x33, 0x8b, 0x5f, 0x30, 0x66, 0x89, 0x83]);
            routine.AddRange(BitConverter.GetBytes(0x18e + (2 * table)));
        }

        routine.AddRange([0x66, 0x0b, 0xc0, 0xc3]);
        routine.ToArray().CopyTo(exe, FileOffset(ProgramTablesImporter.CharacterRoutineAddress));
        for (var table = 0; table < CharacterTable.Words; table++)
        {
            for (var character = 1; character <= Character.Last; character++)
            {
                BitConverter
                    .GetBytes((ushort)((1000 * character) + table))
                    .CopyTo(
                        exe,
                        FileOffset(ProgramTablesImporter.CharacterTablesAddress + (22 * table) + (2 * (character - 1)))
                    );
            }
        }
    }

    [TestMethod]
    public void TheCharacterTablesAreTheSixTablesOfElevenWordsTheRoutineCopiesFromByTheCharacter()
    {
        var characters = ProgramTablesImporter.Import(Executable(_ => { })).Characters!;

        characters.Of(new Character { Value = 1 }).Should().Equal(1000, 1001, 1002, 1003, 1004, 1005);
        characters.Of(new Character { Value = 7 }).Should().Equal(7000, 7001, 7002, 7003, 7004, 7005);
        characters.Of(new Character { Value = 11 }).Should().Equal(11000, 11001, 11002, 11003, 11004, 11005);
    }

    // computer-characters.txt holds the output of the emulator verb character: the original's routine 0x420ba0 for each character 1 to 11.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheSixWordsOfEachCharacterOfTheInstallAreTheOnesTheOriginalsRoutineStores()
    {
        var characters = TestProgram.Tables().Characters!;

        foreach (var scenario in EmulatorFixture.Load("computer-characters.txt"))
        {
            var character = new Character
            {
                Value = int.Parse(scenario.Command.Split(':')[1], CultureInfo.InvariantCulture),
            };

            characters
                .Of(character)
                .Should()
                .Equal(
                    [
                        .. scenario
                            .Lines[0]["words"]
                            .Split(',')
                            .Select(word => ushort.Parse(word, NumberStyles.HexNumber, CultureInfo.InvariantCulture)),
                    ],
                    because: scenario.Name
                );
        }
    }

    [TestMethod]
    public void AnotherStoreOffsetInTheCharacterRoutineRefusesTheProgram()
    {
        // The fourth block stores at +0x194; the byte of its displacement becomes +0x19a.
        var exe = Executable(bytes =>
            bytes[FileOffset(ProgramTablesImporter.CharacterRoutineAddress) + 13 + (24 * 3) + 20] = 0x9a
        );

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    static void WriteWorkerTables(byte[] exe)
    {
        void Write(int address, params byte[] code) => code.CopyTo(exe, FileOffset(address));

        void Request(int address, int job, int tool, int second = 0) =>
            Write(
                address,
                [
                    0xb8,
                    (byte)job,
                    0,
                    0,
                    0,
                    0x89,
                    0x07,
                    0xb8,
                    (byte)tool,
                    0,
                    0,
                    0,
                    0x89,
                    0x47,
                    0x18,
                    0xb8,
                    (byte)second,
                    0,
                    0,
                    0,
                    0x89,
                    0x47,
                    0x1c,
                ]
            );

        Request(ProgramTablesImporter.BuilderRequestAddress, 7, 0x30);
        Request(ProgramTablesImporter.DiggerRequestAddress, 5, 0x24);
        Request(ProgramTablesImporter.GeologistRequestAddress, Geologist.Number, 0x30);
        foreach (var (type, address) in ProgramTablesImporter.WorkerRequestAddresses)
        {
            // The first tool is made up from the type's code, none for the forester's and the smelters' handlers; the toolmaker's and the
            // weaponsmith's handlers load a second tool too.
            var tool =
                type == BuildingType.Forester || type == BuildingType.IronSmelter || type == BuildingType.GoldSmelter
                    ? 0
                    : 2 * (TestCatalog.CodeOf(type) + 3);
            var second =
                type == BuildingType.Toolmaker ? 2 * 5
                : type == BuildingType.Weaponsmith ? 2 * 6
                : 0;
            Request(address, MadeJob(type), tool, second);
        }

        for (var type = 0; type < BuildingTables.TableTypes; type++)
        {
            BitConverter
                .GetBytes((ushort)(1 << (type % 5)))
                .CopyTo(exe, FileOffset(ProgramTablesImporter.MaterialOrderAddress) + 2 * type);
            BitConverter
                .GetBytes((ushort)(0x100 * (2 * type + 1)))
                .CopyTo(exe, FileOffset(ProgramTablesImporter.BlowStepAddress) + 4 * type);
            BitConverter
                .GetBytes((ushort)(0x100 * (2 * type + 1) + 1))
                .CopyTo(exe, FileOffset(ProgramTablesImporter.BlowStepAddress) + 4 * type + 2);
        }
    }

    // The instructions of the draw routine and the woodcutter's handler that Read checks: the loads of the two tables,
    // the stub of job 5 that jumps to its handler, and the three adds to the figure word.
    static void WriteFigureRoutines(byte[] exe)
    {
        void Write(int address, params byte[] code) => code.CopyTo(exe, FileOffset(address));

        void Load(int at, int table) => Write(at, [0x8d, 0x35, .. BitConverter.GetBytes(table)]);

        Load(ProgramTablesImporter.FigureBaseLoadAddress, ProgramTablesImporter.FigureBaseAddress);
        Load(ProgramTablesImporter.FigureOffsetLoadAddress, ProgramTablesImporter.FigureOffsetAddress);
        var stub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Woodcutter.Number;
        Write(stub, [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.WoodcutterHandlerAddress - (stub + 5))]);
        void Add(int at, int word) => Write(at, [0x66, 0x81, 0x47, 0x08, (byte)word, (byte)(word >> 8)]);

        Add(ProgramTablesImporter.WoodcutterWalkAddress, 0x0b00);
        Add(ProgramTablesImporter.WoodcutterCarryingAddress, 0x1000);
        Add(ProgramTablesImporter.WoodcutterCuttingAddress, 0x0e80);
        var stonecutterStub =
            ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Stonecutter.Number;
        Write(
            stonecutterStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.StonecutterHandlerAddress - (stonecutterStub + 5))]
        );
        Add(ProgramTablesImporter.StonecutterWalkAddress, 0x0d00);
        Add(ProgramTablesImporter.StonecutterCarryingAddress, 0x1200);
        Add(ProgramTablesImporter.StonecutterStepBackAddress, 0x1200);
        Add(ProgramTablesImporter.StonecutterCuttingAddress, 0x1280);
        var hutStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Fisher.Number;
        Write(hutStub, [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.FisherHandlerAddress - (hutStub + 5))]);
        Add(ProgramTablesImporter.FisherWalkAddress, 0x2c00);
        Add(ProgramTablesImporter.FisherCarryingAddress, 0x2f00);
        Add(ProgramTablesImporter.FisherHighAddress, 0x2c80);
        Add(ProgramTablesImporter.FisherHighFacingAddress, 0x2d80);
        var builderStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Builder.Number;
        Write(
            builderStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.BuilderHandlerAddress - (builderStub + 5))]
        );
        Add(ProgramTablesImporter.BuilderWalkAddress, 0x1500);
        Add(ProgramTablesImporter.BuilderWorkAddress, 0x1580);
        var foresterStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Forester.Number;
        Write(
            foresterStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.ForesterHandlerAddress - (foresterStub + 5))]
        );
        Add(ProgramTablesImporter.ForesterWalkAddress, 0x0e00);
        Add(ProgramTablesImporter.ForesterWorkAddress, 0x1080);
        var farmerStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Farmer.Number;
        Write(
            farmerStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.FarmerHandlerAddress - (farmerStub + 5))]
        );
        Add(ProgramTablesImporter.FarmerWalkAddress, 0x3d00);
        Add(ProgramTablesImporter.FarmerCarryingAddress, 0x4000);
        Add(ProgramTablesImporter.FarmerSowAddress, 0x3d80);
        Add(ProgramTablesImporter.FarmerHarvestAddress, 0x3e80);
        var diggerStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Digger.Number;
        Write(
            diggerStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.DiggerHandlerAddress - (diggerStub + 5))]
        );
        Add(ProgramTablesImporter.DiggerWalkAddress, 0x1600);
        Add(ProgramTablesImporter.DiggerHighAddress, 0x1680);
        var sawmillerStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Sawmiller.Number;
        Write(
            sawmillerStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.SawmillerHandlerAddress - (sawmillerStub + 5))]
        );
        Add(ProgramTablesImporter.SawmillerWalkAddress, 0x1700);
        Add(ProgramTablesImporter.SawmillerCarryingAddress, 0x1780);
        Add(ProgramTablesImporter.SawmillerSawAddress, 0x1800);
        var millerStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Miller.Number;
        Write(
            millerStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.MillerHandlerAddress - (millerStub + 5))]
        );
        Add(ProgramTablesImporter.MillerWalkAddress, 0x1900);
        Add(ProgramTablesImporter.MillerCarryingAddress, 0x1980);
        Add(ProgramTablesImporter.MillerGrindAddress, 0x1a00);
        var bakerStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Baker.Number;
        Write(bakerStub, [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.BakerHandlerAddress - (bakerStub + 5))]);
        Add(ProgramTablesImporter.BakerWalkAddress, 0x1b00);
        Add(ProgramTablesImporter.BakerCarryingAddress, 0x1b80);
        Add(ProgramTablesImporter.BakerBakeAddress, 0x1c00);
        var butcherStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Butcher.Number;
        Write(
            butcherStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.ButcherHandlerAddress - (butcherStub + 5))]
        );
        Add(ProgramTablesImporter.ButcherWalkAddress, 0x1b00);
        Add(ProgramTablesImporter.ButcherCarryingAddress, 0x1b80);
        Add(ProgramTablesImporter.ButcherWorkAddress, 0x1c00);
        var pigFarmerStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * PigFarmer.Number;
        Write(
            pigFarmerStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.PigFarmerHandlerAddress - (pigFarmerStub + 5))]
        );
        Add(ProgramTablesImporter.PigFarmerWalkAddress, 0x1b00);
        Add(ProgramTablesImporter.PigFarmerCarryingAddress, 0x1b80);
        Add(ProgramTablesImporter.PigFarmerWorkAddress, 0x1c00);
        var minerStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Miner.Number;
        Write(minerStub, [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.MinerHandlerAddress - (minerStub + 5))]);
        Add(ProgramTablesImporter.MinerWalkAddress, 0x2000);
        Add(ProgramTablesImporter.MinerWorkAddress, 0x2080);
        Add(ProgramTablesImporter.MinerStoneAddress, 0x2700);
        Add(ProgramTablesImporter.MinerIronOreAddress, 0x2500);
        Add(ProgramTablesImporter.MinerCoalAddress, 0x2600);
        Add(ProgramTablesImporter.MinerGoldOreAddress, 0x2400);
        Write(ProgramTablesImporter.MineDepositAddress, [4, 3, 2, 1]);
        Write(ProgramTablesImporter.DepositYieldAddress, [0, 14, 11, 13, 10]);
        var smelterWorkerStub =
            ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * SmelterWorker.Number;
        Write(
            smelterWorkerStub,
            [
                0xe9,
                .. BitConverter.GetBytes(ProgramTablesImporter.SmelterWorkerHandlerAddress - (smelterWorkerStub + 5)),
            ]
        );
        Add(ProgramTablesImporter.SmelterWorkerWalkAddress, 0x2100);
        Add(ProgramTablesImporter.SmelterWorkerWorkAddress, 0x2180);
        var boatBuilderStub =
            ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * BoatBuilder.Number;
        Write(
            boatBuilderStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.BoatBuilderHandlerAddress - (boatBuilderStub + 5))]
        );
        Add(ProgramTablesImporter.BoatBuilderWalkAddress, 0x2200);
        Add(ProgramTablesImporter.BoatBuilderCarryingAddress, 0x2240);
        Add(ProgramTablesImporter.BoatBuilderWorkAddress, 0x2280);
        var boatmanStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Boatman.Number;
        Write(
            boatmanStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.BoatmanHandlerAddress - (boatmanStub + 5))]
        );
        Load(ProgramTablesImporter.BoatmanCarriedLoadAddress, ProgramTablesImporter.BoatmanCarriedAddress);
        Add(ProgramTablesImporter.BoatmanLandAddress, 0x0100);
        Add(ProgramTablesImporter.BoatmanRowsAddress, 0x0200);
        var toolmakerStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Toolmaker.Number;
        Write(
            toolmakerStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.ToolmakerHandlerAddress - (toolmakerStub + 5))]
        );
        Add(ProgramTablesImporter.ToolmakerWalkAddress, 0x2200);
        Add(ProgramTablesImporter.ToolmakerWorkAddress, 0x2280);
        var weaponsmithStub =
            ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Weaponsmith.Number;
        Write(
            weaponsmithStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.WeaponsmithHandlerAddress - (weaponsmithStub + 5))]
        );
        Add(ProgramTablesImporter.WeaponsmithWalkAddress, 0x2300);
        Add(ProgramTablesImporter.WeaponsmithWorkAddress, 0x2380);
        var geologistStub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Geologist.Number;
        Write(
            geologistStub,
            [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.GeologistHandlerAddress - (geologistStub + 5))]
        );
        Add(ProgramTablesImporter.GeologistWalkAddress, 0x2400);
        Add(ProgramTablesImporter.GeologistWorkAddress, 0x2480);
        for (var level = 0; level <= Knight.LastLevel; level++)
        {
            var knightStub =
                ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * (Knight.Number + level);
            var handler = ProgramTablesImporter.KnightHandlerAddress + ProgramTablesImporter.KnightHandlerSize * level;
            Write(knightStub, [0xe9, .. BitConverter.GetBytes(handler - (knightStub + 5))]);
            Add(handler + ProgramTablesImporter.KnightWalkOffset, 0x7800 + 0x100 * level);
            Add(handler + ProgramTablesImporter.KnightHighOffset, 0x7d90 + 0x100 * level);
            Add(handler + ProgramTablesImporter.KnightFightOffset, 0x7cd0 + 0x100 * level);
        }

        var dyingStub =
            ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * ProgramTablesImporter.DyingJob;
        Write(dyingStub, [0xe9, .. BitConverter.GetBytes(ProgramTablesImporter.DyingHandlerAddress - (dyingStub + 5))]);
        Add(ProgramTablesImporter.DyingAddAddress, 0x8700);

        Write(ProgramTablesImporter.PigGrowthAddress, [.. Enumerable.Range(0, 16).Select(i => (byte)(i * 3))]);
    }

    static int FileOffset(int address) => RawStart + address - ImageBase - SectionStart;

    [TestMethod]
    public void TheTablesAreFoundByTheirAddressInTheSection()
    {
        var exe = Executable(bytes =>
        {
            for (var code = 0; code < RuleTables.ClassCount; code++)
            {
                bytes[FileOffset(ProgramTablesImporter.ClassTableAddress) + code] = (byte)(code * 3);
            }

            for (var i = 0; i < RuleTables.StartStockRows * TestCatalog.Names.Length; i++)
            {
                bytes[FileOffset(ProgramTablesImporter.StartStockAddress) + i] = (byte)(i + 1);
            }
        });

        var tables = ProgramTablesImporter.Import(exe);

        tables.ClassOf(new MapObject { Code = 17 }).Should().Be(new ObjectClass { Value = 17 * 3 });
        tables.StartStock[2][TestCatalog.GoodOf(6)].Should().Be((byte)(2 * TestCatalog.Names.Length + 5 + 1));
    }

    [TestMethod]
    public void AFileThatIsNoExecutableIsRefused()
    {
        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import([1, 2, 3]))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Be("Siedler1.exe is truncated.");
    }

    [TestMethod]
    public void AnExecutableCutShortBeforeItsSectionsIsRefusedAsTruncated()
    {
        var exe = Executable(_ => { })[..0x60];

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Be("Siedler1.exe is truncated.");
    }

    [TestMethod]
    public void ATableOutsideEverySectionIsRefused()
    {
        var exe = Executable(_ => { }, sectionAt: SectionStart + SectionSize);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void TablesOfTheWrongSizesAreRefused()
    {
        var rows = MadeProgram.MadeStartStock();

        FluentActions
            .Invoking(() => new RuleTables(new ObjectClass[RuleTables.ClassCount], rows[..^1]))
            .Should()
            .ThrowExactly<ArgumentException>();
        FluentActions
            .Invoking(() => new RuleTables(new ObjectClass[RuleTables.ClassCount - 1], rows))
            .Should()
            .ThrowExactly<ArgumentException>();
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheTablesOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();

        Fnv([.. tables.Classes.Select(c => (byte)c.Value)]).Should().Be(0xAAD8621C6BD7A8D0UL);
        Fnv([
                .. tables.StartStock.SelectMany(row =>
                    Enumerable.Range(1, TestCatalog.Names.Length).Select(code => row[TestCatalog.GoodOf(code)])
                ),
            ])
            .Should()
            .Be(0x5495C7981E661835UL);
    }

    // The signs of the geologist, the codes 0x70 to 0x78, are class 0 in the program's class table, so a flag or a building site takes their
    // node over (docs/rules/geologist.md, Return). GeologistTests runs on made-up tables that give class 0 to every code but the flag and the
    // buildings, and relies on this fact.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheSignsAreClass0InTheClassTableOfTheInstall()
    {
        var tables = TestProgram.Tables();

        for (var code = MapObject.FirstDecayingCode; code < MapObject.EndDecayingCode; code++)
        {
            tables
                .ClassOf(new MapObject { Code = (byte)code })
                .Value.Should()
                .Be(0, because: $"the class of the code 0x{code:x}");
        }
    }

    [TestMethod]
    public void TheTablesOfTheWalkAreFoundByTheirAddress()
    {
        var exe = Executable(bytes =>
        {
            for (
                var shape = RuleTables.StepTimeFirst;
                shape < RuleTables.StepTimeFirst + RuleTables.StepTimeCount;
                shape++
            )
            {
                BitConverter
                    .GetBytes((ushort)(1000 + shape))
                    .CopyTo(bytes, FileOffset(ProgramTablesImporter.StepTimeAddress) + 2 * shape);
            }

            for (var type = 0; type < BuildingTables.DoorSlots; type++)
            {
                bytes[FileOffset(ProgramTablesImporter.DoorSpeedAddress) + type] = (byte)(type + 7);
            }

            for (var size = 0; size < RuleTables.ScanWindowCount; size++)
            {
                BitConverter
                    .GetBytes((ushort)(size * 5))
                    .CopyTo(bytes, FileOffset(ProgramTablesImporter.ScanWindowAddress) + 2 * size);
            }
        });

        var tables = ProgramTablesImporter.Import(exe);

        tables.StepTime(13).Should().Be((ushort)1013);
        tables
            .StepTime(-32)
            .Should()
            .Be((ushort)(1000 - 32), because: "a step shape below the table reads the bytes before it");
        tables.StepTime(500).Should().Be((ushort)0, because: "a shape outside the table reads as 0");
        tables.ScanWindows[3].Should().Be((ushort)(3 * 5));
    }

    [TestMethod]
    public void TheDoorSpeedsOfEachTypeAndOfNoBuildingAreFoundByTheirAddress()
    {
        var exe = Executable(bytes =>
        {
            for (var slot = 0; slot < BuildingTables.DoorSlots; slot++)
            {
                bytes[FileOffset(ProgramTablesImporter.DoorSpeedAddress) + slot] = (byte)(slot + 7);
            }
        });

        var tables = ProgramTablesImporter.Import(exe);

        // The doors of the type t stand at the table's entry t and, while it is built, at t + 0x20; the first entry is the door of no building.
        tables.DoorSpeed(new Building(BuildingType.Forester, 0, 0, 0)).Should().Be((byte)(9 + 7));
        tables
            .DoorSpeed(new Building(BuildingType.Forester, 0, 0, 0, constructing: true))
            .Should()
            .Be((byte)(9 + 0x20 + 7));
        tables.DoorSpeed(new Building(BuildingType.Castle, 0, 0, 0)).Should().Be((byte)(0x18 + 7));
        tables
            .DoorSpeed(new Building(BuildingType.Castle, 0, 0, 0, constructing: true))
            .Should()
            .Be((byte)(0x18 + 0x20 + 7));
        tables.NoBuildingDoor.Should().Be((byte)7);
        tables.DoorSpeed((Building?)null).Should().Be((byte)7);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheTablesOfTheWalkOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();
        var exe = TestProgram.OpenInstall().ReadAll(Install.Program);

        // peek:43f208:320 (the 160 words from the step shape -32), peek:43c92b:64, and peek:421d28:16 (the scan window words 0 to 7).
        Fnv([.. tables.StepTimes.SelectMany(BitConverter.GetBytes)]).Should().Be(0x05BF5D4714B4FBADUL);
        Fnv(ProgramTablesImporter.DoorSpeedBytes(exe)).Should().Be(0x993304FEA7F369C8UL);
        Fnv([.. tables.ScanWindows.Take(8).SelectMany(BitConverter.GetBytes)]).Should().Be(0x5AC52FC0C8AECD88UL);
    }

    // The words 1 to 8 of the program's table at 0x421d28, by map size value (docs/rules/map-form.md, "The scan window").
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheInstallHoldsAScanWindowForEachOfTheEightMapSizes()
    {
        var tables = TestProgram.Tables();

        MapSize
            .Offered.Select(size => (int)tables.ScanWindow(size.Value))
            .Should()
            .Equal([16, 30, 55, 90, 150, 220, 350, 500]);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EveryDoorOfTheInstallReadsTheValueOfTheProgramsTableForEachTypeAndForNoBuilding()
    {
        var tables = TestProgram.Tables();
        var doors = ProgramTablesImporter.DoorSpeedBytes(TestProgram.OpenInstall().ReadAll(Install.Program));

        tables.Catalog.Buildings.Length.Should().Be(24);
        foreach (var entry in tables.Catalog.Buildings)
        {
            var type = new BuildingType { Name = entry.Name };

            tables
                .DoorSpeed(new Building(type, 0, 0, 0))
                .Should()
                .Be(doors[entry.OriginalCode!.Value], because: entry.Name);
            tables
                .DoorSpeed(new Building(type, 0, 0, 0, constructing: true))
                .Should()
                .Be(doors[entry.OriginalCode.Value | 0x20], because: $"{entry.Name} under construction");
        }

        tables.DoorSpeed((Building?)null).Should().Be(doors[0], because: "the door of a place with no building");
    }

    [TestMethod]
    public void TheSizeAndNeedsTablesOfTheBuildingTypesAreFoundByTheirAddress()
    {
        var exe = Executable(bytes =>
        {
            for (var type = 0; type < BuildingTables.TableTypes; type++)
            {
                bytes[FileOffset(ProgramTablesImporter.BuildingSizeAddress) + type] = (byte)(type % 3);
                bytes[FileOffset(ProgramTablesImporter.BuildingNeedsAddress) + 2 * type] = (byte)(type + 1);
                bytes[FileOffset(ProgramTablesImporter.BuildingNeedsAddress) + 2 * type + 1] = (byte)(type + 2);
            }
        });

        var tables = ProgramTablesImporter.Import(exe);

        // The size of the type t is t % 3 and its needs t + 1 planks and t + 2 stones: the mill (0xf) 0 is a mine, the farm (0xc) 0, the
        // baker (0x10) 1 small, the butcher (0xd) 1 small, the pig farm (0xe) 2 large.
        tables.SizeOf(BuildingType.Mill).Should().Be(BuildingSize.Mine);
        tables.SizeOf(BuildingType.Baker).Should().Be(BuildingSize.Small);
        tables.SizeOf(BuildingType.PigFarm).Should().Be(BuildingSize.Large);
        tables.NeedsOf(BuildingType.Mill).Should().Be(new BuildingNeeds { Planks = 16, Stones = 17 });
        tables.NeedsOf(BuildingType.Castle).Should().Be(new BuildingNeeds { Planks = 0, Stones = 0 });
    }

    [TestMethod]
    public void TheMinesOfTheCatalogDigTheDepositAndTheGoodTheProgramsTablesNameForTheirType()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        // The deposit bytes of the types 5 to 8 are 4, 3, 2, 1 (0x43dc83); the good of a deposit byte is the byte of the table 0x434941
        // from the index 1 on: 14, 11, 13, 10.
        foreach (var (code, deposit, good) in new[] { (5, 4, 10), (6, 3, 13), (7, 2, 11), (8, 1, 14) })
        {
            var digging = tables.DiggingOf(TestCatalog.BuildingOf(code));

            (digging?.Deposit).Should().Be(deposit, because: $"the deposit of the type {code}");
            (digging?.Yields).Should().Be(GoodTables.GoodOf(good, "the test"), because: $"the good of the type {code}");
        }

        tables.DiggingOf(BuildingType.Castle).Should().BeNull(because: "a type that is no mine digs nothing");
        tables.DiggingOf(TestCatalog.BuildingOf(9)).Should().BeNull(because: "the type after the mines digs nothing");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheBuildingSizeAndNeedsTablesOfTheInstallMatchTheEmulator()
    {
        var exe = TestProgram.OpenInstall().ReadAll(Install.Program);

        // peek:449f18:48 (planks and stones of the types 0 to 0x17) and peek:42d307:24 (their sizes).
        Fnv(ProgramTablesImporter.BuildingNeedsBytes(exe)).Should().Be(0x6649B1F9CA0A7982UL);
        Fnv(ProgramTablesImporter.BuildingSizeBytes(exe)).Should().Be(0xE5A6690EA07D4A89UL);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EveryBuildingTypeOfTheInstallReadsTheSizeAndTheNeedsOfTheProgramsTables()
    {
        var tables = TestProgram.Tables();
        var exe = TestProgram.OpenInstall().ReadAll(Install.Program);
        var sizes = ProgramTablesImporter.BuildingSizeBytes(exe);
        var needs = ProgramTablesImporter.BuildingNeedsBytes(exe);

        foreach (var entry in tables.Catalog.Buildings.Where(entry => entry.OriginalCode < BuildingTables.TableTypes))
        {
            var code = entry.OriginalCode!.Value;
            var type = new BuildingType { Name = entry.Name };

            tables
                .SizeOf(type)
                .Should()
                .Be(sizes[code] is 1 or 2 ? (BuildingSize)sizes[code] : BuildingSize.Mine, because: entry.Name);
            tables
                .NeedsOf(type)
                .Should()
                .Be(new BuildingNeeds { Planks = needs[2 * code], Stones = needs[2 * code + 1] }, because: entry.Name);
        }
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheFourTypesOfTheSlicesTakeTheSizeAndNeedsOfTheOriginal()
    {
        var tables = TestProgram.Tables();

        tables.SizeOf(BuildingType.Woodcutter).Should().Be(BuildingSize.Small);
        tables.SizeOf(BuildingType.Stonecutter).Should().Be(BuildingSize.Small);
        tables.SizeOf(BuildingType.Forester).Should().Be(BuildingSize.Small);
        tables.SizeOf(BuildingType.Sawmill).Should().Be(BuildingSize.Large);
        tables.NeedsOf(BuildingType.Woodcutter).Should().Be(new BuildingNeeds { Planks = 2, Stones = 0 });
        tables.NeedsOf(BuildingType.Stonecutter).Should().Be(new BuildingNeeds { Planks = 2, Stones = 0 });
        tables.NeedsOf(BuildingType.Forester).Should().Be(new BuildingNeeds { Planks = 2, Stones = 0 });
        tables.NeedsOf(BuildingType.Sawmill).Should().Be(new BuildingNeeds { Planks = 3, Stones = 2 });
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheFigureTablesOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();

        // peek:4501a1:548 (274 words, 2 for each row 0 to 0x88) and peek:4503c5:1024 (512 words, 2 for each figure byte).
        Fnv([.. tables.Figures.Bases.SelectMany(BitConverter.GetBytes)]).Should().Be(0x7A4340847303DFB6UL);
        Fnv([.. tables.Figures.Offsets.SelectMany(BitConverter.GetBytes)]).Should().Be(0x9074A7BD864B08BDUL);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheCarriedGoodFiguresOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();

        // The 27 words one for each good from 0x43f4b7 (the handler 0x43f8ae loads 0x43f4b7 and adds 2 * good, docs/rules/goods.md):
        // each word is the row of the figure bases in its high byte.
        tables
            .Figures.Carried.ToArray()
            .Should()
            .Equal([
                0x0000,
                0x3000,
                0x3500,
                0x3B00,
                0x4100,
                0x4600,
                0x4B00,
                0x1400,
                0x0700,
                0x5100,
                0x0800,
                0x1C00,
                0x1D00,
                0x1E00,
                0x1A00,
                0x1B00,
                0x6800,
                0x6D00,
                0x6500,
                0x6700,
                0x6B00,
                0x6A00,
                0x6600,
                0x6900,
                0x6C00,
                0x5700,
                0x5600,
            ]);
    }

    [TestMethod]
    public void TheCarriedGoodFiguresAreFoundByTheirAddress()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.CarriedFigureAddress) + 15] = 0x2a);

        ((int)ProgramTablesImporter.Import(exe).Figures.Carried[7])
            .Should()
            .Be(0x2a00, because: "the word of good 7 at the address plus 2 * 7");
    }

    [TestMethod]
    public void TheBoatmansFigureAddsAreFoundByTheirAddresses()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.BoatmanCarriedAddress) + 15] = 0x2a);

        var adds = ProgramTablesImporter.Import(exe).Get<BoatmanFigureAdds>(new Boatman());

        ((int)adds.Land).Should().Be(0x0100);
        ((int)adds.Rows).Should().Be(0x0200);
        ((int)adds.Carried[7]).Should().Be(0x2a00, because: "the word of good 7 at the address plus 2 * 7");
    }

    [TestMethod]
    public void TheWalkRowsAreFoundByTheirAddress()
    {
        var exe = Executable(bytes =>
        {
            for (var i = 0; i < RuleTables.WalkRowCount * RuleTables.WalkRowSize; i++)
            {
                bytes[FileOffset(ProgramTablesImporter.WalkRowAddress) + i] = (byte)(i * 7);
            }
        });

        var tables = ProgramTablesImporter.Import(exe);

        tables.WalkRows.Length.Should().Be(RuleTables.WalkRowCount * RuleTables.WalkRowSize);
        tables.WalkRows[19].Should().Be((byte)(19 * 7));
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheWalkRowsOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();

        // peek:4388ff:192 (24 rows of 8 bytes).
        Fnv(tables.WalkRows).Should().Be(0x6EFEA098351E0AF5UL);
    }

    [TestMethod]
    public void TheFrameRowsAreFoundByTheirAddress()
    {
        var exe = Executable(bytes =>
        {
            bytes[FileOffset(ProgramTablesImporter.FrameRowAddress) + 10] = 0xff;
            bytes[FileOffset(ProgramTablesImporter.FrameRowAddress) + 11] = 2;
        });

        var tables = ProgramTablesImporter.Import(exe);

        tables.Figures.FrameRows.Length.Should().Be(RuleTables.FrameRowCount);
        tables.Figures.FrameRow(10).Should().Be(-1, because: "a signed byte for the frame 10");
        tables.Figures.FrameRow(11).Should().Be(2);
#pragma warning disable MSTEST0032 // The assertion pins the constant to its value.
        ProgramTablesImporter.FrameRowAddress.Should().Be(0x43f402);
#pragma warning restore MSTEST0032
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheFrameRowsOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();

        // peek:43f402:181 (the bytes up to the carried goods' table at 0x43f4b7).
        Fnv([.. tables.Figures.FrameRows.Select(row => (byte)row)]).Should().Be(0x02AE63A4FDE36C2DUL);
    }

    [TestMethod]
    public void TheTablesOfTheRemovalAreFoundByTheirAddress()
    {
        var exe = Executable(bytes =>
        {
            for (var good = 0; good < ProgramTablesImporter.GoodSlots; good++)
            {
                bytes[FileOffset(ProgramTablesImporter.GoodKindAddress) + good] = (byte)(good % 3);
            }

            for (var length = 0; length < RuleTables.RoadCapacityCount; length++)
            {
                bytes[FileOffset(ProgramTablesImporter.RoadCapacityAddress) + length] = (byte)(length * 2);
            }
        });

        var tables = ProgramTablesImporter.Import(exe);

        // The kind byte of good g is g % 3: 0 counts low, 1 high, 2 in none.
        tables.FillCounterOf(TestCatalog.GoodOf(9)).Should().Be(FillCounter.Low);
        tables.FillCounterOf(TestCatalog.GoodOf(10)).Should().Be(FillCounter.High);
        tables.FillCounterOf(TestCatalog.GoodOf(11)).Should().Be(FillCounter.None);
        tables.RoadCapacities[5].Should().Be((byte)(5 * 2));
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheTablesOfTheRemovalOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();
        var kinds = ProgramTablesImporter.GoodKindBytes(TestProgram.OpenInstall().ReadAll(Install.Program));

        // peek:462d6d:32 (a byte for each of 32 goods) and peek:462acd:8 (a count for each of 8 length classes).
        Fnv(kinds).Should().Be(0x1C7E05E97572CBCBUL);
        Fnv(tables.RoadCapacities).Should().Be(0x6FC87DA442D34B9DUL);
        foreach (var entry in tables.Catalog.Goods)
        {
            var expected = kinds[entry.OriginalCode!.Value] switch
            {
                0 => FillCounter.Low,
                1 => FillCounter.High,
                _ => FillCounter.None,
            };
            entry.Counter.Should().Be(expected, because: $"the counter of {entry.Name}");
        }
    }

    [TestMethod]
    public void TheGoodClassesAndTheHandoutOrdersAreReadFromTheirAddresses()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables.ClassOfGood(Good.Plank).Should().Be(new GoodClass { Class = 1, Word = RequestWord.First });
        tables
            .ClassOfGood(Good.Stone)
            .Should()
            .BeNull(because: "a class byte of 0xff sends the good to storage at once");
        // The synthetic orders hold one step each: order 0 the class 1 of the first word and the good 8 (stock offset 14), order 1
        // the class 2 of the second word and the good 10 (offset 18), order 2 the class 3 of the first word and the good 12 (offset 22).
        Steps(tables.DistributionOrder(2))
            .Should()
            .Equal(new[] { "First 1: 8" }, because: "any other draw picks the first order");
        Steps(tables.DistributionOrder(0))
            .Should()
            .Equal(new[] { "Second 2: 10" }, because: "the draw 0 picks the second order");
        Steps(tables.DistributionOrder(1))
            .Should()
            .Equal(new[] { "First 3: 12" }, because: "the draw 1 picks the third");
        Steps(tables.DistributionOrder(8))
            .Should()
            .Equal(Steps(tables.DistributionOrder(0)), because: "the draw is taken to 0 to 7");
    }

    // A step as text: its request word, its class, and the goods it hands out.
    static string[] Steps(IEnumerable<DistributionStep> order) =>
        [
            .. order.Select(step =>
                $"{step.Class.Word} {step.Class.Class}: {string.Join(',', step.Goods.Select(TestCatalog.CodeOf))}"
            ),
        ];

    [TestMethod]
    public void AFoodStepOfTheTableNamesTheThreeFoodGoods()
    {
        var exe = Executable(bytes =>
        {
            bytes[FileOffset(ProgramTablesImporter.DistributionAddresses[0]) + 4] = 0xff;
            bytes[FileOffset(ProgramTablesImporter.DistributionAddresses[0]) + 5] = 0xff;
        });

        var tables = ProgramTablesImporter.Import(exe);

        Steps(tables.DistributionOrder(2)).Should().Equal(["First 1: 1,3,6"]);
    }

    [TestMethod]
    public void AnOrderWhoseStepNamesNoRequestWordIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.DistributionAddresses[0])] = 0x43);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("hand-out");
    }

    // The setting offsets in the order the player setup's routines store them (0x445716 to 0x4457e6): the words at +0x140 to +0x15a, then the
    // nine tool weights at -0x80 to -0x70.
    static readonly int[] AllSettingOffsets =
    [
        .. Enumerable.Range(0, 4).Select(i => 0x140 + 2 * i),
        .. Enumerable.Range(0, 5).Select(i => 0x148 + 2 * i),
        .. Enumerable.Range(0, 5).Select(i => 0x152 + 2 * i),
        .. Enumerable.Range(0, 9).Select(i => -0x80 + 2 * i),
    ];

    const int PlankRankAddress = 0x445752;
    const int MillRankAddress = 0x4457d4;
    const int PigRankAddress = 0x4457c6;

    [TestMethod]
    public void TheDistributionDefaultsAreTheWordsThePlayerSetupStoresAtEachSettingsOffset()
    {
        var defaults = ProgramTablesImporter.Import(Executable(_ => { })).DistributionDefaults;

        defaults.Count.Should().Be(23, because: "one word for each setting");
        defaults[DistributionSetting.ConstructionPlanks].Should().Be((ushort)0x9234);
        defaults[DistributionSetting.MillGrain].Should().Be((ushort)0x6d56);
        defaults[DistributionSetting.PigFarmGrain].Should().Be((ushort)0x6e57);
        defaults[DistributionSetting.GraniteMineFood]
            .Should()
            .Be((ushort)0x1100, because: "the first word of the first routine");
        defaults[DistributionSetting.PliersWeight]
            .Should()
            .Be((ushort)(0x1100 + 22), because: "the last word of the last routine");
    }

    [TestMethod]
    public void APlayerSetupThatDoesNotStoreItsWordAtTheMillsOffsetIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(MillRankAddress) + 10] = 0x5c);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void ThePigGrowthTableIsReadFromTheTableAtTheEndOfTheWork()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        var rates = tables.Get<PigFarmRates>(new PigFarmer());
        rates
            .Growth.ToArray()
            .Should()
            .Equal(
                new ushort[] { 0x0300, 0x0906, 0x0f0c, 0x1512, 0x1b18, 0x211e, 0x2724, 0x2d2a },
                because: "the eight words of the table"
            );
    }

    [TestMethod]
    public void APlayerSetupThatDoesNotStoreItsWordAtThePigFarmsOffsetIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(PigRankAddress) + 10] = 0x5c);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void TheJobAndToolEachBuildingAsksForAreReadFromItsHandler()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Get<WorkerRequest>(new Builder())
            .Should()
            .Be(new WorkerRequest { Job = Job.Of(7), Tool = TestCatalog.GoodOf(0x18) });
        tables
            .WorkerOf(BuildingType.Woodcutter)
            .Should()
            .Be(new WorkerRequest { Job = Job.Of(5), Tool = TestCatalog.GoodOf(5) });
        tables
            .WorkerOf(BuildingType.Stonecutter)
            .Should()
            .Be(new WorkerRequest { Job = Job.Of(7), Tool = TestCatalog.GoodOf(7) });
        tables.WorkerOf(BuildingType.Forester).Should().Be(new WorkerRequest { Job = Job.Of(8), Tool = Good.None });
        tables
            .WorkerOf(BuildingType.Sawmill)
            .Should()
            .Be(new WorkerRequest { Job = Job.Of(6), Tool = TestCatalog.GoodOf(20) });
        tables
            .WorkerOf(BuildingType.Castle)
            .Should()
            .BeNull(because: "the castle's handler asks for no worker of this kind");
    }

    [TestMethod]
    public void EachFoodBuildingAsksForTheJobAndToolItsHandlerLoads()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        foreach (
            var type in new[]
            {
                BuildingType.Fisher,
                BuildingType.Farm,
                BuildingType.Baker,
                BuildingType.Mill,
                BuildingType.PigFarm,
                BuildingType.Butcher,
            }
        )
        {
            tables
                .WorkerOf(type)
                .Should()
                .Be(
                    new WorkerRequest
                    {
                        Job = Job.Of(MadeJob(type)),
                        Tool = TestCatalog.GoodOf(TestCatalog.CodeOf(type) + 3),
                    },
                    because: $"type {type.Name}"
                );
        }
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheFoodBuildingsAskForTheWorkersOfTheOriginalsHandlers()
    {
        var tables = TestProgram.Tables();

        (BuildingType Type, int Job, int Tool, BuildingSize Size, int Planks, int Stones)[] expected =
        [
            (BuildingType.Fisher, 11, 18, BuildingSize.Small, 2, 0),
            (BuildingType.Farm, 14, 20, BuildingSize.Large, 4, 1),
            (BuildingType.Butcher, 13, 19, BuildingSize.Large, 2, 1),
            (BuildingType.PigFarm, 12, 0, BuildingSize.Large, 4, 1),
            (BuildingType.Mill, 15, 0, BuildingSize.Small, 3, 1),
            (BuildingType.Baker, 16, 0, BuildingSize.Large, 2, 1),
        ];
        foreach (var (type, job, tool, size, planks, stones) in expected)
        {
            tables
                .WorkerOf(type)
                .Should()
                .Be(
                    new WorkerRequest { Job = Job.Of(job), Tool = TestCatalog.GoodOf(tool) },
                    because: $"type {type.Name}"
                );
            tables.SizeOf(type).Should().Be(size, because: $"type {type.Name} size");
            tables.NeedsOf(type).Should().Be(new BuildingNeeds { Planks = planks, Stones = stones });
        }
    }

    [TestMethod]
    public void TheMilitaryTypesTakeTheirKnightRoomFromTheTableTheirHandlerLoads()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables.Catalog.Require(BuildingType.GuardHut).KnightRoom.Should().Be(5);
        tables.Catalog.Require(BuildingType.Watchtower).KnightRoom.Should().Be(6);
        tables.Catalog.Require(BuildingType.LargeCastle).KnightRoom.Should().Be(7);
        tables
            .Catalog.Require(BuildingType.Baker)
            .KnightRoom.Should()
            .Be(0, because: "a type that is no military building has no room");
        tables.Catalog.Require(BuildingType.LargeCastle).OriginalCode.Should().Be(0x16);
        tables
            .Catalog.Require(BuildingType.LargeCastle)
            .IsStorage.Should()
            .BeFalse(because: "the large castle is no storage");
        tables.Catalog.Require(BuildingType.Castle).IsStorage.Should().BeTrue();
    }

    [TestMethod]
    public void TheMilitaryDefaultsAreTheBytesAndTheWordThePlayerSetupStores()
    {
        var defaults = ProgramTablesImporter.Import(Executable(_ => { })).MilitaryDefaults;

        defaults[MilitarySetting.Attackers].Should().Be(0, because: "the setup stores no choice of attackers");
        defaults[MilitarySetting.CastleDefenders].Should().Be(3);
        for (var line = 0; line < MilitarySetting.Lines; line++)
        {
            defaults[MilitarySetting.Occupation(line)]
                .Should()
                .Be(line + 1, because: $"the high nibble of line {line}");
            defaults[MilitarySetting.Kept(line)].Should().Be(line, because: $"the low nibble of line {line}");
        }
    }

    [TestMethod]
    public void TheScanOfTheEnemyDistanceHoldsTheNodesOfTheEntriesTheWordsNameInThreeGroups()
    {
        var scan = ProgramTablesImporter.Import(Executable(_ => { })).EnemyScan;

        // The entries 1 to 3 of the spiral are the seed of the first group of six, 1,0, and its rotations 1,1 and 0,1; the entry 7 is the seed 2,0 and the entry 8 its rotation 2,2.
        scan.Offsets[0].Should().Equal((1, 0), (1, 1));
        scan.Offsets[1].Should().Equal((0, 1));
        scan.Offsets[2].Should().Equal((2, 0), (2, 2));
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheScanOfTheEnemyDistanceOfTheInstallHoldsTheNodesOfTheEmulatorsOffsets()
    {
        // The recording's node offsets (enemy-scan-offsets.txt): the column in the low 6 bits, the row from bit 7, on the map of 64 by 32.
        var line = File.ReadAllLines("enemy-scan-offsets.txt")
            .Single(l => l.StartsWith("width=", StringComparison.Ordinal));
        var nodes = line[(line.IndexOf("nodes=", StringComparison.Ordinal) + 6)..]
            .Split(',')
            .Select(int.Parse)
            .ToArray();
        (int, int) Of(int offset)
        {
            var (column, row) = (offset & 63, (offset >> 7) & 31);

            return (column < 32 ? column : column - 64, row < 16 ? row : row - 32);
        }

        var exe = TestProgram.OpenInstall().ReadAll(Install.Program);
        var words = Enumerable
            .Range(0, 93)
            .Select(i =>
                BitConverter.ToInt16(
                    ProgramTablesImporter.Slice(exe, ProgramTablesImporter.EnemyScanAddress, 186),
                    2 * i
                )
            )
            .ToArray();
        var expected = new List<List<(int, int)>> { new() };
        foreach (var word in words)
        {
            if (word < 0)
            {
                expected.Add([]);
            }
            else
            {
                expected[^1].Add(Of(nodes[word / 4]));
            }
        }

        var scan = ProgramTablesImporter.EnemyScanTable(exe);

        scan.Offsets.Select(group => group.Length).Should().Equal(60, 12, 18);
        for (var group = 0; group < EnemyScan.Groups; group++)
        {
            scan.Offsets[group]
                .Select(offset => ((offset.Dx + 32 + 64) % 64 - 32, (offset.Dy + 16 + 32) % 32 - 16))
                .Should()
                .Equal(expected[group], because: $"the group {group}");
        }
    }

    [TestMethod]
    public void AScanOfTheEnemyDistanceWithOnlyTwoGroupsIsRefused()
    {
        var exe = Executable(bytes =>
            BitConverter.GetBytes((short)-1).CopyTo(bytes, FileOffset(ProgramTablesImporter.EnemyScanAddress) + 6)
        );

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    public void TheBlowsOfAFightAreTheTablesOfTheProgram()
    {
        var blows = ProgramTablesImporter.Import(Executable(_ => { })).FightBlows;

        blows.Blow(3, 0).Should().Be(3, because: "the made-up sequence 3 starts with its number");
        blows.Blow(3, 1).Should().BeGreaterThanOrEqualTo(FightBlows.EndOfSequence, because: "and ends after it");
        blows.Choices(4).Should().Be(5);
        blows.Pose(2, 0).Should().Be(0x22);
    }

    [TestMethod]
    public void TheAvoidanceShapesOfTheRoadSearchAreTheTablesOfTheProgram()
    {
        var shapes = ProgramTablesImporter.Import(Executable(_ => { })).RoadAvoidance!;

        shapes.Farm.Should().HaveCount(49);
        shapes.Farm[10].Should().Be(10, because: "the made-up farm shape holds the index modulo 64");
        shapes.Forester.Should().HaveCount(169);
        shapes.Forester[10].Should().Be(11, because: "and the forester's holds the index plus one");
    }

    [TestMethod]
    public void AnAvoidanceShapeWithACostAboveTheGridCapIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.ForesterAvoidanceAddress) + 5] = 64);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheAvoidanceShapesOfTheInstallAreHexagonsOfCostsThatRiseToNineAtTheirCenters()
    {
        // The shapes of 0x46f6f1 and 0x46f722 read from Siedler1.exe (docs/rules/computer-roads.md, "Costs and layers"): each is a hexagon
        // of costs that rise toward the center node, 9 there, and the outermost nodes of the hexagon hold 7 (farm) and 4 (forester).
        var shapes = ProgramTablesImporter.RoadAvoidanceShapes(TestProgram.OpenInstall().ReadAll(Install.Program));

        shapes.Farm[3 * RoadAvoidance.FarmSide + 3].Should().Be(9);
        shapes.Farm[0].Should().Be(7);
        shapes.Forester[6 * RoadAvoidance.ForesterSide + 6].Should().Be(9);
        shapes.Forester[0].Should().Be(4);
    }

    [TestMethod]
    public void ABlowSequenceWithNoEndIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.FightSequenceAddress) + 1] = 0x01);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheBlowsOfAFightOfTheInstallAreTheTablesTheEmulatorsRunReads()
    {
        // The rows of 0x43217f read from Siedler1.exe (docs/rules/military-fight.md, "The blows"): 0xff ends a row, the bytes after it are
        // the next row's padding or its first entry.
        var blows = ProgramTablesImporter.FightBlowsTable(TestProgram.OpenInstall().ReadAll(Install.Program));

        int[] firstRow = [1, 2, 4, 2, 0, 2, 4, 2, 1, 0, 2, 2, 3, 0, 0, 0xff];
        int[] lastRow = [1, 4, 3, 2, 2, 1, 2, 0, 0, 4, 3, 0, 0xff];
        Enumerable.Range(0, firstRow.Length).Select(index => blows.Blow(0, index)).Should().Equal(firstRow);
        Enumerable.Range(0, lastRow.Length).Select(index => blows.Blow(7, index)).Should().Equal(lastRow);
        Enumerable.Range(0, FightBlows.Values).Select(blows.Choices).Should().Equal(10, 11, 14, 11, 10);
        Enumerable
            .Range(0, 10)
            .Select(pick => blows.Pose(0, pick))
            .Should()
            .Equal(0x18, 0x23, 0x29, 0x38, 0x43, 0x48, 0x53, 0x59, 0x64, 0x79);
        Enumerable
            .Range(0, 14)
            .Select(pick => blows.Pose(2, pick))
            .Should()
            .Equal(0x11, 0x12, 0x17, 0x21, 0x22, 0x26, 0x27, 0x62, 0x66, 0x67, 0x71, 0x72, 0x76, 0x77);
    }

    [TestMethod]
    public void APlayerSetupThatDoesNotStoreItsOccupationByteBeforeThePlayerBlockIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.OccupationStoreAddress + 8 + 7)] = 0x00);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    [DataRow((byte)0x50, DisplayName = "an occupation above 4")]
    [DataRow((byte)0x12, DisplayName = "a kept minimum above its occupation")]
    [DataRow((byte)0x05, DisplayName = "a kept minimum above 4")]
    public void APlayerSetupThatStoresAnOccupationOutsideTheRoomTableIsRefused(byte stored)
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.OccupationStoreAddress + 8 + 1)] = stored);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheMilitarySettingsOfTheInstallStartAtTheValuesOfThePlayerSetupAndTheRoomsOfTheTypesAreThePrograms()
    {
        var exe = TestProgram.OpenInstall().ReadAll(Install.Program);
        var defaults = ProgramTablesImporter.MilitaryDefaults(exe);

        MilitarySetting
            .All.Select(setting => (setting.Name, defaults[setting]))
            .Should()
            .Equal(
                ("attackers", 0),
                ("hinterland-occupation", 1),
                ("hinterland-kept", 0),
                ("third-line-occupation", 2),
                ("third-line-kept", 1),
                ("second-line-occupation", 3),
                ("second-line-kept", 2),
                ("front-line-occupation", 4),
                ("front-line-kept", 3),
                ("castle-defenders", 3)
            );
        var catalog = TestProgram.Tables().Catalog;
        catalog.Require(BuildingType.GuardHut).OccupationRoom.Should().Equal(1, 1, 2, 2, 3);
        catalog.Require(BuildingType.Watchtower).OccupationRoom.Should().Equal(1, 2, 3, 4, 6);
        catalog.Require(BuildingType.LargeCastle).OccupationRoom.Should().Equal(1, 3, 6, 9, 12);
    }

    [TestMethod]
    public void TheClaimOfEachTypeIsItsWeightRowReadByDistanceAndAMaskOfAnotherShapeIsRefused()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Catalog.Require(BuildingType.GuardHut)
            .Claim!.Weights.ToArray()
            .Should()
            .Equal([-1, -1, 7, 6, 5, 4, 3, 2, 1]);
        tables
            .Catalog.Require(BuildingType.LargeCastle)
            .Claim!.Weights.ToArray()
            .Should()
            .Equal([.. tables.Catalog.Require(BuildingType.Castle).Claim!.Weights]);

        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.ClaimMaskAddress) + 8 * 17 + 8] = 3);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        refusal.Message.Should().Contain("radius mask");
    }

    [TestMethod]
    public void EachTypeTakesItsWeightFromTheTableAt0x41e615()
    {
        var weights = HistoryEditionBuildingWeights.ByCode.ToArray();
        var tables = ProgramTablesImporter.Import(
            Executable(exe => weights.CopyTo(exe, FileOffset(ProgramTablesImporter.BuildingWeightAddress)))
        );

        foreach (var entry in tables.Catalog.Buildings.Where(entry => entry.OriginalCode is not null))
        {
            entry.Weight.Should().Be(weights[entry.OriginalCode!.Value], because: entry.Name);
        }

        tables.Catalog.Require(BuildingType.Castle).Weight.Should().Be(20);
    }

    [TestMethod]
    public void TheMilitaryTypesTakeTheirGoldRoomFromTheImmediateTheirHandlerLoadsAfterTheRoomTable()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables.Catalog.Require(BuildingType.GuardHut).GoldRoom.Should().Be(2);
        tables.Catalog.Require(BuildingType.Watchtower).GoldRoom.Should().Be(4);
        tables.Catalog.Require(BuildingType.LargeCastle).GoldRoom.Should().Be(8);
        tables
            .Catalog.Require(BuildingType.Baker)
            .GoldRoom.Should()
            .Be(0, because: "a type that is no military building has no room for gold");
    }

    [TestMethod]
    public void AProgramWhoseHandlerLoadsNoGoldRoomWhereExpectedIsRefused()
    {
        var exe = Executable(_ => { });
        exe[FileOffset(ProgramTablesImporter.KnightRoomTables[2].LoadAddress + ProgramTablesImporter.GoldRoomOffset)] =
            0x90;

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        refusal.Message.Should().Contain("0x42f0bf");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheMilitaryTypesOfTheInstallHoldGoldUpTo2And4And8()
    {
        var tables = TestProgram.Tables();

        tables.Catalog.Require(BuildingType.GuardHut).GoldRoom.Should().Be(2);
        tables.Catalog.Require(BuildingType.Watchtower).GoldRoom.Should().Be(4);
        tables.Catalog.Require(BuildingType.LargeCastle).GoldRoom.Should().Be(8);
    }

    [TestMethod]
    public void TheFourTargetTypesTakeTheirOfferFromTheClickAndTheReachFromTheCount()
    {
        var catalog = ProgramTablesImporter.Import(Executable(_ => { })).Catalog;

        catalog.Require(BuildingType.GuardHut).Attack.Should().Be(new AttackRule { Reach = 30, Offer = 4 });
        catalog.Require(BuildingType.Watchtower).Attack.Should().Be(new AttackRule { Reach = 30, Offer = 7 });
        catalog.Require(BuildingType.LargeCastle).Attack.Should().Be(new AttackRule { Reach = 30, Offer = 13 });
        catalog.Require(BuildingType.Castle).Attack.Should().Be(new AttackRule { Reach = 30, Offer = 21 });
        catalog.Require(BuildingType.Baker).Attack.Should().BeNull();
    }

    [TestMethod]
    public void AProgramWhoseCountEndsNoRingLimitWhereExpectedIsRefused()
    {
        var exe = Executable(_ => { });
        exe[FileOffset(ProgramTablesImporter.AttackReachAddress)] = 0x90;

        FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which.Message.Should()
            .Contain("0x4448ed");
    }

    [TestMethod]
    public void AProgramWhoseClickMovesNoOfferWhereExpectedIsRefused()
    {
        var exe = Executable(_ => { });
        exe[FileOffset(ProgramTablesImporter.AttackOffers[1].MoveAddress)] = 0x90;

        FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which.Message.Should()
            .Contain("0x443ea5");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheTargetTypesOfTheInstallOfferUpTo3And6And12And20Within32Rings()
    {
        var catalog = TestProgram.Tables().Catalog;

        catalog.Require(BuildingType.GuardHut).Attack.Should().Be(new AttackRule { Reach = 32, Offer = 3 });
        catalog.Require(BuildingType.Watchtower).Attack.Should().Be(new AttackRule { Reach = 32, Offer = 6 });
        catalog.Require(BuildingType.LargeCastle).Attack.Should().Be(new AttackRule { Reach = 32, Offer = 12 });
        catalog.Require(BuildingType.Castle).Attack.Should().Be(new AttackRule { Reach = 32, Offer = 20 });
    }

    [TestMethod]
    public void AProgramWhoseHandlerLoadsNoRoomTableWhereExpectedIsRefused()
    {
        var exe = Executable(_ => { });
        exe[FileOffset(ProgramTablesImporter.KnightRoomTables[1].LoadAddress)] = 0x90;

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        refusal.Message.Should().Contain("0x42f02d");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheMilitaryTypesOfTheInstallHaveTheSizesNeedsDoorsAndRoomsOfTheProgram()
    {
        var tables = TestProgram.Tables();

        (
            BuildingType Type,
            BuildingSize Size,
            int Planks,
            int Stones,
            int Door,
            int Room,
            int Early,
            int Late
        )[] expected =
        [
            (BuildingType.GuardHut, BuildingSize.Small, 1, 1, 18, 3, 0x1000, 0x1000),
            (BuildingType.Watchtower, BuildingSize.Large, 2, 3, 15, 6, 0x800, 0x556),
            (BuildingType.LargeCastle, BuildingSize.Large, 5, 5, 20, 12, 0x400, 0x2ab),
        ];
        foreach (var (type, size, planks, stones, door, room, early, late) in expected)
        {
            var entry = tables.Catalog.Require(type);
            entry.Size.Should().Be(size, because: type.Name);
            entry.Needs.Should().Be(new BuildingNeeds { Planks = planks, Stones = stones }, because: type.Name);
            ((int)entry.StandingDoor).Should().Be(door, because: type.Name);
            ((int)entry.ConstructingDoor).Should().Be(1, because: type.Name);
            entry.KnightRoom.Should().Be(room, because: type.Name);
            entry.EarlyBlowStep.Should().Be((ushort)early, because: type.Name);
            entry.LateBlowStep.Should().Be((ushort)late, because: type.Name);
            entry.Worker.Should().BeNull(because: type.Name);
        }

        tables.Catalog.Require(BuildingType.LargeCastle).SecondFigure.Should().BeTrue();
        tables.Catalog.Require(BuildingType.Watchtower).SecondFigure.Should().BeFalse();
        tables.Catalog.Require(BuildingType.GuardHut).Stones.Take(2).ToArray().Should().Equal([false, true]);
    }

    [TestMethod]
    public void TheToolmakersAndTheWeaponsmithsRequestsCarryASecondToolAndTheOthersNone()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables.WorkerOf(BuildingType.Toolmaker)!.SecondTool.Should().Be(TestCatalog.GoodOf(5));
        tables.WorkerOf(BuildingType.Weaponsmith)!.SecondTool.Should().Be(TestCatalog.GoodOf(6));
        tables.WorkerOf(BuildingType.Sawmill)!.SecondTool.Should().Be(Good.None);
        tables.WorkerOf(BuildingType.Toolmaker)!.Job.Should().Be(Job.Of(18));
    }

    [TestMethod]
    public void AHandlerThatLoadsNoSecondToolIsRefused()
    {
        var address = ProgramTablesImporter.WorkerRequestAddresses[0].Address;
        var exe = Executable(bytes => bytes[FileOffset(address) + 15] = 0x90);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        refusal.Message.Should().Contain("two tools");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheMiningTypesOfTheInstallHaveTheSizesNeedsDoorsWorkersAndToolsOfTheProgram()
    {
        var tables = TestProgram.Tables();

        (
            BuildingType Type,
            BuildingSize Size,
            int Planks,
            int Stones,
            int Door,
            int Job,
            int Tool,
            int Second
        )[] expected =
        [
            (BuildingType.GraniteMine, BuildingSize.Mine, 4, 1, 22, 9, 23, 0),
            (BuildingType.CoalMine, BuildingSize.Mine, 5, 0, 22, 9, 23, 0),
            (BuildingType.IronMine, BuildingSize.Mine, 5, 0, 22, 9, 23, 0),
            (BuildingType.GoldMine, BuildingSize.Mine, 5, 0, 22, 9, 23, 0),
            (BuildingType.IronSmelter, BuildingSize.Large, 3, 2, 15, 10, 0, 0),
            (BuildingType.GoldSmelter, BuildingSize.Large, 4, 1, 15, 10, 0, 0),
            (BuildingType.Toolmaker, BuildingSize.Large, 3, 3, 15, 18, 17, 22),
            (BuildingType.Weaponsmith, BuildingSize.Large, 2, 1, 10, 19, 17, 24),
        ];
        foreach (var (type, size, planks, stones, door, job, tool, second) in expected)
        {
            var entry = tables.Catalog.Require(type);
            entry.Size.Should().Be(size, because: type.Name);
            entry.Needs.Should().Be(new BuildingNeeds { Planks = planks, Stones = stones }, because: type.Name);
            ((int)entry.StandingDoor).Should().Be(door, because: type.Name);
            ((int)entry.ConstructingDoor).Should().Be(1, because: type.Name);
            entry.Worker!.Job.Should().Be(Job.Of(job), because: type.Name);
            entry.Worker.Tool.Should().Be(TestCatalog.GoodOf(tool), because: type.Name);
            entry.Worker.SecondTool.Should().Be(TestCatalog.GoodOf(second), because: type.Name);
        }

        tables.SizeOf(BuildingType.Castle).Should().Be(BuildingSize.None, because: "the castle is no mine");
        tables.Catalog.Require(BuildingType.Toolmaker).SecondFigure.Should().BeTrue();
    }

    // The type 3 and its job 17 as the program's tables and instructions have them (docs/rules/boat-builder.md): the size at 0x42d30a, the
    // needs at 0x449f1e, the door bytes at 0x43c92e and 0x43c94e, the blow steps at 0x43f106, the request at 0x42e45b, and the adds of the
    // figure handler at 0x4401ae, 0x4401cb, and 0x4401d6.
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheBoatBuilderOfTheInstallMatchesTheProgram()
    {
        var tables = TestProgram.Tables();

        var entry = tables.Catalog.Require(BuildingType.BoatBuilder);
        entry.OriginalCode.Should().Be(3);
        entry.Size.Should().Be(BuildingSize.Small);
        entry.Needs.Should().Be(new BuildingNeeds { Planks = 3, Stones = 0 });
        ((int)entry.StandingDoor).Should().Be(15);
        ((int)entry.ConstructingDoor).Should().Be(1);
        entry.EarlyBlowStep.Should().Be((ushort)0x1000);
        entry.LateBlowStep.Should().Be((ushort)0x800);
        entry.Worker!.Job.Should().Be(new BoatBuilder());
        entry.Worker.Tool.Should().Be(TestCatalog.GoodOf(17));
        entry.Worker.SecondTool.Should().Be(Good.None);
        tables
            .Get<FoodHutFigureAdds>(new BoatBuilder())
            .Should()
            .Be(
                new FoodHutFigureAdds
                {
                    Walk = 0x4e00,
                    Carrying = 0x5000,
                    Work = 0x4e80,
                }
            );
    }

    [TestMethod]
    public void TheCatalogHoldsTheTwentyFourBuildingTypesWithTheirCodesNamesAndEvidence()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Catalog.Buildings.Select(entry => entry.Name)
            .ToArray()
            .Should()
            .Equal([
                "baker",
                "boat-builder",
                "butcher",
                "castle",
                "coal-mine",
                "farm",
                "fisher-hut",
                "forester-hut",
                "gold-mine",
                "gold-smelter",
                "granite-mine",
                "guard-hut",
                "iron-mine",
                "iron-smelter",
                "large-castle",
                "mill",
                "pig-farm",
                "sawmill",
                "stonecutter-hut",
                "storehouse",
                "toolmaker",
                "watchtower",
                "weaponsmith",
                "woodcutter-hut",
            ]);
        tables.Catalog.Buildings.Count(entry => entry.OriginalCode is not null).Should().Be(24);
        tables.Catalog.Buildings.All(entry => !string.IsNullOrEmpty(entry.NameEvidence)).Should().BeTrue();
        tables.Catalog.Require(BuildingType.Woodcutter).OriginalCode.Should().Be(2);
        tables.Catalog.Require(BuildingType.Castle).OriginalCode.Should().Be(0x18);
    }

    [TestMethod]
    public void TheSecondFigureAndTheStorageOfATypeAreTheFactsTheProgramsRulesStateForItsCode()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        // The mask 0x4a0400 tests the codes 10, 17, 19, and 22 (0x43ceb4): the storehouse, the sawmill, the toolmaker, and the large castle.
        tables.TakesSecondFigure(BuildingType.Sawmill).Should().BeTrue();
        tables.TakesSecondFigure(BuildingType.Toolmaker).Should().BeTrue();
        tables.TakesSecondFigure(BuildingType.Weaponsmith).Should().BeFalse();
        tables.TakesSecondFigure(BuildingType.Storehouse).Should().BeTrue();
        tables.TakesSecondFigure(BuildingType.Woodcutter).Should().BeFalse();
        tables.TakesSecondFigure(BuildingType.Castle).Should().BeFalse();
        tables.IsStorage(BuildingType.Castle).Should().BeTrue();
        tables.IsStorage(BuildingType.Storehouse).Should().BeTrue();
        tables.IsStorage(BuildingType.Sawmill).Should().BeFalse();
    }

    [TestMethod]
    [DataRow(30)]
    [DataRow(28)]
    public void AHandlerThatAsksForAJobTheCatalogLacksIsRefused(int job)
    {
        var address = ProgramTablesImporter.WorkerRequestAddresses[0].Address;
        var exe = Executable(bytes => bytes[FileOffset(address) + 1] = (byte)job);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;

        refusal.Message.Should().Contain($"job {job}");
        refusal.Message.Should().Contain("no entry");
    }

    [TestMethod]
    public void TheCatalogHoldsTheJobsOfTheEngineWithTheirCodesNamesAndEvidence()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Catalog.Jobs.Select(entry => entry.Name)
            .ToArray()
            .Should()
            .Equal([.. Job.Ported.Select(job => job.Name).Order(StringComparer.Ordinal)]);
        // The engine's own job, the converter worker, has no number of the original (ADR 0022); every other job has one.
        tables
            .Catalog.Jobs.All(entry => entry.OriginalCode is not null || entry.Name == "converter-worker")
            .Should()
            .BeTrue();
        tables.Catalog.Require(new ConverterWorker()).OriginalCode.Should().BeNull();
        tables.Catalog.Jobs.All(entry => !string.IsNullOrEmpty(entry.NameEvidence)).Should().BeTrue();
        tables.Catalog.Require(new Woodcutter()).OriginalCode.Should().Be(5);
        tables.Catalog.Require(new CastleSettler()).OriginalCode.Should().Be(4);
        tables.Catalog.Require(new Knight(2)).OriginalCode.Should().Be(24);
        tables.Catalog.EntryOf(new UnportedJob(28)).Should().BeNull();
    }

    [TestMethod]
    public void AHandlerThatDoesNotLoadItsJobIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.BuilderRequestAddress)] = 0x31);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("worker");
    }

    [TestMethod]
    public void TheBuildersOrderOfMaterialsAndStepsOfBlowsAreReadForEachType()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        // The made-up order word of type t has the bit t % 5 set: a set bit means a stone.
        tables.StoneAt(BuildingType.Woodcutter, 2).Should().BeTrue();
        tables.StoneAt(BuildingType.Woodcutter, 0).Should().BeFalse();
        tables.StoneAt(BuildingType.Forester, 4).Should().BeTrue();
        // The made-up steps of type t are 0x100 * (2t + 1) before the progress word's top bit is set and one more after.
        ((int)tables.BlowStep(BuildingType.Woodcutter, late: false))
            .Should()
            .Be(0x500);
        ((int)tables.BlowStep(BuildingType.Woodcutter, late: true)).Should().Be(0x501);
        ((int)tables.BlowStep(BuildingType.Forester, late: false)).Should().Be(0x1300);
    }

    [TestMethod]
    public void TheBuildersFigureAddsAreReadFromItsHandlerAndItsStubIsChecked()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));
        tables
            .Get<BuilderFigureAdds>(new Builder())
            .Should()
            .Be(new BuilderFigureAdds { Walk = 0x1500, Work = 0x1580 });

        var stub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Builder.Number;
        var exe = Executable(bytes => bytes[FileOffset(stub)] = 0x90);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("builder");
    }

    [TestMethod]
    public void TheDiggersRequestAndFigureAddsAreReadFromTheHandlersAndHisStubIsChecked()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        // The made-up handler loads the job 5 and the tool word 0x24: the request is what the handler says, not the digger's own numbers.
        tables
            .Get<WorkerRequest>(new Digger())
            .Should()
            .Be(new WorkerRequest { Job = Job.Of(5), Tool = TestCatalog.GoodOf(18) });
        tables
            .Get<FigureAdds>(new Digger())
            .Should()
            .Be(
                new FigureAdds
                {
                    Walk = 0x1600,
                    Carrying = 0x1600,
                    Cutting = 0x1680,
                }
            );

        var stub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Digger.Number;
        var exe = Executable(bytes => bytes[FileOffset(stub)] = 0x90);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("digger");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheDiggersRequestAndFigureAddsOfTheInstallMatchTheEmulator()
    {
        // peek:42d52a:15 (mov eax, 2; mov [edi], eax; mov eax, 0x20; mov [edi+0x18], eax: the tool word halved is the good 16), and
        // peek:43fa87:100 (the handler: add word [edi+8], 0x380 at 0x43fade and 0x300 at 0x43fae9).
        var tables = TestProgram.Tables();

        tables
            .Get<WorkerRequest>(new Digger())
            .Should()
            .Be(new WorkerRequest { Job = new Digger(), Tool = TestCatalog.GoodOf(16) });
        ((int)tables.Get<FigureAdds>(new Digger()).Walk).Should().Be(0x300);
        ((int)tables.Get<FigureAdds>(new Digger()).Cutting).Should().Be(0x380);
    }

    [TestMethod]
    public void TheKnightsFightAddIsReadFromEachLevelsHandlerAndTheDyingFigureAddFromItsHandler()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        for (var level = 0; level <= Knight.LastLevel; level++)
        {
            tables
                .Get<FightFigureAdds>(new Knight(level))
                .Should()
                .Be(
                    new FightFigureAdds { Fight = (ushort)(0x7cd0 + 0x100 * level), Dying = 0x8700 },
                    because: $"level {level}"
                );
        }
    }

    [TestMethod]
    public void ADyingFigureHandlerTheStubOfItsJobDoesNotReachIsRefused()
    {
        var stub =
            ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * ProgramTablesImporter.DyingJob;
        var exe = Executable(bytes => bytes[FileOffset(stub)] = 0x90);

        FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which.Message.Should()
            .Contain("dying");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheKnightsFightAddsAndTheDyingFigureAddOfTheInstallAreTheProgramsImmediates()
    {
        // The disassembly of the handlers at 0x4404ab (the first level, 0x33 bytes a level): add word [edi+8], 0x7cd0 at 0x4404bd for a figure byte
        // from 0x80 below 0xc0 (after the sound call 0x440611), 0x7d90 at 0x4404c8 from 0xc0, 0x7800 at 0x4404d3 below 0x80; and the dying
        // figure's handler at 0x4405aa (the stub of job 27): add word [edi+8], 0x8700 at 0x440606.
        var tables = TestProgram.Tables();

        for (var level = 0; level <= Knight.LastLevel; level++)
        {
            tables
                .Get<FightFigureAdds>(new Knight(level))
                .Should()
                .Be(
                    new FightFigureAdds { Fight = (ushort)(0x7cd0 + 0x200 * level), Dying = 0x8700 },
                    because: $"level {level}"
                );
        }
    }

    [TestMethod]
    public void TheGeologistsRequestIsReadFromTheCodeOfHisClick()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        // The made-up code loads the job 20 and the tool word 0x30, as the click's code does: the request is what the code says.
        tables
            .Get<WorkerRequest>(new Geologist())
            .Should()
            .Be(new WorkerRequest { Job = Job.Of(Geologist.Number), Tool = TestCatalog.GoodOf(24) });

        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.GeologistRequestAddress)] = 0x31);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("0x42bdd6");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheGeologistsRequestOfTheInstallMatchesTheEmulator()
    {
        // peek:42bdd6:23 (mov eax, 0x14; mov [edi], eax; mov eax, 0x22; mov [edi+0x18], eax; mov eax, 0; mov [edi+0x1c], eax): the job 20
        // and the tool word 0x22, the good 17, which the builder's request names too.
        var tables = TestProgram.Tables();

        tables
            .Get<WorkerRequest>(new Geologist())
            .Should()
            .Be(new WorkerRequest { Job = new Geologist(), Tool = TestCatalog.GoodOf(17) });
    }

    [TestMethod]
    public void TheSawmillersFigureAddsAreReadFromHisHandlerAndHisStubIsChecked()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Get<SawmillerFigureAdds>(new Sawmiller())
            .Should()
            .Be(
                new SawmillerFigureAdds
                {
                    Walk = 0x1700,
                    Carrying = 0x1780,
                    Saw = 0x1800,
                }
            );

        var stub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Sawmiller.Number;
        var exe = Executable(bytes => bytes[FileOffset(stub)] = 0x90);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("sawmiller");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheSawmillersFigureAddsOfTheInstallMatchTheProgram()
    {
        // The handler of the stub of job 6 (0x43fc21, found by objdump of the program's instructions): add word [edi+8], 0x1580 at 0x43fca5
        // for a figure byte from 0x80, 0x1700 at 0x43fcc2 for the state 5 that lays the plank down next (byte 15 is 0xd), and 0xc00 at 0x43fccd
        // for the walk; the draw run of the recording (settler-draws.txt, sawmiller) draws with them.
        TestProgram
            .Tables()
            .Get<SawmillerFigureAdds>(new Sawmiller())
            .Should()
            .Be(
                new SawmillerFigureAdds
                {
                    Walk = 0xc00,
                    Carrying = 0x1700,
                    Saw = 0x1580,
                }
            );
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheMillersFigureAddsAndTheMillsRankStartOfTheInstallMatchTheProgram()
    {
        // The handler of the stub of job 15 (0x4400d3, read from the program's instructions): add word [edi+8], 0x4380 at 0x4400df for a
        // figure byte from 0x80, 0x4500 at 0x4400fc for the state 5 that lays the flour down next (byte 15 is 0xd), and 0x4300 at 0x440107
        // for the walk; the draw run of the recording (settler-draws.txt, miller) draws with them. The player setup 0x44579c stores
        // 0x7fee at +0x15a, whose high byte the mill's handler shifts for the rank of its request for grain.
        var tables = TestProgram.Tables();
        tables
            .Get<FoodHutFigureAdds>(new Miller())
            .Should()
            .Be(
                new FoodHutFigureAdds
                {
                    Walk = 0x4300,
                    Carrying = 0x4500,
                    Work = 0x4380,
                }
            );
        tables.DistributionDefaults[DistributionSetting.MillGrain].Should().Be((ushort)0x7fee);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EveryDistributionDefaultOfTheInstallIsTheWordOfTheTableOfTheRules()
    {
        // The 23 defaults the four setup routines store (docs/rules/distribution.md, the table of the settings), by stable name.
        var expected = new System.Collections.Generic.Dictionary<string, ushort>
        {
            ["granite-mine-food"] = 0x332c,
            ["coal-mine-food"] = 0xb31a,
            ["iron-mine-food"] = 0xb31a,
            ["gold-mine-food"] = 0xffdc,
            ["construction-planks"] = 0xffdc,
            ["boat-builder-planks"] = 0x0ccb,
            ["toolmaker-planks"] = 0x4cc2,
            ["toolmaker-iron"] = 0xb31a,
            ["weaponsmith-iron"] = 0xffdc,
            ["iron-smelter-coal"] = 0x7fee,
            ["gold-smelter-coal"] = 0xffdc,
            ["weaponsmith-coal"] = 0xccb0,
            ["pig-farm-grain"] = 0xffdc,
            ["mill-grain"] = 0x7fee,
            ["shovel-weight"] = 0x2661,
            ["hammer-weight"] = 0xffdc,
            ["fishing-rod-weight"] = 0x332c,
            ["butcher-knife-weight"] = 0x1996,
            ["scythe-weight"] = 0x332c,
            ["hatchet-weight"] = 0x6658,
            ["saw-weight"] = 0x7fee,
            ["pickaxe-weight"] = 0xb31a,
            ["pliers-weight"] = 0x1996,
        };
        var tables = TestProgram.Tables();

        tables.DistributionDefaults.Count.Should().Be(expected.Count);
        foreach (var (setting, _) in DistributionSetting.All)
        {
            tables.DistributionDefaults[setting].Should().Be(expected[setting.Name], because: setting.Name);
        }
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheBakersFigureAddsOfTheInstallMatchTheProgram()
    {
        // The handler of the stub of job 16 (0x440112, read from the program's instructions): add word [edi+8], 0x4880 at 0x44011e for a
        // figure byte from 0x80, 0x4a00 at 0x44013b for the state 5 that lays the bread down next (byte 15 is 0xd), and 0x4800 at 0x440146
        // for the walk; the draw run of the recording (settler-draws.txt, baker) draws with them.
        TestProgram
            .Tables()
            .Get<FoodHutFigureAdds>(new Baker())
            .Should()
            .Be(
                new FoodHutFigureAdds
                {
                    Walk = 0x4800,
                    Carrying = 0x4a00,
                    Work = 0x4880,
                }
            );
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void ThePigFarmersFigureAddsRankStartAndGrowthTableOfTheInstallMatchTheProgram()
    {
        // The handler of the stub of job 12 (0x43ff56, read from the program's instructions): add word [edi+8], 0x3280 at 0x43ff5d for a
        // figure byte from 0x80, 0x3400 at 0x43ff7a for the state 5 that lays the pig down next (byte 15 is 0xd), and 0x3200 at 0x43ff85
        // for the walk. The player setup 0x44579c stores 0xffdc at +0x158, whose high byte the pig farm's handler shifts for the rank of its
        // request for grain. The table at 0x433684 (peek:433684:16) holds eight words, the draw below which a pig grows at each held count.
        var tables = TestProgram.Tables();
        tables
            .Get<FoodHutFigureAdds>(new PigFarmer())
            .Should()
            .Be(
                new FoodHutFigureAdds
                {
                    Walk = 0x3200,
                    Carrying = 0x3400,
                    Work = 0x3280,
                }
            );
        var rates = tables.Get<PigFarmRates>(new PigFarmer());
        tables.DistributionDefaults[DistributionSetting.PigFarmGrain].Should().Be((ushort)0xffdc);
        rates.Growth.ToArray().Should().Equal([0, 6000, 8000, 10000, 11000, 12000, 13000, 14000]);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheButchersFigureAddsOfTheInstallMatchTheProgram()
    {
        // The handler of the stub of job 13 (0x43ff90, read from the program's instructions): add word [edi+8], 0x3780 at 0x43fff8 for a
        // figure byte from 0x80, 0x3a00 at 0x440015 for the state 5 that lays the meat down next (byte 15 is 0xd), and 0x3700 at 0x440020
        // for the walk; the draw run of the recording (settler-draws.txt, butcher) draws with them.
        TestProgram
            .Tables()
            .Get<FoodHutFigureAdds>(new Butcher())
            .Should()
            .Be(
                new FoodHutFigureAdds
                {
                    Walk = 0x3700,
                    Carrying = 0x3a00,
                    Work = 0x3780,
                }
            );
    }

    [TestMethod]
    public void TheBakersFigureAddsAreReadFromHisHandlerAndHisStubIsChecked()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Get<FoodHutFigureAdds>(new Baker())
            .Should()
            .Be(
                new FoodHutFigureAdds
                {
                    Walk = 0x1b00,
                    Carrying = 0x1b80,
                    Work = 0x1c00,
                }
            );

        var stub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Baker.Number;
        var exe = Executable(bytes => bytes[FileOffset(stub)] = 0x90);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("baker");
    }

    [TestMethod]
    public void TheButchersFigureAddsAreReadFromHisHandlerAndHisStubIsChecked()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Get<FoodHutFigureAdds>(new Butcher())
            .Should()
            .Be(
                new FoodHutFigureAdds
                {
                    Walk = 0x1b00,
                    Carrying = 0x1b80,
                    Work = 0x1c00,
                }
            );

        var stub = ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Butcher.Number;
        var exe = Executable(bytes => bytes[FileOffset(stub)] = 0x90);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("butcher");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheFillByteOfEveryGoodWithAClassIsTheByteOfTheRequestWordThatAsksForIt()
    {
        // peek:462d6d:32 (the kind table) and peek:464117:64 (the class table): one rule counts a good on its way, back, and in.
        var tables = TestProgram.Tables();
        for (var code = 1; code < TestCatalog.Names.Length; code++)
        {
            var good = TestCatalog.GoodOf(code);
            var expected = tables.ClassOfGood(good) is { } asked
                ? (asked.Word == RequestWord.First ? FillCounter.Low : FillCounter.High)
                : FillCounter.None;
            tables.FillCounterOf(good).Should().Be(expected, because: $"the fill byte of the good {code}");
        }
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheBuildersFigureAddsOfTheInstallMatchTheEmulator()
    {
        // peek:43faf4:120 (the handler: add word [edi+8], 0x580 at 0x43fb55 and 0x500 at 0x43fb60).
        TestProgram
            .Tables()
            .Get<BuilderFigureAdds>(new Builder())
            .Should()
            .Be(new BuilderFigureAdds { Walk = 0x500, Work = 0x580 });
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheWorkerRequestsAndTheBuildersTablesOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();

        // peek:42d5fc:15, peek:42d952:15, peek:42d994:15, peek:42d9d6:15, peek:42da18:15 (the handlers' job and tool words; the tool
        // word halved is the good whose stock word lies at 4 plus the word in the storage item), peek:43f0ba:48 (the order words), and
        // peek:43f0fa:96 (the steps).
        tables
            .Get<WorkerRequest>(new Builder())
            .Should()
            .Be(new WorkerRequest { Job = new Builder(), Tool = TestCatalog.GoodOf(17) });
        tables
            .WorkerOf(BuildingType.Woodcutter)
            .Should()
            .Be(new WorkerRequest { Job = new Woodcutter(), Tool = TestCatalog.GoodOf(21) });
        tables
            .WorkerOf(BuildingType.Stonecutter)
            .Should()
            .Be(new WorkerRequest { Job = Job.Of(7), Tool = TestCatalog.GoodOf(23) });
        tables.WorkerOf(BuildingType.Forester).Should().Be(new WorkerRequest { Job = Job.Of(8), Tool = Good.None });
        tables
            .WorkerOf(BuildingType.Sawmill)
            .Should()
            .Be(new WorkerRequest { Job = Job.Of(6), Tool = TestCatalog.GoodOf(22) });
        tables.StoneAt(BuildingType.Woodcutter, 0).Should().BeFalse();
        tables.StoneAt(BuildingType.Sawmill, 0).Should().BeFalse();
        tables.StoneAt(BuildingType.Sawmill, 1).Should().BeFalse();
        tables.StoneAt(BuildingType.Sawmill, 2).Should().BeTrue();
        tables.StoneAt(BuildingType.Sawmill, 3).Should().BeTrue();
        ((int)tables.BlowStep(BuildingType.Forester, late: false)).Should().Be(0x1000);
        ((int)tables.BlowStep(BuildingType.Forester, late: true)).Should().Be(0x1000);
        ((int)tables.BlowStep(BuildingType.Sawmill, late: false)).Should().Be(0x0800);
        ((int)tables.BlowStep(BuildingType.Sawmill, late: true)).Should().Be(0x0556);
    }

    [TestMethod]
    public void APlayerSetupThatDoesNotStoreItsWordAtTheRankOffsetIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(PlankRankAddress) + 10] = 0x5c);

        FluentActions.Invoking(() => ProgramTablesImporter.Import(exe)).Should().ThrowExactly<InvalidDataException>();
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheGoodClassesHandoutOrdersAndPlankRankStartOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();

        // peek:464117:64, peek:42a313:150 (the three orders of 12 steps), and peek:445752:16 (mov ax, 0xffdc, stored at +0x148).
        tables.ClassOfGood(Good.Plank).Should().Be(new GoodClass { Class = 1, Word = RequestWord.First });
        tables.ClassOfGood(Good.Stone).Should().Be(new GoodClass { Class = 4, Word = RequestWord.Second });
        var first = tables.DistributionOrder(2);
        var second = tables.DistributionOrder(0);
        var third = tables.DistributionOrder(1);
        (new[] { first.Length, second.Length, third.Length }).Should().Equal([12, 12, 12]);
        Steps(first.Take(2)).Should().Equal(["First 1: 8", "Second 4: 10"]);
        Steps(second.Take(1)).Should().Equal(["Second 4: 10"]);
        Steps(third.Take(1)).Should().Equal(["First 0: 1,3,6"]);
        tables.DistributionDefaults[DistributionSetting.ConstructionPlanks].Should().Be((ushort)0xffdc);
        // The whole class table (the class and request word of each of the 32 goods, the log's included) and all 36 steps of the three
        // orders, as text (the draws 0, 1, and 2 in turn): the digest is of that text built from the same peeks, decoded as the reader does.
        var table = ProgramTablesImporter.GoodClassTable(TestProgram.OpenInstall().ReadAll(Install.Program));
        var classes = table.Select(c => c is { } asked ? $"{asked.Word} {asked.Class}" : "storage");
        foreach (var entry in tables.Catalog.Goods)
        {
            entry.Request.Should().Be(table[entry.OriginalCode!.Value], because: $"the request of {entry.Name}");
        }

        var orders = Enumerable.Range(0, 3).SelectMany(draw => Steps(tables.DistributionOrder(draw)));
        Fnv(Encoding.UTF8.GetBytes(string.Join('|', classes) + "#" + string.Join('|', orders)))
            .Should()
            .Be(0xC2431101D4476AF0UL, because: "the class table and the three orders");
    }

    [TestMethod]
    public void TheTransportPrioritiesAreTheRanksTheDefaultOrderRoutineWrites()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables.TransportPriority(Good.Fish).Should().Be(26, because: "good 1");
        tables.TransportPriority(TestCatalog.GoodOf(26)).Should().Be(1, because: "good 26");
    }

    [TestMethod]
    public void TheCatalogHoldsTheOriginalsTwentySixGoodsWithTheirCodesNamesAndEvidence()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables.Catalog.Goods.Length.Should().Be(26);
        tables
            .Catalog.Goods.Select(good => good.OriginalCode!.Value)
            .Order()
            .ToArray()
            .Should()
            .Equal([.. Enumerable.Range(1, 26)]);
        tables.Catalog.EntryOf(TestCatalog.GoodOf(7))!.Name.Should().Be("log");
        tables.Catalog.EntryOf(new Good { Name = "iron-ore" })!.OriginalCode.Should().Be(11);
        tables
            .Catalog.Goods.All(good => !string.IsNullOrWhiteSpace(good.NameEvidence))
            .Should()
            .BeTrue(because: "each name cites evidence");
        tables
            .Catalog.Goods.Select(good => good.Name)
            .ToArray()
            .Should()
            .Equal(
                tables.Catalog.Goods.Select(good => good.Name).Order(StringComparer.Ordinal).ToArray(),
                because: "ordinal order of the stable names"
            );
    }

    [TestMethod]
    public void TheNameOfEachGoodInTheCatalogIsTheNameTheTestCatalogGivesItsCode()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        foreach (var entry in tables.Catalog.Goods)
        {
            entry.Name.Should().Be(TestCatalog.Names[entry.OriginalCode!.Value - 1]);
        }
    }

    // The handover counter and resource-1 counting the domain derived from a good's number before the entries stated them
    // (0x43c4ea, 0x462c8d): the oracle the importer's facts are compared with.
    static FillCounter OldHandover(int code) =>
        (code >= 9 ? code != 13 : code == 7) ? FillCounter.High : FillCounter.Low;

    [TestMethod]
    public void TheHandoverCounterAndResource1CountingOfEveryOriginalGoodAreThoseTheProgramsRoutinesTest()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        foreach (var code in Enumerable.Range(1, 26))
        {
            var good = TestCatalog.GoodOf(code);

            tables.HandoverCounterOf(good).Should().Be(OldHandover(code), because: $"the handover of the good {code}");
            tables
                .CountsAgainstResource1(good)
                .Should()
                .Be(code is 14 or 15, because: $"resource 1 of the good {code}");
        }
    }

    [TestMethod]
    public void EveryOriginalGoodCarriesTheLowThreeBitsOfItsCodeAsItsPushOutResidue()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        // The residue of the goods 1 to 26 in order: the push-out writes the good's code (0x46505a), and the road choice reads
        // its low three bits, so 8, 16, and 24 leave 0, and 6, 14, 22 and 7, 15, 23 leave the two values that are no direction.
        int[] residues = [1, 2, 3, 4, 5, 6, 7, 0, 1, 2, 3, 4, 5, 6, 7, 0, 1, 2, 3, 4, 5, 6, 7, 0, 1, 2];
        foreach (var code in Enumerable.Range(1, 26))
        {
            tables
                .PushOutResidue(TestCatalog.GoodOf(code))
                .Should()
                .Be(residues[code - 1], because: $"the push-out residue of the good {code}");
        }
    }

    [TestMethod]
    public void ADistributionStepThatNamesAGoodCodeWithNoEntryIsRefused()
    {
        var exe = Executable(bytes =>
            BitConverter
                .GetBytes((short)(2 * 30))
                .CopyTo(bytes, FileOffset(ProgramTablesImporter.DistributionAddresses[0]) + 4)
        );

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("good 31");
        refusal.Message.Should().Contain("no entry");
    }

    [TestMethod]
    public void AWorkersToolThatNamesAGoodCodeWithNoEntryIsRefused()
    {
        var address = ProgramTablesImporter.WorkerRequestAddresses[0].Address;
        var exe = Executable(bytes => BitConverter.GetBytes(2 * 40).CopyTo(bytes, FileOffset(address) + 8));

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("good 40");
        refusal.Message.Should().Contain("no entry");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void EveryRuleOfTheInstallReadsTheValueItReadBeforeForEachOfTheGoods()
    {
        var tables = TestProgram.Tables();
        var exe = TestProgram.OpenInstall().ReadAll(Install.Program);
        var kinds = ProgramTablesImporter.GoodKindBytes(exe);
        var classes = ProgramTablesImporter.GoodClassTable(exe);

        tables.Catalog.Goods.Length.Should().Be(26);
        foreach (var code in Enumerable.Range(1, 26))
        {
            var good = TestCatalog.GoodOf(code);

            tables.ClassOfGood(good).Should().Be(classes[code], because: $"the request of the good {code}");
            tables
                .FillCounterOf(good)
                .Should()
                .Be(
                    kinds[code] switch
                    {
                        0 => FillCounter.Low,
                        1 => FillCounter.High,
                        _ => FillCounter.None,
                    },
                    because: $"the counter of the good {code}"
                );
            tables.HandoverCounterOf(good).Should().Be(OldHandover(code), because: $"the handover of the good {code}");
            tables
                .CountsAgainstResource1(good)
                .Should()
                .Be(code is 14 or 15, because: $"resource 1 of the good {code}");
        }
    }

    [TestMethod]
    public void ADefaultOrderRoutineWithoutItsInstructionsIsRefused()
    {
        var exe = Executable(bytes =>
            bytes[
                FileOffset(ProgramTablesImporter.TransportPriorityAddress)
                    + ProgramTablesImporter.TransportPriorityStep * 4
            ] = 0x90
        );

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("transport priority table");
    }

    [TestMethod]
    public void AGoodsOrderRoutineWithoutItsInstructionsIsRefusedByItsOwnName()
    {
        var exe = Executable(bytes =>
            bytes[
                FileOffset(ProgramTablesImporter.GoodsOrderAddress) + ProgramTablesImporter.TransportPriorityStep * 4
            ] = 0x90
        );

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("goods order table").And.Contain("0x445643");
    }

    [TestMethod]
    public void ADefaultOrderWhoseRanksAreNotOneTo26EachOnceIsRefused()
    {
        var exe = Executable(bytes =>
            bytes[
                FileOffset(ProgramTablesImporter.TransportPriorityAddress)
                    + ProgramTablesImporter.TransportPriorityStep * 4
                    + 1
            ] = 26
        );

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("transport priority table");
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheTransportPrioritiesOfTheInstallMatchTheEmulator()
    {
        var tables = TestProgram.Tables();

        // The bytes 1 to 26 of the prio= line of the goods and remove verbs, which run 0x445570 at the game's start.
        Fnv(Enumerable.Range(1, 26).Select(code => (byte)tables.TransportPriority(TestCatalog.GoodOf(code))))
            .Should()
            .Be(0xBBF1449BF71E9134UL);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheFigureTablesHoldTheWordsTheDrawRoutineReadsUnaligned()
    {
        var tables = TestProgram.Tables();

        // 0x44fff3 reads a pair of words at 4 times the high byte of the figure word in the bases (0x4501a1, odd) and at 4
        // times its low byte in the offsets (0x4503c5, odd): the woodcutter's rows 0x0b (walk), 0x10 (way back with the log),
        // and 0x0f (felling), the carrier's row 0, and the offsets of the figure bytes 9 and 0.
        var bases = tables.Figures.Bases;
        var offsets = tables.Figures.Offsets;
        bases.AsSpan()[..2].ToArray().Should().Equal([0, 0]);
        bases.AsSpan()[(2 * 0x0b)..(2 * 0x0b + 2)].ToArray().Should().Equal([48, 54]);
        bases.AsSpan()[(2 * 0x0f)..(2 * 0x0f + 2)].ToArray().Should().Equal([272, -1]);
        bases.AsSpan()[(2 * 0x10)..(2 * 0x10 + 2)].ToArray().Should().Equal([48, 60]);
        offsets.AsSpan()[18..20].ToArray().Should().Equal([9, 1]);
        offsets.AsSpan()[..2].ToArray().Should().Equal([0, 0]);
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheWoodcuttersFigureWordsOfTheInstallAreThoseOfHisDrawHandler()
    {
        var adds = TestProgram.Tables().Get<FigureAdds>(new Woodcutter());

        // 0x43fb6b, the handler of job 5: add word [edi+8], imm16 at 0x43fc16 (walk), 0x43fc0b (way back with the log), 0x43fbe5 (figure byte from 0x80).
        adds.Should()
            .Be(
                new FigureAdds
                {
                    Walk = 0x0b00,
                    Carrying = 0x1000,
                    Cutting = 0x0e80,
                }
            );
    }

    [TestMethod]
    public void TheWoodcuttersFigureWordsAreTheImmediatesOfHisHandler()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Get<FigureAdds>(new Woodcutter())
            .Should()
            .Be(
                new FigureAdds
                {
                    Walk = 0x0b00,
                    Carrying = 0x1000,
                    Cutting = 0x0e80,
                }
            );
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheStonecuttersFigureWordsOfTheInstallAreThoseOfHisDrawHandler()
    {
        var adds = TestProgram.Tables().Get<FigureAdds>(new Stonecutter());

        // 0x43fcd8, the handler of job 7: add word [edi+8], imm16 at 0x43fd7d (walk), 0x43fd55 (way back with the stone), 0x43fd2f
        // (figure byte from 0x80).
        adds.Should()
            .Be(
                new FigureAdds
                {
                    Walk = 0x0d00,
                    Carrying = 0x1200,
                    Cutting = 0x1280,
                }
            );
    }

    [TestMethod]
    public void TheStonecuttersFigureWordsAreTheImmediatesOfHisHandler()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Get<FigureAdds>(new Stonecutter())
            .Should()
            .Be(
                new FigureAdds
                {
                    Walk = 0x0d00,
                    Carrying = 0x1200,
                    Cutting = 0x1280,
                }
            );
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheForestersFigureWordsOfTheInstallAreThoseOfHisDrawHandler()
    {
        var adds = TestProgram.Tables().Get<ForesterFigureAdds>(new Forester());

        // 0x43fd88, the handler of job 8: add word [edi+8], imm16 at 0x43fdea (walk) and 0x43fddf (figure byte from 0x80).
        adds.Should().Be(new ForesterFigureAdds { Walk = 0x0e00, Work = 0x1080 });
    }

    [TestMethod]
    public void TheForestersFigureWordsAreTheImmediatesOfHisHandler()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Get<ForesterFigureAdds>(new Forester())
            .Should()
            .Be(new ForesterFigureAdds { Walk = 0x0e00, Work = 0x1080 });
    }

    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheFarmersFigureWordsOfTheInstallAreThoseOfHisDrawHandler()
    {
        var adds = TestProgram.Tables().Get<FarmerFigureAdds>(new Farmer());

        // 0x44002b, the handler of job 14: add word [edi+8], imm16 at 0x4400c8 (walk), 0x4400bd (the way back with the grain), 0x44003c
        // (sowing, figure byte from 0x80), and 0x440097 (harvest).
        adds.Should()
            .Be(
                new FarmerFigureAdds
                {
                    Walk = 0x3d00,
                    Carrying = 0x4000,
                    Sow = 0x3d80,
                    Harvest = 0x3e80,
                }
            );
    }

    [TestMethod]
    public void TheFarmersFigureWordsAreTheImmediatesOfHisHandler()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Get<FarmerFigureAdds>(new Farmer())
            .Should()
            .Be(
                new FarmerFigureAdds
                {
                    Walk = 0x3d00,
                    Carrying = 0x4000,
                    Sow = 0x3d80,
                    Harvest = 0x3e80,
                }
            );
    }

    [TestMethod]
    public void AForestersStubThatJumpsElsewhereIsRefused()
    {
        var exe = Executable(bytes =>
            bytes[
                FileOffset(ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Forester.Number)
                    + 1
            ] ^= 1
        );

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("forester");
    }

    [TestMethod]
    public void AStonecuttersStepBackThatAddsOtherThanHisWayBackIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.StonecutterStepBackAddress) + 5] ^= 1);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("figure");
    }

    [TestMethod]
    public void TheFigureWordsOfTheFisherAreTheImmediatesOfHisHandler()
    {
        var tables = ProgramTablesImporter.Import(Executable(_ => { }));

        tables
            .Get<FisherFigureAdds>(new Fisher())
            .Should()
            .Be(
                new FisherFigureAdds
                {
                    Walk = 0x2c00,
                    Carrying = 0x2f00,
                    High = 0x2c80,
                    HighFacing = 0x2d80,
                }
            );
    }

    [TestMethod]
    public void AStubOfTheFisherThatJumpsElsewhereIsRefused()
    {
        var exe = Executable(bytes =>
            bytes[
                FileOffset(ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Fisher.Number) + 1
            ] ^= 1
        );

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("fisher");
    }

    [TestMethod]
    public void AJobWhoseDataNoModuleReadsIsAnErrorOfTheLoad()
    {
        var exe = Executable(_ => { });
        var modules = JobTablesRegistry.Modules().Where(module => module.Job is not Builder).ToArray();

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe, modules))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("no tables module read");
        refusal.Message.Should().Contain("Builder");
    }

    [TestMethod]
    public void AHandlerOtherThanTheJobsIsRefused()
    {
        var exe = Executable(bytes =>
            bytes[
                FileOffset(ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Woodcutter.Number)
                    + 1
            ] ^= 1
        );

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("figure");
        refusal.Message.Should().Contain("woodcutter");
    }

    [TestMethod]
    public void AHandlerWithoutItsAddInstructionIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.WoodcutterCarryingAddress)] = 0x90);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("figure");
    }

    [TestMethod]
    public void ADrawRoutineThatLoadsOtherTablesIsRefused()
    {
        var exe = Executable(bytes => bytes[FileOffset(ProgramTablesImporter.FigureOffsetLoadAddress) + 2] ^= 1);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("figure");
    }

    // The file signatures of a PE32 executable: "MZ" at the file's start and "PE\0\0" (0x4550 as a little-endian word) at the
    // offset e_lfanew that the word at 0x3c holds (the Microsoft PE format specification).
    [TestMethod]
    public void ALongFileWithAWrongMzSignatureIsRefusedAsNoExecutable()
    {
        var exe = Executable(bytes => bytes[1] = (byte)'z');

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Be("Siedler1.exe is no PE executable.");
    }

    [TestMethod]
    public void ALongFileWithAWrongPeSignatureIsRefusedAsNoExecutable()
    {
        var exe = Executable(bytes => bytes[0x40 + 2] = (byte)'X');

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Be("Siedler1.exe is no PE executable.");
    }

    // The hand-out order of a storage ends at a negative word and holds at most one step for each of the 26 goods in each of the two
    // request words: 2 * 26 = 52 steps (hand arithmetic). A list of 53 valid steps never ends, so step 52 is the first one refused.
    [TestMethod]
    public void AnOrderListWithNoTerminatingWordIsRefusedAtItsFiftyThirdStep()
    {
        var exe = Executable(bytes =>
        {
            for (var step = 0; step < 53; step++)
            {
                byte[] code = [0x42, 0, 1, 0, 2, 0];
                code.CopyTo(bytes, FileOffset(ProgramTablesImporter.DistributionAddresses[0]) + 6 * step);
            }
        });

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal
            .Message.Should()
            .Be("Siedler1.exe holds no order of the storage's hand-out at 0x42a313: step 52 is no step.");
    }

    // The routine at 0x445752 starts with mov ax, imm16 (0x66 0xb8, docs/rules/construction-materials.md); another first byte is another
    // routine, and the message names the address and what the code no longer does.
    [TestMethod]
    public void APlayerSetupThatDoesNotLoadItsWordIsRefusedAtTheFirstInstruction()
    {
        var exe = Executable(bytes => bytes[FileOffset(PlankRankAddress)] = 0x90);

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal
            .Message.Should()
            .Be(
                "Siedler1.exe holds no figure routine as expected: the code at 0x445752 no longer loads the word of the player's default."
            );
    }

    [TestMethod]
    public void AStonecuttersStubThatJumpsElsewhereIsRefused()
    {
        var exe = Executable(bytes =>
            bytes[
                FileOffset(
                    ProgramTablesImporter.JobStubAddress + ProgramTablesImporter.JobStubSize * Stonecutter.Number
                ) + 1
            ] ^= 1
        );

        var refusal = FluentActions
            .Invoking(() => ProgramTablesImporter.Import(exe))
            .Should()
            .ThrowExactly<InvalidDataException>()
            .Which;
        refusal.Message.Should().Contain("no longer jumps to the stonecutter's handler");
    }

    // Made-up waiting-carrier tables: phase word i is 0x100 * i + 7, figure word i is 0x8800 + i, and offset byte k is 3 * k (mod 256).
    // Hand arithmetic: phase 15 = 0x0f07; figure 127 = 0x887f; offset 127 = 381 mod 256 = 125; offset 43 = 129, a signed byte of -127.
    [TestMethod]
    public void TheWaitingCarriersTablesAreReadFromAMadeUpExecutable()
    {
        var exe = Executable(bytes =>
        {
            for (var i = 0; i < RuleTables.IdlePhaseCount; i++)
            {
                BitConverter
                    .GetBytes((short)(0x100 * i + 7))
                    .CopyTo(bytes, FileOffset(ProgramTablesImporter.IdlePhaseAddress) + 2 * i);
            }

            for (var i = 0; i < RuleTables.IdleFigureCount; i++)
            {
                BitConverter
                    .GetBytes(unchecked((short)(0x8800 + i)))
                    .CopyTo(bytes, FileOffset(ProgramTablesImporter.IdleFigureAddress) + 2 * i);
            }

            for (var k = 0; k < RuleTables.IdleOffsetCount; k++)
            {
                bytes[FileOffset(ProgramTablesImporter.IdleOffsetAddress) + k] = (byte)(3 * k);
            }
        });

        var tables = ProgramTablesImporter.Import(exe);

        var figures = tables.Figures;
        figures.IdlePhases.Length.Should().Be(RuleTables.IdlePhaseCount);
        figures.IdlePhases[0].Should().Be((short)7);
        figures.IdlePhases[15].Should().Be((short)0x0f07);
        figures.IdleFigures.Length.Should().Be(RuleTables.IdleFigureCount);
        figures.IdleFigures[0].Should().Be(unchecked((short)0x8800));
        figures.IdleFigures[127].Should().Be(unchecked((short)0x887f));
        figures.IdleOffsets.Length.Should().Be(RuleTables.IdleOffsetCount);
        figures.IdleOffsets[0].Should().Be((sbyte)0);
        figures.IdleOffsets[43].Should().Be((sbyte)-127);
        figures.IdleOffsets[127].Should().Be((sbyte)125);
    }

    static ulong Fnv(IEnumerable<byte> bytes) => bytes.Aggregate(FnvOffset, (hash, value) => (hash ^ value) * FnvPrime);

    // The waiting carriers' tables of the reference build (0x44d87d, 0x44d89d, 0x674923): the first phase word, the first
    // figure word (row 0x88), and the offsets of a node whose road runs north and south (directions 2 and 5, bits 0x24).
    [TestMethod]
    [TestCategory(Needs.Install)]
    public void TheWaitingCarriersTablesAreReadFromTheProgram()
    {
        var tables = TestProgram.Tables();

        var figures = tables.Figures;
        ((int)figures.IdlePhases[0]).Should().Be(0x0240);
        figures.IdleFigures[0].Should().Be(unchecked((short)0x8800));
        figures.IdleOffsets[2 * 0x24].Should().Be((sbyte)2);
        figures.IdleOffsets[2 * 0x24 + 1].Should().Be((sbyte)1);
        // The row 0x88 of the figure bases, the last before the figure offsets: the base 192 and no second figure.
        figures.Bases.AsSpan()[(2 * 0x88)..(2 * 0x88 + 2)].ToArray().Should().Equal([192, -1]);
    }
}
