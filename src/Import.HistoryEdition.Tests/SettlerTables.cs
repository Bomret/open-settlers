namespace OpenSettlers.Tests;

/// <summary>
/// Figure tables over made-up job data. They live in this test project because <c>SettlerFigureTables</c> is internal to the
/// History Edition source.
/// </summary>
static class SettlerTables
{
    // The figure term of a boatman waiting on a node with the flag byte.
    public static SettlerDraw WaitingBoatman(byte flags) =>
        new()
        {
            Row = 0,
            X = 0,
            Y = 0,
            Part = SettlerPart.Figure,
            Job = new Boatman(),
            Activity = new WaitsToGoHome { Approach = new Heading { Value = 0 } },
            Heading = null,
            Frame = 0,
            Step = 0,
            Player = 0,
            Carried = Good.None,
            Node = new WaitingNode
            {
                Column = 0,
                LakeMark = (flags & WaitingNodes.LakeMark) != 0,
                Roads = RoadSet.Empty,
            },
        };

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
        WorkerFigureAdds smelterWorker = default,
        WorkerFigureAdds toolmaker = default,
        WorkerFigureAdds weaponsmith = default,
        MinerFigureAdds miner = default,
        FoodHutFigureAdds boatBuilder = default,
        BoatmanFigureAdds? boatman = null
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
                    (new Miner(), miner),
                    (new SmelterWorker(), smelterWorker),
                    (new Toolmaker(), toolmaker),
                    (new Weaponsmith(), weaponsmith),
                    (new BoatBuilder(), boatBuilder),
                    (new Boatman(), boatman ?? new BoatmanFigureAdds { Land = 0, Rows = 0 }),
                    (new Geologist(), new WorkerFigureAdds { Walk = 0, Work = 0 }),
                ]
            ),
            sequences
        );
}
