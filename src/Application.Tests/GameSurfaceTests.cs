using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The game is a coordinator: it applies commands, runs the tick, and builds the digest (ADR 0013). Everything else a caller
// reaches is a read-only part or a read-only query (the job search of a building type); the behaviours that change the game are
// internal to the assemblies that build and drive it.
[TestClass]
public sealed class GameSurfaceTests
{
    [TestMethod]
    public void TheGamePublishesOnlyTheCommandTheTickTheDigestTheSetupOperationsTheRemovalQueryAndTheJobSearchQueryAsMethods()
    {
        var methods = typeof(Game)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName)
            .Select(method => method.Name)
            .Order();

        string[] expected =
        [
            "ApplyCommands",
            "AttackOffer",
            "CastleWaitingSlot",
            "Digest",
            "Enqueue",
            "LeavingCountOf",
            "OwnedNodes",
            "PlaceCarrierOnRoad",
            "PlaceFinishedBuilding",
            "PlaceGood",
            "RemovalCommandAt",
            "SearchOf",
            "SetLayoutMode",
            "SettingsOf",
            "StandKnight",
            "StandKnightsInBuilding",
            "StandWorkerInFinishedHut",
            "StorageOf",
            "SupplyStateOf",
            "Tick",
            "WaitingSlotOf",
        ];

        methods.ToArray().Should().Equal(expected);
    }

    [TestMethod]
    public void EveryPublicPropertyOfTheGameIsReadOnly()
    {
        var writable = typeof(Game)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.SetMethod is { IsPublic: true })
            .Select(property => property.Name);

        writable.ToArray().Should().Equal([]);
    }

    [TestMethod]
    public void TheGamePublishesOnlyTheCountersAndTheStateItsCallersRead()
    {
        var properties = typeof(Game)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.Name)
            .Order();
        string[] expected =
        [
            "AppliedCommands",
            "Buildings",
            "CarrierFlagCursor",
            "CastleLeavingCount",
            "CastleStock",
            "Clock",
            "Flags",
            "History",
            "HutPassState",
            "Map",
            "Network",
            "OccupiedMovementSlots",
            "PassPhase",
            "PassScanCursor",
            "Players",
            "RandomState",
            "Revision",
            "RoadPlanner",
            "Settings",
            "SettlerRoom",
            "Settlers",
            "Sink",
            "SupplyState",
            "Tables",
            "TickCount",
        ];

        properties.ToArray().Should().Equal([.. expected.Order()]);
    }

    [TestMethod]
    public void NoPublicMemberOfTheGameReturnsOneOfItsBehaviorObjects()
    {
        System.Type[] behaviors =
        [
            typeof(CarrierBehavior),
            typeof(MainPass),
            typeof(CastleRoster),
            typeof(HutWork),
            typeof(SettlerMovement),
            typeof(SettlerSupply),
            typeof(GoodsTransport),
            typeof(Removal),
            typeof(WalkBehavior),
            typeof(WalkHomeBehavior),
            typeof(ActivityRegistry),
            typeof(Causes),
        ];

        var leaking = typeof(Game)
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(member =>
                member switch
                {
                    PropertyInfo property => (member.Name, Type: property.PropertyType),
                    MethodInfo method => (member.Name, Type: method.ReturnType),
                    _ => (member.Name, Type: typeof(void)),
                }
            )
            .Where(member => behaviors.Contains(member.Type))
            .Select(member => member.Name);

        leaking.ToArray().Should().Equal([]);
    }

    [TestMethod]
    public void TheGameLivesInTheApplicationAssembly()
    {
        typeof(Game).Assembly.GetName().Name.Should().Be("OpenSettlers.Application");
    }
}
