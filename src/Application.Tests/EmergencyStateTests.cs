using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The first-site bookkeeping of the emergency program (0x449a63, 0x462ad5, 0x442704) on the state of one player.
[TestClass]
public sealed class EmergencyStateTests
{
    [TestMethod]
    public void TheFirstWoodcutterSawmillAndStonecutterPlacedTakeTheirSlotsAndNoLaterOneDoes()
    {
        var state = new EmergencyState();
        state.Arm(7, 2);

        state.NotePlaced(BuildingType.Woodcutter, 3);
        state.NotePlaced(BuildingType.Woodcutter, 4);
        state.NotePlaced(BuildingType.Sawmill, 5);
        state.NotePlaced(BuildingType.Stonecutter, 6);
        state.NotePlaced(BuildingType.Farm, 7);

        (state.FirstWoodcutter, state.FirstSawmill, state.FirstStonecutter).Should().Be((3, 5, 6));
        state.IsFirst(4).Should().BeFalse();
        state.IsFirst(5).Should().BeTrue();
    }

    [TestMethod]
    public void AProgramThatIsOverNotesNoFirstSite()
    {
        var state = new EmergencyState();

        state.NotePlaced(BuildingType.Woodcutter, 3);

        state.FirstWoodcutter.Should().Be(0);
    }

    [TestMethod]
    public void ABuildingTakenDownIsForgottenAsAFirstSiteAndTheNextOfItsKindTakesTheSlot()
    {
        var state = new EmergencyState();
        state.Arm(7, 2);
        state.NotePlaced(BuildingType.Woodcutter, 3);

        state.Forget(3);
        state.NotePlaced(BuildingType.Woodcutter, 4);

        state.FirstWoodcutter.Should().Be(4);
    }

    [TestMethod]
    public void ThePlacementOfTheCastleStartsTheProgramWithTheGoodsItSetAside()
    {
        var state = new EmergencyState
        {
            PlankShortage = true,
            Timer = 1,
            FirstSawmill = 9,
        };

        state.Arm(7, 2);

        (state.Over, state.PlankShortage, state.Timer, state.FirstSawmill, state.OwedPlanks, state.OwedStones)
            .Should()
            .Be((false, false, 0, 0, 7, 2));
    }
}
