namespace OpenSettlers.Tests;

/// <summary>
/// Figure tables over made-up job data. They live in this test project because <c>SettlerFigureTables</c> is internal to the
/// History Edition source.
/// </summary>
static class SettlerTables
{
    // Figure tables over made-up job data: the given adds of each job, all 0 (the carrier's row) for the ones not given, and the figure
    // bases, offsets, and waiting carriers' tables given apart from the rule tables.
    public static SettlerFigureTables TablesOf(
        short[] bases,
        short[] offsets,
        byte[] sequences,
        short[]? carried = null,
        FigureAdds woodcutter = default,
        FisherFigureAdds typeOneHut = default,
        (short[] Phases, short[] Figures, sbyte[] Offsets)? idle = null,
        BuilderFigureAdds builder = default,
        FigureAdds stonecutter = default,
        ForesterFigureAdds forester = default,
        FigureAdds digger = default,
        SawmillerFigureAdds sawmiller = default,
        FoodHutFigureAdds miller = default,
        FarmerFigureAdds farmer = default,
        FoodHutFigureAdds baker = default,
        FoodHutFigureAdds butcher = default,
        FoodHutFigureAdds pigFarmer = default,
        WorkerFigureAdds smelterWorker = default
    ) =>
        new(
            new RuleTables(
                new ObjectClass[RuleTables.ClassCount],
                MadeProgram.MadeStartStock(),
                figureBases: bases,
                figureOffsets: offsets,
                carriedFigures: carried ?? [],
                idlePhases: idle?.Phases,
                idleFigures: idle?.Figures,
                idleOffsets: idle?.Offsets,
                jobData:
                [
                    (new Woodcutter(), woodcutter),
                    (new Stonecutter(), stonecutter),
                    (new Digger(), digger),
                    (new Builder(), builder),
                    (new Forester(), forester),
                    (new Sawmiller(), sawmiller),
                    (new Miller(), miller),
                    (new Fisher(), typeOneHut),
                    (new Farmer(), farmer),
                    (new Baker(), baker),
                    (new Butcher(), butcher),
                    (new PigFarmer(), pigFarmer),
                    (new Knight(0), typeOneHut),
                    (new Knight(1), typeOneHut),
                    (new Knight(2), typeOneHut),
                    (new Knight(3), typeOneHut),
                    (new Knight(4), typeOneHut),
                    (
                        new Miner(),
                        new MinerFigureAdds
                        {
                            Walk = 0,
                            Work = 0,
                            Stone = 0,
                            IronOre = 0,
                            Coal = 0,
                            GoldOre = 0,
                        }
                    ),
                    (new SmelterWorker(), smelterWorker),
                    (new Toolmaker(), new WorkerFigureAdds { Walk = 0, Work = 0 }),
                    (new Weaponsmith(), new WorkerFigureAdds { Walk = 0, Work = 0 }),
                    (new Geologist(), new WorkerFigureAdds { Walk = 0, Work = 0 }),
                ]
            ),
            sequences
        );
}
