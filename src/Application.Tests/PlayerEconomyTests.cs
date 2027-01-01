using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// Every player of the game places a castle and builds on its own land (INV-0020: each command kind applies for every player by the
// rule of player 0). The games run on made-up tables (ConstructionTables) on a flat grass map of 64 by 64 nodes. The first tests use
// the castle of ConstructionWorld at 15,5 for player 0 and its copy 32 rows south at 15,37 for player 1. The mirror tests put four
// players on one row, 16 columns apart: the map is a torus and flat, so a shift of 16 columns is the mirror image that maps each
// player's ground and neighbors onto the next player's.
[TestClass]
public sealed class PlayerEconomyTests
{
    static readonly MapSize Size = MapSize.Offered[2];

    const int South = 32;

    static GameStart Setup(int players) =>
        new() { Players = [.. Enumerable.Range(0, players).Select(player => new PlayerSetup { Player = player })] };

    static Game NewGame(int players, bool handsOutGoods = false) =>
        GameBench.Create(
            ConstructionTables.Tables(),
            GameBench.Flat(Size),
            handsOutGoods: handsOutGoods,
            setup: Setup(players)
        );

    static Command Cmd(
        Game game,
        int player,
        int kind,
        int x,
        int y,
        int[]? directions = null,
        BuildingType? building = null,
        int? value = null,
        DistributionSetting? setting = null,
        MilitarySetting? military = null
    ) =>
        new()
        {
            Tick = game.TickCount,
            Player = player,
            Kind = kind,
            X = x,
            Y = y,
            Directions = directions,
            Building = building,
            Value = value,
            Setting = setting,
            Military = military,
        };

    // Applies the command at once, with no pass, and tells whether the game applied it.
    static bool Apply(
        Game game,
        int player,
        int kind,
        int x,
        int y,
        int[]? directions = null,
        BuildingType? building = null,
        int? value = null,
        DistributionSetting? setting = null,
        MilitarySetting? military = null
    )
    {
        var revision = game.Revision;
        game.Enqueue(Cmd(game, player, kind, x, y, directions, building, value, setting, military));
        game.ApplyCommands();

        return game.Revision > revision;
    }

    // The player's castle at 15,5 shifted by the rows.
    static void Castle(Game game, int player, int rows)
    {
        Apply(game, player, CommandKind.PlaceCastle, 15, 5 + rows).Should().BeTrue();
    }

    [TestMethod]
    public void Player1PlacesACastleWhilePlayer0sStandsAndASecondOneIsRefused()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);

        Apply(game, 1, CommandKind.PlaceCastle, 15, 5 + South).Should().BeTrue();

        game.Players.HasCastle(1).Should().BeTrue();
        game.Players.CastleOf(0)!.Value.X.Should().Be(15);
        game.Players.CastleOf(1)!.Value.Y.Should().Be(5 + South);
        game.Buildings.Count(b => b.Type == BuildingType.Castle && b.Player == 1).Should().Be(1);
        game.Settlers.Where(s => s.Player == 1)
            .Should()
            .NotBeEmpty(because: "the castle's first settlers are player 1's");
        game.Flags.Count(flag => !flag.IsFree && flag.Player == 1)
            .Should()
            .Be(1, because: "the castle's flag is player 1's");

        var revision = game.Revision;
        Apply(game, 1, CommandKind.PlaceCastle, 40, 5 + South).Should().BeFalse(because: "a player has one castle");
        game.Revision.Should().Be(revision);
        game.Players.CastleOf(1)!.Value.X.Should().Be(15);
    }

    [TestMethod]
    public void Player1sCastleMakesItsKnightsPlayer1sAndLeavesPlayer0sCountsAsTheyWere()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        var zero = (Knights: (int[])game.Players.KnightsAt[0].Clone(), Strength: game.Players.Strength[0]);

        Castle(game, 1, South);

        var knights = game.Settlers.Where(s => s.Player == 1 && s.Job is Knight).ToList();
        knights.Should().NotBeEmpty();
        game.Settlers.Count(s => s.Player == 1).Should().Be(game.Settlers.Count(s => s.Player == 0));
        game.Players.KnightsAt[1][0].Should().Be(knights.Count);
        game.Players.Strength[1].Should().Be(knights.Count);
        game.Players.KnightsAt[0].Should().Equal(zero.Knights);
        game.Players.Strength[0].Should().Be(zero.Strength);
    }

    [TestMethod]
    public void ACastlePlacedWhileASettlerSlotIsFreeRecordsPlaceCastleForEachOfItsSettlers()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        ((SettlerTable)game.Settlers).Free(5);
        var freed = game.History.SettlerId(5);

        Castle(game, 1, South);

        game.History.SettlerId(5).Should().NotBe(freed, because: "the freed slot's new settler is a new thing");

        var slots = Enumerable.Range(0, game.Settlers.Count).Where(slot => game.Settlers[slot].Player == 1).ToList();
        slots.Should().HaveCount(game.Settlers.Count(s => s.Player == 0) + 1, because: "player 0's freed slot is gone");
        slots.Should().Contain(5, because: "the first settler took the freed slot");
        foreach (var slot in slots)
        {
            game.History.EventsOf(game.History.SettlerId(slot))
                .Should()
                .Contain(e => e.Type == EventType.PlaceCastle, because: $"settler {slot} is the castle's");
        }
    }

    [TestMethod]
    public void ASettingOfPlayer1ChangesOnlyPlayer1sWordsAndPlayer0sStayAsTheyWere()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        Castle(game, 1, South);
        var setting = DistributionSetting.GraniteMineFood;
        var word = game.Settings.Word(setting);
        var step = game.Settings.Step(setting) == 3 ? 4 : 3;

        Apply(game, 1, CommandKind.SetSetting, 0, 0, value: step, setting: setting).Should().BeTrue();

        game.SettingsOf(1).Step(setting).Should().Be(step);
        game.Settings.Word(setting).Should().Be(word, because: "player 0's words are its own");
        game.SettingsOf(0).Changed().Should().BeEmpty();
        game.SettingsOf(1).Changed().Should().ContainSingle();

        Apply(game, 0, CommandKind.SetSetting, 0, 0, value: step, setting: setting)
            .Should()
            .BeTrue(because: "the same command is player 0's to give");

        game.Settings.Step(setting).Should().Be(step);
    }

    [TestMethod]
    public void AMilitarySettingOfPlayer1ChangesOnlyPlayer1sMilitarySetting()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        Castle(game, 1, South);
        var setting = MilitarySetting.Occupation(1);
        var before = game.Players.Military[0].Value(setting);
        var value = before == 2 ? 3 : 2;

        Apply(game, 1, CommandKind.SetSetting, 0, 0, value: value, military: setting).Should().BeTrue();

        game.Players.Military[1].Value(setting).Should().Be(value);
        game.Players.Military[0].Value(setting).Should().Be(before);
        game.Players.Military[1].Changed().Should().ContainSingle();
        game.Players.Military[0].Changed().Should().BeEmpty();
        game.SettingsOf(1).Changed().Should().BeEmpty(because: "a military setting is no distribution word");
    }

    [TestMethod]
    public void ASettingOfAPlayerOutsideTheGameIsRefusedWithNoChange()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        var revision = game.Revision;

        Apply(game, 2, CommandKind.SetSetting, 0, 0, value: 3, setting: DistributionSetting.GraniteMineFood)
            .Should()
            .BeFalse();
        Apply(game, 4, CommandKind.SetSetting, 0, 0, value: 3, setting: DistributionSetting.GraniteMineFood)
            .Should()
            .BeFalse();

        game.Revision.Should().Be(revision);
        game.Settings.Changed().Should().BeEmpty();
    }

    // The sawmill needs 3 planks and 2 stones, the third and fourth material being stones (as SawmillSiteTests has it).
    static RuleTables SawmillTables()
    {
        var needs = new byte[2 * TestCatalog.BuildingSlots];
        needs[2 * TestCatalog.CodeOf(BuildingType.Sawmill)] = 3;
        needs[(2 * TestCatalog.CodeOf(BuildingType.Sawmill)) + 1] = 2;
        var order = new ushort[TestCatalog.BuildingSlots];
        order[TestCatalog.CodeOf(BuildingType.Sawmill)] = 0x000c;

        return ConstructionTables.Tables(needs: needs, materialOrder: order);
    }

    [TestMethod]
    public void ASitesRequestStartsFromThePlankSettingOfItsOwnPlayer()
    {
        var game = GameBench.Create(SawmillTables(), GameBench.Flat(Size), setup: Setup(2));
        Castle(game, 0, 0);
        Castle(game, 1, South);
        Lay(game, 0, 0);
        Lay(game, 1, South);
        var setting = DistributionSetting.ConstructionPlanks;
        Apply(game, 1, CommandKind.SetSetting, 0, 0, value: 5, setting: setting).Should().BeTrue();
        var sites = game.Flags.Where(flag => !flag.IsFree && flag.X == 15 && flag.Y is 9 or 9 + South).ToList();
        sites.Should().HaveCount(2);

        for (var tick = 0; tick < 200 && sites.Any(flag => flag.RequestOf(RequestWord.First).Rank == 0); tick++)
        {
            game.Tick();
        }

        game.SettingsOf(1).Rank(setting).Should().BeLessThan(game.Settings.Rank(setting));
        var ranks = sites.ToDictionary(flag => flag.Player, flag => (int)flag.RequestOf(RequestWord.First).Rank);
        ranks[0].Should().Be(0x3e, because: "player 0 keeps the default start");
        ranks[1].Should().BeLessThan(ranks[0], because: "player 1's lower plank setting starts its request lower");
    }

    [TestMethod]
    public void ASiteOfPlayer0RefusesPlayer1sCastle()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        var revision = game.Revision;

        Apply(game, 1, CommandKind.PlaceCastle, 20, 5).Should().BeFalse();

        game.Revision.Should().Be(revision);
        game.Players.HasCastle(1).Should().BeFalse();
    }

    [TestMethod]
    [DataRow(4)]
    [DataRow(-1)]
    [DataRow(2)]
    public void ACommandOfAPlayerOutsideTheGameIsRefusedWithNoChange(int player)
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        var digest = (game.Settlers.Count, game.Buildings.Count, game.Flags.Count);
        var revision = game.Revision;

        foreach (var kind in new[] { CommandKind.PlaceCastle, CommandKind.PlaceFlag, CommandKind.PlaceBuilding })
        {
            Apply(game, player, kind, 40, 5 + South, building: BuildingType.Sawmill).Should().BeFalse();
        }

        Apply(game, player, CommandKind.BuildRoad, 16, 6, [0, 0]).Should().BeFalse();
        Apply(game, player, CommandKind.RemoveFlag, 16, 6).Should().BeFalse();
        Apply(game, player, CommandKind.SendGeologist, 16, 6).Should().BeFalse();
        Apply(game, player, CommandKind.Attack, 20, 20, value: 1).Should().BeFalse();
        game.Revision.Should().Be(revision);
        (game.Settlers.Count, game.Buildings.Count, game.Flags.Count).Should().Be(digest);
    }

    // The flags and roads of ConstructionWorld that matter here, of player 0 or 1: the castle's flag joins the flag two steps east
    // (16,6 and 18,6), and a sawmill's site at 14,8 has its flag at 15,9, which a road joins to the castle's flag.
    static void Lay(Game game, int player, int rows, BuildingType? type = null)
    {
        Apply(game, player, CommandKind.PlaceFlag, 18, 6 + rows).Should().BeTrue();
        Apply(game, player, CommandKind.BuildRoad, 16, 6 + rows, [0, 0]).Should().BeTrue();
        Apply(game, player, CommandKind.PlaceFlag, 15, 9 + rows).Should().BeTrue();
        Apply(game, player, CommandKind.BuildRoad, 16, 6 + rows, [2, 2, 2, 3]).Should().BeTrue();
        game.StorageOf(player).Add(ConstructionTables.DiggerTool);
        Apply(game, player, CommandKind.PlaceBuilding, 14, 8 + rows, building: type ?? BuildingType.Sawmill)
            .Should()
            .BeTrue();
    }

    [TestMethod]
    public void Player1BuildsASawmillOnItsOwnLandFromItsOwnCastle()
    {
        // The sawmill needs 3 planks and 2 stones, the third and fourth material being stones (as SawmillSiteTests has it).
        var needs = new byte[2 * TestCatalog.BuildingSlots];
        needs[2 * TestCatalog.CodeOf(BuildingType.Sawmill)] = 3;
        needs[(2 * TestCatalog.CodeOf(BuildingType.Sawmill)) + 1] = 2;
        var order = new ushort[TestCatalog.BuildingSlots];
        order[TestCatalog.CodeOf(BuildingType.Sawmill)] = 0x000c;
        var game = GameBench.Create(
            ConstructionTables.Tables(needs: needs, materialOrder: order),
            GameBench.Flat(Size),
            handsOutGoods: true,
            setup: Setup(2)
        );
        Castle(game, 0, 0);
        Castle(game, 1, South);
        for (var count = 0; count < 5; count++)
        {
            game.StorageOf(1).Add(Good.Plank);
            game.StorageOf(1).Add(Good.Stone);
        }

        var planks = (Zero: game.StorageOf(0).Count(Good.Plank), One: game.StorageOf(1).Count(Good.Plank));
        var stones = (Zero: game.StorageOf(0).Count(Good.Stone), One: game.StorageOf(1).Count(Good.Stone));
        Lay(game, 1, South);
        var site = game.Buildings.Single(b => b.Type == BuildingType.Sawmill);
        site.Player.Should().Be(1);
        site.Constructing.Should().BeTrue();
        game.Flags.Single(flag => !flag.IsFree && flag.X == 15 && flag.Y == 9 + South).Player.Should().Be(1);
        // The ground is uneven: the node lies two below the site's height, so the digger has work.
        game.Map.At(14, 8 + South).Height = site.Site!.TargetHeight - 2;

        for (var tick = 0; tick < 60000 && site.Constructing; tick++)
        {
            game.Tick();
        }

        site.Constructing.Should().BeFalse(because: "the builder and the goods of player 1's castle build the site");
        game.StorageOf(1).Count(Good.Plank).Should().BeLessThan(planks.One);
        game.StorageOf(1).Count(Good.Stone).Should().BeLessThan(stones.One);
        game.StorageOf(0).Count(Good.Plank).Should().Be(planks.Zero);
        game.StorageOf(0).Count(Good.Stone).Should().Be(stones.Zero);
        game.Settlers.Where(s => s.Player == 0 && s.Job is Builder or Digger)
            .Should()
            .OnlyContain(s => s.Activity is WaitsInCastle, because: "no worker of player 0 left its castle");
    }

    [TestMethod]
    public void ThePlayer1CommandsOnPlayer0sLandAreRefusedWithNoChange()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        Castle(game, 1, South);
        Apply(game, 0, CommandKind.PlaceFlag, 18, 6).Should().BeTrue();
        var revision = game.Revision;

        Apply(game, 1, CommandKind.PlaceFlag, 12, 5).Should().BeFalse(because: "the node is player 0's");
        Apply(game, 1, CommandKind.BuildRoad, 16, 6, [0, 0]).Should().BeFalse(because: "the flag is player 0's");
        Apply(game, 1, CommandKind.PlaceBuilding, 14, 8, building: BuildingType.Sawmill)
            .Should()
            .BeFalse(because: "the site is player 0's");
        game.Revision.Should().Be(revision);

        Apply(game, 0, CommandKind.PlaceFlag, 12, 5)
            .Should()
            .BeTrue(because: "the same commands are player 0's to give");
        Apply(game, 0, CommandKind.BuildRoad, 16, 6, [0, 0]).Should().BeTrue();
        Apply(game, 0, CommandKind.PlaceBuilding, 14, 8, building: BuildingType.Sawmill).Should().BeTrue();
    }

    // What of player 0's ground the rows above the middle of the map hold: its nodes' roads and objects, its flags, and its roads.
    static string Ground(Game game) =>
        string.Join(
            ';',
            Enumerable
                .Range(0, South * Size.Width)
                .Select(index =>
                    $"{index}:{game.Map.At(index).Object.Code}:{string.Concat(Enumerable.Range(0, 6).Select(d => game.Map.At(index).Roads.Has(d) ? '1' : '0'))}"
                )
                .Concat(
                    game.Flags.Where(flag => !flag.IsFree && flag.Player == 0).Select(flag => $"f{flag.X},{flag.Y}")
                )
                .Concat(game.Buildings.Where(b => !b.IsFree && b.Player == 0).Select(b => $"b{b.Type.Name}{b.X},{b.Y}"))
        );

    [TestMethod]
    public void Player1CannotTakeDownPlayer0sFlagRoadOrBuildingAndItsOwnRoadLeavesPlayer0sAsTheyWere()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        Castle(game, 1, South);
        Lay(game, 0, 0, BuildingType.Woodcutter);
        Apply(game, 0, CommandKind.PlaceFlag, 12, 8).Should().BeTrue();
        Lay(game, 1, South, BuildingType.Woodcutter);
        var before = Ground(game);
        var revision = game.Revision;

        Apply(game, 1, CommandKind.RemoveFlag, 12, 8).Should().BeFalse(because: "the flag is player 0's");
        Apply(game, 1, CommandKind.RemoveRoad, 17, 6).Should().BeFalse(because: "the road is player 0's");
        Apply(game, 1, CommandKind.RemoveBuilding, 14, 8).Should().BeFalse(because: "the building is player 0's");
        Apply(game, 1, CommandKind.BuildRoad, 12, 8, [0, 0]).Should().BeFalse(because: "the flag is player 0's");
        game.Revision.Should().Be(revision);
        Ground(game).Should().Be(before);

        Apply(game, 1, CommandKind.RemoveRoad, 17, 6 + South).Should().BeTrue(because: "the road is player 1's");

        Ground(game).Should().Be(before);
        game.Network.Roads.Count.Should().Be(3, because: "player 0's two roads and player 1's other road stand");

        Apply(game, 0, CommandKind.RemoveFlag, 12, 8).Should().BeTrue(because: "player 0 takes down its own flag");
        Apply(game, 0, CommandKind.RemoveRoad, 17, 6).Should().BeTrue(because: "player 0 takes down its own road");
        Apply(game, 0, CommandKind.RemoveBuilding, 14, 8)
            .Should()
            .BeTrue(because: "player 0 takes down its own building");
    }

    // ----- INV-0020: the mirror test -----

    const int Players = 4;

    // Where the four players' castles stand and which cell of the map is each player's quarter: the cell of player 0 shifted by the
    // difference of the castles. The map is flat and wraps, so a shift is a mirror image.
    sealed class Quarters
    {
        // Four players on one row, 16 columns apart: the next player's land lies near the hut east of each castle.
        public static Quarters Row { get; } =
            new()
            {
                CastleX = [8, 24, 40, 56],
                CastleY = [20, 20, 20, 20],
                CellWidth = 16,
                CellHeight = 64,
            };

        // Two columns and two rows, 32 apart: no player's land touches another's.
        public static Quarters Grid { get; } =
            new()
            {
                CastleX = [8, 40, 8, 40],
                CastleY = [16, 16, 48, 48],
                CellWidth = 32,
                CellHeight = 32,
            };

        public required int[] CastleX { get; init; }

        public required int[] CastleY { get; init; }

        public required int CellWidth { get; init; }

        public required int CellHeight { get; init; }

        public (int X, int Y) Shift(int player) => (CastleX[player] - CastleX[0], CastleY[player] - CastleY[0]);

        // The hut's weight settles the border with the next player's land, where castles alone would weigh the same on both sides and the
        // lower number would take the node: at 4 columns east no node of the row's ground is held by two players alike.
        public int HutX(int player) => CastleX[player] + 4;
    }

    static int Wrap(int x) => ((x % Size.Width) + Size.Width) % Size.Width;

    static int WrapY(int y) => ((y % Size.Height) + Size.Height) % Size.Height;

    // Four players with their castles, each with a guard hut with two knights 4 columns east of its castle: on the row the hut's enemy
    // distance is 3 (the next player's land lies in the first group around it), so the next player's hut is a target of each player's
    // attack.
    static Game FourPlayers(Quarters q, bool castles)
    {
        var game = NewGame(Players);
        if (!castles)
        {
            return game;
        }

        for (var player = 0; player < Players; player++)
        {
            Apply(game, player, CommandKind.PlaceCastle, q.CastleX[player], q.CastleY[player]).Should().BeTrue();
        }

        for (var player = 0; player < Players; player++)
        {
            game.PlaceFinishedBuilding(BuildingType.GuardHut, q.HutX(player), q.CastleY[player], player)
                .Should()
                .BeTrue();
            game.StandKnightsInBuilding(q.HutX(player), q.CastleY[player], [new Knight(0), new Knight(0)])
                .Should()
                .BeNull();
            for (var line = 0; line < 4; line++)
            {
                game.Players.Military[player].TrySet(MilitarySetting.Occupation(line), 4).Should().BeTrue();
                game.Players.Military[player].TrySet(MilitarySetting.Kept(line), 0).Should().BeTrue();
            }
        }

        foreach (var hut in game.Buildings.Where(b => b.Type == BuildingType.GuardHut))
        {
            hut.EnemyDistance.Should().Be(3, because: "the next player's land lies in the first group around the hut");
        }

        return game;
    }

    // What the game holds of the player's ground and things, with every column counted from the player's own castle column and every
    // owner counted from the player: the ground is the player's quarter of the map.
    static string Print(Game game, Quarters q, int player)
    {
        var (shiftX, shiftY) = q.Shift(player);
        var lines = new List<string>();
        for (var y = 0; y < q.CellHeight; y++)
        {
            for (var column = 0; column < q.CellWidth; column++)
            {
                var node = game.Map.At(Wrap(shiftX + column), WrapY(shiftY + y));
                var owner = node.Owner.IsNobody ? -1 : (node.Owner.PlayerNumber - player + Players) % Players;
                var roads = string.Concat(Enumerable.Range(0, 6).Select(d => node.Roads.Has(d) ? '1' : '0'));
                lines.Add($"n{column},{y}:{owner}:{node.Object.Code}:{roads}:{node.Height}");
            }
        }

        lines.AddRange(
            game.Buildings.Where(b => !b.IsFree && b.Player == player)
                .Select(b =>
                    $"b{b.Type.Name}:{Wrap(b.X - shiftX)},{WrapY(b.Y - shiftY)}:{b.Constructing}:{b.Occupied}:{b.EnemyDistance}:{b.Knights.Count}:{b.UnderAttack}"
                )
        );
        lines.AddRange(
            game.Flags.Where(flag => !flag.IsFree && flag.Player == player)
                .Select(flag => $"f{Wrap(flag.X - shiftX)},{WrapY(flag.Y - shiftY)}")
        );
        lines.AddRange(
            game.Settlers.Where(s => s.Player == player)
                .Select(s => $"s{s.Job}:{s.Activity.GetType().Name}:{Wrap(s.X - shiftX)},{WrapY(s.Y - shiftY)}")
        );
        lines.Add($"leaving{game.LeavingCountOf(player)}");
        lines.Add($"castle{game.Players.HasCastle(player)}");
        lines.AddRange(
            new[] { Good.Plank, Good.Stone, Good.Log }.Select(good =>
                $"stock{good.Name}{game.StorageOf(player).Count(good)}"
            )
        );

        lines.Sort(StringComparer.Ordinal);

        return string.Join('\n', lines);
    }

    // Each player's change by the commands of one tick is the mirror image of player 0's: the ground was mirrored before the tick, the
    // tick changed player 0's, and the prints of the four players are alike right after it.
    static void TheTickChangesEachPlayerAsItChangesPlayer0(Game game, Quarters q, Func<int, Command> command)
    {
        var before = Enumerable.Range(0, Players).Select(player => Print(game, q, player)).ToList();
        for (var player = 1; player < Players; player++)
        {
            before[player]
                .Should()
                .Be(
                    before[0],
                    because: $"the ground of player {player} mirrors player 0's: {Diff(before[player], before[0])}"
                );
        }

        for (var player = 0; player < Players; player++)
        {
            game.Enqueue(command(player));
        }

        var applied = game.AppliedCommands.Count;
        game.Tick();

        game.AppliedCommands.Count.Should().Be(applied + Players, because: "each player's command applies");
        var after = Enumerable.Range(0, Players).Select(player => Print(game, q, player)).ToList();
        after[0].Should().NotBe(before[0], because: "the commands changed player 0's side");
        for (var player = 1; player < Players; player++)
        {
            after[player]
                .Should()
                .Be(
                    after[0],
                    because: $"the change of player {player} is the mirror image of player 0's: {Diff(after[player], after[0])}"
                );
        }
    }

    // The lines the two prints do not share, for the message of a failed comparison.
    static string Diff(string a, string b)
    {
        var (first, second) = (a.Split('\n'), b.Split('\n'));

        return string.Join(
            " | ",
            first
                .Except(second)
                .Select(line => "+" + line)
                .Concat(second.Except(first).Select(line => "-" + line))
                .Take(12)
        );
    }

    static Command At(
        Game game,
        Quarters q,
        int player,
        int kind,
        int dx,
        int dy,
        int[]? directions = null,
        BuildingType? type = null
    ) => Cmd(game, player, kind, Wrap(q.CastleX[player] + dx), WrapY(q.CastleY[player] + dy), directions, type);

    // Applies the command at the offset from each player's castle, for each player in turn, and expects each to apply.
    static void ForEachPlayer(
        Game game,
        Quarters q,
        int kind,
        int dx,
        int dy,
        int[]? directions = null,
        BuildingType? building = null
    )
    {
        for (var player = 0; player < Players; player++)
        {
            Apply(game, player, kind, q.CastleX[player] + dx, q.CastleY[player] + dy, directions, building)
                .Should()
                .BeTrue();
        }
    }

    // The flag a prep puts 3 columns east of the castle's flag (the flag is south-east of the castle).
    static void Flag(Game game, Quarters q) => ForEachPlayer(game, q, CommandKind.PlaceFlag, 3, 1);

    static void Road(Game game, Quarters q) => ForEachPlayer(game, q, CommandKind.BuildRoad, 1, 1, [0, 0]);

    static void Site(Game game, Quarters q) =>
        ForEachPlayer(game, q, CommandKind.PlaceBuilding, -4, -2, building: BuildingType.Woodcutter);

    [TestMethod]
    public void TheCastlesOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Grid;
        var game = FourPlayers(q, castles: false);

        TheTickChangesEachPlayerAsItChangesPlayer0(
            game,
            q,
            player => Cmd(game, player, CommandKind.PlaceCastle, q.CastleX[player], q.CastleY[player])
        );
    }

    [TestMethod]
    public void TheFlagsOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);

        TheTickChangesEachPlayerAsItChangesPlayer0(game, q, player => At(game, q, player, CommandKind.PlaceFlag, 4, 4));
    }

    [TestMethod]
    public void TheRoadsOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);
        Flag(game, q);

        TheTickChangesEachPlayerAsItChangesPlayer0(
            game,
            q,
            player => At(game, q, player, CommandKind.BuildRoad, 1, 1, [0, 0])
        );
    }

    [TestMethod]
    public void TheTakenInRoadsOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);
        // A road east from the castle's flag to the hut's, and a flag south of its second step, which the road passes.
        ForEachPlayer(game, q, CommandKind.BuildRoad, 1, 1, [0, 0, 0, 0]);
        ForEachPlayer(game, q, CommandKind.PlaceFlag, 3, 2);

        TheTickChangesEachPlayerAsItChangesPlayer0(
            game,
            q,
            player => At(game, q, player, CommandKind.TakeInRoads, 3, 2)
        );
    }

    [TestMethod]
    public void TheBuildingSitesOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);

        TheTickChangesEachPlayerAsItChangesPlayer0(
            game,
            q,
            player => At(game, q, player, CommandKind.PlaceBuilding, -4, -2, type: BuildingType.Sawmill)
        );
    }

    [TestMethod]
    public void TheFlagRemovalsOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);
        Flag(game, q);

        TheTickChangesEachPlayerAsItChangesPlayer0(
            game,
            q,
            player => At(game, q, player, CommandKind.RemoveFlag, 3, 1)
        );
    }

    [TestMethod]
    public void TheBuildingRemovalsOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);
        Site(game, q);

        TheTickChangesEachPlayerAsItChangesPlayer0(
            game,
            q,
            player => At(game, q, player, CommandKind.RemoveBuilding, -4, -2)
        );
    }

    [TestMethod]
    public void TheRoadRemovalsOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);
        Flag(game, q);
        Road(game, q);

        TheTickChangesEachPlayerAsItChangesPlayer0(
            game,
            q,
            player => At(game, q, player, CommandKind.RemoveRoad, 2, 1)
        );
    }

    [TestMethod]
    public void TheGeologistsOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);
        Flag(game, q);
        Road(game, q);
        // Each castle's list of waiting settlers names a geologist once its settlers have taken their first turn.
        for (
            var tick = 0;
            tick < 400 && Enumerable.Range(0, Players).Any(p => game.WaitingSlotOf(p, new Geologist()) is null);
            tick++
        )
        {
            game.Tick();
        }

        TheTickChangesEachPlayerAsItChangesPlayer0(
            game,
            q,
            player => At(game, q, player, CommandKind.SendGeologist, 3, 1)
        );
    }

    // The slots and the keeper of the player's castle: his state with its good and the destination flag counted from the castle, and his node counted the same
    // way: the two parts of the carry-out.
    static string[] CarryOut(Game game, Quarters q, int player)
    {
        var (shiftX, shiftY) = q.Shift(player);
        string Bound(int? flag) =>
            flag is { } slot ? $"{Wrap(game.Flags[slot].X - shiftX)},{WrapY(game.Flags[slot].Y - shiftY)}" : "none";
        var storage = game.StorageOf(player);
        var keeper = game.Settlers.First(settler => settler.Player == player && settler.Job is CastleSettler);
        var carried = keeper.Activity switch
        {
            StepsOutWithGood { Good: var good, Destination: var to } => $"{good.Name}>{Bound(to)}",
            PutsDownGood { Good: var good, Destination: var to } => $"{good.Name}>{Bound(to)}",
            _ => "",
        };
        var slots = new[] { storage.FirstOutstanding, storage.SecondOutstanding }.Select(slot =>
            slot.IsFree ? "-" : $"{slot.Good.Name}>{Bound(slot.Destination)}"
        );
        return
        [
            string.Join(' ', slots),
            $"{keeper.Activity.GetType().Name} {carried} {Wrap(keeper.X - shiftX)},{WrapY(keeper.Y - shiftY)}",
        ];
    }

    // INV-0020: one rule for the storages of every player. The turns of the tables are staggered by slot, so a player's step can come some ticks after
    // another's: each part of the carry-out is compared as the row of its changes.
    [TestMethod]
    public void TheHandOutsOfFourPlayersAreCarriedOutAlike()
    {
        var q = Quarters.Grid;
        var game = NewGame(Players, handsOutGoods: true);
        ForEachPlayer(game, q, CommandKind.PlaceCastle, 0, 0);
        for (var player = 0; player < Players; player++)
        {
            for (var plank = 0; plank < 20; plank++)
            {
                game.StorageOf(player).Add(Good.Plank);
            }
        }

        Flag(game, q);
        Road(game, q);
        ForEachPlayer(game, q, CommandKind.PlaceBuilding, 2, 0, building: BuildingType.Forester);
        var changes = Enumerable
            .Range(0, Players)
            .Select(player => CarryOut(game, q, player).Select(part => new List<string> { part }).ToList())
            .ToList();

        for (var tick = 0; tick < 1000; tick++)
        {
            game.Tick();
            for (var player = 0; player < Players; player++)
            {
                foreach (var (row, part) in changes[player].Zip(CarryOut(game, q, player)))
                {
                    if (row[^1] != part)
                    {
                        row.Add(part);
                    }
                }
            }
        }

        int Laid(int player) =>
            game.History.Events.All.Count(e =>
                e.Type == EventType.PutGood && e.Thing == game.History.FlagId(game.StorageOf(player).FlagSlot)
            );
        Laid(0).Should().Be(2, because: "the keeper carried the forester's two planks out");
        for (var player = 1; player < Players; player++)
        {
            Laid(player).Should().Be(Laid(0));
            for (var part = 0; part < changes[0].Count; part++)
            {
                changes[player]
                    [part]
                    .Should()
                    .Equal(changes[0][part], because: $"player {player}'s storage works as player 0's");
            }
        }
    }

    // INV-0020: the keeper of every player holds the node of his flag while he stands on it, the one with the settler slot 0 too. A settler who walks to
    // the flag from the next node of the road waits there (the frame of a blocked step west) until the keeper has gone back in.
    [TestMethod]
    public void ASettlerBoundForTheFlagOfEachOfFourPlayersWaitsWhileTheKeeperStandsOnIt()
    {
        const int BlockedWest = 0x51 + 3;
        var q = Quarters.Grid;
        // A step takes longer than the 16 passes between two turns of a settler, so the walker has a turn while the keeper is on the flag.
        var game = GameBench.Create(
            ConstructionTables.Tables(stepTime: 200),
            GameBench.Flat(Size),
            setup: Setup(Players)
        );
        ForEachPlayer(game, q, CommandKind.PlaceCastle, 0, 0);
        Flag(game, q);
        Road(game, q);
        var keepers = new Settler[Players];
        for (var player = 0; player < Players; player++)
        {
            keepers[player] = game.Settlers.First(s => s.Player == player && s.Job is CastleSettler);
            game.StorageOf(player).PutOutstanding(Good.Plank, null);
        }

        var walkers = new Settler?[Players];
        var seen = Enumerable.Range(0, Players).Select(_ => new HashSet<string>()).ToArray();
        for (var tick = 0; tick < 2000; tick++)
        {
            game.Tick();
            for (var player = 0; player < Players; player++)
            {
                var (flagX, flagY) = (q.CastleX[player] + 1, q.CastleY[player] + 1);
                if ((keepers[player].X, keepers[player].Y) != (flagX, flagY))
                {
                    continue;
                }

                if (walkers[player] is not { } walker)
                {
                    walker = game.Settlers[game.StandKnight(flagX + 1, flagY, player)];
                    walker.Activity = new Walks { Errand = new ToStorage(), Heading = Heading.Facing(0) };
                    walkers[player] = walker;
                }
                else if (walker.X == flagX)
                {
                    seen[player].Add("on the flag");
                }
                else if (walker.Frame == BlockedWest)
                {
                    seen[player].Add("waits");
                }
            }
        }

        for (var player = 0; player < Players; player++)
        {
            seen[player].Should().Equal(["waits"], because: $"the keeper of player {player} stands on the flag");
        }
    }

    [TestMethod]
    public void TheAttacksOfFourPlayersInOneTickAreMirrorImages()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);

        // Each player's attack goes against the hut of the next player (the neighbor to the east; the last one's is the first's).
        TheTickChangesEachPlayerAsItChangesPlayer0(
            game,
            q,
            player => Cmd(game, player, CommandKind.Attack, q.HutX((player + 1) % Players), q.CastleY[0], value: 1)
        );
    }

    // Adds the goods and the jobless settlers to the player's castle, sends the recruit command, and tells the knights made
    // (-1 where the command was refused).
    static int Recruited(Game game, int player, int count, int swords, int shields, int jobless)
    {
        var stock = game.StorageOf(player);
        stock.Add(Good.Sword, swords);
        stock.Add(Good.Shield, shields);
        for (var i = 0; i < jobless; i++)
        {
            ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), player, 0, 0, 0, new WaitsInCastle()));
        }

        var knights = game.Settlers.Count(s => s.Player == player && s.Job is Knight { Level: 0 });
        var made = game.Players.KnightsAt[player][0];
        var applied = Apply(game, player, CommandKind.Recruit, 0, 0, value: count);
        var result = game.Settlers.Count(s => s.Player == player && s.Job is Knight { Level: 0 }) - knights;
        game.Players.KnightsAt[player][0]
            .Should()
            .Be(made + result, because: "each knight made counts in the player's block");

        return applied ? result : -1;
    }

    // The scenarios of the recruit verb (computer-settings.txt, the routine 0x447770 run in the emulator): settlers of 16 bytes (the
    // byte 0 holds the owner in its top two bits and the job in the low six, 0x15 jobless and 0x19 knight; the byte 10 is 1 for a settler that
    // waits; the byte 14 is its storage) and storages written SLOT=OWNER-SWORDS,SHIELDS,JOBLESS,HEAD.
    public static IEnumerable<object[]> RecruitCases =>
        EmulatorFixture
            .Load("computer-settings.txt")
            .Where(scenario => scenario.Command.StartsWith("recruit:"))
            .Select(scenario => new object[] { scenario.Name });

    // Player 1's castle with no sword, no shield, and none of its first settlers waiting, so a test writes the state it recruits from.
    static (Game Game, StorageItem Storage) EmptiedCastleOfPlayer1()
    {
        var game = NewGame(2);
        Castle(game, 1, 0);
        var storage = game.StorageOf(1);
        while (storage.Take(Good.Sword) || storage.Take(Good.Shield)) { }

        foreach (var settler in game.Settlers.Where(s => s.Player == 1))
        {
            settler.Activity = new Door { TimeLeft = 1 };
        }

        return (game, storage);
    }

    static int HexWord(string word) => Convert.ToInt32(word, 16);

    // The recruit routine makes knights of the waiting jobless settlers in table order while a sword and a shield remain, up to the count, takes
    // one of each from the storage, and clears the storage's list head of the jobless where it made a knight.
    [TestMethod]
    [DynamicData(nameof(RecruitCases))]
    public void ARecruitCommandMakesTheKnightsTheRecordedRoutineMakes(string name)
    {
        var scenario = EmulatorFixture.Load("computer-settings.txt").Single(candidate => candidate.Name == name);
        var arguments = scenario.Command.Split(':');
        var (game, _) = EmptiedCastleOfPlayer1();
        // Each recorded storage is an item of the table; a settler waits in the item its byte 14 names.
        var items = new Dictionary<int, StorageItem>();
        foreach (var recorded in arguments[3].Split(';'))
        {
            var parts = recorded.Split('=')[1].Split('-');
            var words = parts[1].Split(',').Select(HexWord).ToArray();
            var item = game.Storages.Allocate(HexWord(parts[0]));
            item.Add(Good.Sword, words[0]);
            item.Add(Good.Shield, words[1]);
            item.JoblessCount = (ushort)words[2];
            item.Entry(new Jobless()) = words[3] == 0 ? null : words[3];
            items[HexWord(recorded.Split('=')[0])] = item;
        }

        var table = (SettlerTable)game.Settlers;
        var slots = new List<(int Slot, byte First)>();
        foreach (var item in arguments[2].Split(';'))
        {
            var bytes = Convert.FromHexString(item.Split('=')[1]);
            Job job = (bytes[0] & 0x3f) switch
            {
                0x15 => new Jobless(),
                0x19 => new Knight(0),
                _ => new Carrier(),
            };
            Activity activity =
                bytes[10] == 1 ? new WaitsInCastle { Storage = items[bytes[14]].Slot } : new Door { TimeLeft = 1 };
            slots.Add((table.Add(new Settler(job, bytes[0] >> 6, 0, 0, 0, activity)), bytes[0]));
        }

        var knights = game.Players.KnightsAt[1][0];
        Apply(game, 1, CommandKind.Recruit, 0, 0, value: HexWord(arguments[1]));

        game.Players.KnightsAt[1][0].Should().Be(knights + HexWord(scenario.Lines[0]["n"]));
        slots
            .Select(s => game.Settlers[s.Slot].Job is Knight)
            .Should()
            .Equal(scenario.Lines[0]["s"].Split(',').Select(entry => (HexWord(entry.Split(':')[1]) & 0x3f) == 0x19));
        foreach (var after in scenario.Lines[0]["m"].Split(','))
        {
            var recorded = after.Split(':');
            var words = recorded[1].Split('/').Select(HexWord).ToArray();
            var item = items[HexWord(recorded[0])];
            item.Count(Good.Sword).Should().Be(words[0], because: $"the swords of item {recorded[0]}");
            item.Count(Good.Shield).Should().Be(words[1], because: $"the shields of item {recorded[0]}");
            item.JoblessCount.Should()
                .Be((ushort)words[2], because: $"the settlers without a job of item {recorded[0]}");
            (item.Entry(new Jobless()) ?? 0)
                .Should()
                .Be((ushort)words[3], because: $"the list head of item {recorded[0]}");
        }
    }

    // The first castle's keeper has the settler slot 0, which holds a dummy in the original's table. After the castle's fall he can wait in a storage
    // without a job.
    [TestMethod]
    public void ARecruitCommandMakesAKnightOfTheSettlerOfTheSlot0()
    {
        var game = NewGame(2);
        Castle(game, 0, 0);
        var storage = game.StorageOf(0);
        storage.Add(Good.Sword, 1);
        storage.Add(Good.Shield, 1);
        foreach (var settler in game.Settlers)
        {
            settler.Activity = new Door { TimeLeft = 1 };
        }

        game.Settlers[0].TakeUp(new Jobless());
        game.Settlers[0].Activity = new WaitsInCastle { Storage = storage.Slot };

        Apply(game, 0, CommandKind.Recruit, 0, 0, value: 1).Should().BeTrue();

        game.Settlers[0].Job.Should().Be(new Knight(0));
    }

    [TestMethod]
    public void TheSameRecruitCommandGivenTwiceForOneTickRecruitsTwice()
    {
        var (game, storage) = EmptiedCastleOfPlayer1();
        var knights = game.Settlers.Count(settler => settler.Player == 1 && settler.Job is Knight);
        for (var i = 0; i < 3; i++)
        {
            ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), 1, 0, 0, 0, new WaitsInCastle()));
        }

        storage.Add(Good.Sword, 3);
        storage.Add(Good.Shield, 3);

        game.Enqueue(Cmd(game, 1, CommandKind.Recruit, 0, 0, value: 1));
        game.Enqueue(Cmd(game, 1, CommandKind.Recruit, 0, 0, value: 1));
        game.ApplyCommands();

        game.Settlers.Count(settler => settler.Player == 1 && settler.Job is Knight).Should().Be(knights + 2);
    }

    [TestMethod]
    public void ARecruitCommandClearsTheListHeadOfTheJoblessWhicheverSettlerItNames()
    {
        var (game, storage) = EmptiedCastleOfPlayer1();
        var slot = ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), 1, 0, 0, 0, new WaitsInCastle()));
        storage.Add(Good.Sword, 1);
        storage.Add(Good.Shield, 1);
        storage.Entry(new Jobless()) = (ushort)(slot + 40);

        Apply(game, 1, CommandKind.Recruit, 0, 0, value: 1).Should().BeTrue();

        storage.Entry(new Jobless()).Should().BeNull(because: "0x447770 clears the head wherever it makes a knight");
    }

    [TestMethod]
    public void ARecruitCommandWithNoShieldMakesNoKnightAndLeavesTheListHead()
    {
        var (game, storage) = EmptiedCastleOfPlayer1();
        ((SettlerTable)game.Settlers).Add(new Settler(new Jobless(), 1, 0, 0, 0, new WaitsInCastle()));
        storage.Add(Good.Sword, 5);
        storage.Entry(new Jobless()) = 1;

        Apply(game, 1, CommandKind.Recruit, 0, 0, value: 3).Should().BeFalse();

        storage.Entry(new Jobless()).Should().Be(1);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(65536)]
    public void ARecruitCommandOfACountOutsideOneToSixtyFiveThousandRefusesAndChangesNothing(int count)
    {
        var game = NewGame(1);
        Castle(game, 0, 0);

        var swords = game.StorageOf(0).Count(Good.Sword);
        var knights = game.Players.KnightsAt[0][0];

        Recruited(game, 0, count, 5, 5, 5).Should().Be(-1);

        game.StorageOf(0).Count(Good.Sword).Should().Be(swords + 5);
        game.Players.KnightsAt[0][0].Should().Be(knights);
    }

    [TestMethod]
    public void TheRecruitCommandsOfFourPlayersMakeTheSameKnightsEach()
    {
        var q = Quarters.Row;
        var game = FourPlayers(q, castles: true);

        var made = Enumerable.Range(0, Players).Select(player => Recruited(game, player, 2, 3, 3, 3)).ToList();

        made.Should().Equal(2, 2, 2, 2);
    }
}
