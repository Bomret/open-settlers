using System.Collections.Generic;

namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;

/// <summary>
/// The toolmaker's tables: his figure adds from the immediates of his handler (<c>0x4401e1</c>), where the stub of job 18 must jump to it
/// (<c>docs/rules/mining-buildings.md</c>), and his state.
/// </summary>
[StateName(
    0x28,
    "makes-tools",
    "the start routine 0x43d511 of job 18 takes it (0x43d5ec); the state is the toolmaker's work; inferred name, docs/rules/mining-buildings.md"
)]
sealed class ToolmakerTables : JobTables<Toolmaker>
{
    /// <inheritdoc />
    public override void Read(byte[] exe, ICollection<(Job Job, object Data)> data)
    {
        ProgramTablesImporter.ExpectStub(
            exe,
            Job,
            ProgramTablesImporter.ToolmakerHandlerAddress,
            "jumps to the toolmaker's handler"
        );
        data.Add(
            (
                Job,
                new WorkerFigureAdds
                {
                    Walk = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.ToolmakerWalkAddress),
                    Work = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.ToolmakerWorkAddress),
                }
            )
        );
    }
}
