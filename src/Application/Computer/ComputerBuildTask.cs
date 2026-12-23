using System;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The build task of the executor's rotation (<c>0x469a7a</c>, slots 2, 6, 10, 11, and 14, <c>docs/rules/computer-build.md</c>): it rebuilds the words of the
/// player's block the entry reads from the engine's state, runs the entry (<see cref="BuildNeeds.Entry"/>), writes back the words the entry changes, and
/// places the goal it chose.
/// </summary>
/// <param name="players">The player blocks: the opponent fields, the goal lists, the emergency program, and the distribution words.</param>
/// <param name="buildings">The building table: the counts of the player's buildings and sites by the number the original gives the type.</param>
/// <param name="catalog">The content catalog: which building types the set has.</param>
/// <param name="ownedNodes">The nodes a player owns (the dword <c>+0x112</c>).</param>
/// <param name="place">Places the chosen goal for the player (<see cref="ComputerPlacement.Place"/>).</param>
/// <param name="survey">Runs the survey (<c>0x474da3</c>) for the player.</param>
/// <param name="send">Sends a command of the player and tells whether the rules applied it (<see cref="CommandSink.Send"/>).</param>
public sealed class ComputerBuildTask(
    PlayerBlocks players,
    BuildingTable buildings,
    ContentCatalog catalog,
    Func<int, int> ownedNodes,
    Action<int, int> place,
    Action<int> survey,
    Func<Command, string, bool> send
)
{
    // The cause the task's command carries in the history.
    const string Cause = "build task";

    // The goal lists the entry reads: the flag's, the buildings' (1 to 24), and the geologist's (25), at +0x434 and 48 bytes apiece.
    const int FirstList = 0x434;
    const int ListBytes = 48;
    const int ListsRead = 26;

    // The block words the entry reads or writes (docs/rules/computer-build.md, "The words of the block").
    const int Finished = 2;
    const int Sites = 0x30;
    const int Ratios = 0x33c;
    const int Waiting = 0x366;
    const int Stock = 0x39c;
    const int Needs = 0x3d0;
    const int Timers = 0x402;

    /// <summary>Runs the task for a computer player.</summary>
    public void Run(int player)
    {
        var fields = players.FieldsOf(player)!;
        var words = WordsOf(player);
        var chosen = 0;
        BuildNeeds.Entry(words, goal => chosen = goal, () => survey(player), Available);

        for (var goal = 0; goal < OpponentFields.Goals; goal++)
        {
            fields.Needs[goal] = words[Needs + (2 * goal)];
            fields.GoalTimers[goal] = words[Timers + (2 * goal)];
        }

        // Goal 3 (the boat builder's planks) writes the distribution word +0x14a: a command of the player sets the exact word (INV-0020).
        if (words[0x14a] != players.Distribution[player].Word(DistributionSetting.BoatBuilderPlanks))
        {
            send(
                new Command
                {
                    Tick = 0,
                    Player = player,
                    Kind = CommandKind.SetSetting,
                    X = 0,
                    Y = 0,
                    Setting = DistributionSetting.BoatBuilderPlanks,
                    Word = words[0x14a],
                },
                Cause
            );
        }

        if (chosen != 0)
        {
            place(player, chosen);
        }
    }

    // A building goal needs its type (BuildGoals); the geologist's goal 24 and the flag's goal 25 need none.
    internal bool Available(int goal) => BuildGoals.IsAvailable(catalog, goal);

    /// <summary>Builds the words of the player's block the entry reads.</summary>
    internal NeedWords WordsOf(int player)
    {
        var fields = players.FieldsOf(player)!;
        var words = new NeedWords();

        // +0x2 and +0x30: the player's finished buildings and its sites by the number of the type (Building_Place counts a site at +0x30 plus twice the code).
        for (var slot = 0; slot < buildings.Count; slot++)
        {
            var building = buildings[slot];
            if (building.IsFree || building.Player != player || BuildGoals.GoalOf(building.Type) is not { } code)
            {
                continue;
            }

            var offset = (building.Constructing ? Sites : Finished) + (2 * code);
            words[offset]++;
        }

        words[0x112] = (ushort)ownedNodes(player);
        words[0x114] = (ushort)(ownedNodes(player) >> 16);

        // +0x162 and +0x163: the emergency program's flags (bit 0 over, 1 plank shortage, 2 stone shortage, 3 to 5 the first sites ready, 6 restricted).
        var emergency = players.Emergency(player);
        var flags =
            (emergency.Over ? 1 : 0)
            | (emergency.PlankShortage ? 2 : 0)
            | (emergency.StoneShortage ? 4 : 0)
            | (emergency.WoodcutterReady ? 8 : 0)
            | (emergency.SawmillReady ? 0x10 : 0)
            | (emergency.StonecutterReady ? 0x20 : 0)
            | (emergency.Restricted ? 0x40 : 0);
        words[0x162] = (ushort)(flags << 8);
        words[0x166] = (ushort)emergency.FirstWoodcutter;
        words[0x168] = (ushort)emergency.FirstSawmill;
        words[0x16a] = (ushort)emergency.FirstStonecutter;

        words[0x198] = players.WordsOf(player)[5];
        words[0x1aa] = fields.MilitaryLevel;
        words[0x1b8] = fields.BuildThreshold;

        for (var i = 0; i < fields.Ratios.Length; i++)
        {
            words[Ratios + (2 * i)] = fields.Ratios[i];
        }

        for (var i = 0; i < fields.Waiting.Length; i++)
        {
            words[Waiting + (2 * i)] = fields.Waiting[i];
        }

        for (var i = 0; i < fields.Stock.Length; i++)
        {
            words[Stock + (2 * i)] = fields.Stock[i];
        }

        for (var goal = 0; goal < OpponentFields.Goals; goal++)
        {
            words[Needs + (2 * goal)] = fields.Needs[goal];
            words[Timers + (2 * goal)] = fields.GoalTimers[goal];
        }

        var lists = players.GoalsOf(player)!;
        for (var goal = 0; goal < ListsRead; goal++)
        {
            for (var entry = 0; entry < GoalLists.Entries; entry++)
            {
                var item = lists[goal, entry];
                var at = FirstList + (ListBytes * goal) + (6 * entry);
                words[at] = item.Score;
                words[at + 2] = (ushort)item.X;
                words[at + 4] = (ushort)item.Y;
            }
        }

        foreach (var (setting, offset) in DistributionSetting.All)
        {
            words[offset] = players.Distribution[player].Word(setting);
        }

        return words;
    }
}
