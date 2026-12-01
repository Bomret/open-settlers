using System.Collections.Generic;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// The geologist's tables: his figure adds from the immediates of his handler (<c>0x4403f5</c>), where the stub of job 20 must jump to it
/// (<c>docs/rules/mining-buildings.md</c>), and the request his click makes (<c>0x42bdd6</c>, <c>docs/rules/geologist.md</c>).
/// </summary>
sealed class GeologistTables : JobTables<Geologist>
{
    /// <inheritdoc />
    public override void Read(byte[] exe, ICollection<(Job Job, object Data)> data)
    {
        ProgramTablesImporter.ExpectStub(
            exe,
            Job,
            ProgramTablesImporter.GeologistHandlerAddress,
            "jumps to the geologist's handler"
        );
        data.Add(
            (
                Job,
                new WorkerFigureAdds
                {
                    Walk = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.GeologistWalkAddress),
                    Work = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.GeologistWorkAddress),
                }
            )
        );
        data.Add((Job, ProgramTablesImporter.WorkerRequest(exe, ProgramTablesImporter.GeologistRequestAddress)));
    }
}
