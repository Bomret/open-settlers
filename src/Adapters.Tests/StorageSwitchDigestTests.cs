using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// A switch change is a command: the game records it, a second game that takes the same commands ends in the same state and digest, and a command that
// changes nothing leaves the digest as it was (docs/rules/storehouse.md, "The switches"). The castle of player 0 stands at 10,10 on made-up tables.
[TestClass]
public sealed class StorageSwitchDigestTests
{
    static Game NewGame()
    {
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        var game = GameFactory.Create(MadeProgram.MadeTables(), map);
        Send(game, CommandKind.PlaceCastle, 0, 10, 10, null, null);

        return game;
    }

    static void Send(Game game, int kind, int player, int x, int y, StorageSwitch? which, SwitchMode? mode)
    {
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = player,
                Kind = kind,
                X = x,
                Y = y,
                Switch = which,
                Mode = mode,
            }
        );
        game.Tick();
    }

    [TestMethod]
    public void TwoGamesThatTakeTheSameSwitchCommandHoldTheSameDigestAndTheCommandIsInTheGameHistory()
    {
        var first = NewGame();
        var second = NewGame();

        Send(first, CommandKind.SetSwitch, 0, 10, 10, StorageSwitch.Settlers, SwitchMode.EmptyOut);
        Send(second, CommandKind.SetSwitch, 0, 10, 10, StorageSwitch.Settlers, SwitchMode.EmptyOut);

        second.AppliedCommands.Should().Equal(first.AppliedCommands);
        first.AppliedCommands.Should().Contain(command => command.Kind == CommandKind.SetSwitch);
        second.Digest().Should().Be(first.Digest());
        first.History.EventsOf(first.History.BuildingId(0)).Should().Contain(e => e.Type == EventType.SwitchSet);
    }

    // The switches are set on the item itself, with no command in the game's record, so that only the mix of the item's state can tell the digests apart.
    [TestMethod]
    public void EachSettingOfEachSwitchOfAStorageIsADifferentStateOfTheDigest()
    {
        var control = NewGame();
        var digests = new System.Collections.Generic.HashSet<ulong> { control.Digest() };

        foreach (var which in new[] { StorageSwitch.Goods, StorageSwitch.Settlers })
        {
            foreach (var mode in new[] { SwitchMode.Refuse, SwitchMode.EmptyOut })
            {
                var game = NewGame();
                var item = game.Storages.All.First();
                if (which == StorageSwitch.Goods)
                {
                    item.GoodsSwitch = mode;
                }
                else
                {
                    item.SettlersSwitch = mode;
                }

                game.AppliedCommands.Should().Equal(control.AppliedCommands, because: "no command set the switch");
                digests.Add(game.Digest()).Should().BeTrue(because: $"{which} {mode} is a state of its own");
            }
        }
    }

    [TestMethod]
    public void ARefusedSwitchCommandLeavesTheDigestAndTheRecordAsTheyWere()
    {
        var control = NewGame();
        var refused = NewGame();

        Send(refused, CommandKind.SetSwitch, 1, 10, 10, StorageSwitch.Goods, SwitchMode.Refuse);
        control.Tick();

        refused.AppliedCommands.Should().Equal(control.AppliedCommands, because: "a refused command is not recorded");
        refused.Digest().Should().Be(control.Digest());
    }
}
