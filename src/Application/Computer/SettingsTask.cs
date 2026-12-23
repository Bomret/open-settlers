using System;
using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The settings task (<c>0x47378a</c>, <c>docs/rules/computer-settings.md</c>): the military half (<c>0x46cf43</c>) decides the attackers, the
/// knights to make, the castle's defenders, and the occupation of the four lines from the player's knights and military buildings, and starts the
/// surge countdowns; the distribution half (<c>0x473795</c>) writes the tool weights and the requests from the land, the front line, and the
/// stock. Every change reaches the game as a command of the computer player through the sink (ADR 0024, INV-0020), the setting commands
/// by the rules of a person's, so the history names the task as their cause.
/// </summary>
/// <param name="players">The player blocks: the knights, the military settings, the character's words, and the countdowns.</param>
/// <param name="buildings">The building table.</param>
/// <param name="settlers">The settler table.</param>
/// <param name="storagesOf">The player's storages in slot order: the recruiting sums over all of them.</param>
/// <param name="ownedNodes">The count of nodes the player owns.</param>
/// <param name="draws">The draws.</param>
/// <param name="sink">The command sink, taken when the task runs.</param>
public sealed class SettingsTask(
    PlayerBlocks players,
    IReadOnlyList<Building> buildings,
    IReadOnlyList<Settler> settlers,
    Func<int, IEnumerable<StorageItem>> storagesOf,
    Func<int, int> ownedNodes,
    IRandomDraws draws,
    Func<CommandSink> sink
)
{
    /// <summary>The task's name, which its commands carry as their cause in the history.</summary>
    public const string Name = "settings";

    // The guard hut, the watchtower, and the large castle (the original's types 0xb, 0x15, and 0x16): the buildings that hold the player's knights.
    static readonly BuildingType[] MilitaryTypes =
    [
        BuildingType.GuardHut,
        BuildingType.Watchtower,
        BuildingType.LargeCastle,
    ];

    // The surge's values (0x46d0b6): the word +0x170 and the word +0x1b0.
    const int SurgeStart = 0x4b0;
    const int FirstStart = 0x3a98;

    /// <summary>The task as an entry of the executor's rotation.</summary>
    public OpponentTask AsTask() => new(Name, Run);

    /// <summary>Runs the task for the computer player.</summary>
    public void Run(int player)
    {
        if (players.FieldsOf(player) is not { } fields)
        {
            return;
        }

        MilitaryHalf(player, fields);
        DistributionHalf(player, fields);
    }

    void MilitaryHalf(int player, OpponentFields fields)
    {
        var words = players.WordsOf(player);
        var draw = draws.Draw();
        var plan = Plan(player, fields, words, draw);
        var military = players.Military[player];
        Set(player, MilitarySetting.Attackers, plan.Strong ? 1 : 0);
        if (plan.StartSurge)
        {
            var countdowns = players.Countdowns(player);
            countdowns.Surge = SurgeStart;
            countdowns.First = FirstStart;
            countdowns.SurgeRuns = true;
            countdowns.SurgeEarly = true;
        }

        if (plan.Recruit > 0)
        {
            Send(
                new Command
                {
                    Player = player,
                    Kind = CommandKind.Recruit,
                    Tick = 0,
                    X = 0,
                    Y = 0,
                    Value = plan.Recruit,
                }
            );
            // The recruiting changed the knights, which the rest of the task counts.
            plan = Plan(player, fields, words, draw);
        }

        fields.KnightTotal = plan.KnightTotal;
        fields.MilitaryLevel = (ushort)plan.Level;
        Set(player, MilitarySetting.CastleDefenders, plan.Defenders);
        for (var line = 0; line < plan.Occupation.Length; line++)
        {
            var (occupation, kept) = (plan.Occupation[line], plan.Kept[line]);
            // A setting never leaves its line's kept minimum above its occupation, so the one that moves toward the other goes second.
            if (kept <= military.OccupationOf(line))
            {
                Set(player, MilitarySetting.Kept(line), kept);
                Set(player, MilitarySetting.Occupation(line), occupation);
            }
            else
            {
                Set(player, MilitarySetting.Occupation(line), occupation);
                Set(player, MilitarySetting.Kept(line), kept);
            }
        }
    }

    MilitaryPlan Plan(int player, OpponentFields fields, IReadOnlyList<ushort> words, ushort draw)
    {
        var counts = new ushort[MilitaryTypes.Length * 4];
        foreach (var building in buildings)
        {
            if (
                building.IsFree
                || building.Player != player
                || building.Constructing
                || Array.IndexOf(MilitaryTypes, building.Type) is not (>= 0 and var kind)
            )
            {
                continue;
            }

            counts[(kind * 4) + (building.EnemyDistance & 3)]++;
        }

        // simplicity: a storage's jobless count is the settlers without a job waiting in it, which the original keeps in the item's word +0x40; the
        // word is kept at the places that create settlers only, so the sum reads the settlers (docs/rules/computer-settings.md).
        var summaries = storagesOf(player)
            .Select(storage => new StorageSummary
            {
                Swords = storage.Count(Good.Sword),
                Shields = storage.Count(Good.Shield),
                Jobless = settlers.Count(s =>
                    s.Player == player
                    && s.Job is Jobless
                    && s.Activity is WaitsInCastle { } waits
                    && waits.Storage == storage.Slot
                ),
            })
            .ToList();

        return ComputerMilitary.Plan(
            draw,
            words[0],
            words[4],
            players.Countdowns(player).First,
            players.Countdowns(player).Surge,
            [.. players.KnightsAt[player].Select(count => (ushort)count)],
            fields.Waiting,
            // simplicity: the block's words +0x18, +0x2c, and +0x2e have no writer in the program, so they stay 0 (docs/rules/computer-settings.md).
            new ushort[3],
            counts,
            summaries
        );
    }

    void DistributionHalf(int player, OpponentFields fields)
    {
        var front = players.Military[player].OccupationOf(3);
        foreach (var (setting, word) in ComputerDistribution.Words(ownedNodes(player), front, fields.Stock))
        {
            if (players.Distribution[player].Word(setting) != word)
            {
                Send(
                    new Command
                    {
                        Player = player,
                        Kind = CommandKind.SetSetting,
                        Tick = 0,
                        X = 0,
                        Y = 0,
                        Setting = setting,
                        Word = word,
                    }
                );
            }
        }
    }

    // Sends a military setting where the player's value differs.
    void Set(int player, MilitarySetting setting, int value)
    {
        if (players.Military[player].Value(setting) != value)
        {
            Send(
                new Command
                {
                    Player = player,
                    Kind = CommandKind.SetSetting,
                    Tick = 0,
                    X = 0,
                    Y = 0,
                    Military = setting,
                    Value = value,
                }
            );
        }
    }

    void Send(Command command) => sink().Send(command, Name);
}
