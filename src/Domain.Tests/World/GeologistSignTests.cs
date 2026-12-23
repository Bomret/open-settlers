using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.World;

[TestClass]
public sealed class GeologistSignTests
{
    // 0x432931 to 0x432973: the code is 0x6e plus twice the type, plus one below an amount of 12; a node with no deposit byte shows 0x78.
    [TestMethod]
    [DataRow(1, 20, 0x70)]
    [DataRow(1, 11, 0x71)]
    [DataRow(2, 12, 0x72)]
    [DataRow(3, 5, 0x75)]
    [DataRow(4, 31, 0x76)]
    [DataRow(4, 1, 0x77)]
    [DataRow(0, 0, 0x78)]
    public void ASignShowsTheDepositTypeAndAmount(int type, int amount, int code) =>
        ((int)MapObject.SignOf(type, amount).Code).Should().Be(code);

    [TestMethod]
    public void TheSignsAreTheDecayingCodesAndShowTheirType()
    {
        MapObject.SignOf(3, 30).SignedDepositType.Should().Be(3);
        MapObject.SignOf(0, 0).Kind.Should().Be(MapObjectKind.Sign);
        MapObject.SignOf(0, 0).IsDepositSign.Should().BeFalse();
        MapObject.SignOf(2, 2).Kind.Should().Be(MapObjectKind.Sign);
    }
}
