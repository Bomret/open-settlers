using System;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The executor's state 0 (<c>0x474bf4</c>, <c>docs/rules/computer-executor.md</c>, "The castle's siting"): a computer player with no castle surveys nobody's
/// land and, once the game clock and a draw let it, places its castle on the best site the survey found.
/// </summary>
/// <param name="players">The player blocks: the goal lists and the opponent fields.</param>
/// <param name="map">The map.</param>
/// <param name="buildings">The building table.</param>
/// <param name="tables">The rule tables.</param>
/// <param name="draws">The game's random draws.</param>
/// <param name="now">The game clock in clock units (<see cref="GameClock.Now"/>).</param>
/// <param name="survey">Runs the survey (<c>0x474da3</c>) for the player.</param>
/// <param name="send">Sends a command of the player and tells whether the rules applied it (<see cref="CommandSink.Send"/>).</param>
public sealed class CastleSiting(
    PlayerBlocks players,
    Map map,
    BuildingTable buildings,
    RuleTables tables,
    IRandomDraws draws,
    Func<ushort> now,
    Action<int> survey,
    Func<Command, string, bool> send
)
{
    // The cause the command carries in the history.
    const string Cause = "castle siting";

    // The goal list of the castle's sites (+0x8b4).
    const int CastleGoal = 24;

    readonly RingSearches _searches = new(map, buildings, tables);

    /// <summary>One turn of a computer player in state 0.</summary>
    public void Run(int player)
    {
        survey(player);
        if (!Places(now()))
        {
            return;
        }

        var fields = players.FieldsOf(player)!;
        var goals = players.GoalsOf(player)!;
        while (goals.Best(CastleGoal) is { } entry)
        {
            var site = goals[CastleGoal, entry];
            goals.Clear(CastleGoal, entry);
            var verdict = BuildSite.Evaluate(tables, map, site.X, site.Y, player, hasCastle: false, buildings, fields);
            if (verdict.Site != SiteClass.Castle)
            {
                // 0x474cf9: no castle fits there any more, as where another player took the land.
                continue;
            }

            // The searches refill the player's counters, which the digest holds. The original scores the site again and compares the score with the
            // entry's word it has just cleared, so the comparison (0x474d51) never turns the site down.
            _searches.Run(fields.Counters, player, site.X, site.Y, SiteClass.Castle);
            // The handler sets the executor's state 1 and the count 24 (0x474d7e to 0x474d9d).
            send(
                new Command
                {
                    Tick = 0,
                    Player = player,
                    Kind = CommandKind.PlaceCastle,
                    X = site.X,
                    Y = site.Y,
                },
                Cause
            );

            return;
        }
    }

    // Whether the turn goes on to the sites (0x474c06 to 0x474c50). The clock is a 16-bit word, so the wait comes again after each wrap.
    bool Places(ushort clock) =>
        clock switch
        {
            < 2000 => false,
            < 6000 => (draws.Draw() & 0x3f) == 0,
            < 9000 => (draws.Draw() & 0x1f) == 0,
            < 10000 => (draws.Draw() & 0xf) == 0,
            _ => true,
        };
}
