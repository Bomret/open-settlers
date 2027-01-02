using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class MapViewStateTests
{
    const string Seed = "1234567812345678";

    [TestMethod]
    public void OpeningGeneratesTheMapOfTheGivenSeedAndSize()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);

        state.Map.Should().NotBeNull();
        state.Map.Size.Width.Should().Be(32);
        state.Problem.Should().BeNull();
        state.SeedText.Should().Be(Seed);
    }

    [TestMethod]
    public void AValidNewSeedRegeneratesTheMap()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);
        var first = state.Map;

        var changed = state.Apply("8765432187654321", 1);

        changed.Should().BeTrue();
        state.Map.Should().NotBeSameAs(first);
        Layers.Digest(state.Map!, MapLayer.Height).Should().NotBe(Layers.Digest(first!, MapLayer.Height));
    }

    [TestMethod]
    public void TheAppliedSeedTypedInGroupsDoesNotRegenerate()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);

        var changed = state.Apply("1234 5678 1234 5678", 1);

        changed.Should().BeFalse();
    }

    [TestMethod]
    public void ANewSizeRegeneratesTheMap()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);

        var changed = state.Apply(Seed, 2);

        changed.Should().BeTrue();
        state.Map!.Size.Width.Should().Be(64);
        state.SizeValue.Should().Be(2);
    }

    [TestMethod]
    public void TheSameSeedAndSizeKeepTheMap()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);
        var first = state.Map;

        state.Apply(Seed, 1).Should().BeFalse();
        state.Map.Should().BeSameAs(first);
    }

    [TestMethod]
    public void AnInvalidSeedShowsItsReasonAndKeepsTheLastMap()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);
        var first = state.Map;

        var changed = state.Apply("12345678123456", 2);

        changed.Should().BeFalse();
        state.Map.Should().BeSameAs(first);
        state.Problem.Should().Contain("14 characters");
        state.SizeValue.Should().Be(1);
        state.SeedText.Should().Be(Seed);
    }

    [TestMethod]
    public void AValidChangeClearsTheProblem()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);
        state.Apply("9", 1);

        state.Apply("8765432187654321", 1);

        state.Problem.Should().BeNull();
    }

    [TestMethod]
    public void ASizeTheOriginalDoesNotOfferKeepsTheLastMap()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);
        var first = state.Map;

        state.Apply(Seed, 9).Should().BeFalse();
        state.Map.Should().BeSameAs(first);
        state.Problem.Should().NotBeNull();
    }

    [TestMethod]
    public void TheStockLevelIsThatOfTheAppliedSeed()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);

        // The screen seed 1234567812345678 is the free-game seed 3905,0577,7739, whose level the emulator gave as 2
        // (opponents:3905,0577,7739).
        state.StockLevel.Should().Be(2);
    }

    [TestMethod]
    public void TheSettlerRateIsThatOfTheAppliedSeed()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);

        // The free-game seed 3905,0577,7739 opens the screen with the rate 16 (opponents:3905,0577,7739, byte +0x37c).
        state.SettlerRate.Should().Be(16);
    }

    [TestMethod]
    public void TheOpponentsAreDerivedAgainFromEachAppliedSeed()
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);

        // The characters of opponents:3905,0577,7739 and opponents:C6FA,FA88,88C6, the free-game seeds of the two screen seeds.
        state.Opponents.Select(seat => seat.Computer!.Value.Character.Value).Should().Equal(6, 7, 7);

        state.Apply("8765432187654321", 1).Should().BeTrue();
        state.Opponents.Select(seat => seat.Computer!.Value.Character.Value).Should().Equal(2);

        state.Apply("9", 1).Should().BeFalse();
        state.Opponents.Should().ContainSingle(because: "a refused seed keeps the last world and its opponents");
    }

    [TestMethod]
    public void OpeningWithAnInvalidSeedHasNoMapAndAReason()
    {
        var state = MapViewState.Open(MadeProgram.Made(), "0000000000000000", 1);

        state.Map.Should().BeNull();
        state.Problem.Should().Contain("'0'");
    }

    // Seed.TryParse reads this screen seed as the words 5A5A, A5A5, C3C3 (the digits are the octal 24-bit numbers
    // 5A5AA5 and A5C3C3, each digit plus one). Seed.ToMapSeed xors the words with those masks, so it gives the map
    // seed 0,0,0, which holds no land mass covering a quarter of the map. A typed zero seed is refused by the parser
    // instead. Seed.ToScreen does not give this text: it shows the words as the free-game screen does.
    const string NoLandSeed = "3756635662452814";

    const string NoLandProblem = "no map for this seed: no land mass covers a quarter of the map";

    [TestMethod]
    public void TheNoLandScreenSeedGivesTheMapSeedZero()
    {
        Adapters.Simulation.Seed.TryParse(NoLandSeed, out var seed, out _).Should().BeTrue();
        seed.ToMapSeed()
            .Should()
            .Be(
                new MapSeed
                {
                    W0 = 0,
                    W1 = 0,
                    W2 = 0,
                }
            );
    }

    [TestMethod]
    public void OpeningOnASeedWithNoLandHoldsNoMapAndNamesTheGeneratorsReason()
    {
        var state = MapViewState.Open(MadeProgram.Made(), NoLandSeed, 1);

        state.Map.Should().BeNull();
        state.Problem.Should().Be(NoLandProblem);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void ASeedWithNoLandKeepsTheLastMapItsSeedAndSize(int sizeValue)
    {
        var state = MapViewState.Open(MadeProgram.Made(), Seed, 1);
        var first = state.Map;

        var changed = state.Apply(NoLandSeed, sizeValue);

        changed.Should().BeFalse();
        state.Map.Should().BeSameAs(first);
        state.SeedText.Should().Be(Seed);
        state.SizeValue.Should().Be(1);
        state.Problem.Should().Be(NoLandProblem);
    }

    [TestMethod]
    public void ASeedWithNoLandTypedAgainAfterARefusedOpeningIsRefusedAgain()
    {
        var state = MapViewState.Open(MadeProgram.Made(), NoLandSeed, 1);

        var changed = state.Apply(NoLandSeed, 1);

        changed.Should().BeFalse();
        state.Map.Should().BeNull();
        state.Problem.Should().Be(NoLandProblem);
    }

    [TestMethod]
    public void AValidSeedAfterARefusedSeedWithNoLandGeneratesItsMapAndClearsTheReason()
    {
        var state = MapViewState.Open(MadeProgram.Made(), NoLandSeed, 1);

        var changed = state.Apply(Seed, 1);

        changed.Should().BeTrue();
        state.Map.Should().NotBeNull();
        state.SeedText.Should().Be(Seed);
        state.Problem.Should().BeNull();
    }

    [TestMethod]
    public void OpeningOnALayoutHoldsTheMapItDrawsAndItsSeed()
    {
        var layout = Layout.Read(LayoutText.Text(objects: """[{"x": 7, "y": 2, "code": 8}]""")).Layout!;

        var state = MapViewState.OpenLayout(layout);

        Layers.Digest(state.Map!, MapLayer.Object).Should().Be(Layers.Digest(layout.BuildMap(), MapLayer.Object));
        state.SeedText.Should().Be(layout.Seed.ToScreen());
        state.SizeValue.Should().Be(1);
        state.StockLevel.Should().Be(StartStock.LevelOf(layout.Seed));
        state.SettlerRate.Should().Be(StartStock.SettlerRateOf(layout.Seed));
        state.Problem.Should().BeNull();
    }

    // A broken rule file draws no map and names its file and key, on a layout as on a seed.
    [TestMethod]
    public void OpeningOnALayoutWithUnreadableRuleTablesDrawsNoMapAndNamesTheProblem()
    {
        var layout = Layout.Read(LayoutText.Text()).Layout!;

        var state = MapViewState.OpenLayout(layout, "rules/jobs.jsonc: jobs.builder.tool: unknown good");

        state.Map.Should().BeNull();
        state.Problem.Should().Contain("rules/jobs.jsonc: jobs.builder.tool: unknown good");
    }

    [TestMethod]
    public void ApplyingOnALayoutWithUnreadableRuleTablesKeepsTheFileAndKeyInTheProblem()
    {
        var layout = Layout.Read(LayoutText.Text()).Layout!;
        var state = MapViewState.OpenLayout(layout, "rules/jobs.jsonc: jobs.builder.tool: unknown good");

        state.Apply("abc", layout.Size.Value);

        state.Map.Should().BeNull();
        state.Problem.Should().Contain("rules/jobs.jsonc: jobs.builder.tool: unknown good");
    }

    [TestMethod]
    public void ALayoutStateRefusesANewSeedAndKeepsItsMap()
    {
        var state = MapViewState.OpenLayout(Layout.Read(LayoutText.Text()).Layout!);
        var map = state.Map;

        state.Apply("8765432187654321", 2).Should().BeFalse();

        state.Map.Should().BeSameAs(map);
        state.Problem.Should().Contain("layout");
    }

    // A loaded game keeps the seed and the size it was saved with, as a layout's game keeps the layout's.
    [TestMethod]
    public void ALoadedGameShowsItsMapAndRefusesANewSeedAndSize()
    {
        var map = LaidGame.Laid().Map;

        var state = MapViewState.OpenLoaded("1234 5678 1234 5634", map);
        state.Map.Should().BeSameAs(map);
        state.SeedText.Should().Be("1234 5678 1234 5634");
        state.SizeValue.Should().Be(map.Size.Value);
        state.Problem.Should().BeNull();

        state.Apply("8765432187654321", 2).Should().BeFalse();
        state.Map.Should().BeSameAs(map);
        state.Problem.Should().Be("The game runs on a save: its seed and size cannot change.");

        var unread = MapViewState.OpenLoaded("", null, "rules/jobs.jsonc: jobs.builder.tool: unknown good");
        unread.Map.Should().BeNull();
        unread.Apply("8765432187654321", 2).Should().BeFalse();
        unread.Problem.Should().Contain("rules/jobs.jsonc: jobs.builder.tool: unknown good");
    }

    [TestMethod]
    public void WithoutTablesTheStateNamesTheProblemAndHoldsNoMap()
    {
        var state = MapViewState.Open(null, Seed, 1, "Siedler1.exe is missing");

        state.Map.Should().BeNull();
        state.Problem.Should().Contain("Siedler1.exe is missing");
        state.Apply("0000000000000001", 2).Should().BeFalse();
        state.Map.Should().BeNull();
        state.Problem.Should().Contain("Siedler1.exe is missing");
    }

    [TestMethod]
    public void OpeningOnAPortThatReadsDrawsTheMapFromItsTables()
    {
        var tables = MapViewState.ReadTables(FakeRuleTables.Made, out var problem);
        var state = MapViewState.Open(tables, Seed, 1, problem);

        problem.Should().BeNull();
        state.Map.Should().NotBeNull();
    }

    [TestMethod]
    [DataRow(typeof(IOException))]
    [DataRow(typeof(InvalidDataException))]
    public void OpeningOnAPortThatFailsDrawsNoMapAndShowsTheFailure(Type failure)
    {
        var port = new FakeRuleTables(() =>
            throw (Exception)Activator.CreateInstance(failure, "the program is unreadable")!
        );

        var tables = MapViewState.ReadTables(port, out var problem);
        var state = MapViewState.Open(tables, Seed, 1, problem);

        state.Map.Should().BeNull();
        state.Problem.Should().Contain("the program is unreadable");
    }

    // A broken rule file of the basic set shows its file and key, and the view does not blame a program it never read.
    [TestMethod]
    public void ARuleFileThatFailsShowsItsFileAndKeyWithoutNamingAProgram()
    {
        var port = new FakeRuleTables(() =>
            throw new InvalidDataException("rules/world.jsonc: stepTimes.-4: 0 is outside 1 to 65535")
        );

        var tables = MapViewState.ReadTables(port, out var problem);
        var state = MapViewState.Open(tables, Seed, 1, problem);

        state.Map.Should().BeNull();
        state.Problem.Should().Contain("rules/world.jsonc: stepTimes.-4: 0 is outside 1 to 65535");
        state.Problem!.Should().NotContain("program");
    }
}
