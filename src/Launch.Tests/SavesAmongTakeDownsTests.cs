using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// Games in which buildings, flags, roads, and storages come and go at random, saved and loaded all the time. Every save is taken, and the loaded game goes on
// as the saved one does, until the next save.
[TestClass]
public sealed class SavesAmongTakeDownsTests
{
    const int Ticks = 1600;
    const int TicksBetweenSaves = 20;

    static readonly RuleTables Tables = ComputerOpponentLayoutTests.Basic();

    // The draws are fixed, so a run that fails fails again.
    [TestMethod]
    [DataRow("storehouse-goods", 1, 1)]
    [DataRow("castle-falls", 2, 0)]
    [DataRow("computer-opponent", 3, 0)]
    public void EverySaveIsTakenAndTheLoadedGameGoesOnAsTheSavedOne(string layout, int draws, int fewestStorages)
    {
        var game = ComputerOpponentLayoutTests.Started(
            Tables,
            Layout.ReadFile(Path.Combine(LayoutFiles.Folder(), $"{layout}.jsonc"))
        );
        var loaded = RestoredGameTests.Loaded(game.State(), Tables, () => Tables);
        var random = new Random(draws);
        var (buildings, flags, storages) = (0, 0, 0);

        while (game.TickCount < Ticks)
        {
            if (random.Next(10) == 0)
            {
                var command = Drawn(game, random);
                game.Enqueue(command);
                loaded.Enqueue(command);
            }

            if (game.TickCount == Ticks / 2)
            {
                game.TakeCastleDown(1).Should().Be(loaded.TakeCastleDown(1));
            }

            var before = (Buildings: game.Buildings.Count, Flags: game.Flags.Count, Storages: game.Storages.Count);
            game.Tick();
            loaded.Tick();
            buildings += game.Buildings.Count < before.Buildings ? 1 : 0;
            flags += game.Flags.Count < before.Flags ? 1 : 0;
            storages += game.Storages.Count < before.Storages ? 1 : 0;

            if (game.TickCount % TicksBetweenSaves == 0)
            {
                loaded.Digest().Should().Be(game.Digest(), because: $"both games are at the tick {game.TickCount}");
                var state = game.State();
                GameStates.Difference(state, loaded.State()).Should().BeNull();
                loaded = RestoredGameTests.Loaded(state, Tables, () => Tables);
            }
        }

        buildings.Should().BePositive(because: "the table of the buildings got shorter");
        flags.Should().BePositive(because: "the table of the flags got shorter");
        storages.Should().BeGreaterThanOrEqualTo(fewestStorages, because: "the table of the storages got shorter");
    }

    // One command of a player at a place that is often allowed. The game drops the ones that are not.
    static Command Drawn(Game game, Random random)
    {
        var size = game.Map.Size;
        var flag = game.Flags[random.Next(2) == 0 ? game.Flags.Count - 1 : random.Next(game.Flags.Count)];
        var building = game.Buildings[
            random.Next(2) == 0 ? game.Buildings.Count - 1 : random.Next(game.Buildings.Count)
        ];
        var types = game.Tables.Catalog.Buildings;
        // A place near a flag, where the player has land.
        var (x, y) = (
            (flag.X + random.Next(-4, 5)) & (size.Width - 1),
            (flag.Y + random.Next(-4, 5)) & (size.Height - 1)
        );
        var command = new Command
        {
            Player = flag.Player,
            Kind = CommandKind.PlaceFlag,
            Tick = game.TickCount,
            X = x,
            Y = y,
        };

        return random.Next(8) switch
        {
            0 or 1 => command with
            {
                Kind = CommandKind.PlaceBuilding,
                Building = new BuildingType { Name = types[random.Next(types.Length)].Name },
            },
            2 => command,
            3 or 4 or 5 => command with
            {
                Kind = CommandKind.BuildRoad,
                X = flag.X,
                Y = flag.Y,
                Directions = [.. Enumerable.Repeat(random.Next(Direction.Count), random.Next(2, 5))],
            },
            6 => command with { Kind = CommandKind.RemoveFlag, X = flag.X, Y = flag.Y },
            _ when building.Type != BuildingType.Castle => command with
            {
                Player = building.Player,
                Kind = CommandKind.RemoveBuilding,
                X = building.X,
                Y = building.Y,
            },
            _ => command with { Kind = CommandKind.RemoveRoad },
        };
    }
}
