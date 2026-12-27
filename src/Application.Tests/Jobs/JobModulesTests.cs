using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Domain;

namespace OpenSettlers.Tests.Jobs;

// The generated registry (ADR 0016) builds the job rules modules of the application layer.
[TestClass]
public sealed class JobModulesTests
{
    static System.Collections.Generic.IReadOnlyList<JobRules> Modules() =>
        JobModules.Build(
            new JobParts
            {
                Movement = null!,
                Settings = null!,
                Buildings = null!,
                Flags = null!,
                History = null!,
                Draws = null!,
                LayGood = null!,
                Hut = null!,
            }
        );

    [TestMethod]
    public void TheRegistryHoldsTheModulesOfTheHutsAndTheBuildingJobsInTheOrderOfTheirTypeNames()
    {
        Modules()
            .Select(module => module.JobType)
            .ToArray()
            .Should()
            .Equal([
                typeof(Baker),
                typeof(BoatBuilder),
                typeof(Builder),
                typeof(Butcher),
                typeof(Carrier),
                typeof(ConverterWorker),
                typeof(Digger),
                typeof(Farmer),
                typeof(Fisher),
                typeof(Forester),
                typeof(Geologist),
                typeof(Knight),
                typeof(Miller),
                typeof(Miner),
                typeof(PigFarmer),
                typeof(Sawmiller),
                typeof(SmelterWorker),
                typeof(Stonecutter),
                typeof(Toolmaker),
                typeof(Weaponsmith),
                typeof(Woodcutter),
            ]);
    }

    [TestMethod]
    public void OnlyTheModulesOfTheWoodcutterTheStonecutterTheForesterTheMillerTheFisherTheFarmerTheButcherTheBakerThePigFarmerAndTheBoatBuilderLetTheirSettlerStandInTheHut()
    {
        Modules()
            .Where(module => module.CanStandInHut)
            .Select(module => module.JobType)
            .ToArray()
            .Should()
            .Equal([
                typeof(Baker),
                typeof(BoatBuilder),
                typeof(Butcher),
                typeof(Farmer),
                typeof(Fisher),
                typeof(Forester),
                typeof(Miller),
                typeof(PigFarmer),
                typeof(Stonecutter),
                typeof(Woodcutter),
            ]);
    }

    [TestMethod]
    public void TheModulesOfTheHutsNameTheCauseOfTheirWork()
    {
        Modules()
            .Where(module => module.CanStandInHut)
            .Select(module => module.Cause)
            .ToArray()
            .Should()
            .Equal([
                Cause.Settlers,
                Cause.Settlers,
                Cause.Settlers,
                Cause.Farming,
                Cause.Fishing,
                Cause.Forestry,
                Cause.Settlers,
                Cause.Settlers,
                Cause.Stonecutting,
                Cause.Woodcutting,
            ]);
    }
}
