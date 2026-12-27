namespace OpenSettlers.Adapters.Simulation;

/// <summary>The fields of the original's settler item that the typed settler does not hold as they are (bytes 10 to 15, and the stamp).</summary>
public readonly record struct SettlerFields
{
    /// <summary>Byte 10, the state.</summary>
    public required int State { get; init; }

    /// <summary>Byte 11, what the settler walks to, or the good a carrier or boatman carries.</summary>
    public required int Mode { get; init; }

    /// <summary>The word at 12: the flag the settler walks to, a good's destination, the door's time, or a vector.</summary>
    public required int Target { get; init; }

    /// <summary>Byte 14: the direction back, a storage's slot, or a walk's count.</summary>
    public required int Heading { get; init; }

    /// <summary>Byte 15: the state after a step's wait, a walk's memory, or a count.</summary>
    public required int Next { get; init; }

    /// <summary>The word at 8. For the carrier or boatman that waits next to a flag, its low byte holds the
    /// approach.</summary>
    public required ushort Stamp { get; init; }
}

/// <summary>
/// The exporter of the typed settler: it writes the original's state, mode, target, heading, and next (bytes 10 to 15 of the
/// settler's item) and the stamp, field for field, for the digest, the event snapshots, and the readouts (ADR 0013). The
/// original shares those four fields between its states; each activity here writes the ones it uses from its own data, and the
/// others from its <see cref="Residue"/>, which the rules never name: only this class and <c>Become</c> handle it.
/// </summary>
public static class SettlerEncoder
{
    const int StorageMode = 0xfe;

    // The mode of a settler a storage's settlers switch sends out (0x438f68).
    const int WanderMode = 0xfd;
    const int BuildingMode = 0xff;
    const int GeologistMode = 6;
    const int WayBackMark = 0x80;
    const int BlowingMode = 0xff;
    const int SearchingMode = 1;
    const int SecondFigureBit = 0x80;
    const int WalksState = 2;
    const int PutsDownState = 0xd;

    /// <summary>The stable name of the one state every added converter's work shares (ADR 0022); no original state code has it.</summary>
    public const string ConvertsName = "converts";

    /// <summary>
    /// The state the exporters write for the work of an added converter: the exporter word of <see cref="ConvertsName"/>
    /// (<see cref="ExporterWords"/>), whose low byte is clear, so it equals no state code of the original (bytes 0 to 0x4a). Every place
    /// that writes or reads a state holds it as the whole word.
    /// </summary>
    public static readonly int ConvertsState = ExporterWords.Of(ConvertsName);

    /// <summary>The original's fields for the settler.</summary>
    public static SettlerFields Fields(Settler settler, ContentCatalog catalog)
    {
        var raw = Of(settler.Activity, catalog);
        var stamp = settler.Stamp;
        if (settler.Activity is WaitsOffRoad { Approach: var approach })
        {
            // The carrier or boatman that waits next to a flag keeps the heading it stopped with in the low byte of its
            // stamp. It keeps it from the state 0x42 to the states 0x43 to 0x45, which the going of its road leads it to.
            stamp = (ushort)((stamp & 0xff00) | (byte)approach.Value);
        }

        return new SettlerFields
        {
            State = raw.State,
            Mode = raw.Mode,
            Target = raw.Target,
            Heading = raw.Heading,
            Next = raw.Next,
            Stamp = stamp,
        };
    }

    /// <summary>The bytes the activity leaves as they are when the settler takes up another activity.</summary>
    internal static Residue ResidueOf(Activity activity, ContentCatalog catalog)
    {
        var raw = Of(activity, catalog);

        return new Residue
        {
            Mode = raw.Mode,
            Target = raw.Target,
            Heading = raw.Heading,
            Next = raw.Next,
        };
    }

    /// <summary>The bytes the settler's activity leaves as they are when the settler takes up another activity.</summary>
    public static Residue ResidueOf(Settler settler, ContentCatalog catalog) => ResidueOf(settler.Activity, catalog);

    /// <summary>The word the original's settler item holds for a good's destination flag: the flag's slot plus one, 0 for none.</summary>
    internal static int DestinationWord(int? destination) => destination is { } slot ? slot + 1 : 0;

    readonly record struct Raw
    {
        public required int State { get; init; }

        public required int Mode { get; init; }

        public required int Target { get; init; }

        public required int Heading { get; init; }

        public required int Next { get; init; }
    }

    static Raw Of(Activity activity, ContentCatalog catalog)
    {
        var r = activity.Residue;

        return activity switch
        {
            WaitsInCastle a => new()
            {
                State = a.Code,
                Mode = r.Mode,
                Target = r.Target,
                Heading = a.Storage,
                Next = r.Next,
            },
            Walks a => new()
            {
                State = a.Code,
                Mode = ModeOf(a.Errand),
                Target = TargetOf(a.Errand),
                Heading = a.Heading.Value,
                Next = a.Tries,
            },
            WalksRoad a => new()
            {
                State = a.Code,
                Mode = GoodWords.Of(catalog, a.Load?.Good ?? Good.None),
                Target = a.Load is { } load ? DestinationWord(load.Destination) : r.Target,
                Heading = a.Heading.Value,
                Next = a.Marked ? 0xff : a.Waits,
            },
            Door a => new()
            {
                State = a.Code,
                Mode =
                    a.EnteringStorage ? StorageMode
                    : a.IntoBuilding ? BuildingMode
                    : r.Mode,
                Target = a.TimeLeft,
                Heading = r.Heading,
                Next = r.Next,
            },
            WaitsOutStep a => Of(a.Then, catalog) with { State = a.Code, Next = a.Then.Code },
            EntersBuilding a => new()
            {
                State = a.Code,
                Mode = a.Storage ? StorageMode : r.Mode,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            StepsOntoFlag a => Of(a.Then, catalog) with { State = a.Code, Next = a.Then.Code },
            LeavesToAttack a => Of(a.Then, catalog) with { State = a.Code, Next = a.Then.Code },
            AtEnemyFlag a => OfTrip(a.Code, a.Trip),
            Builds a => new()
            {
                State = a.Code,
                Mode = a.Blowing ? BlowingMode : SearchingMode,
                Target = a.Site,
                Heading = a.Materials | (a.SecondFigure ? SecondFigureBit : 0),
                Next = a.Blows,
            },
            LeavesSite a => new()
            {
                State = a.Code,
                Mode = StorageMode,
                Target = 0,
                Heading = 0,
                Next = WalksState,
            },
            // The digger's work: the pass in byte 11, the site's height and the node of the pass in the word at 12, the phase in byte 14.
            Digs a => new()
            {
                State = a.Code,
                Mode = a.Pass,
                Target = a.Target | (a.Node << 8),
                Heading = a.Phase,
                Next = r.Next,
            },
            // The sawmiller's work: byte 11 is 0xff while he saws and 0 while he waits for a log; with the plank in his hands it holds the
            // good, the word at 12 is 0, and byte 15 is the state he lays it down in.
            Saws a => new()
            {
                State = a.Code,
                Mode = a.Sawing ? BlowingMode : 0,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            // The converter worker's work: the state and the byte 11 the recipe's encoding names, where a test of an original converter
            // states one; the work of an added converter is the one shared state (ConvertsState) with byte 11 counting the stretches
            // (0 while he waits for his inputs).
            // The encoding of the smelters' work counts the stretches left down in the low byte of the word at 12.
            Converts a => new()
            {
                State = a.Recipe.Encoding?.State ?? ConvertsState,
                Mode = a.Recipe.Encoding?.Mode switch
                {
                    RecipeMode.Working or RecipeMode.Countdown => a.Phase == 0 ? 0 : BlowingMode,
                    _ => a.Phase,
                },
                Target =
                    a.Recipe.Encoding?.Mode == RecipeMode.Countdown && a.Phase != 0
                        ? (r.Target & 0xff00) | (a.Recipe.Stretches.Length - a.Phase)
                        : r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            // The miller's work: byte 11 counts the stretches of the work (0 while he waits for grain).
            Grinds a => new()
            {
                State = a.Code,
                Mode = a.Phase,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            // The miner's work: byte 11 holds the stretch of the cycle, byte 13 the good his last try brought out.
            Mines a => new()
            {
                State = a.Code,
                Mode = a.Phase,
                Target = (r.Target & 0xff) | ((GoodWords.Of(catalog, a.Dug) & 0xff) << 8),
                Heading = r.Heading,
                Next = r.Next,
            },
            // The smelter worker's work: byte 11 is 0xff while he works and 0 while he waits for coal and ore; the low byte of the word at 12
            // counts the stretches left, and the byte 13 (the smelter's type) stays.
            Smelts a => new()
            {
                State = a.Code,
                Mode = a.Phase == 0 ? 0 : BlowingMode,
                Target = a.Phase == 0 ? r.Target : (r.Target & 0xff00) | a.Remaining,
                Heading = r.Heading,
                Next = r.Next,
            },
            // The toolmaker's work: byte 11 counts the strokes of the work (0 while he waits for a plank and an iron).
            MakesTools a => new()
            {
                State = a.Code,
                Mode = a.Stroke,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            // The boat builder's work: byte 11 counts the strokes of the work (0 while he waits for a plank).
            MakesBoats a => new()
            {
                State = a.Code,
                Mode = a.Stroke,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            // The weaponsmith's work: byte 11 counts the strokes of the work (0 while he waits for coal and iron).
            MakesWeapons a => new()
            {
                State = a.Code,
                Mode = a.Stroke,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            // The baker's work: byte 11 counts the stretches of the work (0 while he waits for flour).
            Bakes a => new()
            {
                State = a.Code,
                Mode = a.Phase,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            // The pig farmer's work: byte 11 counts the stretches of the work (0 while he waits for grain).
            TendsPigs a => new()
            {
                State = a.Code,
                Mode = a.Phase,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            // The butcher's work: byte 11 is 0xff while he works on a pig and 0 while he waits for one.
            Butchers a => new()
            {
                State = a.Code,
                Mode = a.Working ? BlowingMode : 0,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            StepsOutWithGood a => new()
            {
                State = a.Code,
                Mode = GoodWords.Of(catalog, a.Good),
                Target = DestinationWord(a.Destination),
                Heading = r.Heading,
                Next = PutsDownState,
            },
            PutsDownGood a => new()
            {
                State = a.Code,
                Mode = GoodWords.Of(catalog, a.Good),
                Target = DestinationWord(a.Destination),
                Heading = r.Heading,
                Next = r.Next,
            },
            HandsOver a => new()
            {
                State = a.Code,
                Mode = GoodWords.Of(catalog, a.Load?.Good ?? Good.None),
                Target = a.Load is { } load ? DestinationWord(load.Destination) : r.Target,
                Heading = a.Heading.Value,
                Next = a.Marked ? 0xff : 0,
            },
            Leaving a => new()
            {
                State = a.Code,
                Mode = ModeOf(a.Errand),
                Target = TargetOf(a.Errand),
                Heading = r.Heading,
                Next = r.Next,
            },
            WalksFree a => OfTrip(a.Code, a.Trip),
            RowsToShore a => OfTrip(a.Code, a.Trip),
            KnightWalks a => OfTrip(a.Code, a.Trip),
            // The knight inside a military building: the word at 14 holds the knight that went in before him (the building's list of
            // knights inside, whose head the building's word at 10 holds).
            KnightInside a => new()
            {
                State = a.Code,
                Mode = r.Mode,
                Target = r.Target,
                Heading = (a.Previous ?? 0) & 0xff,
                Next = (a.Previous ?? 0) >> 8,
            },
            // The states of a fight (docs/rules/military-fight.md): the word at 14 is the opponent's slot where the state has one.
            AttackerAwaits a => LinkedTo(a.Code, r, a.Defender),
            AttackerWon a => LinkedTo(a.Code, r, a.Defender),
            DefenderComesOut a => new()
            {
                State = a.Code,
                Mode = r.Mode,
                Target = r.Target,
                Heading = r.Heading,
                Next = 0x2f,
            },
            Fights a => new()
            {
                State = a.Code,
                Mode = a.Position,
                Target = (a.Blow << 8) | (a.Won ? 1 : 0),
                Heading = a.Opponent & 0xff,
                Next = a.Opponent >> 8,
            },
            WalkerInFight a => new()
            {
                State = a.Code,
                Mode = a.Remaining.East & 0xff,
                Target = (1 << 8) | (a.Remaining.South & 0xff),
                Heading = a.Word & 0xff,
                Next = a.Word >> 8,
            },
            MetInFight a => new()
            {
                State = a.Code,
                Mode = a.Remaining.East & 0xff,
                Target = (a.Direction << 8) | (a.Remaining.South & 0xff),
                Heading = a.Walker & 0xff,
                Next = a.Walker >> 8,
            },
            WonField a => new()
            {
                State = a.Code,
                Mode = 1,
                Target = ((a.Remaining.South & 0xff) << 8) | (a.Remaining.East & 0xff),
                Heading = a.Walker & 0xff,
                Next = a.Walker >> 8,
            },
            ResumesWalk a => new()
            {
                State = a.Code,
                Mode = a.Remaining.East & 0xff,
                Target = a.Remaining.South & 0xff,
                Heading = 0,
                Next = 1,
            },
            Cuts a => new()
            {
                State = a.Code,
                Mode = a.Back.East & 0xff,
                Target = ((a.SecondVariant ? 0xff : 0) << 8) | (a.Back.South & 0xff),
                Heading = a.Count,
                Next = a.Memory,
            },
            // The fisher's cast: the way back in bytes 11 and 12, the turns in byte 13, the catch in byte 14, the casts in byte 15.
            Fishes a => new()
            {
                State = a.Code,
                Mode = a.Back.East & 0xff,
                Target = (a.Turns << 8) | (a.Back.South & 0xff),
                Heading = a.Caught ? 1 : 0,
                Next = a.Casts,
            },
            // The stonecutter's cut: the way back in bytes 11 and 12, the part of the cut in byte 13, the quarter in the word at 14.
            CutsStone a => new()
            {
                State = a.Code,
                Mode = a.Back.East & 0xff,
                Target = (a.Phase << 8) | (a.Back.South & 0xff),
                Heading = a.Quarter & 0xff,
                Next = a.Quarter >> 8,
            },
            // The forester's wait: the way back in bytes 11 and 12 (and again, as the arrival left it, in byte 13 and the next word's
            // low byte), byte 14 not 0 once the sapling is down, and the walk's memory in byte 15.
            Plants a => new()
            {
                State = a.Code,
                Mode = a.Back.East & 0xff,
                Target = ((a.Back.East & 0xff) << 8) | (a.Back.South & 0xff),
                Heading = a.Planted ? 0xff : 0,
                Next = a.Memory,
            },
            // The geologist's test: the way back in bytes 11 and 12 and 14, byte 13 not 0 once he has shown the sign, and the walk's memory in
            // byte 15.
            TestsGround a => new()
            {
                State = a.Code,
                Mode = a.Back.East & 0xff,
                Target = ((a.Shown ? 0xff : 0) << 8) | (a.Back.South & 0xff),
                Heading = a.Back.South & 0xff,
                Next = a.Memory,
            },
            // The farmer's wait: the way back in bytes 11 and 12, byte 13 1 while he harvests and 0 while he sows, and the walk's memory in byte 15.
            TendsField a => new()
            {
                State = a.Code,
                Mode = a.Back.East & 0xff,
                Target = ((a.Harvests ? 1 : 0) << 8) | (a.Back.South & 0xff),
                Heading = 0,
                Next = a.Memory,
            },
            SearchesHome a => new()
            {
                State = a.Code,
                Mode = a.FarEndFirst ? a.FarEndMark : 0,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
            WaitsAtFlag a => new()
            {
                State = a.Code,
                Mode = a.Direction.Value,
                Target = a.Flag,
                Heading = r.Heading,
                Next = r.Next,
            },
            ClaimsNode a => new()
            {
                State = a.Code,
                Mode = r.Mode,
                Target = r.Target,
                Heading = a.Heading.Value,
                Next = r.Next,
            },
            _ => new()
            {
                State = activity.Code,
                Mode = r.Mode,
                Target = r.Target,
                Heading = r.Heading,
                Next = r.Next,
            },
        };
    }

    // A state whose only named byte is the word at 14, the slot of the knight it fights.
    static Raw LinkedTo(int state, Residue r, int slot) =>
        new()
        {
            State = state,
            Mode = r.Mode,
            Target = r.Target,
            Heading = slot & 0xff,
            Next = slot >> 8,
        };

    static int ModeOf(Errand errand) =>
        errand switch
        {
            ToBuilding => BuildingMode,
            ToFlag => GeologistMode,
            ToRoad road => road.Direction.Value,
            ToWander => WanderMode,
            _ => StorageMode,
        };

    static int TargetOf(Errand errand) => errand.Flag;

    // A free walk: the vector's east steps in the mode and its south steps in the low byte of the target, the way-back mark in
    // the high byte of the target and the way back's south steps (or what the walk is for) in the heading.
    static Raw OfTrip(int state, Trip trip)
    {
        var (mark, heading) = trip.Purpose switch
        {
            ToTree tree => (tree.Back.East & 0xff, tree.Back.South),
            ToHeap heap => (heap.Back.East & 0xff, heap.Back.South),
            ToWater water => (water.Back.East & 0xff, water.Back.South),
            ToSpot spot => (spot.Back.East & 0xff, spot.Back.South),
            ToField field => (field.Back.East & 0xff, field.Back.South),
            ToDeposit deposit => (deposit.Back.East & 0xff, deposit.Back.South),
            BackToHut back => (WayBackMark, back.Carrying ? 1 : 0),
            Attacks => (0, 0),
            _ => (WayBackMark, -1),
        };

        return new Raw
        {
            State = state,
            Mode = trip.Remaining.East & 0xff,
            Target = (mark << 8) | (trip.Remaining.South & 0xff),
            Heading = heading,
            Next = trip.Memory,
        };
    }
}
