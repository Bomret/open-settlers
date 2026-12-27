namespace OpenSettlers.Domain.Settlers;

/// <summary>
/// What a settler does at one moment, with exactly the data that doing it needs: waiting in the castle, walking along a
/// road, searching for a tree, walking home. A settler has one activity at a time and leaves it for the next. Each
/// activity type keeps the <see cref="Code"/> of the original's settler state it stands for, so the exporters, the name table,
/// and the readouts show it raw (ADR 0013, INV-0006).
/// </summary>
public abstract record Activity
{
    private protected Activity() { }

    /// <summary>The code of the original's settler state (byte 10 of the settler's item) that the activity stands for.</summary>
    public abstract int Code { get; }

    /// <summary>
    /// The bytes of the original's item that the activity does not use, kept as they were so that they are exported again
    /// exactly (<see cref="Domain.Settlers.Residue"/>). No rule reads or writes them.
    /// </summary>
    public Residue Residue { get; init; }

    /// <summary>
    /// Whether the view draws a settler in this activity, by its frame and the time left of its step (<c>docs/rules/settlers.md</c>,
    /// "Drawing the walk"). Such a settler takes one more turn every pass where the game gives the settlers in view their turns
    /// (<c>MainPass.EveryPassTurns</c>), so its figure does not stand still between its slice turns. That turn is decided by
    /// <see cref="TakesEveryPassTurn"/>, which also holds for the castle's settler and the searching geologist, which are not drawn.
    /// An activity the original draws overrides this; the others are not drawn.
    /// </summary>
    public virtual bool IsDrawn => false;

    /// <summary>
    /// Whether a settler in this activity takes one more turn every pass where the game gives the settlers in view their turns
    /// (<c>MainPass.EveryPassTurns</c>): every activity the view draws, the castle's settler, whose turns grow the castle
    /// under construction (<see cref="BuildsCastle"/>), and the searching geologist, whose search ends in that one turn
    /// (<see cref="LooksForDeposit"/>). The engine gives the turn to each settler in such an activity; the original gives it only to
    /// a settler in view.
    /// </summary>
    public virtual bool TakesEveryPassTurn => IsDrawn;

    /// <summary>
    /// Whether this is one of the activities the play script's <c>fast-forward &lt;job&gt; carrying</c> waits for. One is
    /// a carrier or boatman on its road with a good in its hands. Another is a settler on its free walk back to its hut
    /// with the good it took. So is a hut's worker or a storage's keeper with a good at the door and on the step out of
    /// it. The activities where a settler hands a good over or puts it down are not among them.
    /// </summary>
    public virtual bool Carries => false;

    /// <summary>Where the activity takes the settler along the roads, or null where it takes it nowhere along them.</summary>
    public virtual Errand? GoingTo => null;

    /// <summary>The same activity going to <paramref name="errand"/> instead; an activity that goes nowhere is unchanged.</summary>
    public virtual Activity Redirected(Errand errand) => this;

    /// <summary>The same activity with <paramref name="residue"/> as the bytes it leaves unused.</summary>
    public Activity Carrying(Residue residue) => this with { Residue = residue };
}

/// <summary>State 1: a settler waits in a storage. Each turn it enters its slot in the storage's list of waiting settlers.</summary>
public sealed record WaitsInCastle : Activity
{
    /// <summary>The slot of the storage the settler waits in. The castle is 0.</summary>
    public int Storage { get; init; } = 0;

    /// <inheritdoc />
    public override int Code => 1;
}

/// <summary>An activity that takes the settler along the roads to an errand: a walk, or the way out of the castle to it.</summary>
public abstract record HasErrand : Activity
{
    /// <summary>Where the activity leads.</summary>
    public required Errand Errand { get; init; }

    /// <inheritdoc />
    public override Errand? GoingTo => Errand;

    /// <inheritdoc />
    public override Activity Redirected(Errand errand) => this with { Errand = errand };
}

/// <summary>State 2: the settler walks the roads to <see cref="Errand"/>.</summary>
public sealed record Walks : HasErrand
{
    /// <summary>The direction back to the node the settler came from.</summary>
    public required Heading Heading { get; init; }

    /// <summary>The turns spent on a blocked step (byte 15), counted from 0.</summary>
    public int Tries { get; init; } = 0;

    /// <inheritdoc />
    public override int Code => 2;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>State 3: a carrier or boatman walks its road, with a good in its hands or none.</summary>
public sealed record WalksRoad : Activity
{
    /// <summary>The good the carrier carries, or null.</summary>
    public required Load? Load { get; init; }

    /// <summary>The direction back to the node the carrier came from.</summary>
    public required Heading Heading { get; init; }

    /// <summary>The turns the carrier has spent at the end of a road that holds two carriers.</summary>
    public int Waits { get; init; } = 0;

    /// <summary>Whether the carrier is marked to go: its road was taken down or joined.</summary>
    public bool Marked { get; init; } = false;

    /// <inheritdoc />
    public override int Code => 3;

    /// <inheritdoc />
    public override bool IsDrawn => true;

    /// <inheritdoc />
    public override bool Carries => Load is { Good.IsNone: false };
}

/// <summary>State 4: the settler has stepped through a door and waits out what the door's speed leaves of the step.</summary>
public sealed record Door : Activity
{
    /// <summary>The time the door step has left, where the settler goes on.</summary>
    public required int TimeLeft { get; init; }

    /// <summary>Whether the settler came home to a storage and enters it (the walk home).</summary>
    public bool EnteringStorage { get; init; } = false;

    /// <summary>
    /// Whether the step goes into a military building from its flag, with byte 11 0xff (the building mode, <c>0x432426</c> for a defender
    /// that won, <c>0x430469</c> and <c>0x43028d</c> for an attacker); the encoder writes it so.
    /// </summary>
    public bool IntoBuilding { get; init; } = false;

    /// <inheritdoc />
    public override int Code => 4;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>An activity of a step whose time runs out before the settler takes up <see cref="Then"/>.</summary>
public abstract record StepsBefore : Activity
{
    /// <summary>The activity the settler takes when the step's time has run out.</summary>
    public required Activity Then { get; init; }

    /// <inheritdoc />
    public override Errand? GoingTo => Then.GoingTo;

    /// <inheritdoc />
    public override Activity Redirected(Errand errand) => this with { Then = Then.Redirected(errand) };
}

/// <summary>State 5: the settler waits out a step and then takes up <see cref="StepsBefore.Then"/>.</summary>
public sealed record WaitsOutStep : StepsBefore
{
    /// <inheritdoc />
    public override int Code => 5;

    /// <inheritdoc />
    public override bool IsDrawn => true;

    /// <summary>The step out of the door holds the good the settler lays down after it.</summary>
    public override bool Carries => Then is PutsDownGood;
}

/// <summary>State 6: the settler stands on the flag of the building it walks into and waits for the node of the door.</summary>
public sealed record EntersBuilding : Activity
{
    /// <summary>Whether the building is a storage the settler walks home to.</summary>
    public bool Storage { get; init; } = false;

    /// <inheritdoc />
    public override int Code => 6;
}

/// <summary>State 7: the settler steps from a hut onto its flag, and then takes up <see cref="StepsBefore.Then"/>.</summary>
public sealed record StepsOntoFlag : StepsBefore
{
    /// <inheritdoc />
    public override int Code => 7;
}

/// <summary>
/// State 9: the builder works in the building site he stands in (<c>0x43ec82</c>, <c>docs/rules/construction.md</c>): he takes the site's
/// materials one after the other in the order of the type's order word, and for each makes eight blows that add a step to the site's
/// progress word.
/// </summary>
public sealed record Builds : Activity
{
    /// <summary>The slot of the building site in the building table (the word at 12).</summary>
    public required int Site { get; init; }

    /// <summary>Whether he is making the blows of a material (byte 11 is 0xff) and not looking for the next one (byte 11 is 1).</summary>
    public required bool Blowing { get; init; }

    /// <summary>The materials he has taken so far, the index of the next in the order (the low four bits of byte 14).</summary>
    public required int Materials { get; init; }

    /// <summary>Whether his figure is the second one the types 10, 17, 19, and 22 take (bit 7 of byte 14, the frames 0x64 and 0x6a to 0x6d).</summary>
    public required bool SecondFigure { get; init; }

    /// <summary>The blows left of the material (byte 15).</summary>
    public required int Blows { get; init; }

    /// <inheritdoc />
    public override int Code => 9;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 8: the digger works in the ground of the large site he entered (<c>0x43e45e</c>, <c>docs/rules/digging.md</c>). He makes sixteen
/// passes, the first with <see cref="Pass"/> 15 and the last with 0, over the site's node and its six neighbours; in each he visits the
/// nodes whose height is the pass's, walks onto each, and changes its height by one toward the site's height, lowering in the odd passes and
/// raising in the even ones.
/// </summary>
public sealed record Digs : Activity
{
    /// <summary>The pass he is in, 15 down to 0 (byte 11): the height the pass names is the target's plus a delta the pass number gives.</summary>
    public required int Pass { get; init; }

    /// <summary>The site's height (byte 12).</summary>
    public required int Target { get; init; }

    /// <summary>The node of the pass he works at, 6 (east) down to 0 (the site's node) (byte 13); direction 6 - <see cref="Node"/> leads from the site to it.</summary>
    public required int Node { get; init; }

    /// <summary>Where he is in the work of the node (byte 14): 0 the wait for a busy node, 1 the next node, 2 the dig, 3 the step onto the node.</summary>
    public required int Phase { get; init; }

    /// <inheritdoc />
    public override int Code => 8;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x18: the sawmiller works in the sawmill he stands in (<c>0x4359fe</c>, <c>docs/rules/sawmilling.md</c>). Without a log on site he waits
/// for one; with one, he takes it out of the building's fill and saws for 0x93f clock units, then carries a plank out to the flag.
/// </summary>
public sealed record Saws : Activity
{
    /// <summary>Whether he saws a log (byte 11 is 0xff) and not waits for one (byte 11 is 0).</summary>
    public required bool Sawing { get; init; }

    /// <inheritdoc />
    public override int Code => 0x18;

    /// <summary>Drawn while he saws; waiting for a log he is not drawn.</summary>
    public override bool IsDrawn => Sawing;
}

/// <summary>
/// The converter worker works in the converter he stands in, by the recipe of its building (ADR 0022). Unless every input is on site he
/// waits; with every input on site, he takes one of each out of the building's fill and works the recipe's stretches (<see cref="Phase"/>
/// counts them from 1), then carries the output out to the flag. The activity stands for the state the recipe's encoding names where it
/// has one, a test of an original converter, and for the one shared state <c>converts</c> where it has none.
/// </summary>
public sealed record Converts : Activity
{
    /// <summary>The recipe the worker plays.</summary>
    public required Recipe Recipe { get; init; }

    /// <summary>The stretch of the work: 0 waits until every input is on site, 1 and on are the recipe's stretches in order.</summary>
    public required int Phase { get; init; }

    /// <summary>The state the recipe's encoding names; 0 for a recipe with none, whose state the exporters write as the shared word.</summary>
    public override int Code => Recipe.Encoding?.State ?? 0;

    /// <summary>Drawn exactly while a stretch holds the node; waiting for his inputs or in a stretch that lets it go he is not drawn.</summary>
    public override bool IsDrawn => Phase > 0 && Recipe.Stretches[Phase - 1].HoldsNode;
}

/// <summary>
/// State 0x23: the miller works in the mill he stands in (<c>0x43386b</c>, <c>docs/rules/milling.md</c>). Without grain on site he waits for
/// some; with grain, he takes it out of the building's fill and grinds in four stretches (byte 11 counts them from 1): two grindings of
/// 0x17f clock units with the node held, each followed by a pause of 0x5dc units with the node free. After the fourth he carries
/// the flour out to the flag.
/// </summary>
public sealed record Grinds : Activity
{
    /// <summary>The stretch of the work (byte 11): 0 waits for grain, 1 and 3 grind, 2 and 4 pause.</summary>
    public required int Phase { get; init; }

    /// <inheritdoc />
    public override int Code => 0x23;

    /// <summary>Drawn while he grinds, with the node held (the stretches 1 and 3); waiting for grain or pausing he is not drawn.</summary>
    public override bool IsDrawn => Phase is 1 or 3;
}

/// <summary>
/// State 0x1e: the smelter worker works in the smelter he stands in (<c>0x434133</c>, <c>docs/rules/smelting.md</c>). Without a coal and an ore on
/// site he waits; with both, he takes one of each out of the building's fill and works in stretches of 0x180 clock units, counted down from
/// 0x14 in the low byte of the word at 12. When the count reaches 0 he lets his node go, and after one more stretch he carries the metal out to
/// the flag.
/// </summary>
public sealed record Smelts : Activity
{
    /// <summary>The stretch of the work: 0 waits for coal and ore (byte 11 is 0), 1 works with the node held, 2 is the last stretch with the node free.</summary>
    public required int Phase { get; init; }

    /// <summary>The stretches left (the byte at 12); it has no meaning while he waits.</summary>
    public int Remaining { get; init; }

    /// <inheritdoc />
    public override int Code => 0x1e;

    /// <summary>Drawn while he works with the node held; waiting or in the last stretch he is not drawn.</summary>
    public override bool IsDrawn => Phase == 1;
}

/// <summary>
/// State 0x29: the boat builder works in the boat builder's house he stands in (<c>0x432c01</c>, <c>docs/rules/boat-builder.md</c>). Without a
/// plank on site he waits; with one, he takes it out of the building's fill, holds the house's node, and works seven strokes (byte 11 counts
/// them up from 1) that each raise the boat's progress. Then he lets the node go and carries the boat out to the flag.
/// </summary>
public sealed record MakesBoats : Activity
{
    /// <summary>The stroke of the work (byte 11): 0 waits for a plank, 1 to 8 work with the node held.</summary>
    public required int Stroke { get; init; }

    /// <inheritdoc />
    public override int Code => 0x29;

    /// <summary>Drawn while he works with the node held; waiting for a plank he is not drawn.</summary>
    public override bool IsDrawn => Stroke != 0;
}

/// <summary>
/// State 0x28: the toolmaker works in the toolmaker's building he stands in (<c>0x432e04</c>, <c>docs/rules/toolmaking.md</c>). Without a plank
/// and an iron on site he waits; with both, he takes one of each out of the building's fill and works in three stretches (byte 11 counts them
/// from 1) of 0x600 clock units, the first one 0x5ff. After the last one he lets his node go, picks the tool by the player's tool weights, and
/// carries it out to the flag.
/// </summary>
public sealed record MakesTools : Activity
{
    /// <summary>The stretch of the work (byte 11): 0 waits for a plank and an iron, 1 to 3 work with the node held.</summary>
    public required int Stroke { get; init; }

    /// <inheritdoc />
    public override int Code => 0x28;

    /// <summary>Drawn while he works with the node held; waiting for the goods he is not drawn.</summary>
    public override bool IsDrawn => Stroke != 0;
}

/// <summary>
/// State 0x27: the weaponsmith works in the weaponsmith's building he stands in (<c>0x4330be</c>, <c>docs/rules/weaponsmithing.md</c>). Byte 11 counts
/// his strokes: 0 while he waits, 1 to 6 while he works with the node held. At the first of a pair of weapons he waits for a coal and an iron on
/// site and takes one of each; at the second he takes nothing. After the seventh stroke he lets the node go and carries the weapon out to the flag.
/// </summary>
public sealed record MakesWeapons : Activity
{
    /// <summary>The stroke of the work (byte 11): 0 waits, 1 to 6 work with the node held.</summary>
    public required int Stroke { get; init; }

    /// <inheritdoc />
    public override int Code => 0x27;

    /// <summary>Drawn while he works with the node held; waiting he is not drawn.</summary>
    public override bool IsDrawn => Stroke != 0;
}

/// <summary>
/// State 0x2a: the geologist stands on the flag he searches from and, at each turn, draws up to eight nodes of the first 64 spiral entries
/// around his node for a mountain node to test (<c>0x432a3d</c>, <c>docs/rules/geologist.md</c>). Where one has no object and a mountain
/// triangle, he walks there; two draws of a node that holds a sign, or eight that hold nothing to test, send him home. He is not drawn:
/// the turn is over in one pass.
/// </summary>
public sealed record LooksForDeposit : Activity
{
    /// <inheritdoc />
    public override int Code => 0x2a;

    /// <summary>
    /// The original's view pass (<c>0x42f4f1</c>) gives a settler in view his turn before it builds his draw record, and state 0x2a
    /// always ends in that one turn, with the free walk (state 0x10) or the walk home (state 2), so the geologist in view spends at most
    /// one pass in it. Inferred, not confirmed: that he is never drawn on his flag, which holds only where he reaches the flag before
    /// the view pass in his pass (<c>docs/rules/geologist.md</c>, Search). **Departure from the engine:** the engine gives this turn to every geologist in the
    /// state, in view or not; the original gives it only to one in view (<c>docs/rules/settlers.md</c>). He is not drawn.
    /// </summary>
    public override bool TakesEveryPassTurn => true;
}

/// <summary>
/// State 0x2b: the geologist stands on the node he tests and waits (frame 0x8d, then 0x8e), reads the node's deposit, puts its sign
/// down, and waits again before he turns back (<c>0x4328a9</c>, <c>docs/rules/geologist.md</c>).
/// </summary>
public sealed record TestsGround : Activity
{
    /// <summary>The steps of the way back to the flag, east and south (bytes 11, 12, and 14).</summary>
    public required Vector Back { get; init; }

    /// <summary>Whether he has read the node and shown its sign, and waits to turn back (byte 13 not 0).</summary>
    public required bool Shown { get; init; }

    /// <summary>The memory the free walk to the node left (byte 15).</summary>
    public required int Memory { get; init; }

    /// <inheritdoc />
    public override int Code => 0x2b;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x1d: the miner works in the mine he stands in (<c>0x43430d</c>, <c>docs/rules/mining.md</c>). Byte 11 holds the stretch of the
/// cycle: 0 waits, 1 checks the food, 2 and 3 stand at the pit head, 4 rests and then makes the first try, 6 and 7 make the second and the
/// third, 8 comes up, 9 and 10 hold the load. After a try that took the deposit down, byte 13 holds the good, and the cycle ends in his
/// step out to the flag with it. He is drawn while he holds his node.
/// </summary>
public sealed record Mines : Activity
{
    /// <summary>The stretch of the cycle (byte 11, 0 to 10).</summary>
    public required int Phase { get; init; }

    /// <summary>The good his last try brought out (byte 13); none where no try hit in this cycle.</summary>
    public Good Dug { get; init; }

    /// <summary>Whether he holds his node (the settler word of the node is his slot): then the view draws him.</summary>
    public bool Held { get; init; }

    /// <inheritdoc />
    public override int Code => 0x1d;

    /// <inheritdoc />
    public override bool IsDrawn => Held;
}

/// <summary>
/// State 0x24: the baker works in the bakery he stands in (<c>0x433694</c>, <c>docs/rules/baking.md</c>). Without flour on site he waits for
/// some; with flour, he takes it out of the building's fill and bakes in two stretches (byte 11 counts them from 1): a baking of 0x2ff clock
/// units with the node held, then a pause of 0x5dc units with the node free. After the pause he carries the bread out to the flag.
/// </summary>
public sealed record Bakes : Activity
{
    /// <summary>The stretch of the work (byte 11): 0 waits for flour, 1 bakes, 2 pauses.</summary>
    public required int Phase { get; init; }

    /// <inheritdoc />
    public override int Code => 0x24;

    /// <summary>Drawn while he bakes, with the node held (the stretch 1); waiting for flour or pausing he is not drawn.</summary>
    public override bool IsDrawn => Phase == 1;
}

/// <summary>
/// State 0x25: the pig farmer works in the pig farm he stands in (<c>0x4333c1</c>, <c>docs/rules/pig-farming.md</c>). Without grain on site he
/// waits for some; with grain, he takes it out of the building's fill and works in stretches (byte 11 counts them): the odd ones work
/// with the node held (0x17f clock units), the even ones pause with the node free (0x800 units) while the pigs the farm holds may grow.
/// After the third stretch of a round the farm may give a pig, which he carries out to the flag.
/// </summary>
public sealed record TendsPigs : Activity
{
    /// <summary>The stretch of the work (byte 11): 0 waits for grain, 1, 3, and 5 work, 2, 4, and 6 pause.</summary>
    public required int Phase { get; init; }

    /// <inheritdoc />
    public override int Code => 0x25;

    /// <summary>Drawn while he works, with the node held (the stretches 1, 3, and 5); waiting for grain or pausing he is not drawn.</summary>
    public override bool IsDrawn => Phase is 1 or 3 or 5;
}

/// <summary>
/// State 0x26: the butcher works in the shop he stands in (<c>0x4332a8</c>, <c>docs/rules/butchering.md</c>). Without a pig on site he waits
/// for one; with a pig he takes it out of the building's fill and works one stretch of 0x5ff clock units with the node held (byte 11 is
/// then 0xff), after which he carries the meat out to the flag.
/// </summary>
public sealed record Butchers : Activity
{
    /// <summary>Whether he is at work on a pig (byte 11 0xff) and not waiting for one (byte 11 0).</summary>
    public required bool Working { get; init; }

    /// <inheritdoc />
    public override int Code => 0x26;

    /// <summary>Drawn while he works, with the node held; waiting for a pig he is not drawn.</summary>
    public override bool IsDrawn => Working;
}

/// <summary>
/// State 0xb: a worker who makes a good inside his building (the sawmiller or the miller, for example) or the keeper of a storage waits at the building's door with the
/// good in his hands until the node of the flag is free and the flag has a free place for it (<c>0x43e1d0</c>, <c>0x43e228</c>), then steps onto the flag and lays
/// the good down.
/// </summary>
public sealed record StepsOutWithGood : Activity
{
    /// <summary>The good he carries out (byte 11): the good the worker made, or the good of the storage's outstanding slot.</summary>
    public required Good Good { get; init; }

    /// <summary>The slot of the flag the good is bound for (the word at 12): a storage's keeper has one for a good a request asked for, every other worker none.</summary>
    public int? Destination { get; init; }

    /// <inheritdoc />
    public override int Code => 0xb;

    /// <inheritdoc />
    public override bool Carries => true;
}

/// <summary>State 0xd: the settler stands on the flag with a good in his hands and lays it on the flag (<c>0x43c6aa</c>), then enters the building.</summary>
public sealed record PutsDownGood : Activity
{
    /// <summary>The good he lays down (byte 11).</summary>
    public required Good Good { get; init; }

    /// <summary>The slot of the flag the good is bound for (the word at 12), which the place takes with the good. It is null for none.</summary>
    public int? Destination { get; init; }

    /// <inheritdoc />
    public override int Code => 0xd;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x4a: the builder has finished the building and waits at its door until the node of the flag is free, then steps onto the flag
/// to go home (<c>0x43e008</c>).
/// </summary>
public sealed record LeavesSite : Activity
{
    /// <inheritdoc />
    public override int Code => 0x4a;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>State 10: the settler stands by while the castle is built.</summary>
public sealed record BuildsCastle : Activity
{
    /// <inheritdoc />
    public override int Code => 0xa;

    /// <summary>
    /// The settler stands on the castle's node, which the original's view pass (<c>0x42f4f1</c>) scans while the castle is shown, so
    /// each pass its turn grows the castle by the pass's units times 128 (<c>docs/rules/construction.md</c>). It is not drawn.
    /// </summary>
    public override bool TakesEveryPassTurn => true;
}

/// <summary>
/// State 12: the keeper of a storage waits inside for a good in the storage's outstanding slots (<c>0x438df7</c>, <c>docs/rules/storehouse.md</c>, "The
/// keeper"). The castle's settler takes it when the castle stands, a storehouse's keeper when he arrives, and both after each good carried out.
/// </summary>
public sealed record BuiltCastle : Activity
{
    /// <inheritdoc />
    public override int Code => 0xc;
}

/// <summary>State 14: a carrier or boatman hands the good it carries over to the building at its flag.</summary>
public sealed record HandsOver : Activity
{
    /// <summary>The good still in the carrier's hands, or null once it is handed over.</summary>
    public required Load? Load { get; init; }

    /// <summary>The direction back to the node the carrier came from.</summary>
    public required Heading Heading { get; init; }

    /// <summary>Whether the carrier is in the second half of the handover, or is marked to go.</summary>
    public bool Marked { get; init; } = false;

    /// <inheritdoc />
    public override int Code => 0xe;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>State 15: the settler leaves a storage by its door onto the storage's flag.</summary>
public sealed record Leaving : HasErrand
{
    /// <inheritdoc />
    public override int Code => 0xf;
}

/// <summary>State 16, or state 22 for the stonecutter's walk: the settler walks free along a vector.</summary>
public sealed record WalksFree : Activity
{
    /// <summary>The walk.</summary>
    public required Trip Trip { get; init; }

    /// <summary>
    /// Whether the stonecutter looks for a stone heap beside his node at each turn of the walk (state 22, <c>0x436a84</c>): he
    /// stops where one stands north-west of him. The walk of every other settler, and the stonecutter's way back, is state 16.
    /// </summary>
    public bool EyesHeaps { get; init; } = false;

    /// <inheritdoc />
    public override int Code => EyesHeaps ? 0x16 : 0x10;

    /// <inheritdoc />
    public override bool IsDrawn => true;

    /// <inheritdoc />
    public override bool Carries => Trip.Purpose is BackToHut { Carrying: true };
}

/// <summary>State 17: the woodcutter cuts the tree it stands on, one falling step at a time.</summary>
public sealed record Cuts : Activity
{
    /// <summary>The steps of the way back to the hut's flag.</summary>
    public required Vector Back { get; init; }

    /// <summary>Whether the tree takes the second cutting variant.</summary>
    public required bool SecondVariant { get; init; }

    /// <summary>The falling steps done, 0 to 5.</summary>
    public required int Count { get; init; }

    /// <summary>The memory the free walk to the tree left.</summary>
    public required int Memory { get; init; }

    /// <inheritdoc />
    public override int Code => 0x11;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>State 18: the woodcutter inside its hut looks for a tree.</summary>
public sealed record LooksForTree : Activity
{
    /// <inheritdoc />
    public override int Code => 0x12;
}

/// <summary>State 19: the forester inside his hut looks for a free meadow node to plant on.</summary>
public sealed record LooksForSpot : Activity
{
    /// <inheritdoc />
    public override int Code => 0x13;
}

/// <summary>State 20: the forester stands on the node he plants on, waits, and puts the sapling down (<c>0x4389bf</c>).</summary>
public sealed record Plants : Activity
{
    /// <summary>The steps of the way back to the hut's flag, east and south (bytes 11 and 12).</summary>
    public required Vector Back { get; init; }

    /// <summary>Whether the sapling is down and he waits to turn back (byte 14 not 0).</summary>
    public required bool Planted { get; init; }

    /// <summary>The memory the free walk to the node left (byte 15).</summary>
    public required int Memory { get; init; }

    /// <inheritdoc />
    public override int Code => 0x14;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>State 33 (0x21): the farmer inside his farm looks for a node to sow or a ripe field (<c>0x433b35</c>).</summary>
public sealed record LooksForField : Activity
{
    /// <inheritdoc />
    public override int Code => 0x21;
}

/// <summary>State 34 (0x22): the farmer stands on a node and sows it or harvests the field on it (<c>0x433a3a</c>).</summary>
public sealed record TendsField : Activity
{
    /// <summary>The steps of the way back to the farm's flag, east and south (bytes 11 and 12).</summary>
    public required Vector Back { get; init; }

    /// <summary>Whether he harvests a ripe field (byte 13 is 1) and not sows (byte 13 is 0).</summary>
    public required bool Harvests { get; init; }

    /// <summary>The memory the free walk to the node left (byte 15).</summary>
    public required int Memory { get; init; }

    /// <inheritdoc />
    public override int Code => 0x22;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>State 21: the stonecutter inside his hut looks for a stone heap.</summary>
public sealed record LooksForStone : Activity
{
    /// <inheritdoc />
    public override int Code => 0x15;
}

/// <summary>
/// State 23: the stonecutter stands on the node of the heap he cuts, steps back onto the node he came by, and takes the stone
/// with him (<c>0x435c5c</c>).
/// </summary>
public sealed record CutsStone : Activity
{
    /// <summary>The steps of the way back to the hut's flag, east and south (bytes 11 and 12).</summary>
    public required Vector Back { get; init; }

    /// <summary>The part of the cut: 0 the step onto the heap, 1 the stroke, 2 the step back (byte 13).</summary>
    public required int Phase { get; init; }

    /// <summary>A quarter of the step onto the heap's time, the point where the stroke begins (the word at 14).</summary>
    public required int Quarter { get; init; }

    /// <inheritdoc />
    public override int Code => 0x17;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>State 0x1f: the fisher inside his building looks for a free node at a shore (<c>0x433f71</c>, <c>docs/rules/fishing.md</c>).</summary>
public sealed record LooksForWater : Activity
{
    /// <inheritdoc />
    public override int Code => 0x1f;
}

/// <summary>
/// State 0x20: the fisher stands on the node he found and casts for fish (<c>0x433e05</c>, <c>docs/rules/fishing.md</c>). Each cast
/// takes two turns of the state; a cast draws against the lake detail of the water node beside him and lowers the detail by one
/// where it catches, and the fisher turns back after a catch or ten casts.
/// </summary>
public sealed record Fishes : Activity
{
    /// <summary>The steps of the way back to the building's flag, east and south (bytes 11 and 12).</summary>
    public required Vector Back { get; init; }

    /// <summary>The turns made, a cast on each odd one (byte 13).</summary>
    public required int Turns { get; init; }

    /// <summary>Whether a fish is caught (byte 14).</summary>
    public required bool Caught { get; init; }

    /// <summary>The casts made (byte 15).</summary>
    public required int Casts { get; init; }

    /// <inheritdoc />
    public override int Code => 0x20;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>State 25: the settler looks for the nearest flag on the way home.</summary>
public sealed record SearchesHome : Activity
{
    /// <summary>Whether the search starts from the far end of its table of offsets.</summary>
    public bool FarEndFirst { get; init; } = false;

    /// <summary>
    /// The byte 11 the search starts at the far end by: the byte the walk before it left, kept as it was (not 0), 1 where a rule
    /// starts the search. Its value is of no meaning while <see cref="FarEndFirst"/> is false.
    /// </summary>
    public int FarEndMark { get; init; } = 1;

    /// <inheritdoc />
    public override int Code => 0x19;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 73 (<c>0x49</c>, <c>0x43584a</c>): a settler a storage emptied out has stepped out and picks a node 8 to 15 nodes away in each direction, with no
/// object on it and a height other than 0, to walk to as a free walk on the way home (<c>docs/rules/storehouse.md</c>, "The switches").
/// </summary>
public sealed record Wanders : Activity
{
    /// <inheritdoc />
    public override int Code => 0x49;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>State 28: the settler claims the node it stands on to start the way home.</summary>
public sealed record ClaimsHomeNode : Activity
{
    /// <inheritdoc />
    public override int Code => 0x1c;
}

/// <summary>
/// State 0x1a (<c>0x4350f8</c>): a boatman whose water road goes while he is on it looks for a place to row to, the nearest flag of
/// his player that a land road leaves, else a random node with no object (<c>docs/rules/carriers.md</c>, "The boatman").
/// </summary>
public sealed record SeeksShore : Activity
{
    /// <inheritdoc />
    public override int Code => 0x1a;

    /// <summary>He rows the empty boat, as on his road (confirmed by the draw runs of the boatman).</summary>
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x1b (<c>0x4349a0</c>): the boatman rows freely over the lake along a vector until he comes to a node without the lake mark,
/// and walks home from there.
/// </summary>
public sealed record RowsToShore : Activity
{
    /// <summary>The row: the steps left and the walk's memory, as a free walk holds them.</summary>
    public required Trip Trip { get; init; }

    /// <inheritdoc />
    public override int Code => 0x1b;

    /// <summary>He rows the empty boat, as on his road (confirmed by the draw runs of the boatman).</summary>
    public override bool IsDrawn => true;
}

/// <summary>State 53: a knight walks free along a vector and looks for a knight of another player.</summary>
public sealed record KnightWalks : Activity
{
    /// <summary>The walk.</summary>
    public required Trip Trip { get; init; }

    /// <inheritdoc />
    public override int Code => 0x35;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x41: a knight sent to attack steps from the door of its building onto the building's flag south-east of it (<c>0x43de75</c>,
/// <c>docs/rules/military-attack.md</c>), as the step of state 7 is, and then takes up <see cref="StepsBefore.Then"/>, its walk in state
/// 0x35.
/// </summary>
public sealed record LeavesToAttack : StepsBefore
{
    /// <inheritdoc />
    public override int Code => 0x41;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// State 0x34: a knight sent to attack has used up its vector and stands on the flag of the enemy building (<c>0x43013b</c>,
/// <c>docs/rules/military-attack.md</c>). With knights in the building the fight follows (<see cref="AttackerCalls"/>); with none the attacker
/// captures it (<c>docs/rules/military-fight.md</c>, "The capture").
/// </summary>
public sealed record AtEnemyFlag : Activity
{
    /// <summary>The walk that ended: its vector is used up, its memory 8.</summary>
    public required Trip Trip { get; init; }

    /// <inheritdoc />
    public override int Code => 0x34;

    /// <inheritdoc />
    public override bool IsDrawn => true;
}

/// <summary>
/// The post of a knight inside a building: the state the original gives it by the building it entered (<c>0x43d6e9</c>,
/// <c>docs/rules/military-buildings.md</c>), which fixes the limits of its promotion draws (<c>0x439569</c>).
/// </summary>
public enum KnightPost
{
    /// <summary>A guard hut (state 0x46).</summary>
    GuardHut,

    /// <summary>A watchtower (state 0x47).</summary>
    Watchtower,

    /// <summary>A large castle or any other military type but the guard hut and the watchtower, a type the catalog adds included (state 0x48).</summary>
    LargeCastle,

    /// <summary>The first castle's defender (state 0x4b, entered by <c>0x42e7e0</c> and <c>0x43d6e9</c>).</summary>
    CastleDefender,
}

/// <summary>
/// States 0x46 to 0x48 and 0x4b: a knight stands inside a guard hut, a watchtower, another military building, or the first castle in the state the
/// mission start writes for the settlers of an occupied building (<c>0x41f2d2</c>, <c>docs/rules/territory.md</c>). Its turn is the
/// promotion draw of the knight inside (<c>0x439635</c>, <c>docs/rules/military-buildings.md</c>).
/// </summary>
public sealed record KnightInside : Activity
{
    /// <summary>The post the knight holds.</summary>
    public required KnightPost Post { get; init; }

    /// <summary>The slot of the knight that went in before this one (the head of the building's list at the time), null for the first.</summary>
    public int? Previous { get; init; }

    /// <summary>The original's state of the post: 0x46, 0x47, 0x48, or 0x4b. The one place the codes live.</summary>
    public override int Code =>
        Post switch
        {
            KnightPost.GuardHut => 0x46,
            KnightPost.Watchtower => 0x47,
            KnightPost.LargeCastle => 0x48,
            KnightPost.CastleDefender => 0x4b,
            _ => throw new System.ArgumentOutOfRangeException(nameof(Post), Post, "no such post"),
        };
}

/// <summary>
/// A state code the engine has no name for, kept as it is: no rule takes a settler into it and its turn changes nothing. A settler
/// that a layout or a snapshot places in such a state keeps the code raw (INV-0006).
/// </summary>
public sealed record RawState : Activity
{
    /// <summary>The code of the original's state.</summary>
    public required int StateCode { get; init; }

    /// <inheritdoc />
    public override int Code => StateCode;
}

/// <summary>
/// The activities of a carrier or boatman that stands next to the flag at the end of its road, off its node (states
/// 0x42 to 0x45). The settler keeps the heading it stopped with, marked as a step tried again.
/// </summary>
public abstract record WaitsOffRoad : Activity
{
    /// <summary>The heading the carrier held when it stopped, marked as a step tried again.</summary>
    public required Heading Approach { get; init; }
}

/// <summary>State 66: a carrier or boatman waits next to a flag at the end of its road, off its node.</summary>
public sealed record WaitsAtFlag : WaitsOffRoad
{
    /// <summary>The slot of the flag the carrier waits next to.</summary>
    public required int Flag { get; init; }

    /// <summary>The direction in which the road leaves that flag.</summary>
    public required Direction Direction { get; init; }

    /// <inheritdoc />
    public override int Code => 0x42;
}

/// <summary>State 67: a carrier or boatman that waits next to a flag claims its node to go on with a good to
/// fetch.</summary>
public sealed record ClaimsNode : WaitsOffRoad
{
    /// <summary>The direction back to the node the carrier came from.</summary>
    public required Heading Heading { get; init; }

    /// <inheritdoc />
    public override int Code => 0x43;
}

/// <summary>State 68: a carrier or boatman that waited next to a flag is told to go home because its road
/// went.</summary>
public sealed record WaitsToGoHome : WaitsOffRoad
{
    /// <inheritdoc />
    public override int Code => 0x44;
}

/// <summary>State 69: a carrier or boatman that waited next to a flag is taken along when its road is joined.</summary>
public sealed record WaitsToRejoin : WaitsOffRoad
{
    /// <inheritdoc />
    public override int Code => 0x45;
}
