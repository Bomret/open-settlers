using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace OpenSettlers.Import.ContentSet;

/// <summary>
/// Reads the rule files of a content set's folder into <see cref="StandInRules"/>: the four JSONC files named by
/// <see cref="OpenSettlersRuleTables.Files"/>. A broken file is an <see cref="InvalidDataException"/> of the form
/// <c>&lt;file&gt;: &lt;key&gt;: &lt;reason&gt;</c>.
/// </summary>
static class StandInRulesReader
{
    static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // The set's goods by stable name, in the order of their numbers 1 to 26; the graphics source keys a good's image by the name.
    internal static readonly string[] GoodNames =
    [
        "fish",
        "pig",
        "meat",
        "grain",
        "flour",
        "bread",
        "log",
        "plank",
        "boat",
        "stone",
        "iron-ore",
        "iron",
        "coal",
        "gold-ore",
        "gold",
        "shovel",
        "hammer",
        "fishing-rod",
        "butcher-knife",
        "scythe",
        "hatchet",
        "saw",
        "pickaxe",
        "pliers",
        "sword",
        "shield",
    ];

    static readonly IReadOnlyDictionary<string, int> ClassNames = new Dictionary<string, int>
    {
        ["plant"] = 1,
        ["stone"] = 2,
        ["flag"] = 3,
        ["small-building"] = 4,
        ["large-building"] = 5,
        ["castle"] = 6,
    };

    static readonly IReadOnlyDictionary<string, Direction> DirectionTerms = new[]
    {
        "east",
        "south-east",
        "south",
        "west",
        "north-west",
        "north",
    }
        .Select((name, at) => (name, direction: new Direction { Value = at }))
        .ToDictionary(entry => entry.name, entry => entry.direction);

    static readonly IReadOnlyDictionary<string, Good> GoodTerms = GoodNames.ToDictionary(
        name => name,
        name => new Good { Name = name }
    );

    static readonly IReadOnlyDictionary<string, FillCounter> CounterTerms = new Dictionary<string, FillCounter>
    {
        ["low"] = FillCounter.Low,
        ["high"] = FillCounter.High,
        ["none"] = FillCounter.None,
    };

    // A handover fills the low or the high byte of a building's fill: a good counted in no byte is no handover.
    static readonly IReadOnlyDictionary<string, FillCounter> HandoverTerms = new Dictionary<string, FillCounter>
    {
        ["low"] = FillCounter.Low,
        ["high"] = FillCounter.High,
    };

    static readonly IReadOnlyDictionary<string, bool> Resource1Terms = new Dictionary<string, bool>
    {
        ["counts"] = true,
        ["none"] = false,
    };

    static readonly IReadOnlyDictionary<string, RequestWord> WordTerms = new Dictionary<string, RequestWord>
    {
        ["first"] = RequestWord.First,
        ["second"] = RequestWord.Second,
    };

    static readonly IReadOnlyDictionary<string, BuildingSize> SizeTerms = new Dictionary<string, BuildingSize>
    {
        ["mine"] = BuildingSize.Mine,
        ["small"] = BuildingSize.Small,
        ["large"] = BuildingSize.Large,
    };

    // The deposit types the map's generation lays (1 to 4, docs/rules/mining.md), by the name a mine's "digs" gives.
    static readonly IReadOnlyDictionary<string, int> DepositTerms = new Dictionary<string, int>
    {
        ["gold"] = 1,
        ["iron-ore"] = 2,
        ["coal"] = 3,
        ["stone"] = 4,
    };

    static readonly IReadOnlyDictionary<string, bool> SecondFigureTerms = new Dictionary<string, bool>
    {
        ["second-figure"] = true,
        ["one-figure"] = false,
    };

    static readonly IReadOnlyDictionary<string, bool> MaterialTerms = new Dictionary<string, bool>
    {
        ["plank"] = false,
        ["stone"] = true,
    };

    // The jobs a worker request names, by the name their manifest keys carry.
    static IReadOnlyDictionary<string, Job> JobTerms { get; } =
        OpenSettlersSource.Jobs.ToDictionary(look => look.Key, look => look.Job);

    /// <summary>Reads the rule files in <paramref name="folder"/>.</summary>
    public static StandInRules Read(string folder)
    {
        var world = Open(folder, OpenSettlersRuleTables.WorldFile)
            .Fields([
                "objectClasses",
                "stepTimes",
                "scanWindows",
                "frameRows",
                "roadCapacities",
                "walkRows",
                "characters",
                "avoidance",
                "objectCounters",
                "attackChances",
            ]);
        var avoidance = world["avoidance"].Fields(["farm", "forester"]);
        var goods = Open(folder, OpenSettlersRuleTables.GoodsFile)
            .Fields(["goods", "distribution", "startStock", "settings"]);
        var buildings = Open(folder, OpenSettlersRuleTables.BuildingsFile).Fields(["buildings", "military"]);
        var jobs = Open(folder, OpenSettlersRuleTables.JobsFile).Fields(["names", "jobs"]);
        var settings = goods["settings"].Fields([.. DistributionSetting.All.Select(entry => entry.Setting.Name)]);
        var (buildingRules, castleDoor, castleTieRank, castleClaim, castleAttack) = Buildings(buildings["buildings"]);
        var jobData = jobs["jobs"].Fields(["builder", "digger", "geologist", "pig-farmer"]);
        var pig = jobData["pig-farmer"].Fields(["growth"]);

        return new StandInRules
        {
            ObjectClasses = ObjectClasses(world["objectClasses"]),
            StepTimeByRise = StepTimes(world["stepTimes"]),
            ScanWindows = ScanWindows(world["scanWindows"]),
            FrameRows = FrameRows(world["frameRows"]),
            RoadCapacities = [.. world["roadCapacities"].Items(8).Select(item => (byte)item.Int(1, 255))],
            WalkRows =
            [
                .. world["walkRows"]
                    .Items(RuleTables.WalkRowCount)
                    .Select(row =>
                        row.Items(6).Select(item => item.Term(DirectionTerms, "direction")).ToImmutableArray()
                    ),
            ],
            Characters =
            [
                .. world["characters"]
                    .Items(Character.Last)
                    .Select(row =>
                        row.Items(CharacterTable.Words).Select(item => (ushort)item.Int(0, ushort.MaxValue)).ToArray()
                    ),
            ],
            AvoidFarm = Square(avoidance["farm"], RoadAvoidance.FarmSide),
            AvoidForester = Square(avoidance["forester"], RoadAvoidance.ForesterSide),
            ObjectCounters =
            [
                .. world["objectCounters"]
                    .Items(ObjectCounterTable.Count / 16)
                    .SelectMany(row => row.Items(16).Select(item => (byte)item.Int(0, 255))),
            ],
            AttackChances =
            [
                .. world["attackChances"]
                    .Items(AttackChanceTable.Count)
                    .Select(item => (ushort)item.Int(0, ushort.MaxValue)),
            ],
            Goods = Goods(goods["goods"], goods["startStock"]),
            Distribution =
            [
                .. goods["distribution"].Items(3).Select(order => order.Items().Select(ReadStep).ToImmutableArray()),
            ],
            Settings = settings.ToDictionary(
                pair => DistributionSetting.Named(pair.Key)!.Value,
                pair => (ushort)pair.Value.Int(0, ushort.MaxValue)
            ),
            Buildings = buildingRules,
            CastleDoor = castleDoor,
            CastleTieRank = castleTieRank,
            CastleClaim = castleClaim,
            CastleAttack = castleAttack,
            Military = Military(buildings["military"]),
            BuilderTool = Tool(jobData["builder"].Fields(["tool"])["tool"]),
            DiggerTool = Tool(jobData["digger"].Fields(["tool"])["tool"]),
            GeologistTool = Tool(jobData["geologist"].Fields(["tool"])["tool"]),
            Jobs = JobsNamed(jobs["names"]),
            PigGrowthPercent = [.. pig["growth"].Items(8).Select(item => item.Int(0, 100))],
        };
    }

    // A square of costs, 0 to 63, as rows of equal length, read row by row.
    static byte[] Square(RuleNode node, int side) =>
        [.. node.Items(side).SelectMany(row => row.Items(side).Select(item => (byte)item.Int(0, 63)))];

    static readonly IReadOnlyDictionary<string, int> AttackerTerms = new Dictionary<string, int>
    {
        ["weak"] = 0,
        ["strong"] = 1,
    };

    // The military settings each player starts with: the attackers, an occupation and a kept minimum for each of the four lines (the
    // kept minimum never above the occupation), and the castle's defenders.
    static IReadOnlyDictionary<MilitarySetting, int> Military(RuleNode node)
    {
        var lineNames = new[] { "hinterland", "third-line", "second-line", "front-line" };
        var fields = node.Fields(["attackers", "castleDefenders", .. lineNames]);
        var values = new Dictionary<MilitarySetting, int>
        {
            [MilitarySetting.Attackers] = fields["attackers"].Term(AttackerTerms, "attackers"),
            [MilitarySetting.CastleDefenders] = fields["castleDefenders"]
                .Int(MilitarySetting.MinDefenders, MilitarySetting.MaxDefenders),
        };
        for (var line = 0; line < lineNames.Length; line++)
        {
            var step = fields[lineNames[line]].Fields(["occupation", "kept"]);
            var occupation = step["occupation"].Int(0, MilitarySetting.MaxStep);
            var kept = step["kept"].Int(0, MilitarySetting.MaxStep);
            if (kept > occupation)
            {
                throw step["kept"].Fault("is above the occupation");
            }

            values[MilitarySetting.Occupation(line)] = occupation;
            values[MilitarySetting.Kept(line)] = kept;
        }

        return values;
    }

    // The jobs the jobs file lists by stable name. The rules of every job of the engine hang on its type, so the set has each of them: a
    // name that is no job's, and a job the list leaves out, refuse the file.
    static ImmutableArray<Job> JobsNamed(RuleNode node)
    {
        var listed = node.Items()
            .Select(item =>
                Job.Named(item.Text())
                ?? throw item.Fault(
                    $"'{item.Text()}' is no stable name of a job, use {string.Join(", ", Job.Ported.Select(job => job.Name).Order(StringComparer.Ordinal))}"
                )
            )
            .ToImmutableArray();
        var missing = Job.Ported.Where(job => !listed.Contains(job)).Select(job => job.Name).ToList();
        if (missing.Count > 0)
        {
            throw node.Fault($"the list leaves out {string.Join(", ", missing)}, which the set has");
        }

        return listed;
    }

    // What a converter makes and how: the inputs (one or two, each a good with the rank its request starts from, 0 to 255, default 255),
    // the output good, the stretches of the work, and the work frame. The catalog refuses the rest (ContentCatalog.CheckRecipe), without
    // naming the file.
    static Recipe ReadRecipe(RuleNode node)
    {
        var fields = node.Fields(["inputs", "output", "stretches", "workFrame"]);
        var inputs = fields["inputs"].Items();
        if (inputs.Count is 0 or > 2)
        {
            throw fields["inputs"].Fault($"holds {inputs.Count} entries, a recipe has one or two inputs");
        }

        if (fields["stretches"].Items().Count == 0)
        {
            throw fields["stretches"].Fault("holds no entry, a recipe has at least one stretch");
        }

        return new Recipe
        {
            Inputs =
            [
                .. inputs.Select(input =>
                {
                    var members = input.Fields(["good"], ["rank"]);

                    return new RecipeInput
                    {
                        Good = members["good"].Term(GoodTerms, "good"),
                        RankBase = members.TryGetValue("rank", out var rank) ? (byte)rank.Int(0, 255) : (byte)0xff,
                    };
                }),
            ],
            Output = fields["output"].Term(GoodTerms, "good"),
            Stretches =
            [
                .. fields["stretches"]
                    .Items()
                    .Select(stretch =>
                    {
                        var members = stretch.Fields(["time", "holdsNode", "atWork"], ["addsTime"]);

                        return new RecipeStretch
                        {
                            Time = members["time"].Int(0, ushort.MaxValue),
                            HoldsNode = members["holdsNode"].Bool(),
                            AtWork = members["atWork"].Bool(),
                            AddsTime = members.TryGetValue("addsTime", out var adds) && adds.Bool(),
                        };
                    }),
            ],
            WorkFrame = fields["workFrame"].Int(0x80, 0xff),
        };
    }

    // The building types the buildings file names, with the name each has there.
    static IEnumerable<(BuildingType Type, string Name)> Named() =>
        OpenSettlersSource.FinishedKeys.Select(finished => (finished.Type, finished.Type.Name));

    // The root of a rule file, which the walk steps file shares with the rule files.
    internal static RuleNode Open(string folder, string file)
    {
        var path = Path.Combine(folder, file);
        if (!File.Exists(path))
        {
            throw new InvalidDataException($"{file}: $: missing (looked in {folder})");
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path), Options);

            return new RuleNode(file, "", document.RootElement.Clone());
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{file}: line {e.LineNumber + 1}: not valid JSONC: {e.Message}", e);
        }
    }

    static ImmutableArray<ObjectClass> ObjectClasses(RuleNode node)
    {
        var classes = new int[RuleTables.ClassCount];
        var listed = new bool[RuleTables.ClassCount];
        foreach (var (name, listing) in node.Members())
        {
            if (!ClassNames.TryGetValue(name, out var value))
            {
                throw listing.Fault($"unknown object class; the known ones are {string.Join(", ", ClassNames.Keys)}");
            }

            foreach (var item in listing.Items())
            {
                var (first, last) = item.Range(0, RuleTables.ClassCount - 1);
                for (var code = first; code <= last; code++)
                {
                    classes[code] = listed[code] ? throw item.Fault($"object code {code} is listed twice") : value;
                    listed[code] = true;
                }
            }
        }

        return [.. classes.Select(value => new ObjectClass { Value = value })];
    }

    static ImmutableArray<ushort> StepTimes(RuleNode node)
    {
        var fields = node.Fields(Enumerable.Range(-4, StandInRules.Rises).Select(rise => rise.ToString()));

        return
        [
            .. Enumerable
                .Range(-4, StandInRules.Rises)
                .Select(rise => (ushort)fields[rise.ToString()].Int(1, ushort.MaxValue)),
        ];
    }

    // A file names the sizes 1 to 3 and may name any larger one. A size it leaves out takes the window of the largest size it names.
    static IReadOnlyDictionary<int, ushort> ScanWindows(RuleNode node)
    {
        var fields = node.Fields(MapSize.Offered.Take(3).Select(Name), MapSize.Offered.Skip(3).Select(Name));
        var largest = MapSize.Offered.Last(size => fields.ContainsKey(Name(size)));

        return MapSize.Offered.ToDictionary(
            size => size.Value,
            size => (ushort)fields.GetValueOrDefault(Name(size), fields[Name(largest)]).Int(1, ushort.MaxValue)
        );

        static string Name(MapSize size) => $"{size.Width}x{size.Height}";
    }

    static ImmutableArray<sbyte> FrameRows(RuleNode node)
    {
        var fields = node.Fields(["default", "frames"]);
        var rows = Enumerable
            .Repeat((sbyte)fields["default"].Int(sbyte.MinValue, sbyte.MaxValue), RuleTables.FrameRowCount)
            .ToArray();
        foreach (var (name, row) in fields["frames"].Members())
        {
            if (
                !int.TryParse(name, out var frame)
                || frame.ToString() != name
                || frame < 0
                || frame >= RuleTables.FrameRowCount
            )
            {
                throw row.Fault($"not a frame number, 0 to {RuleTables.FrameRowCount - 1}");
            }

            rows[frame] = (sbyte)row.Int(sbyte.MinValue, sbyte.MaxValue);
        }

        return [.. rows];
    }

    static ImmutableArray<StandInGood> Goods(RuleNode goods, RuleNode startStock)
    {
        var entries = goods.Fields(GoodNames);
        var stock = startStock.Fields(GoodNames);
        var byRank = new Dictionary<int, string>();
        var result = new List<StandInGood>();
        foreach (var name in GoodNames)
        {
            var fields = entries[name].Fields(["counts", "handover", "resource1", "priority", "request"]);
            var priority = fields["priority"].Int(1, GoodNames.Length);
            if (byRank.TryGetValue(priority, out var other))
            {
                throw fields["priority"]
                    .Fault($"rank {priority} is also the priority of {other}; each rank is given once");
            }

            byRank[priority] = name;
            var request = fields["request"];
            result.Add(
                new StandInGood
                {
                    Good = GoodTerms[name],
                    Counts = fields["counts"].Term(CounterTerms, "counting"),
                    Handover = fields["handover"].Term(HandoverTerms, "handover counter"),
                    CountsAgainstResource1 = fields["resource1"].Term(Resource1Terms, "resource 1 counting"),
                    Priority = priority,
                    Request = request.IsText ? NoRequest(request) : Request(request),
                    StartStock =
                    [
                        .. stock[name].Items(RuleTables.StartStockRows).Select(item => (byte)item.Int(0, 255)),
                    ],
                }
            );
        }

        return [.. result];
    }

    // A good that goes to storage: the one text a request may be.
    static GoodClass? NoRequest(RuleNode node) =>
        node.Text() == "storage" ? null : throw node.Fault("a request is \"storage\" or { \"class\", \"word\" }");

    static GoodClass Request(RuleNode node)
    {
        var fields = node.Fields(["class", "word"]);

        return new GoodClass
        {
            Class = fields["class"].Int(0, 7),
            Word = fields["word"].Term(WordTerms, "request word"),
        };
    }

    static DistributionStep ReadStep(RuleNode node)
    {
        var fields = node.Fields(["request", "goods"]);
        var goods = fields["goods"].Items();
        if (goods.Count == 0)
        {
            throw fields["goods"].Fault("a step names at least one good");
        }

        return new DistributionStep
        {
            Class = Request(fields["request"]),
            Goods = [.. goods.Select(item => item.Term(GoodTerms, "good"))],
        };
    }

    static (
        IReadOnlyDictionary<BuildingType, StandInBuilding> Rules,
        (byte Standing, byte Constructing) CastleDoor,
        int CastleTieRank,
        TerritoryClaim CastleClaim,
        AttackRule? CastleAttack
    ) Buildings(RuleNode node)
    {
        var entries = node.Fields(Named().Select(entry => entry.Name));
        var castle = entries["castle"].Fields(["door", "tieRank", "claim"], ["attack"]);
        var result = new Dictionary<BuildingType, StandInBuilding>();
        foreach (var (type, name) in Named().Where(entry => entry.Type != BuildingType.Castle))
        {
            var fields = entries[name]
                .Fields(
                    ["size", "needs", "door", "materials", "blows", "secondFigure", "tieRank"],
                    [
                        "worker",
                        "digs",
                        "recipe",
                        "knightRoom",
                        "goldRoom",
                        "occupationRoom",
                        "claim",
                        "attack",
                        "weight",
                        "storage",
                    ]
                );
            var needs = fields["needs"].Fields(["planks", "stones"]);
            var blows = fields["blows"].Fields(["firstHalf", "secondHalf"]);
            var (standing, constructing) = Door(fields["door"]);
            var knightRoom = fields.TryGetValue("knightRoom", out var room) ? room.Int(1, 15) : 0;

            // Every type but the castle, which the castle entry reads, claims territory only while knights occupy it: a claim and a
            // knightRoom go together.
            if (knightRoom == 0 && fields.TryGetValue("claim", out var strayClaim))
            {
                throw strayClaim.Fault("claim needs knightRoom");
            }

            if (room is not null && !fields.ContainsKey("claim"))
            {
                throw room.Fault("knightRoom needs claim");
            }

            // Only a military building holds gold, and every military building states how much.
            fields.TryGetValue("goldRoom", out var goldNode);
            if (room is null && goldNode is not null)
            {
                throw goldNode.Fault("goldRoom needs knightRoom");
            }

            if (room is not null && goldNode is null)
            {
                throw room.Fault("knightRoom needs goldRoom");
            }

            var goldRoom = goldNode?.Int(1, 15) ?? 0;
            var occupationRoom = ImmutableArray<int>.Empty;
            if (room is not null)
            {
                occupationRoom =
                [
                    .. (
                        fields.TryGetValue("occupationRoom", out var table)
                            ? table
                            : throw room.Fault("knightRoom needs occupationRoom")
                    )
                        .Items(MilitarySetting.MaxStep + 1)
                        .Select(item => item.Int(1, knightRoom)),
                ];
            }
            else if (fields.TryGetValue("occupationRoom", out var stray))
            {
                throw stray.Fault("occupationRoom needs knightRoom");
            }

            // Only a military building is the target of an attack.
            fields.TryGetValue("attack", out var attackNode);
            if (room is null && attackNode is not null)
            {
                throw attackNode.Fault("attack needs knightRoom");
            }

            result[type] = new StandInBuilding
            {
                Size = fields["size"].Term(SizeTerms, "size"),
                Needs = new BuildingNeeds
                {
                    Planks = needs["planks"].Int(0, 255),
                    Stones = needs["stones"].Int(0, 255),
                },
                StandingDoor = standing,
                ConstructingDoor = constructing,
                Stones = [.. fields["materials"].Items(max: 16).Select(item => item.Term(MaterialTerms, "material"))],
                FirstHalfBlows = blows["firstHalf"].Int(1, 0x8000),
                SecondHalfBlows = blows["secondHalf"].Int(1, 0x8000),
                Worker = fields.TryGetValue("worker", out var worker) ? Worker(worker) : null,
                Digs = fields.TryGetValue("digs", out var digs) ? Digging(digs) : null,
                Recipe = fields.TryGetValue("recipe", out var recipe) ? ReadRecipe(recipe) : null,
                SecondFigure = fields["secondFigure"].Term(SecondFigureTerms, "second figure"),
                TieRank = fields["tieRank"].Int(1, 255),
                IsStorage = fields.TryGetValue("storage", out var storage) && storage.Bool(),
                KnightRoom = knightRoom,
                GoldRoom = goldRoom,
                Weight = fields.TryGetValue("weight", out var weight) ? weight.Int(0, 255) : 0,
                Attack = attackNode is null ? null : Attack(attackNode, knightRoom),
                OccupationRoom = occupationRoom,
                Claim = fields.TryGetValue("claim", out var claim) ? Claim(claim) : null,
            };
        }

        // The castle holds no knightRoom, so its offer is bounded by the most a military building holds.
        return (
            result,
            Door(castle["door"]),
            castle["tieRank"].Int(1, 255),
            Claim(castle["claim"]),
            castle.TryGetValue("attack", out var castleAttack) ? Attack(castleAttack, 15) : null
        );
    }

    // What a military building is as the target of an attack: the rings its window counts knights in (1 to 32) and the most knights it offers
    // against the type (1 to the building's room).
    static AttackRule Attack(RuleNode node, int knightRoom)
    {
        var fields = node.Fields(["reach", "offer"]);

        return new AttackRule { Reach = fields["reach"].Int(1, 32), Offer = fields["offer"].Int(1, knightRoom) };
    }

    // What a building claims of the territory: the nodes up to "fullUpTo" steps away are held outright, and each node after them takes the
    // next weight of "weights" (1 to 127), out to 8 steps.
    static TerritoryClaim Claim(RuleNode node)
    {
        var fields = node.Fields(["fullUpTo", "weights"]);
        var full = fields["fullUpTo"].Int(0, TerritoryClaim.MostRadius);
        var weights = fields["weights"].Items(max: TerritoryClaim.MostRadius - full);

        return new TerritoryClaim
        {
            Weights =
            [
                .. Enumerable.Repeat(TerritoryClaim.Full, full + 1),
                .. weights.Select(weight => weight.Int(1, TerritoryClaim.Cap)),
            ],
        };
    }

    static (byte Standing, byte Constructing) Door(RuleNode node)
    {
        var fields = node.Fields(["standing", "constructing"]);

        return ((byte)fields["standing"].Int(0, 31), (byte)fields["constructing"].Int(0, 31));
    }

    // What a mine digs: the deposit type of the map and the good a dig brings out.
    static MineDigging Digging(RuleNode node)
    {
        var fields = node.Fields(["deposit", "yields"]);

        return new MineDigging
        {
            Deposit = fields["deposit"].Term(DepositTerms, "deposit"),
            Yields = fields["yields"].Term(GoodTerms, "good"),
        };
    }

    static WorkerRequest Worker(RuleNode node)
    {
        var fields = node.Fields(["job", "tool"], ["secondTool"]);

        return new WorkerRequest
        {
            Job = fields["job"].Term(JobTerms, "job"),
            Tool = Tool(fields["tool"]),
            SecondTool = fields.TryGetValue("secondTool", out var second) ? Tool(second) : Good.None,
        };
    }

    // A tool is a good, or "none" for a job that needs none.
    static Good Tool(RuleNode node) => node.IsText && node.Text() == "none" ? Good.None : node.Term(GoodTerms, "good");
}
