using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests.World;

// The importer turns the original's layers into the typed map and the exporter turns the typed map back (ADR 0013).
[TestClass]
public sealed class MapImporterTests
{
    static readonly MapSeed[] Seeds =
    [
        new()
        {
            W0 = 0x1234,
            W1 = 0x5678,
            W2 = 0x9ABC,
        },
        new()
        {
            W0 = 0x6359,
            W1 = 0xA0D2,
            W2 = 0xB4FA,
        },
        new()
        {
            W0 = 1,
            W1 = 2,
            W2 = 3,
        },
    ];

    // The import works node by node, so the sizes 1 to 3 take every seed and the largest map one.
    public static IEnumerable<object[]> SizesAndSeeds =>
        MapSize
            .Offered.Take(3)
            .SelectMany(size => Seeds.Select(seed => new object[] { size, seed }))
            .Append([MapSize.Offered[^1], Seeds[0]]);

    [TestMethod]
    [DynamicData(nameof(SizesAndSeeds))]
    public void ImportingAndExportingAGeneratedMapGivesBackIdenticalLayers(MapSize size, MapSeed seed)
    {
        MapLayers? generated = null;
        var snapshot = new Dictionary<MapLayer, byte[]>();
        MapGenerator.Generate(
            MadeProgram.Made(),
            seed,
            size,
            (pass, layers, _) =>
            {
                if (pass == MapPass.CountResource1)
                {
                    generated = layers;
                    foreach (var layer in Enum.GetValues<MapLayer>())
                    {
                        snapshot[layer] = layers.Layer(layer).ToArray();
                    }
                }
            }
        );

        var exported = MapLayerExporter.Export(MapImporter.Import(generated!));

        foreach (var layer in Enum.GetValues<MapLayer>())
        {
            exported.Layer(layer).ToArray().Should().Equal(snapshot[layer], because: $"{size.Value} {layer}");
        }

        exported.Generator.Should().Be(generated!.Generator);
        exported.Resource1Total.Should().Be(generated.Resource1Total);
    }

    [TestMethod]
    public void EveryValueOfEveryLayerSurvivesImportAndExport()
    {
        var size = MapSize.Offered[0];
        var layers = new MapLayers(size);
        foreach (
            var layer in new[] { MapLayer.Flags, MapLayer.Height, MapLayer.Terrain, MapLayer.Object, MapLayer.Lake }
        )
        {
            var bytes = layers.Bytes(layer);
            for (var tile = 0; tile < bytes.Length; tile++)
            {
                bytes[tile] = (byte)(tile * 7 + (int)layer * 31);
            }
        }

        var exported = MapLayerExporter.Export(MapImporter.Import(layers));

        foreach (var layer in Enum.GetValues<MapLayer>())
        {
            exported.Layer(layer).ToArray().Should().Equal(layers.Layer(layer).ToArray(), because: $"{layer}");
        }
    }

    [TestMethod]
    public void AnObjectCodeTheEngineHasNoNameForSurvivesImportAndExportAsItsRawValue()
    {
        var layers = new MapLayers(MapSize.Offered[0]);
        layers.Bytes(MapLayer.Object)[5] = 0x7f;
        layers.Bytes(MapLayer.Object)[6] = 0xa1;

        var map = MapImporter.Import(layers);

        (((MapObjectKind, byte))((map.At(5).Object.Kind, map.At(5).Object.Code)))
            .Should()
            .Be((MapObjectKind.Other, (byte)0x7f));
        (((MapObjectKind, byte))((map.At(6).Object.Kind, map.At(6).Object.Code)))
            .Should()
            .Be((MapObjectKind.Other, (byte)0x21));
        map.At(6).WaterTriangle.Should().BeTrue();
        var exported = MapLayerExporter.Export(map).Layer(MapLayer.Object);
        (((int)exported[5], (int)exported[6])).Should().Be((0x7f, 0xa1));
    }

    [TestMethod]
    public void TheImporterNamesEveryFieldOfANode()
    {
        var layers = new MapLayers(MapSize.Offered[0]);
        layers.Bytes(MapLayer.Flags)[3] = 0xc5;
        layers.Bytes(MapLayer.Height)[3] = 0x87;
        layers.Bytes(MapLayer.Terrain)[3] = 0x5b;
        layers.Bytes(MapLayer.Object)[3] = 0x84;
        layers.Bytes(MapLayer.Resource)[3] = 0x34;

        var node = MapImporter.Import(layers).At(3);

        node.Roads.Should().Be(RoadSet.Of(0).With(2));
        node.LakeMark.Should().BeTrue();
        node.FlagMark.Should().BeTrue();
        (((int, Owner))((node.Height, node.Owner))).Should().Be((7, new Owner { Code = 4 }));
        (((Terrain, Terrain))((node.Upper, node.Lower)))
            .Should()
            .Be((new Terrain { Code = 5 }, new Terrain { Code = 11 }));
        (((MapObjectKind, bool))((node.Object.Kind, node.WaterTriangle))).Should().Be((MapObjectKind.Castle, true));
        (((int, int))((node.DepositType, node.DepositAmount))).Should().Be((1, 20));
    }

    [TestMethod]
    public void ALinkTakesTheByteOfTheDepositWhenTheMapIsExported()
    {
        var map = new Map(MapSize.Offered[0]);
        map.At(4).DepositType = 2;
        map.At(4).DepositAmount = 9;
        map.At(4).LinkTo(7);
        map.At(5).DepositType = 2;
        map.At(5).DepositAmount = 9;

        var exported = MapLayerExporter.Export(map).Layer(MapLayer.Resource);

        (((int)exported[4], (int)exported[5])).Should().Be((7, 0x49));
    }
}
