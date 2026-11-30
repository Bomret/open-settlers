using System.Collections.Generic;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// The smelter-worker's tables: his figure adds from the immediates of his handler (<c>0x43fe85</c>), where the stub of job 10 must jump to it
/// (<c>docs/rules/mining-buildings.md</c>), and his state.
/// </summary>
[StateName(
    0x1e,
    "smelts",
    "the start routine 0x43d035 of job 10 takes it (0x43d13c); the state is the smelter worker's work; inferred name, docs/rules/mining-buildings.md"
)]
sealed class SmelterWorkerTables : JobTables<SmelterWorker>
{
    /// <inheritdoc />
    public override void Read(byte[] exe, ICollection<(Job Job, object Data)> data)
    {
        ProgramTablesImporter.ExpectStub(
            exe,
            Job,
            ProgramTablesImporter.SmelterWorkerHandlerAddress,
            "jumps to the smelter-worker's handler"
        );
        data.Add(
            (
                Job,
                new WorkerFigureAdds
                {
                    Walk = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.SmelterWorkerWalkAddress),
                    Work = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.SmelterWorkerWorkAddress),
                }
            )
        );
    }
}
