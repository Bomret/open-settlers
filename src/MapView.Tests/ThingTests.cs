using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class ThingTests
{
    static NameTable Names() =>
        new(new RuleTables(new ObjectClass[RuleTables.ClassCount], MadeProgram.MadeStartStock()));

    [TestMethod]
    public void ANamedMapObjectShowsItsRawCodeThenItsName()
    {
        Thing
            .Of(
                new PlacedObject
                {
                    X = 12,
                    Y = 4,
                    Object = new MapObject { Code = 0x0a },
                },
                Names()
            )
            .Line()
            .Should()
            .Be("object 12,4 code=0x0a tree");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void ABuildingNamesItsPlayer(int player)
    {
        var building = new Building(BuildingType.GuardHut, 5, 6, 1) { Player = player };

        Thing
            .Of(building, TestCatalog.Default)
            .Values.Should()
            .Contain(("player", player.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    [TestMethod]
    public void ACodeWithNoNameShowsOnlyItsRawCode()
    {
        Thing
            .Of(
                new PlacedObject
                {
                    X = 13,
                    Y = 4,
                    Object = new MapObject { Code = 0x31 },
                },
                Names()
            )
            .Line()
            .Should()
            .Be("object 13,4 code=0x31");
    }

    [TestMethod]
    public void TheFileOrdersThingsByKindThenRowThenColumn()
    {
        var text = Thing.File([
            new Thing
            {
                Kind = "object",
                X = 5,
                Y = 2,
                Values = [("code", "0x31")],
                Name = null,
            },
            new Thing
            {
                Kind = "object",
                X = 9,
                Y = 1,
                Values = [("code", "0x31")],
                Name = null,
            },
            new Thing
            {
                Kind = "object",
                X = 2,
                Y = 2,
                Values = [("code", "0x31")],
                Name = null,
            },
            new Thing
            {
                Kind = "flag",
                X = 7,
                Y = 7,
                Values = [],
                Name = null,
            },
        ]);

        text.Should().Be("flag 7,7\nobject 9,1 code=0x31\nobject 2,2 code=0x31\nobject 5,2 code=0x31\n");
    }

    [TestMethod]
    public void TheFileOfNoThingsIsEmpty()
    {
        Thing.File([]).Should().Be("");
    }
}
