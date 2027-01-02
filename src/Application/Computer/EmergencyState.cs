using OpenSettlers.Domain;

namespace OpenSettlers.Application.Computer;

/// <summary>
/// The state of a player's emergency program (<c>docs/rules/emergency-program.md</c>): the flags of the player block's byte <c>+0x163</c>, the
/// two bytes of planks and stones its castle's placement set aside (<c>+0x164</c>, <c>+0x165</c>), the slots of its first woodcutter, sawmill, and
/// stonecutter site (<c>+0x166</c>, <c>+0x168</c>, <c>+0x16a</c>), and the timer of the shortage (<c>+0x16c</c>). Every player in the game
/// has the program, and the player check <see cref="EmergencyCheck"/> runs it once a pass cycle. It starts when the player's castle is placed
/// (<see cref="Arm"/>) and ends once the three first buildings are as good as built.
/// </summary>
public sealed class EmergencyState
{
    /// <summary>
    /// Whether the program is over, or never started (bit 0 of <c>+0x163</c>): the player setup sets it, the castle's placement clears it, and
    /// the player check sets it once all three first buildings are ready. While it is set no rule of the program acts.
    /// </summary>
    public bool Over { get; internal set; } = true;

    /// <summary>Whether the castle holds no plank (bit 1): a plank emergency.</summary>
    public bool PlankShortage { get; internal set; }

    /// <summary>Whether the castle holds no stone (bit 2): a stone emergency.</summary>
    public bool StoneShortage { get; internal set; }

    /// <summary>Whether the first woodcutter's site is ready (bit 3).</summary>
    public bool WoodcutterReady { get; internal set; }

    /// <summary>Whether the first sawmill's site is ready (bit 4).</summary>
    public bool SawmillReady { get; internal set; }

    /// <summary>Whether the first stonecutter's site is ready (bit 5); the start of a granite mine sets it as well.</summary>
    public bool StonecutterReady { get; internal set; }

    /// <summary>
    /// Whether the shortage restricts the player's sites (bit 6): the first shortage sets it, and the end of the emergency clears it. While it is
    /// set only the first three sites ask for a builder, and only a woodcutter's, stonecutter's, or sawmill's site asks for a digger.
    /// </summary>
    public bool Restricted { get; internal set; }

    /// <summary>The checks left before a shortage pays the owed goods back (the word at <c>+0x16c</c>); 2 where a shortage begins.</summary>
    public int Timer { get; internal set; }

    /// <summary>The planks the castle's placement set aside, owed to the castle (the byte at <c>+0x164</c>).</summary>
    public int OwedPlanks { get; internal set; }

    /// <summary>The stones the castle's placement set aside, owed to the castle (the byte at <c>+0x165</c>).</summary>
    public int OwedStones { get; internal set; }

    /// <summary>The slot of the first woodcutter's site, 0 for none (the word at <c>+0x166</c>).</summary>
    public int FirstWoodcutter { get; internal set; }

    /// <summary>The slot of the first sawmill's site, 0 for none (the word at <c>+0x168</c>).</summary>
    public int FirstSawmill { get; internal set; }

    /// <summary>The slot of the first stonecutter's site, 0 for none (the word at <c>+0x16a</c>).</summary>
    public int FirstStonecutter { get; internal set; }

    /// <summary>
    /// Whether the site in the slot is one of the first three (the three tests of <c>0x42d5b7</c>): the program lets those ask for materials and
    /// workers in a shortage.
    /// </summary>
    public bool IsFirst(int slot) => slot == FirstWoodcutter || slot == FirstSawmill || slot == FirstStonecutter;

    /// <summary>The whole state as values.</summary>
    internal EmergencyProgramState State() =>
        new()
        {
            Over = Over,
            PlankShortage = PlankShortage,
            StoneShortage = StoneShortage,
            WoodcutterReady = WoodcutterReady,
            SawmillReady = SawmillReady,
            StonecutterReady = StonecutterReady,
            Restricted = Restricted,
            Timer = Timer,
            OwedPlanks = OwedPlanks,
            OwedStones = OwedStones,
            FirstWoodcutter = FirstWoodcutter,
            FirstSawmill = FirstSawmill,
            FirstStonecutter = FirstStonecutter,
        };

    /// <summary>Takes back the state <see cref="State"/> gave.</summary>
    internal void Restore(EmergencyProgramState state)
    {
        Over = state.Over;
        PlankShortage = state.PlankShortage;
        StoneShortage = state.StoneShortage;
        WoodcutterReady = state.WoodcutterReady;
        SawmillReady = state.SawmillReady;
        StonecutterReady = state.StonecutterReady;
        Restricted = state.Restricted;
        Timer = state.Timer;
        OwedPlanks = state.OwedPlanks;
        OwedStones = state.OwedStones;
        FirstWoodcutter = state.FirstWoodcutter;
        FirstSawmill = state.FirstSawmill;
        FirstStonecutter = state.FirstStonecutter;
    }

    /// <summary>
    /// The castle's placement (<c>0x442704</c>) starts the program: it clears bits 0 to 5 (bit 6 stays), the three slots, and the timer, and sets
    /// the planks and stones it took off the start stock aside.
    /// </summary>
    internal void Arm(int owedPlanks, int owedStones)
    {
        Over = false;
        PlankShortage = false;
        StoneShortage = false;
        WoodcutterReady = false;
        SawmillReady = false;
        StonecutterReady = false;
        FirstWoodcutter = 0;
        FirstSawmill = 0;
        FirstStonecutter = 0;
        Timer = 0;
        OwedPlanks = owedPlanks;
        OwedStones = owedStones;
    }

    /// <summary>
    /// A building is placed in the slot (<c>Building_Place</c>, <c>0x449a63</c>): while the program runs, the first woodcutter, sawmill, and
    /// stonecutter of the player each take the slot as the first of their kind, where none is noted yet.
    /// </summary>
    internal void NotePlaced(BuildingType type, int slot)
    {
        if (Over)
        {
            return;
        }

        if (FirstWoodcutter == 0 && type == BuildingType.Woodcutter)
        {
            FirstWoodcutter = slot;
        }

        if (FirstSawmill == 0 && type == BuildingType.Sawmill)
        {
            FirstSawmill = slot;
        }

        if (FirstStonecutter == 0 && type == BuildingType.Stonecutter)
        {
            FirstStonecutter = slot;
        }
    }

    /// <summary>A building in the slot is taken down (<c>0x462ad5</c>, from <c>Building_Remove</c>): a first site of the slot is forgotten.</summary>
    internal void Forget(int slot)
    {
        if (FirstSawmill == slot)
        {
            FirstSawmill = 0;
        }

        if (FirstStonecutter == slot)
        {
            FirstStonecutter = 0;
        }

        if (FirstWoodcutter == slot)
        {
            FirstWoodcutter = 0;
        }
    }
}
