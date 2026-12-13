using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// INV-0014, ADR 0020: no rule of the domain or the application reads or branches on an original code of a good, a building
// type, or a job. The scan parses each file's syntax, so a rule that reaches a code through a new path is caught without a list of
// the rules, and comments and string literals are told apart from code. Every read of the names below is a violation unless an
// allow-list entry anchors its line. Map object, settler state (activity), owner, and terrain codes are not original codes of the
// catalog; their `.Code` reads are allow-listed by line.
[TestClass]
public sealed class OriginalCodeBoundaryTests
{
    // A read of an original code found in one file.
    sealed class Violation(string file, int line, string rule, string text, string access)
    {
        // The flagged access alone: the whole member access of a `.Code` read, else the flagged token.
        public string Access { get; } = access;

        public string File { get; } = file;

        public string Text { get; } = text;

        public int Line { get; } = line;

        public string Rule { get; } = rule;

        public override string ToString() => $"{File}:{Line}: {Rule}";
    }

    // A declaration site that stays: the file it lies in, the exact line, and why it is no rule's read. With onAccess the pattern
    // matches the flagged access alone, so an allowed access cannot hide another violation on its line.
    sealed class Allowed(string fileRegex, string lineRegex, string reason, bool onAccess = false)
    {
        public bool OnAccess { get; } = onAccess;

        public string FileRegex { get; } = fileRegex;

        public string LineRegex { get; } = lineRegex;

        public string Reason { get; } = reason;

        public override string ToString() => $"{FileRegex} {LineRegex}";
    }

    static readonly Allowed[] AllowList =
    [
        new(
            @"^src/Domain/(Good|Building|Job)Entry\.cs$",
            @"^public int\? OriginalCode \{ get; init; \}$",
            "the catalog entry record declares the field the importer fills and the exporters read"
        ),
        new(
            @"^src/Domain/Job\.cs$",
            @"^public abstract int\? OriginalCode \{ get; \}$",
            "the job type declares the number the original gives it"
        ),
        new(
            @"^src/Domain/Jobs/\w+\.cs$",
            @"^public override int\? OriginalCode => (Number|Raw|Number \+ Level|null);$",
            "each job type declares its own number, or none where the engine's own job has none (the converter worker); UnportedJob declares its raw field"
        ),
        new(
            @"^src/Domain/Jobs/\w+\.cs$",
            @"^public const int (Number|LastNumber) = \d+;$",
            "each job type declares the number or the numbers the lookup maps to it; the job lookup generator reads them"
        ),
        new(
            @"^src/Domain/Jobs/UnportedJob\.cs$",
            @"^(public sealed record UnportedJob\(int Raw\) : Job|public int Raw \{ get; \} =|IsPorted\(Raw\) \? throw new ArgumentException\(.*nameof\(Raw\)\) : Raw;|public override int GetHashCode\(\) => Raw;)$",
            "UnportedJob declares, validates, and hashes its own raw field, the one thing it holds"
        ),
        new(
            @"^src/Domain/Jobs/UnportedJob\.cs$",
            @"^public override bool ArrivesHomeGenerically => !\(Raw is 14 or 20 or >= 22\);$",
            "a stand-in for a job with no catalog entry and no stable name, where the number is all there is to go by; it pins the table at 0x437dfb and retires when the job is ported (INV-0014, Statement)"
        ),
        new(
            @"^src/Domain/Terrain\.cs$",
            @"^public static Terrain Higher\(Terrain a, Terrain b\) => a\.Code >= b\.Code \? a : b;$",
            "a terrain code is no original code of the catalog"
        ),
        new(
            @"^src/Application/RingSearches\.cs$",
            @"^static int (OwnerBits|TerrainByte|ObjectByte)\(in Node node\) => .*$",
            "the ring searches test the owner, terrain, and object bytes of a node by bit, as the original's counters do; they are no original codes of the catalog"
        ),
        new(
            @"^src/Application/RingSearches\.cs$",
            @"^return tables\.Catalog\.EntryOf\(buildings\[slot\]\.Type\)\?\.OriginalCode is \{ \} code \? code & 0x1f : null;$",
            "the survey's counters are the original's arrays indexed by building type, so a counter's place is the low five bits of the type's original code (slice 02 of the computer opponent, ADR 0024); the type has no other route to its counter"
        ),
        new(
            @"^src/Application/BuildSite\.cs$",
            @"^military = nodes\[i\]\.Object\.Code is >= 2 and < 5 && IsMilitary\(tables, buildings, nodes\[i\]\.LinkedSlot\);$",
            "the evaluator's scan of the second ring (0x44bf01) takes the object codes 2 to 4 for a building, as the original's does; the codes are the map's, no original code of the catalog (slice 02 of the computer opponent)"
        ),
        new(
            @"^src/Application/BuildSite\.cs$",
            @"^&& tables\.Catalog\.EntryOf\(buildings\[slot\]\.Type\)\?\.OriginalCode is \{ \} code$",
            "the evaluator sets its bit 0 for a building of the original's types 11, 21, 22, and 24 (0x44bf85 to 0x44bf9f), which only the original code names (slice 02 of the computer opponent, ADR 0024)"
        ),
        new(
            @"^src/Application/ComputerOpponent\.cs$",
            @"^\(set, entry\) => entry\.OriginalCode is >= 1 and <= 24 and var code \? set \| \(1u << code\) : set$",
            "the survey scores the goal of each building code 1 to 24 that the content set has a type for; a type with no code is no goal (slice 02 of the computer opponent, ADR 0024)"
        ),
        new(
            @"^src/Application/Census\.cs$",
            @"^\|\| catalog\.EntryOf\(building\.Type\)\?\.OriginalCode is not \{ \} code$",
            "the census counts the buildings by the original's type code (0x474265, the jump table at 0x47434a), which only the original code names (slice 03 of the computer opponent, ADR 0024)"
        ),
        new(
            @"^src/Application/Census\.cs$",
            @"^&& settler\.Job\.OriginalCode is \{ \} code$",
            "the census counts the waiting settlers by the original's job number, the index of its statistics array (0x474979, slice 03 of the computer opponent, ADR 0024)"
        ),
        new(
            @"^src/Application/Census\.cs$",
            @"^if \(entry\.OriginalCode is >= 1 and var code && code <= fields\.Stock\.Length\)$",
            "the census sums the stock by the original's good code, the index of its statistics array (0x474a71, slice 03 of the computer opponent, ADR 0024)"
        ),
        new(
            @"^src/Application/SitePruning\.cs$",
            @"^return node\.Owner\.Code >= 4 && node\.Owner != own && tables\.ClassOf\(node\.Object\)\.Value >= EnemyClass;$",
            "the enemy site list keeps a node whose owner bits mark another player's land (0x46c19c); that is the owner byte of the node, no original code of the catalog (slice 03 of the computer opponent, ADR 0024)"
        ),
        new(
            @"^src/Application/ComputerOpponent\.cs$",
            @"^node\.Owner\.Code >= 4$",
            "the target test of the survey and of the attack task (0x46c94f) reads the owner bits of a node as the original does; they are no original code of the catalog"
        ),
        new(
            @"^src/Application/ComputerOpponent\.cs$",
            @"^&& node\.Object\.Code is >= 2 and < 5$",
            "the target test of the survey and of the attack task (0x46c94f) reads the building object codes 2 to 4 of a node as the original does; they are no original codes of the catalog"
        ),
        new(
            @"^src/Application/ComputerOpponent\.cs$",
            @"^&& tables\.Catalog\.EntryOf\(buildings\[slot\]\.Type\)\?\.OriginalCode is \{ \} code$",
            "the survey's attack branch and the attack task ask for a building of the original's types 11, 21, 22, and 24 (0x4750c4 to 0x4750da, 0x46ca00 to 0x46ca1f), which only the original code names (slice 02 of the computer opponent, ADR 0024)"
        ),
        new(
            @"^src/Application/AttackTask\.cs$",
            @"^if \(node\.Owner == own \|\| node\.Owner\.Code < 4 \|\| node\.Object\.Code is < 2 or >= 5\)$",
            "the attack task's target test (0x46c94f) reads the owner bits and the building object codes 2 to 4 of a node as the original does; they are no original codes of the catalog"
        ),
        new(
            @"^src/Application/AttackTask\.cs$",
            @"^for \(int left = node\.Object\.Code; left >= 0; left--, cursor\+\+\)$",
            "the attack task's scan reads as many entries as the node's building object code and one (0x46c899); a map object code is no original code of the catalog"
        ),
        new(
            @"^src/Application/AttackTask\.cs$",
            @"^(first\s*\.\s*(Object|Upper|Lower)|second\s*\.\s*Owner)\s*\.\s*Code$",
            "the attack task forms the target words from the first bytes of the map (0x46c8e4 to 0x46c91c): the terrain, object, and owner codes are bytes of a node, no original codes of the catalog",
            onAccess: true
        ),
        new(
            @"^src/(Domain/(RuleTables|MapObject|Fnv1a)|Application/(HutWork|StonecutterRules|FarmerRules))\.cs$",
            @"(^|\W)(mapObject|sapling|Object)\s*\.\s*Code$",
            "a map object code is no original code of the catalog",
            onAccess: true
        ),
        new(
            @"^src/Domain/Jobs/UnportedJob\.cs$",
            @"^public bool Equals\(UnportedJob\? other\) => other is not null && Raw == other\.Raw;$",
            "UnportedJob compares its own raw field for value equality"
        ),
        new(
            @"^src/Domain/Job\.cs$",
            @"^Name\.Length > 0 \? Name : OriginalCode\?\.ToString\(System\.Globalization\.CultureInfo\.InvariantCulture\) \?\? """";$",
            "ToString shows the number of a job that has no stable name; it is a display, no rule reads it"
        ),
        new(
            @"^src/Domain/ContentCatalog\.cs$",
            @"^(Jobs = Checked\(jobs \?\? \[\], ""job"", job => job\.Name, job => job\.OriginalCode, _jobsByName\);|building => building\.OriginalCode,|good => good\.OriginalCode,)$",
            "the catalog constructor hands each kind's original code to the check that refuses two entries with one code; it validates the table, no rule branches on a code"
        ),
    ];

    static readonly CSharpParseOptions ParseOptions = new(documentationMode: DocumentationMode.None);

    // The identifiers that carry a job's number: flagged wherever a token spells them, declaration sites included.
    static readonly HashSet<string> NumberNames = ["Number", "LastNumber", "Raw"];

    static bool IsPlain(SyntaxTrivia trivia) =>
        trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia);

    // The text with every comment blanked, so the lines and the columns stay; string literals are tokens and stay whole.
    static SourceText WithoutComments(SyntaxNode root, string text)
    {
        var chars = text.ToCharArray();
        foreach (var trivia in root.DescendantTrivia().Where(IsPlain))
        {
            for (var i = trivia.Span.Start; i < trivia.Span.End; i++)
            {
                if (chars[i] is not ('\n' or '\r'))
                {
                    chars[i] = ' ';
                }
            }
        }

        return SourceText.From(new string(chars));
    }

    static string? RuleOf(SyntaxToken token)
    {
        if (!token.IsKind(SyntaxKind.IdentifierToken))
        {
            return null;
        }

        var name = token.Parent as IdentifierNameSyntax;
        var qualified = name?.Parent switch
        {
            MemberAccessExpressionSyntax access => access.Name == name,
            MemberBindingExpressionSyntax or NameColonSyntax => true,
            _ => false,
        };

        return token.ValueText switch
        {
            "OriginalCode" => "OriginalCode read",
            var n when NumberNames.Contains(n) => "job number read",
            // The lookup through its type, or written without its type as inside Job, through a using static, or as a method group.
            "Of" when name?.Parent is MemberAccessExpressionSyntax { Expression: var owner } && qualified => owner
                .ToString()
                .Split('.')[^1] == "Job"
                ? "Job.Of( read"
                : null,
            "Of" when name is not null && !qualified => "Of( read without its type",
            // A member read of Code: whichever receiver, it is no code of the catalog only where an allow-list entry says so.
            "Code" when qualified => "Code read",
            _ => null,
        };
    }

    static List<Violation> Violations(string file, string text)
    {
        var tree = CSharpSyntaxTree.ParseText(text, ParseOptions);
        var root = tree.GetRoot();
        var stripped = WithoutComments(root, text);
        var found = new List<Violation>();
        foreach (var token in root.DescendantTokens())
        {
            if (RuleOf(token) is { } rule)
            {
                var line = tree.GetLineSpan(token.Span).StartLinePosition.Line;
                var access =
                    token.Parent is IdentifierNameSyntax { Parent: MemberAccessExpressionSyntax member } name
                    && member.Name == name
                        ? stripped.GetSubText(member.Span).ToString()
                        : token.Text;
                found.Add(new Violation(file, line + 1, rule, stripped.Lines[line].ToString().Trim(), access));
            }
        }

        return found;
    }

    // Splits the violations into those no allow-list entry anchors and the entries that anchored one.
    static (List<string> Reported, HashSet<Allowed> Used) Classify(
        IEnumerable<Violation> violations,
        Allowed[] allowList
    )
    {
        var reported = new List<string>();
        var used = new HashSet<Allowed>();
        foreach (var v in violations)
        {
            var allowed = allowList.FirstOrDefault(a =>
                Regex.IsMatch(v.File, a.FileRegex) && Regex.IsMatch(a.OnAccess ? v.Access : v.Text, a.LineRegex)
            );
            if (allowed is null)
            {
                reported.Add(v.ToString());
            }
            else
            {
                used.Add(allowed);
            }
        }

        return (reported, used);
    }

    // A stale allow-list entry would hide a later read at its site.
    static void AssertEveryEntryUsed(Allowed[] allowList, HashSet<Allowed> used)
    {
        var stale = allowList.Where(entry => !used.Contains(entry)).Select(entry => entry.ToString()).ToList();

        stale
            .Should()
            .BeEmpty(because: "an allow-list entry matches no declaration site:\n" + string.Join("\n", stale));
    }

    static string RootOf()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "tools", "play-run.sh")))
        {
            dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("tools/play-run.sh not found");
        }

        return dir;
    }

    // The files the domain and the application hold, counted from the file system.
    static List<string> HeldFiles(string root) =>
        [
            .. new[] { "src/Domain", "src/Application" }
                .SelectMany(folder =>
                    Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories)
                )
                .Where(file =>
                {
                    var parts = Path.GetRelativePath(root, file).Split('/', '\\');

                    return !parts.Contains("obj") && !parts.Contains("bin");
                })
                .Order(StringComparer.Ordinal),
        ];

    // The same files counted by a walk that shares nothing with HeldFiles.
    static int CountHeld(string root) =>
        new[] { "src/Domain", "src/Application" }.Sum(folder => CountIn(Path.Combine(root, folder)));

    static int CountIn(string directory) =>
        Directory.GetFiles(directory, "*.cs").Length
        + Directory.GetDirectories(directory).Where(sub => Path.GetFileName(sub) is not ("obj" or "bin")).Sum(CountIn);

    static void AssertScannedAll(int scanned, int held)
    {
        held.Should().BeGreaterThan(50);
        scanned
            .Should()
            .Be(held, because: $"the scan reached {scanned} of the {held} files the domain and the application hold");
    }

    [TestMethod]
    public void NoRuleOfTheDomainOrTheApplicationReadsAnOriginalCode()
    {
        var root = RootOf();
        var scanned = 0;
        var violations = new List<Violation>();
        foreach (var file in HeldFiles(root))
        {
            scanned++;
            violations.AddRange(
                Violations(Path.GetRelativePath(root, file).Replace('\\', '/'), File.ReadAllText(file))
            );
        }

        AssertScannedAll(scanned, CountHeld(root));
        var (reported, used) = Classify(violations, AllowList);
        reported.Should().BeEmpty(because: "a rule reads an original code:\n" + string.Join("\n", reported));
        AssertEveryEntryUsed(AllowList, used);
    }

    [TestMethod]
    public void TheScanFailsWhenItReachesFewerFilesThanTheDomainAndTheApplicationHold()
    {
        var held = CountHeld(RootOf());

        FluentActions.Invoking(() => AssertScannedAll(held - 1, held)).Should().Throw<AssertFailedException>();
        FluentActions.Invoking(() => AssertScannedAll(0, held)).Should().Throw<AssertFailedException>();
        FluentActions.Invoking(() => AssertScannedAll(40, 40)).Should().Throw<AssertFailedException>();
        AssertScannedAll(held, held);
    }

    [TestMethod]
    public void AnAllowListEntryThatMatchesNoLineFails()
    {
        var stale = new Allowed(@"^src/Domain/Nowhere\.cs$", "^never$", "matches nothing");
        var live = new Allowed(@"^src/Domain/Planted\.cs$", @"^var c = Object\.Code;$", "a map object code");
        Allowed[] list = [live, stale];

        var (reported, used) = Classify(Violations("src/Domain/Planted.cs", "var c = Object.Code;"), list);

        reported.Should().BeEmpty();
        var failure = FluentActions
            .Invoking(() => AssertEveryEntryUsed(list, used))
            .Should()
            .Throw<AssertFailedException>()
            .Which;
        failure.Message.Should().Contain(stale.FileRegex);
        failure.Message.Should().Contain(stale.LineRegex);
        AssertEveryEntryUsed([live], used);
    }

    static string[] Reported(string file, string source) => [.. Violations(file, source).Select(v => v.ToString())];

    [TestMethod]
    [DataRow("var c = entry.OriginalCode;", "OriginalCode read")]
    [DataRow("if (OriginalCode == 5) { }", "OriginalCode read")]
    [DataRow("var job = Job.Of(code);", "Job.Of( read")]
    [DataRow("var jobs = codes.Select(Job.Of);", "Job.Of( read")]
    [DataRow("var job = Of(code);", "Of( read without its type")]
    [DataRow("var j = a ?? Of(3);", "Of( read without its type")]
    [DataRow("var j = await Of(3);", "Of( read without its type")]
    [DataRow("var j = x is Of(3);", "Of( read without its type")]
    [DataRow("var j = codes.Select(Of);", "Of( read without its type")]
    [DataRow("Func<int, Job> f = x => Of(x);", "Of( read without its type")]
    [DataRow("var n = Woodcutter.Number;", "job number read")]
    [DataRow("var b = Raw is 14;", "job number read")]
    [DataRow("var n = Knight.LastNumber;", "job number read")]
    [DataRow("var c = entry.Code;", "Code read")]
    [DataRow("var c = entry?.Code;", "Code read")]
    [DataRow("var c = jobs[0].Code;", "Code read")]
    [DataRow("var c = settler.Job.Code;", "Code read")]
    [DataRow("var b = x is { Code: 5 };", "Code read")]
    [DataRow("var s = \"http://x\"; var c = entry.OriginalCode;", "OriginalCode read")]
    public void APlantedReadOfAnOriginalCodeIsReportedWithItsFileName(string source, string rule)
    {
        Reported("src/Application/Planted.cs", source).Should().Equal([$"src/Application/Planted.cs:1: {rule}"]);
    }

    [TestMethod]
    public void APlantedReadInAMemberBodyIsReportedAtItsLine()
    {
        Reported(
                "src/Domain/Planted.cs",
                "class P\n{\n    public static Job W => Of(5);\n    bool B => Level < LastNumber - Number;\n}"
            )
            .Should()
            .Equal([
                "src/Domain/Planted.cs:3: Of( read without its type",
                "src/Domain/Planted.cs:4: job number read",
                "src/Domain/Planted.cs:4: job number read",
            ]);
    }

    [TestMethod]
    [DataRow("RoadSet.Of(3);")]
    [DataRow("var h = Fnv1a.Of(name);")]
    [DataRow("static int DirectionOf(int node) => 1;")]
    [DataRow("public static RoadSet Of(int direction) => new();")]
    [DataRow("var s = \"Job.Of(5) and entry.Code and OriginalCode\";")]
    [DataRow("// a comment cites entry.Code, OriginalCode, Job.Of(5), and Woodcutter.Number")]
    [DataRow("/// <see cref=\"OriginalCode\"/> is read by the exporters")]
    [DataRow("var x = 1; // OriginalCode")]
    [DataRow("/* entry.Code\n and Job.Of(3) */")]
    public void APlantedNonViolationIsNotReported(string source)
    {
        Violations("src/Domain/Planted.cs", source).Should().BeEmpty();
    }

    [TestMethod]
    public void ACommentThatSpansLinesKeepsTheLineNumbersOfTheCodeAfterIt()
    {
        Reported("src/Domain/Planted.cs", "/* entry.Code\n */\nvar c = OriginalCode;")
            .Should()
            .Equal(["src/Domain/Planted.cs:3: OriginalCode read"]);
    }

    [TestMethod]
    public void ABareJobNumberIsReportedAnywhereAndTheUnportedJobRuleIsTheOneAllowedException()
    {
        const string Source =
            "class U\n{\n    public override bool ArrivesHomeGenerically => !(Raw is 14 or 20 or >= 22);\n}";

        var (inPlace, used) = Classify(Violations("src/Domain/Jobs/UnportedJob.cs", Source), AllowList);
        var (elsewhere, _) = Classify(Violations("src/Domain/Jobs/Planted.cs", Source), AllowList);

        inPlace.Should().BeEmpty();
        used.Should().HaveCount(1);
        elsewhere.Should().Equal(["src/Domain/Jobs/Planted.cs:3: job number read"]);
    }

    [TestMethod]
    public void AnEntryCodeIsReportedWhereAMapObjectCodeIsAllowed()
    {
        var (entry, _) = Classify(Violations("src/Application/HutWork.cs", "var c = entry.Code;"), AllowList);
        var (heap, used) = Classify(Violations("src/Application/HutWork.cs", "var c = heap.Object.Code;"), AllowList);

        entry.Should().Equal(["src/Application/HutWork.cs:1: Code read"]);
        heap.Should().BeEmpty();
        used.Should().HaveCount(1);
    }

    // A conditional access records as the bare token `Code`, so no allow-list entry matches it: it is reported.
    [TestMethod]
    public void AConditionalMapObjectCodeReadIsReportedBecauseNoEntryMatchesTheBareToken()
    {
        var (reported, used) = Classify(
            Violations("src/Application/HutWork.cs", "var c = mapObject?.Code;"),
            AllowList
        );

        reported.Should().Equal(["src/Application/HutWork.cs:1: Code read"]);
        used.Should().BeEmpty();
    }

    [TestMethod]
    public void AnAllowedMapObjectCodeDoesNotHideAnEntryCodeOnTheSameLine()
    {
        var (reported, used) = Classify(
            Violations("src/Application/HutWork.cs", "var same = at.Object.Code == entry.Code;"),
            AllowList
        );

        reported.Should().Equal(["src/Application/HutWork.cs:1: Code read"]);
        used.Should().HaveCount(1);
    }
}
