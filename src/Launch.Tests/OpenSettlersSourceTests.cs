using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using OpenSettlers.MapView;

namespace OpenSettlers.Tests;

// The tests of the open settlers source that need the map view and the game besides the source: the tests of the source alone
// are in its test project, in the class of the same name. The jobs the content set draws are those the History Edition's figure
// tables hold a handler for (SettlerCases.JobsWithAFigureHandler), and the boatman, whom the map view draws as a carrier; the
// tables' test of the list is in src/Import.HistoryEdition.Tests.
[TestClass]
public sealed class OpenSettlersSourceTests
{
    // Reads the size of a PNG from its header; the pixels are a stand-in, since only Godot decodes them.
    sealed class HeaderDecoder : IImageDecoder
    {
        public DecodedImage? Decode(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (
                bytes.Length < 24
                || !bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
            )
            {
                return null;
            }

            var width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
            var height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));

            return new DecodedImage
            {
                Width = width,
                Height = height,
                Rgba = new byte[width * height * 4],
            };
        }
    }

    static string RepoPath(string relative)
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "tools", "play-run.sh")))
        {
            dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("tools/play-run.sh not found");
        }

        return Path.Combine(dir, relative);
    }

    [TestMethod]
    public void TheCheckedInContentSetDrawsEverySettlerTheBuildersEmit()
    {
        var source = OpenSettlersSource.Load(RepoPath("content/basic"), new HeaderDecoder());
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        // A step at frames 7 and 8, none at any other frame.
        var steps = Substitute.For<IWalkSteps>();
        steps
            .At(Arg.Any<int>(), Arg.Any<int>())
            .Returns(call => call.ArgAt<int>(0) is 7 or 8 ? new StepOffset { Dx = 0, Dy = 0 } : (StepOffset?)null);
        var figures = new SettlerFigures(steps, new FigureTables());
        var heading = new Heading { Value = 0 };
        // The activities the builder draws (a frame that has a step gives each a figure term) and those it does not.
        Activity[] drawnActivities =
        [
            new Walks { Errand = new ToStorage(), Heading = heading },
            new WalksRoad { Load = null, Heading = heading },
            new WalksRoad
            {
                Load = new Load { Good = Good.Log, Destination = null },
                Heading = heading,
            },
            new WaitsOutStep
            {
                Then = new Walks { Errand = new ToStorage(), Heading = heading },
            },
            new HandsOver { Load = null, Heading = heading },
            new HandsOver
            {
                Load = new Load { Good = Good.Log, Destination = null },
                Heading = heading,
            },
            new Door { TimeLeft = 0 },
            new WalksFree
            {
                Trip = new Trip
                {
                    Remaining = new Vector(0, 0),
                    Purpose = new BackToHut { Carrying = false },
                },
            },
            new Cuts
            {
                Back = new Vector(0, 0),
                SecondVariant = false,
                Count = 0,
                Memory = 0,
            },
            new SearchesHome(),
        ];
        Activity[] otherActivities =
        [
            new WaitsAtFlag
            {
                Flag = 0,
                Direction = 0,
                Approach = heading.Retried,
            },
            new ClaimsNode { Heading = heading, Approach = heading.Retried },
            new WaitsToGoHome { Approach = heading.Retried },
            new WaitsToRejoin { Approach = heading.Retried },
        ];

        // Every job the item's byte 0 can carry (bits 2 to 6): a job the History Edition's tables hold a figure handler for must
        // have a figure in the content set for every activity it is drawn in, and a job without one none, so the two sources draw
        // the same jobs.
        var jobsDrawn = 0;
        for (var code = 0; code < 32; code++)
        {
            var job = Job.Of(code);
            Settler Of(Activity activity) => new(job, 3, 4, 3, 0, activity) { Frame = 7 };

            // The boatman takes the carrier's figure, a stand-in until the boat is drawn (SettlerFigures).
            if (!SettlerCases.JobsWithAFigureHandler.Contains(job) && job is not Boatman)
            {
                foreach (var activity in drawnActivities)
                {
                    figures
                        .Draws(map, [Of(activity)], 0)
                        .All(term => term.Ask(source) is null)
                        .Should()
                        .BeTrue(because: $"job {code} {activity}");
                }

                continue;
            }

            jobsDrawn++;
            foreach (var activity in drawnActivities)
            {
                var terms = figures.Draws(map, [Of(activity)], 0);
                terms.Any(term => term.Part == SettlerPart.Figure).Should().BeTrue(because: $"job {code} {activity}");
                foreach (var term in terms)
                {
                    (term.Ask(source) is not null)
                        .Should()
                        .Be(term.Part == SettlerPart.Figure, because: $"job {code} {activity}");
                }
            }

            foreach (var activity in otherActivities)
            {
                foreach (var term in figures.Draws(map, [Of(activity)], 0))
                {
                    (term.Ask(source) is not null)
                        .Should()
                        .Be(term.Part == SettlerPart.Figure, because: $"job {code} {activity}");
                }
            }
        }

        jobsDrawn.Should().BeGreaterThanOrEqualTo(3);

        // A carrier waiting off the road is drawn by the builder's second path, whose Figure term the source must answer.
        var waiting = figures.Draws(
            map,
            [
                new Settler(
                    new Carrier(),
                    3,
                    4,
                    3,
                    0,
                    new WaitsAtFlag
                    {
                        Flag = 0,
                        Direction = 0,
                        Approach = heading.Retried,
                    }
                )
                {
                    Frame = 7,
                },
            ],
            0
        );
        waiting.Any(term => term.Part == SettlerPart.Figure).Should().BeTrue();
        waiting
            .Where(term => term.Part == SettlerPart.Figure)
            .All(term => term.Ask(source) is not null)
            .Should()
            .BeTrue();
    }

    static TerrainTriangle Triangle(int code, bool upper) =>
        new()
        {
            Column = 0,
            Row = 0,
            Upper = upper,
            Terrain = new Terrain { Code = code },
            Apex = 0,
            Left = 0,
            Right = 0,
            X = 100,
            Y = 50,
        };

    // Every term the shared builders can emit, drawn through the checked-in set. A term the set has no entry for fails
    // here, whether a builder gained a term or the manifest lost a key.
    [TestMethod]
    public void TheCheckedInContentSetCoversEveryObjectTermTheBuildersEmit()
    {
        var source = OpenSettlersSource.Load(RepoPath("content/basic"), new HeaderDecoder());
        var map = MapGenerator.Generate(
            MadeProgram.Made(),
            new MapSeed
            {
                W0 = 0x1234,
                W1 = 0x5678,
                W2 = 0x9ABC,
            },
            MapSize.Offered[0]
        );
        var classes = new ObjectClass[RuleTables.ClassCount];
        classes[1] = 3;
        var game = GameFactory.Create(
            new RuleTables(classes, MadeProgram.MadeStartStock(), catalog: TestCatalog.StandIn()),
            map
        );
        game.Enqueue(
            new Command
            {
                Tick = 0,
                Player = 0,
                Kind = CommandKind.PlaceCastle,
                X = 15,
                Y = 5,
            }
        );
        game.Tick();
        game.Enqueue(
            new Command
            {
                Tick = game.TickCount,
                Player = 0,
                Kind = CommandKind.PlaceFlag,
                X = 17,
                Y = 3,
            }
        );
        game.Tick();
        Huts.PlaceAndTick(game, 16, 2);
        var goods = Enumerable.Range(0, 8).Select(place => TestCatalog.GoodOf(place + 1)).ToList();
        var flagGoods = new System.Collections.Generic.Dictionary<
            (int X, int Y),
            System.Collections.Generic.IReadOnlyList<Good>
        >
        {
            [(17, 3)] = goods,
        };

        var terms = ObjectDraws.Of(map, game.Players.CastleOf(0), game.Buildings, flagGoods);

        terms.OfType<BuildingDraw>().Any(draw => draw.Type == BuildingType.Castle).Should().BeTrue();
        terms.OfType<BuildingDraw>().Any(draw => draw.Type == BuildingType.Woodcutter).Should().BeTrue();
        terms.OfType<GoodAtFlag>().Any().Should().BeTrue();
        foreach (var term in terms)
        {
            // The codes 2 to 7 are structures the game draws from its buildings, so the set draws no object for them.
            var drawsNothing = term is MapObjectDraw { Object.Code: < MapObject.FirstTreeCode and not 1 };
            (term.Ask(source) is null).Should().Be(drawsNothing, because: term.ToString());
        }
    }

    // A flat image hangs from the triangle's apex whatever the slope, so a node that drops below the apex opens a gap
    // the rows below the triangle must fill. The image's rows below its triangle (Camera.RowSpacing rows) cover the
    // largest drop a node can have.
    [TestMethod]
    public void EveryTerrainImageCoversTheLargestDrop()
    {
        var source = OpenSettlersSource.Load(RepoPath("content/basic"), new HeaderDecoder());
        const int LargestDrop = Node.MaxHeight * TerrainTriangles.HeightStep;

        for (var code = 0; code < OpenSettlersSource.TerrainCodes; code++)
        {
            foreach (var upper in new[] { true, false })
            {
                var image = source.Draw(Triangle(code, upper))!;
                (image.Height - Camera.RowSpacing >= LargestDrop)
                    .Should()
                    .BeTrue(because: $"{code} {upper}: skirt {image.Height}");
            }
        }
    }
}
