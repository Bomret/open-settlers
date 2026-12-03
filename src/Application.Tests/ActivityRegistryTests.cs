using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Simulation;

namespace OpenSettlers.Tests;

// The table pass hands each settler to the behaviour registered for its activity type (INV-0008: the registry lives in the
// application layer; the behaviours the game registers live in the application's parts, which the adapters wire). The game is the
// bench's, wired from the parts as GameFactory wires them. The activity types are the domain's public ones: this pair reads no
// internal type of another library.
[TestClass]
public sealed class ActivityRegistryTests
{
    static IEnumerable<Type> ActivityTypes() =>
        typeof(Activity)
            .Assembly.GetExportedTypes()
            .Where(type => type.IsSubclassOf(typeof(Activity)) && !type.IsAbstract);

    static Game NewGame() => GameBench.Create(MadeProgram.MadeTables(), GameBench.Flat());

    [TestMethod]
    public void EveryActivityTypeHasABehaviourRegistered()
    {
        var registered = NewGame().Behaviours.Registered;

        var unhandled = ActivityTypes().Except(registered).Select(type => type.Name).ToList();

        unhandled.Count.Should().Be(0, because: $"no behaviour for: {string.Join(", ", unhandled)}");
    }

    [TestMethod]
    public void NoBehaviourIsRegisteredForAnythingButAnActivityType()
    {
        var registered = NewGame().Behaviours.Registered;

        registered.Except(ActivityTypes()).Count().Should().Be(0);
    }

    [TestMethod]
    public void AnActivityTypeTakesExactlyOneBehaviour()
    {
        var registry = new ActivityRegistry();
        registry.Register<WaitsInCastle>((_, _, _) => { });

        FluentActions
            .Invoking(() => registry.Register<WaitsInCastle>((_, _, _) => { }))
            .Should()
            .ThrowExactly<InvalidOperationException>();
    }

    [TestMethod]
    public void TheRegistryHandsASettlerToTheBehaviourOfItsActivityType()
    {
        var registry = new ActivityRegistry();
        var seen = new List<string>();
        registry.Register<WaitsInCastle>((slot, _, activity) => seen.Add($"castle {slot} {activity.Storage}"));
        registry.Register<BuildsCastle>((slot, _, _) => seen.Add($"builds {slot}"));

        registry.Handle(5, new Settler(new Carrier(), 0, 0, 0, 0, new WaitsInCastle { Storage = 2 }));
        registry.Handle(6, new Settler(new CastleSettler(), 0, 0, 0, 0, new BuildsCastle()));

        seen.Should().Equal(["castle 5 2", "builds 6"]);
    }

    [TestMethod]
    public void ASettlerWhoseActivityHasNoBehaviourIsAnError()
    {
        var registry = new ActivityRegistry();

        FluentActions
            .Invoking(() => registry.Handle(0, new Settler(new Carrier(), 0, 0, 0, 0, new BuildsCastle())))
            .Should()
            .ThrowExactly<InvalidOperationException>();
    }
}
