using System;
using OpenSettlers.Domain;

namespace OpenSettlers.Application.Military;

/// <summary>
/// The fight of two knights of different players (<c>docs/rules/military-fight.md</c>), in the two ways it begins: an attacker on the flag of a
/// building with knights in its list (state 0x34 to 0x33, the defender's states 0x2e to 0x31), and two knights of different players that
/// meet in the free walk (state 0x35 to 0x40). The knight that runs the resolution draws the winner from the game's generator
/// (<see cref="IRandomDraws"/>) and the sequence of blows; each blow draws twice more, in the original's order (INV-0002). The loser's weight and
/// count leave the loser's player at the resolution (<see cref="PlayerBlocks"/>), the loser becomes a dying figure, and the winner goes on.
/// A building whose list is empty when the attacker stands on its flag is captured (<see cref="Capture"/>). The castle's defenders come out as a
/// building's knights do, and the player's count of defenders stands in for the castle's byte 8 (0xff). A castle with no defender is captured by taking it down (<see cref="CaptureCastle"/>).
/// **Not ported:** the messages the original posts.
/// </summary>
/// <param name="parts">The shared parts.</param>
public sealed class FightBehavior(JobParts parts)
{
    // The frames of the dying figures of a level 0 knight (0x4322dd, 0x4325b9): the winner's victim and the knight that lost the resolution, plus
    // the level. The program adds the job's number, 0x16 for the first knight, to the bases 0x93 and 0x98.
    const int VictimFrame = 0x93 + 0x16;
    const int LostFrame = 0x98 + 0x16;

    // The timer a dying figure counts down before it is gone, and the one a winner rests by (0x4322f9, 0x436921).
    const ushort DyingTimer = 0xff;
    const ushort RestTimer = 0x7f;

    // The neutral morale a knight on its own land fights at (0x431e3b).
    const int NeutralMorale = 0x1000;

    ActivityRegistry? _registry;

    SettlerMovement Movement => parts.Movement;

    Map Map => Movement.Map;

    SettlerTable Settlers => parts.Settlers ?? throw new InvalidOperationException("a fight needs the settler table");

    FightBlows Blows => Movement.Tables.FightBlows;

    /// <summary>Registers the behaviour of the activities of a fight, and of the knight's walk that looks for a neighbor to fight.</summary>
    public void Register(ActivityRegistry registry)
    {
        _registry = registry;
        registry.Register<KnightWalks>(KnightWalk);
        registry.Register<AtEnemyFlag>(AtFlag);
        registry.Register<AttackerCalls>(Calls);
        registry.Register<AttackerAwaits>(Awaits);
        registry.Register<DefenderComesOut>(ComesOut);
        registry.Register<DefenderStands>(Stands);
        registry.Register<Fights>(Strike);
        registry.Register<DefenderFights>((_, _, _) => { });
        registry.Register<AttackerWon>(AttackerWins);
        registry.Register<Dying>(Die);
        registry.Register<WalkerInFight>(WalkerTurn);
        registry.Register<MetInFight>(MetTurn);
        registry.Register<WonField>(WinsField);
        registry.Register<ResumesWalk>(Resume);
        registry.Register<Freed>((_, _, _) => { });
    }

    // ---- At a building's flag ----

    // The building north-west of the flag the knight stands on, where it is a military building (or the castle) of another player.
    Building? HostileBuilding(Settler knight)
    {
        var (_, _, node) = Movement.Neighbour(knight, 4);
        var building = Movement.BuildingAt(node);

        return building is not null && IsMilitary(building) && building.Player != knight.Player ? building : null;
    }

    // The four types the states 0x34 and 0x2c test (0x431a24 to 0x431a3a): the military buildings, which have room for knights, and the castle.
    bool IsMilitary(Building building) =>
        building.Type == BuildingType.Castle || (Movement.Tables.Catalog.EntryOf(building.Type)?.KnightRoom ?? 0) > 0;

    // State 0x34 (0x43013b): at the end of its timer the attacker tests the building north-west of the flag (a building that is not marked
    // for take-down and is a military type or the castle). Any other node sends it home (state 0x19, mode 0, timer 0, 0x43044e). A building of
    // its own player takes it in as a reinforcement where the building has room (0x43028d), else it goes home. Another player's building with
    // knights in its list makes it take state 0x2c, frame 0xa7, timer 0xbf, and call one out; with an empty list it is captured (0x430469).
    // A castle of its own player has no room, so it sends the attacker home; another player's castle with defenders in its list calls one out.
    // Another player's castle with no defender is captured by its take-down (CaptureCastle, 0x430515). **Not ported:** the messages the capture
    // posts to both players.
    void AtFlag(int slot, Settler settler, AtEnemyFlag at)
    {
        if (!Movement.TimerRan(settler))
        {
            return;
        }

        var (_, _, node) = Movement.Neighbour(settler, 4);
        var building = Movement.BuildingAt(node);
        var room = building is null ? 0 : Movement.Tables.Catalog.EntryOf(building.Type)?.KnightRoom ?? 0;
        if (
            building is null
            || building.IsDemolishing
            || building.Constructing
            || !IsMilitary(building)
            || (building.Type == BuildingType.Castle && building.Player == settler.Player)
        )
        {
            GoHome(settler);
        }
        else if (building.Player == settler.Player)
        {
            if (building.Knights.Count + building.KnightsComing >= room)
            {
                GoHome(settler);
            }
            else
            {
                building.KnightsComing++;
                StepIn(slot, settler, node);
            }
        }
        else if (building.Knights.Count > 0)
        {
            settler.Frame = 0xa7;
            settler.Timer = 0xbf;
            Movement.Become(settler, new AttackerCalls());
            settler.Stamp = Movement.Clock;
        }
        else if (building.Type == BuildingType.Castle)
        {
            CaptureCastle(settler, building);
        }
        else
        {
            Capture(slot, settler, building, node);
        }
    }

    // The castle branch of the capture (0x430515 to 0x430595): the attacker's timer becomes 0, the conqueror's morale adjustment (+0x15e) rises by 1, and
    // the castle goes through Building_Remove (Removal.TakeDown). The attacker keeps state 0x34; at its next turn it finds the castle burning and
    // goes home. Not ported: the two messages.
    void CaptureCastle(Settler settler, Building castle)
    {
        settler.Timer = 0;
        settler.Stamp = Movement.Clock;
        var players = parts.Players ?? throw new InvalidOperationException("a capture needs the players");
        players.MoraleAdjustment[settler.Player]++;
        (parts.Removal ?? throw new InvalidOperationException("a capture needs the removal")).TakeDown(castle);
        parts.History.RecordBuilding(
            parts.Buildings.SlotOf(castle),
            EventType.Captured,
            Cause.Settlers,
            $"{castle.Player} {settler.Player}"
        );
    }

    // State 0x19 with mode 0 and timer 0 (0x43044e): the knight walks home.
    void GoHome(Settler settler)
    {
        settler.Timer = 0;
        Movement.Become(settler, new SearchesHome(), Movement.ResidueOf(settler.Activity) with { Mode = 0 });
    }

    // The capture (0x430469 onward, docs/rules/military-fight.md, "The capture"): the building's goods, its neighbors, and the roads at it go
    // (Removal.HandOver), the building takes the attacker's player, stays occupied, and counts the attacker as on its way in (byte 8 is 1); the
    // enemy distance is scanned and the territory updated for the new owner, and the attacker steps through the door (state 4, mode 0xff). Its gold
    // and its list stay as they are, and the building asks its new owner's castle for knights from the next turn of its handler.
    void Capture(int slot, Settler settler, Building building, int node)
    {
        var old = building.Player;
        var territory = parts.Territory ?? throw new InvalidOperationException("a capture needs the territory");
        (parts.Removal ?? throw new InvalidOperationException("a capture needs the removal")).HandOver(
            building,
            settler.Player
        );
        building.Player = settler.Player;
        // 0x4305c8 to 0x430658: the building's weight leaves the old owner's weight counter (+0x116) and joins the conqueror's.
        if (parts.Players is { } holders)
        {
            var weight = (uint)(Movement.Tables.Catalog.EntryOf(building.Type)?.Weight ?? 0);
            holders.Weight[old] -= weight;
            holders.Weight[settler.Player] += weight;
        }

        building.Occupied = true;
        building.KnightsComing = 1;

        // A computer player's capture lists the building's flag for the roads-and-flags task (0x430b9b, byte 2 bit 7 of the conqueror's block, INV-0019).
        if (parts.Players is { } players && players.IsComputer(settler.Player) && parts.Flags is { } flags)
        {
            var flag = flags[building.Flag];
            players.FieldsOf(settler.Player)!.Captured.Add(flag.X, flag.Y);
        }

        StepIn(slot, settler, node);
        territory.ScanEnemyDistance(building);
        territory.Update(building.X, building.Y);
        parts.History.RecordBuilding(
            parts.Buildings.SlotOf(building),
            EventType.Captured,
            Cause.Settlers,
            $"{old} {settler.Player}"
        );
    }

    // The step through the door of the building north-west of the flag (0x430469 and 0x43028d): the frame 0x28 plus the height difference, the
    // timer of the step, state 4 with mode 0xff. The door's turn ends it in the knight's start routine (HutWork.PassDoor, KnightRules.Start).
    // A defender that won steps back in the same way (0x432426); its flag's node word stays the attacker's, which the original clears with the
    // attacker's dying figure, so it takes the building's node (Occupy) where an attacker leaves the flag (Move).
    void StepIn(int slot, Settler settler, int node, bool leavesFlag = true)
    {
        var here = Map.Index(settler.X, settler.Y);
        var (x, y, _) = Movement.Neighbour(settler, 4);
        var shape = 0x28 + Movement.Height(node) - Movement.Height(here);
        if (leavesFlag)
        {
            Movement.Move(slot, settler, x, y, node);
        }
        else
        {
            (settler.X, settler.Y) = (x, y);
            Movement.Occupy(node, slot);
        }

        settler.Frame = (byte)shape;
        var time = Movement.Tables.StepTime(shape);
        settler.Timer = time;
        settler.Stamp = Movement.Clock;
        Movement.Become(
            settler,
            new Door
            {
                TimeLeft = (ushort)(time * Movement.Tables.DoorSpeed(Movement.BuildingAt(node))) >> 5,
                IntoBuilding = true,
            }
        );
    }

    // State 0x2c (0x43196a): the building is tested again; with an empty list the attacker goes back to state 0x34 (frame 0xb3, timer 0x7f),
    // else the knight that joined first comes out: it leaves the list (the next one's link is cleared), the building counts one knight outside
    // instead of inside, and the attacker takes state 0x2d with the defender's slot while the defender takes state 0x2e. The castle's byte 8
    // reads 0xff, so its player's count of defenders falls by one instead (0x431b2f to 0x431b81).
    void Calls(int slot, Settler settler, AttackerCalls calls)
    {
        if (!Movement.TimerRan(settler))
        {
            return;
        }

        var building = HostileBuilding(settler);
        if (building is null || building.Knights.Count == 0)
        {
            settler.Frame = 0xb3;
            settler.Timer = RestTimer;
            Movement.Become(
                settler,
                new AtEnemyFlag
                {
                    Trip = new Trip
                    {
                        Remaining = new Vector(0, 0),
                        Purpose = new Attacks(),
                        Memory = 8,
                    },
                }
            );
            settler.Stamp = Movement.Clock;

            return;
        }

        // 0x431ac3 to 0x431ad0: where bit 0 of the building's byte 12 is set, the call clears it and posts the message (not ported).
        building.UnderAttack = false;
        var defenderSlot = building.Knights[0];
        building.Knights.RemoveAt(0);
        if (building.Type == BuildingType.Castle)
        {
            if (parts.Players is { } players)
            {
                players.Defenders[building.Player]--;
            }
        }
        else
        {
            building.KnightsComing++;
        }

        if (building.Knights.Count > 0 && Settlers[building.Knights[0]].Activity is KnightInside next)
        {
            Settlers[building.Knights[0]].Activity = next with { Previous = null };
        }

        settler.Timer = 0;
        Movement.Become(settler, new AttackerAwaits { Defender = defenderSlot });
        settler.Frame = 0xa8;
        Movement.Become(Settlers[defenderSlot], new DefenderComesOut());
    }

    // State 0x2d (0x431ce2): until the defender stands on the flag (state 0x2f) the attacker's turn runs the defender's turn; then the fight's
    // resolution runs (0x431d84).
    void Awaits(int slot, Settler settler, AttackerAwaits awaits)
    {
        var defender = Settlers[awaits.Defender];
        if (defender.Activity is not DefenderStands)
        {
            Registry.Handle(awaits.Defender, defender);

            return;
        }

        Resolve(slot, settler, awaits.Defender, defender, inField: false);
    }

    // State 0x2e (0x432003): the defender steps from the door of its building onto the flag south-east of it and waits the step out in state 5,
    // as the step out of a hut is (HutWork.StepOut), but the flag may hold the attacker.
    void ComesOut(int slot, Settler settler, DefenderComesOut comes)
    {
        var here = Map.Index(settler.X, settler.Y);
        if (Movement.Occupant(here) is { } standing && standing != slot)
        {
            return;
        }

        var (x, y, next) = Movement.Neighbour(settler, 1);
        var door = Movement.BuildingAt(here);
        var shape = 0xd + Movement.Height(next) - Movement.Height(here);
        Movement.Release(here);
        (settler.X, settler.Y) = (x, y);
        settler.Frame = (byte)shape;
        var speed = (byte)(Movement.Tables.DoorSpeed(door) ^ 0x1f);
        settler.Timer = (ushort)((ushort)(Movement.Tables.StepTime(shape) * speed) >> 5);
        settler.Stamp = Movement.Clock;
        settler.Activity = new WaitsOutStep { Then = new DefenderStands() };
    }

    // State 0x2f (0x43216a): the defender stands on the flag.
    static void Stands(int slot, Settler settler, DefenderStands stands)
    {
        settler.Timer = 0;
        settler.Frame = 0x54;
    }

    // State 0x32 (0x43279b): once the defender's dying figure has run its timer out, the attacker frees its slot, clears its link, and calls the
    // next defender (state 0x2c, timer 0).
    void AttackerWins(int slot, Settler settler, AttackerWon won)
    {
        if (!LoserRanOut(won.Defender))
        {
            return;
        }

        Movement.Become(
            settler,
            new AttackerCalls(),
            Movement.ResidueOf(settler.Activity) with
            {
                Heading = 0,
                Next = 0,
            }
        );
        settler.Stamp = Movement.Clock;
        settler.Timer = 0;
    }

    // The dying figure's timer is counted down from its own stamp; true where it ran out, and the slot is freed then (the winner's states 0x32,
    // 0x3e, and 0x3f free the loser's slot at the timer's end: 0x43279b, 0x43683b, 0x43693d). A slot that no longer holds the dying figure (its
    // figure went and another settler took the slot) is gone: that settler is left alone. The guard is inferred: the program's states are
    // not recorded to check the slot's figure, and no recording reaches a slot taken over while a loser dies.
    bool LoserRanOut(int loserSlot)
    {
        if (loserSlot >= Settlers.Count || Settlers.IsFree(loserSlot) || !Settlers[loserSlot].Job.Equals(Dying.Figure))
        {
            return true;
        }

        if (!Movement.TimerRan(Settlers[loserSlot]))
        {
            return false;
        }

        Settlers.Free(loserSlot);

        return true;
    }

    // State 0x33 (0x432857): the dying figure frees its node and its slot when its timer is out.
    void Die(int slot, Settler settler, Dying dying)
    {
        if (!Movement.TimerRan(settler))
        {
            return;
        }

        Movement.Release(Map.Index(settler.X, settler.Y));
        Settlers.Free(slot);
    }

    // ---- The resolution and the blows ----

    // The knight's level; the job of a knight in a fight is a knight's.
    static int LevelOf(Settler knight) => ((Knight)knight.Job).Level;

    // The knight's effective strength (0x431d84): the high word of its level's base (0x400 shifted by the level) times its morale factor, the
    // owner's morale where the node it stands on is not its own player's and the neutral 0x1000 where it is.
    int Effective(Settler knight)
    {
        var owner = Map.At(Map.Index(knight.X, knight.Y)).Owner;
        var foreign = owner.IsNobody || owner.PlayerNumber != knight.Player;
        var factor = foreign && parts.Players is { } players ? players.Morale[knight.Player].Value : NeutralMorale;

        return (int)((uint)(ushort)(0x400 << LevelOf(knight)) * (ushort)factor >> 16);
    }

    // The resolution (0x431d84): both knights stand in the states of the blows, the first draw says who wins (the winner's chance is its share of
    // the two strengths), the loser's weight and count leave its player, and the second draw picks the sequence of blows. The knight that runs it
    // keeps the opponent's slot and whether it won.
    void Resolve(int slot, Settler knight, int opponentSlot, Settler opponent, bool inField)
    {
        var kept = Movement.ResidueOf(knight.Activity).Target >> 8;
        knight.Timer = 0;
        opponent.Timer = 0;
        knight.Stamp = Movement.Clock;
        Movement.Become(opponent, inField ? Waits(opponent) : new DefenderFights());
        var mine = Effective(knight);
        var theirs = Effective(opponent);
        var sum = (ushort)(mine + theirs);
        var won = ((uint)sum * parts.Draws.Draw() >> 16) < (uint)mine;
        var loser = won ? opponent : knight;
        if (parts.Players is { } players)
        {
            players.Strength[loser.Player] -= 1 << LevelOf(loser);
            players.KnightsAt[loser.Player][LevelOf(loser)]--;
        }

        var sequence = parts.Draws.Draw() & 0x70;
        Movement.Become(
            knight,
            new Fights
            {
                InField = inField,
                Opponent = opponentSlot,
                Position = sequence,
                Won = won,
                Blow = kept,
            }
        );
        parts.Hut.RecordWork(slot, EventType.FightStarted, parts.History.SettlerId(opponentSlot).ToString());
    }

    // The walker's state 0x3d, the stub of the fight (0x43683a): its fields stay as they were.
    static WalkerInFight Waits(Settler walker) => ((WalkerInFight)walker.Activity) with { StateCode = 0x3d };

    // State 0x30 and 0x3c (0x4321ff): the timer of the knight runs down and the opponent's timer shows the same time; when it runs out the blows
    // are drawn, one after the other while the time a blow takes (0x48 plus a draw's bits 3 and 4) does not carry out of the timer. A blow takes
    // the next value of the sequence, mirrored for the knight that lost, draws its pose from the choices of the value, and sets both knights'
    // frames.
    void Strike(int slot, Settler knight, Fights fights)
    {
        var opponent = Settlers[fights.Opponent];
        if (!Movement.TimerRan(knight))
        {
            opponent.Timer = knight.Timer;

            return;
        }

        while (true)
        {
            var value = Blows.Blow(fights.Position >> 4, fights.Position & 15);
            if (value >= FightBlows.EndOfSequence)
            {
                End(slot, knight, fights);

                return;
            }

            var blow = fights.Won ? value : 4 - value;
            var pick = (int)((uint)Blows.Choices(blow) * parts.Draws.Draw() >> 16);
            var pose = Blows.Pose(blow, pick);
            knight.Frame = (pose >> 4) + 0x92;
            opponent.Frame = (pose & 15) + 0x9c;
            fights = fights with { Position = fights.Position + 1, Blow = blow };
            knight.Activity = fights;
            if (SettlerMovement.AddToTimer(knight, (parts.Draws.Draw() & 0x18) + 0x48))
            {
                opponent.Timer = knight.Timer;

                return;
            }
        }
    }

    // The end of the blows (0x4322c2): the loser becomes a dying figure, and what each knight does next depends on who won and where.
    void End(int slot, Settler knight, Fights fights)
    {
        Finish(slot, knight, fights);
        var winner = fights.Won ? slot : fights.Opponent;
        var loser = fights.Won ? fights.Opponent : slot;
        parts.Hut.RecordWork(winner, EventType.FightWon, parts.History.SettlerId(loser).ToString());
    }

    void Finish(int slot, Settler knight, Fights fights)
    {
        var opponentSlot = fights.Opponent;
        var opponent = Settlers[opponentSlot];
        if (fights.Won)
        {
            Slay(opponent, VictimFrame);
            knight.Frame = 0xa8;
            knight.Timer = 0;
            if (fights.InField)
            {
                var saved = ((WalkerInFight)opponent.Activity).Word;
                Movement.Become(
                    knight,
                    new WonField
                    {
                        Remaining = new Vector((sbyte)(saved & 0xff), (sbyte)(saved >> 8)),
                        Walker = opponentSlot,
                    }
                );
            }
            else
            {
                Movement.Become(knight, new AttackerWon { Defender = opponentSlot });
                // 0x432388: the castle's byte 8 (0xff) stays; the count of its defenders fell when the defender came out.
                if (
                    HostileBuilding(knight) is { } building
                    && building.Type != BuildingType.Castle
                    && building.KnightsComing > 0
                )
                {
                    building.KnightsComing--;
                }
            }

            return;
        }

        if (fights.InField)
        {
            // The walker won: its slot takes the neighbor's node, and it waits for the neighbor's dying figure (state 0x3f).
            var walker = (WalkerInFight)opponent.Activity;
            Movement.Occupy(Map.Index(knight.X, knight.Y), opponentSlot);
            opponent.Frame = 0xb4;
            opponent.Timer = 0;
            opponent.Activity = walker with { StateCode = 0x3f, Word = slot };
        }
        else
        {
            var (_, _, doorNode) = Movement.Neighbour(opponent, 4);
            StepIn(opponentSlot, opponent, doorNode, leavesFlag: false);
        }

        Slay(knight, LostFrame);
        Movement.Become(knight, new Dying());
    }

    // The loser's figure: the dying job, the frame base plus its job's number, and the timer the figure lasts by (0x4322dd, 0x4325b9).
    void Slay(Settler loser, int frameBase)
    {
        loser.Frame = frameBase + LevelOf(loser);
        loser.Timer = DyingTimer;
        loser.TakeUp(Dying.Figure);
        loser.Stamp = Movement.Clock;
    }

    // ---- In the field ----

    // State 0x35 (0x435e5d): the free walk of a knight (HutWork.KnightWalkOn) behind a look at the six neighbors, east to north: a knight of
    // another player in state 0x35 that no marked node lies west of starts a fight (0x436208); another player's knight in state 2 ends the look
    // (0x43628c) and the walk goes on.
    void KnightWalk(int slot, Settler settler, KnightWalks walk)
    {
        var ran = Movement.TimerRan(settler);
        if (ran && Meets(slot, settler, walk))
        {
            return;
        }

        parts.Hut.KnightWalkOn(slot, settler, ran);
    }

    bool Meets(int slot, Settler walker, KnightWalks walk)
    {
        for (var direction = 0; direction < Direction.Count; direction++)
        {
            var (x, y, index) = Movement.Neighbour(walker, direction);
            if (
                Movement.Occupant(index) is not { } otherSlot
                || Settlers[otherSlot] is not { } other
                || other.Player == walker.Player
            )
            {
                continue;
            }

            if (other.Activity is KnightWalks met)
            {
                var west = Map.Index((x - 1) & (Map.Size.Width - 1), y);
                if (Map.At(west).LakeMark)
                {
                    return false;
                }

                Begin(slot, walker, walk, otherSlot, other, met, direction);

                return true;
            }

            if (other.Job is Knight && other.Activity is Walks)
            {
                return false;
            }
        }

        return false;
    }

    // The walker takes state 0x36 (frame 0x63, timer 0xff) and keeps the neighbor's vector bytes; the neighbor takes state 0x37 with the walker's
    // slot and the direction of the step that leads to it.
    static void Begin(
        int slot,
        Settler walker,
        KnightWalks walk,
        int otherSlot,
        Settler other,
        KnightWalks met,
        int direction
    )
    {
        walker.Activity = new WalkerInFight
        {
            StateCode = 0x36,
            Remaining = walk.Trip.Remaining,
            Word = (met.Trip.Remaining.East & 0xff) | ((met.Trip.Remaining.South & 0xff) << 8),
        };
        walker.Frame = 0x63;
        walker.Timer = 0xff;
        other.Activity = new MetInFight
        {
            StateCode = 0x37,
            Remaining = met.Trip.Remaining,
            Direction = direction,
            Walker = slot,
        };
    }

    // The walker's states (0x4362ba, 0x4367ed, 0x43683a, 0x43693d).
    void WalkerTurn(int slot, Settler settler, WalkerInFight walker)
    {
        switch (walker.StateCode)
        {
            case 0x36:
                // The timer only counts down: a turn past its end keeps the low byte.
                if (Movement.TimerRan(settler))
                {
                    settler.Timer = (ushort)(settler.Timer & 0xff);
                }

                break;
            case 0x3a:
                if (Movement.TimerRan(settler))
                {
                    settler.Timer = 0;
                    settler.Activity = walker with { StateCode = 0x3b };
                }

                break;
            case 0x3f:
                if (LoserRanOut(walker.Word))
                {
                    settler.Frame = 0xb3;
                    settler.Timer = 0;
                    settler.Stamp = Movement.Clock;
                    settler.Activity = new KnightWalks
                    {
                        Trip = new Trip
                        {
                            Remaining = walker.Remaining,
                            Purpose = new Attacks(),
                            Memory = 0,
                        },
                    };
                }

                break;
        }
    }

    // The neighbor's states (0x4362fc, 0x43635a, 0x436748).
    void MetTurn(int slot, Settler settler, MetInFight met)
    {
        switch (met.StateCode)
        {
            case 0x37:
                if (Movement.TimerRan(settler))
                {
                    settler.Frame = 0xa7;
                    if (!SettlerMovement.AddToTimer(settler, 0xbf))
                    {
                        settler.Timer = 0;
                    }

                    settler.Activity = met with { StateCode = 0x38 };
                }

                break;
            case 0x38:
                if (Movement.TimerRan(settler))
                {
                    settler.Frame = 0xa8;
                    settler.Timer = 0;
                    settler.Activity = met with { StateCode = 0x39 };
                    StepOnto(met.Walker, Settlers[met.Walker], settler, met.Direction);
                }

                break;
            default:
                var walker = Settlers[met.Walker];
                if (walker.Activity is not WalkerInFight { StateCode: 0x3b })
                {
                    Registry.Handle(met.Walker, walker);

                    break;
                }

                Resolve(slot, settler, met.Walker, walker, inField: true);

                break;
        }
    }

    // The walker steps onto the neighbor's node in the direction (0x4363ad to 0x436747): its vector takes the step, its old node is left, it takes
    // the step's frame and the step's time less 1, and state 0x3a. The node word of the new node stays the neighbor's.
    void StepOnto(int slot, Settler walker, Settler neighbor, int direction)
    {
        var from = Map.Index(walker.X, walker.Y);
        var to = Map.Index(neighbor.X, neighbor.Y);
        var shape = 4 + (9 * direction) + Movement.Height(to) - Movement.Height(from);
        var state = (WalkerInFight)walker.Activity;
        Movement.Release(from);
        (walker.X, walker.Y) = (neighbor.X, neighbor.Y);
        walker.Timer = (ushort)(Movement.Tables.StepTime(shape) - 1);
        walker.Frame = (byte)shape;
        walker.Stamp = Movement.Clock;
        walker.Activity = state with { StateCode = 0x3a, Remaining = state.Remaining.After(direction) };
    }

    // State 0x3e (0x43683b): once the walker's dying figure has run its timer out, its slot is freed and the neighbor rests (state 0x40, frame
    // 0xb3, timer 0x7f).
    void WinsField(int slot, Settler settler, WonField won)
    {
        if (!LoserRanOut(won.Walker))
        {
            return;
        }

        settler.Frame = 0xb3;
        settler.Timer = RestTimer;
        settler.Stamp = Movement.Clock;
        settler.Activity = new ResumesWalk { Remaining = won.Remaining };
    }

    // State 0x40 (0x436a1a): after its rest the knight takes its walk up again.
    // simplicity: the original walks home (state 0x19) where byte 15 is 0, which the vector kept by state 0x3e never leaves.
    void Resume(int slot, Settler settler, ResumesWalk resume)
    {
        if (!Movement.TimerRan(settler))
        {
            return;
        }

        settler.Timer = 0;
        settler.Activity = new KnightWalks
        {
            Trip = new Trip
            {
                Remaining = resume.Remaining,
                Purpose = new Attacks(),
                Memory = 0,
            },
        };
    }

    ActivityRegistry Registry => _registry ?? throw new InvalidOperationException("the fight is not registered");
}
