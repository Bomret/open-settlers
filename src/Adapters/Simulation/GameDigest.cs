using System;
using System.Linq;

namespace OpenSettlers.Adapters.Simulation;

/// <summary>
/// The FNV-1a 64-bit fingerprint of the game state the ticks have produced (a command still queued is no part of it). It covers the tick, the
/// commands applied, the castle and its stock, the flags, and the total of resource 1.
/// It covers the buildings and settlers as the original's items hold them, the goods, the random generator, and every map layer (the owners with
/// them).
/// It covers the owned-node counts where they differ from the map, and the distribution settings that differ from the defaults.
/// It covers every storage past a player's first, with its stock, waiting settlers, and counts of leaving and jobless settlers.
/// It covers every storage's switches where one is off accept.
/// It covers a storage's outstanding slots where they are not as the allocation leaves them.
/// It covers the settler supply where the game runs it, and the state of each player's emergency program where it differs from the setup's.
/// A player 1 to 3 in the game with an economy of its own adds its castle, stock, distribution settings, and supply. Each part is written in the
/// original's encoding (ADR 0013), so the digest does not change with the typed representation.
/// </summary>
public sealed class GameDigest : IGameDigest
{
    const ulong FnvOffset = 0xcbf29ce484222325;
    const ulong FnvPrime = 0x100000001b3;

    /// <inheritdoc/>
    public ulong Of(Game game)
    {
        var hash = Mix(Mix(FnvOffset, game.TickCount), (long)Applied(game));
        hash = Mix(hash, game.Players.CastleOf(0) is { } castle ? castle.X * 65536L + castle.Y : -1);
        MixStock(game.Storages.Of(0), ref hash);
        MixSwitches(game, ref hash);
        MixOutstanding(game, ref hash);
        MixStorages(game, ref hash);

        foreach (var item in FlagEncoder.Items(game.Flags))
        {
            hash = Mix(hash, item);
        }

        // A flag's player (byte 3 of its item) joins the digest only where it is not 0, so the digests of the games of player 0 stay.
        for (var slot = 0; slot < game.Flags.Count; slot++)
        {
            if (game.Flags[slot].Player != 0)
            {
                hash = Mix(Mix(hash, slot), game.Flags[slot].Player);
            }
        }

        hash = Mix(hash, game.CarrierFlagCursor);

        foreach (var road in game.Network.Roads)
        {
            hash = Mix(
                Mix(Mix(Mix(Mix(hash, road.FromSlot), road.FromDirection), road.ToSlot), road.ToDirection),
                road.Water ? 1 : 0
            );
            foreach (var direction in road.Directions)
            {
                hash = Mix(hash, direction);
            }
        }

        hash = Mix(hash, game.Map.Resource1Total);
        MixSettlers(game, ref hash);
        MixWoodcutting(game, ref hash);

        var layers = MapLayerExporter.Export(game.Map);
        foreach (var layer in Enum.GetValues<MapLayer>())
        {
            hash = Mix(hash, (long)layers.Digest(layer));
        }

        MixOwnedNodes(game, ref hash);

        // The settings that differ from the content set's defaults: a game that changed none mixes nothing, so its digest stays as it was.
        foreach (var (setting, word) in game.Settings.Changed())
        {
            hash = Mix(Mix(hash, (long)Fnv1a.Of(setting.Name)), word);
        }

        // The military settings that differ from the start values, and the defenders a castle holds: a game that changed none and holds no
        // defender mixes nothing, so its digest stays as it was.
        for (var player = 0; player < Territory.Players; player++)
        {
            foreach (var (setting, value) in game.Players.Military[player].Changed())
            {
                hash = Mix(Mix(Mix(hash, player), (long)Fnv1a.Of(setting.Name)), value);
            }

            if (game.Players.Defenders[player] != 0)
            {
                hash = Mix(Mix(Mix(hash, player), (long)Fnv1a.Of("defenders")), game.Players.Defenders[player]);
            }
        }

        // A game without the supply mixes nothing for it, so its digest stays as it was.
        if (game.SupplyState is { } supply)
        {
            MixSupply(supply, ref hash);
        }

        MixOtherPlayers(game, ref hash);
        MixEmergency(game, ref hash);
        MixComputerPlayers(game, ref hash);

        return hash;
    }

    // Each player's emergency program (docs/rules/emergency-program.md): the seven flags of the byte +0x163, the timer, the two owed amounts, and
    // the three first sites. A player whose program stands as the player setup left it (over, nothing noted) mixes nothing.
    static void MixEmergency(Game game, ref ulong hash)
    {
        for (var player = 0; player < Territory.Players; player++)
        {
            var state = game.Players.Emergency(player);
            var flags =
                (state.Over ? 1 : 0)
                | (state.PlankShortage ? 2 : 0)
                | (state.StoneShortage ? 4 : 0)
                | (state.WoodcutterReady ? 8 : 0)
                | (state.SawmillReady ? 16 : 0)
                | (state.StonecutterReady ? 32 : 0)
                | (state.Restricted ? 64 : 0);
            if (
                flags == 1
                && state.Timer == 0
                && state.OwedPlanks == 0
                && state.OwedStones == 0
                && state.FirstWoodcutter == 0
                && state.FirstSawmill == 0
                && state.FirstStonecutter == 0
            )
            {
                continue;
            }

            hash = Mix(Mix(Mix(hash, (long)Fnv1a.Of("emergency")), player), flags);
            hash = Mix(Mix(Mix(hash, state.Timer), state.OwedPlanks), state.OwedStones);
            hash = Mix(Mix(Mix(hash, state.FirstWoodcutter), state.FirstSawmill), state.FirstStonecutter);
        }
    }

    // The computer opponent's state (ADR 0024): each computer player's number, character, intelligence, the six words of its character, and its
    // executor state. A game with no computer player mixes nothing here, so its digest stays as it was.
    static void MixComputerPlayers(Game game, ref ulong hash)
    {
        for (var player = 1; player < Territory.Players; player++)
        {
            if (game.Players.ComputerOf(player) is not { } computer)
            {
                continue;
            }

            hash = Mix(
                Mix(Mix(Mix(hash, (long)Fnv1a.Of("computer")), player), computer.Character.Value),
                computer.Intelligence.Value
            );
            foreach (var word in game.Players.WordsOf(player))
            {
                hash = Mix(hash, word);
            }

            hash = Mix(hash, game.Players.ExecutorState[player]);
            hash = Mix(hash, game.Players.Weight[player]);
            var goals = game.Players.GoalsOf(player)!;
            for (var goal = 0; goal < GoalLists.Goals; goal++)
            {
                for (var entry = 0; entry < GoalLists.Entries; entry++)
                {
                    var best = goals[goal, entry];
                    hash = Mix(Mix(Mix(hash, best.Score), best.X), best.Y);
                }
            }

            var fields = game.Players.FieldsOf(player)!;
            hash = Mix(hash, fields.SiteBits);
            for (var array = 0; array < OpponentCounters.Arrays; array++)
            {
                for (var word = 0; word < OpponentCounters.ArrayWords; word++)
                {
                    hash = Mix(hash, fields.Counters[array, word]);
                }
            }

            hash = Mix(Mix(Mix(hash, fields.ExecutorCount), fields.PlankSum), fields.StoneSum);
            hash = Mix(hash, fields.ReviewCursor);
            hash = Mix(Mix(hash, fields.MilitaryLevel), fields.KnightTotal);
            hash = Mix(hash, fields.ScanCursor);
            for (var i = 0; i < CapturedFlags.Capacity; i++)
            {
                hash = fields.Captured[i] is { } captured
                    ? Mix(Mix(Mix(hash, 1), captured.X), captured.Y)
                    : Mix(hash, 0);
            }

            hash = Mix(hash, fields.BuildThreshold);
            var road = fields.Road;
            hash = Mix(Mix(Mix(Mix(Mix(hash, road.Mode), road.Limit), road.Threshold), road.Refill), road.Result);
            var countdowns = game.Players.Countdowns(player);
            hash = Mix(Mix(Mix(hash, countdowns.First), countdowns.Second), countdowns.Surge);
            hash = Mix(
                hash,
                (countdowns.SurgeRuns ? 1 : 0) | (countdowns.SurgeEarly ? 2 : 0) | (countdowns.SurgeLate ? 4 : 0)
            );
            foreach (
                var words in new[] { fields.GoalTimers, fields.Needs, fields.Ratios, fields.Waiting, fields.Stock }
            )
            {
                foreach (var word in words)
                {
                    hash = Mix(hash, word);
                }
            }

            foreach (var list in fields.Sites.All)
            {
                foreach (var entry in list.Entries)
                {
                    hash = Mix(Mix(Mix(hash, entry.Mark), entry.X), entry.Y);
                }
            }
        }
    }

    static void MixSupply(SupplyState supply, ref ulong hash)
    {
        hash = Mix(hash, supply.Period);
        hash = Mix(hash, supply.Countdown);
        hash = Mix(hash, supply.LastClock);
        hash = Mix(hash, supply.KnightAccumulator);
        hash = Mix(hash, supply.KnightsOwed);
        hash = Mix(hash, supply.Running ? 1 : 0);
        hash = Mix(hash, supply.Cap);
        hash = Mix(hash, supply.MayMake ? 1 : 0);
    }

    // The settings, supply, and storage of players 1 to 3, only where the player is in the game with an economy of its own (a second
    // party is not in the game and has no castle): a game of player 0 alone mixes nothing here, so its digest stays as it was.
    static void MixOtherPlayers(Game game, ref ulong hash)
    {
        for (var player = 1; player < Territory.Players; player++)
        {
            if (!game.Players.IsInGame(player))
            {
                continue;
            }

            hash = Mix(hash, player);
            foreach (var (setting, word) in game.SettingsOf(player).Changed())
            {
                hash = Mix(Mix(hash, (long)Fnv1a.Of(setting.Name)), word);
            }

            if (game.SupplyStateOf(player) is { } supply)
            {
                MixSupply(supply, ref hash);
            }

            hash = Mix(hash, game.Players.CastleOf(player) is { } castle ? castle.X * 65536L + castle.Y : -1);
            MixStock(game.Storages.Of(player), ref hash);
        }
    }

    // The switches of the storages (byte 1 of the item): the slot and both settings of each storage with a switch off accept, in slot order. A game
    // whose storages all accept leaves the digest as it is.
    static void MixSwitches(Game game, ref ulong hash)
    {
        foreach (
            var item in game.Storages.All.Where(i =>
                i.GoodsSwitch != SwitchMode.Accept || i.SettlersSwitch != SwitchMode.Accept
            )
        )
        {
            hash = Mix(Mix(Mix(hash, item.Slot), (long)item.GoodsSwitch), (long)item.SettlersSwitch);
        }
    }

    // The outstanding slots of the storages (+0x3a to +0x3f of the item): the item's slot, both goods, and both destination words of each storage whose
    // slots are not as the allocation leaves them, in slot order. A game whose storages handed nothing out leaves the digest as it is.
    static void MixOutstanding(Game game, ref ulong hash)
    {
        foreach (var item in game.Storages.All)
        {
            var (first, second) = (item.FirstOutstanding, item.SecondOutstanding);
            if (first == default && second == default)
            {
                continue;
            }

            hash = Mix(hash, item.Slot);
            foreach (var held in new[] { first, second })
            {
                hash = Mix(
                    Mix(hash, GoodWords.Of(item.Catalog, held.Good)),
                    SettlerEncoder.DestinationWord(held.Destination)
                );
            }
        }
    }

    // Every storage item past a player's first: its stock, waiting settlers, and counts of leaving and jobless settlers, in slot order (the
    // first items' parts are mixed elsewhere). A game with one storage a player leaves the digest as it is.
    static void MixStorages(Game game, ref ulong hash)
    {
        foreach (var item in game.Storages.All)
        {
            if (item == game.Storages.Of(item.Player))
            {
                continue;
            }

            hash = Mix(Mix(hash, item.Slot), item.Player);
            MixStock(item, ref hash);
            MixWaiting(game, item, ref hash);
            hash = Mix(Mix(hash, item.JoblessCount), item.LeavingCount);
        }
    }

    // A storage's stock is the count of each good with an original code, in the order of the codes (the storage item's words). Then come the goods
    // with no code that the storage holds some of, in the catalog's order of stable names. Each adds the hash of its name and its count.
    // A good with no code and a count of 0 leaves the digest as it is.
    static void MixStock(StorageItem stock, ref ulong hash)
    {
        var entries = stock.Catalog.Goods.Select(
            (entry, place) => (entry, count: stock.Stock.Count > place ? stock.Stock[place] : -1)
        );
        foreach (
            var (entry, count) in entries
                .Where(e => e.entry.OriginalCode is not null && e.count >= 0)
                .OrderBy(e => e.entry.OriginalCode)
        )
        {
            hash = Mix(hash, count);
        }

        foreach (var (entry, count) in entries.Where(e => e.entry.OriginalCode is null && e.count > 0))
        {
            hash = Mix(Mix(hash, (long)Fnv1a.Of(entry.Name)), count);
        }
    }

    // The owned-node counts of the players (+0x112), where one differs from the nodes the map holds for the player: the owners are
    // in the layers above, so a count that agrees adds nothing.
    internal static void MixOwnedNodes(Game game, ref ulong hash)
    {
        var map = game.Map;
        var held = new int[Territory.Players];
        for (var index = 0; index < map.Count; index++)
        {
            if (!map.At(index).Owner.IsNobody)
            {
                held[map.At(index).Owner.PlayerNumber]++;
            }
        }

        for (var player = 0; player < Territory.Players; player++)
        {
            if (game.OwnedNodes(player) != held[player])
            {
                hash = Mix(Mix(hash, player), game.OwnedNodes(player));
            }
        }
    }

    // The number of jobs the original's list of waiting settlers has an entry for (0x42 + 2 times the job, up to 0x82).
    const int WaitingJobCount = 32;

    // A storage's list of waiting settlers is in the original's order: the slot that waits for each job number. Then come the jobs with no code
    // that have a settler waiting, in the catalog's order of stable names. Each adds the hash of its name and the slot. A job with no code and no
    // waiting
    // settler leaves the digest as it is.
    internal static void MixWaiting(Game game, ref ulong hash) => MixWaiting(game, game.Storages.Of(0), ref hash);

    static void MixWaiting(Game game, StorageItem storage, ref ulong hash)
    {
        var catalog = game.Tables.Catalog;
        for (var code = 0; code < WaitingJobCount; code++)
        {
            var job = Job.Of(code);
            if (job is UnportedJob || catalog.EntryOf(job)?.OriginalCode == code)
            {
                hash = Mix(hash, SettlerWord(storage.Waiting(job)));
            }
        }

        foreach (var entry in catalog.Jobs.Where(entry => entry.OriginalCode is null))
        {
            if (Job.Named(entry.Name) is { } job && storage.Waiting(job) is { } slot)
            {
                hash = Mix(Mix(hash, (long)Fnv1a.Of(entry.Name)), SettlerWord(slot));
            }
        }
    }

    // A word that names a settler: 0 for none, as the original writes it, and a value no slot has for the slot 0, so that the digest tells the two
    // apart.
    static int SettlerWord(int? slot) =>
        slot switch
        {
            null => 0,
            0 => ushort.MaxValue + 1,
            { } other => other,
        };

    // The commands the game applied, folded one after the other.
    static ulong Applied(Game game)
    {
        var applied = FnvOffset;
        foreach (var command in game.AppliedCommands)
        {
            applied = Mix(
                Mix(Mix(Mix(Mix(applied, command.Tick), command.Player), command.Kind), command.X),
                command.Y
            );
            foreach (var direction in command.Directions ?? [])
            {
                applied = Mix(applied, direction);
            }

            if (command.Building is { } type)
            {
                applied = Mix(applied, BuildingWords.Of(game.Tables.Catalog, type));
            }

            if (command.Setting is { } setting)
            {
                applied = Mix(Mix(applied, (long)Fnv1a.Of(setting.Name)), command.Value ?? -1);
                if (command.Word is { } word)
                {
                    applied = Mix(applied, word);
                }
            }

            if (command.Military is { } military)
            {
                applied = Mix(Mix(applied, (long)Fnv1a.Of(military.Name)), command.Value ?? -1);
            }

            if (command.Switch is { } which)
            {
                applied = Mix(Mix(applied, (long)which), (long?)command.Mode ?? -1);
            }

            // The count of an attack or of a recruit is the command's value.
            if (command.Kind == CommandKind.Attack || command.Kind == CommandKind.Recruit)
            {
                applied = Mix(applied, command.Value ?? -1);
            }
        }

        return applied;
    }

    static void MixWoodcutting(Game game, ref ulong hash)
    {
        foreach (var word in FlagEncoder.Words(game.Flags))
        {
            hash = Mix(hash, word);
        }

        var random = game.RandomState;
        hash = Mix(Mix(Mix(hash, random.W0), random.W1), random.W2);
        var (stamp, timer, x, y, decay) = game.HutPassState;
        hash = Mix(Mix(Mix(Mix(Mix(hash, stamp), timer), x), y), decay);
        foreach (var good in FlagEncoder.Places(game.Flags, game.Tables.Catalog))
        {
            hash = Mix(hash, good);
        }

        foreach (var request in FlagEncoder.Requests(game.Flags))
        {
            hash = Mix(hash, request);
        }
    }

    static void MixSettlers(Game game, ref ulong hash)
    {
        hash = Mix(
            Mix(Mix(Mix(hash, game.Clock.Now), game.PassPhase), game.PassScanCursor),
            game.Storages.Of(0).LeavingCount
        );
        foreach (var building in game.Buildings)
        {
            foreach (
                var value in new[]
                {
                    BuildingEncoder.TypeIndex(building, game.Tables.Catalog),
                    building.X,
                    building.Y,
                    building.Flag,
                    BuildingEncoder.Status(building),
                    building is { IsDemolishing: false, Knights.Count: 0, Worker: 0 }
                        ? SettlerWord(0)
                        : BuildingEncoder.Worker(building),
                    BuildingEncoder.ProgressWord(building),
                    BuildingEncoder.Fill(building),
                    building.Stamp,
                }
            )
            {
                hash = Mix(hash, value);
            }

            if (building.Site is { } site)
            {
                hash = Mix(Mix(Mix(hash, site.Planks), site.Stones), site.TargetHeight);
            }

            // A building of a second party mixes its player in; every other building leaves the hash as a game of one player has it.
            if (game.Players.IsSecondParty(building.Player))
            {
                hash = Mix(hash, building.Player);
            }
        }

        for (var player = 0; player < Territory.Players; player++)
        {
            // A second party's knights tell its games apart: the strength is the sum of its knights' weights (2 to the level) and the
            // count of level 0 is the first of its counts by level. The knights of every other player, and the morale and gold total
            // of all, are not mixed.
            if (
                game.Players.IsSecondParty(player)
                && (game.Players.Strength[player] != 0 || game.Players.KnightsAt[player][0] != 0)
            )
            {
                hash = Mix(Mix(Mix(hash, player), game.Players.Strength[player]), game.Players.KnightsAt[player][0]);
            }
        }

        foreach (var settler in game.Settlers)
        {
            var raw = SettlerEncoder.Fields(settler, game.Tables.Catalog);
            foreach (
                var value in new[]
                {
                    JobWords.Of(game.Tables.Catalog, settler.Job),
                    settler.Player,
                    settler.Frame,
                    settler.Timer,
                    settler.X,
                    settler.Y,
                    raw.Stamp,
                    raw.State,
                    raw.Mode,
                    raw.Target,
                    raw.Heading,
                    raw.Next,
                }
            )
            {
                hash = Mix(hash, value);
            }
        }

        MixWaiting(game, ref hash);

        foreach (var (index, slot) in game.OccupiedMovementSlots)
        {
            hash = Mix(Mix(hash, index), slot);
        }
    }

    static ulong Mix(ulong hash, long value)
    {
        for (var shift = 0; shift < 64; shift += 8)
        {
            hash = (hash ^ (byte)(value >> shift)) * FnvPrime;
        }

        return hash;
    }
}
