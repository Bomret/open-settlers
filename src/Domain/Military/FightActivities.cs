namespace OpenSettlers.Domain.Military;

// The settler states of a fight between two knights of different players (docs/rules/military-fight.md): the attacker at a building's flag
// (0x2c to 0x34), the defender that comes out of the building (0x2e, 0x2f, 0x31), and the two knights that meet in the field (0x36 to 0x40).
// Each record keeps the original's state code and the bytes of the item its state uses (INV-0006); the bytes it does not use stay in the
// residue. The view draws a knight in each of these states but the defender's coming out (state 0x2e, frame 0: the original's view pass draws
// no sprite for it, docs/rules/military-fight.md, "Drawing the fight"): the figure is the frame's, as a walking settler's is.

/// <summary>
/// State 0x2c (<c>0x43196a</c>): the attacker stands on the flag of the building it attacks and tests the building each turn: with a knight
/// in the building's list, it calls the last of the list out, else it goes back to state 0x34.
/// </summary>
public sealed record AttackerCalls : Activity
{
    /// <inheritdoc />
    public override int Code => 0x2c;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x2d (<c>0x431ce2</c>): the attacker waits for the defender it called to stand on the flag; the word at 14 holds the defender's slot.
/// While the defender is not in state 0x2f, the attacker's turn runs the defender's turn. The resolution runs at the end of this state.
/// </summary>
public sealed record AttackerAwaits : Activity
{
    /// <summary>The slot of the defender that comes out.</summary>
    public required int Defender { get; init; }

    /// <inheritdoc />
    public override int Code => 0x2d;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x2e (<c>0x432003</c>): the defender steps from the door of its building onto the flag south-east of it and waits the step out in
/// state 5; byte 15 holds the state 0x2f it takes after.
/// </summary>
public sealed record DefenderComesOut : Activity
{
    /// <inheritdoc />
    public override int Code => 0x2e;
}

/// <summary>State 0x2f (<c>0x43216a</c>): the defender stands on the flag (frame 0x54) and waits for the attacker to start the fight.</summary>
public sealed record DefenderStands : Activity
{
    /// <inheritdoc />
    public override int Code => 0x2f;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x30 for the attacker at a flag and 0x3c for the knight that found its neighbor in the field (<c>0x4321ff</c>): the blows of a
/// fight. The state is one of two knights; the word at 14 holds the opponent's slot. Byte 11 holds the position in the blow table
/// (<see cref="FightBlows"/>): the sequence times 16 plus the index of the next blow. Byte 12 is 1 where this knight wins. Byte 13 holds the
/// last blow's value (before the first blow, whatever byte 13 held).
/// </summary>
public sealed record Fights : Activity
{
    /// <summary>Whether the fight is a meeting in the field (state 0x3c) and not at a building's flag (state 0x30).</summary>
    public required bool InField { get; init; }

    /// <summary>The slot of the opponent.</summary>
    public required int Opponent { get; init; }

    /// <summary>The sequence of blows times 16 plus the index of the next blow in it.</summary>
    public required int Position { get; init; }

    /// <summary>Whether the draw of the resolution made this knight the winner.</summary>
    public required bool Won { get; init; }

    /// <summary>The value of the last blow, 0 to 4.</summary>
    public required int Blow { get; init; }

    /// <inheritdoc />
    public override int Code => InField ? 0x3c : 0x30;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x31: the defender at a flag in a fight. Its routine only returns; the attacker's turn draws the blows and sets both knights' frames.
/// </summary>
public sealed record DefenderFights : Activity
{
    /// <inheritdoc />
    public override int Code => 0x31;

    /// <inheritdoc />
    public override bool IsDrawn => true;

    /// <summary>
    /// No turn of the view pass: the original's view pass leaves this knight's timer and stamp as the attacker's turn set them (<c>fight-draws.txt</c>),
    /// and the draw takes the timer as the time left.
    /// </summary>
    public override bool TakesEveryPassTurn => false;
}

/// <summary>
/// State 0x32 (<c>0x43279b</c>): the attacker won at a flag; it waits for the defender's dying figure to end and frees its slot, then takes up
/// state 0x2c for the next defender. The word at 14 holds the defender's slot.
/// </summary>
public sealed record AttackerWon : Activity
{
    /// <summary>The slot of the defender that lost.</summary>
    public required int Defender { get; init; }

    /// <inheritdoc />
    public override int Code => 0x32;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x33 (<c>0x432857</c>): the knight that lost stands as a dying figure (job 0x1b, frame 0x93 or 0x98 plus its level) until its timer
/// ends, then clears its node and frees its slot.
/// </summary>
public sealed record Dying : Activity
{
    /// <summary>
    /// The job of the dying figure (the job byte 0x6c of the original, <c>0x4322dd</c>), which the knight that lost a fight takes up whatever
    /// activity it keeps. The engine has no job of its own for it.
    /// </summary>
    public static readonly UnportedJob Figure = new(0x1b);

    /// <inheritdoc />
    public override int Code => 0x33;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// The walker of a meeting in the field, the knight that found a neighbor of another player in state 0x35 (<c>0x435e5d</c>): state 0x36
/// waits (<c>0x4362ba</c>), 0x3a steps onto the neighbor's node (<c>0x4367ed</c>), 0x3b waits for the neighbor's resolution (<c>0x43683a</c>), 0x3d
/// is the stub of the fight (<c>0x43683a</c>), and 0x3f is the walker that won (<c>0x43693d</c>). Bytes 11 and 12 hold the vector left to walk
/// and byte 13 holds 1. The word at 14 holds the neighbor's vector bytes until the walker wins, then the neighbor's slot.
/// </summary>
public sealed record WalkerInFight : Activity
{
    /// <summary>The state code: 0x36, 0x3a, 0x3b, 0x3d, or 0x3f.</summary>
    public required int StateCode { get; init; }

    /// <summary>The vector left to walk.</summary>
    public required Vector Remaining { get; init; }

    /// <summary>The word at 14: the neighbor's bytes 11 and 12 (low and high), or from state 0x3f the neighbor's slot.</summary>
    public required int Word { get; init; }

    /// <inheritdoc />
    public override int Code => StateCode;

    /// <inheritdoc />
    public override bool IsDrawn => true;

    /// <summary>
    /// No turn of the view pass for the stub of the fight (state 0x3d): the original's view pass leaves its timer and stamp as the neighbor's turn
    /// set them (<c>fight-draws.txt</c>), and the draw takes the timer as the time left. The other states take the turn.
    /// </summary>
    public override bool TakesEveryPassTurn => StateCode != 0x3d;
}

/// <summary>
/// The neighbor of a meeting in the field, the knight in state 0x35 that the walker found: state 0x37 (<c>0x4362fc</c>) waits, 0x38
/// (<c>0x43635a</c>) takes the walker onto its node, and 0x39 (<c>0x436748</c>) waits for the walker and runs the resolution. Bytes 11 and 12 hold the
/// vector left to walk, byte 13 the direction of the walker's step onto its node, and the word at 14 the walker's slot.
/// </summary>
public sealed record MetInFight : Activity
{
    /// <summary>The state code: 0x37, 0x38, or 0x39.</summary>
    public required int StateCode { get; init; }

    /// <summary>The vector left to walk.</summary>
    public required Vector Remaining { get; init; }

    /// <summary>The direction from the walker's node to this knight's, 0 to 5.</summary>
    public required int Direction { get; init; }

    /// <summary>The slot of the walker.</summary>
    public required int Walker { get; init; }

    /// <inheritdoc />
    public override int Code => StateCode;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x3e (<c>0x43683b</c>): the neighbor won a meeting in the field; it waits for the walker's dying figure to end and frees its slot.
/// Bytes 11 to 13 hold 1 and then the vector's east and south steps (the vector, one byte on from where the walk keeps it), and the word at 14
/// the walker's slot.
/// </summary>
public sealed record WonField : Activity
{
    /// <summary>The vector the knight walks on with.</summary>
    public required Vector Remaining { get; init; }

    /// <summary>The slot of the walker that lost.</summary>
    public required int Walker { get; init; }

    /// <inheritdoc />
    public override int Code => 0x3e;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x40 (<c>0x436a1a</c>): a knight that won a meeting in the field rests (frame 0xb3, timer 0x7f) and then takes up its walk in state
/// 0x35 with the vector it had left. Byte 15 is 1 while the vector is to be walked.
/// </summary>
public sealed record ResumesWalk : Activity
{
    /// <summary>The vector left to walk.</summary>
    public required Vector Remaining { get; init; }

    /// <inheritdoc />
    public override int Code => 0x40;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0, the item of a free slot of the settler table (<c>0x45e273</c> puts the item on the free list). The slot takes the next settler
/// the table adds (<see cref="SettlerTable.Add"/>).
/// </summary>
public sealed record Freed : Activity
{
    /// <inheritdoc />
    public override int Code => 0;
}
