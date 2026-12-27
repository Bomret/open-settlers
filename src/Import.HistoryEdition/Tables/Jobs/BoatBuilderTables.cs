using System.Collections.Generic;

namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;

/// <summary>
/// The boat builder's tables: his figure adds from the immediates of his handler (<c>0x440151</c>), where the stub of job 17 must
/// jump to it, and his state.
/// </summary>
[StateName(
    0x29,
    "makes-boats",
    "0x43d475 sets the state 0x29 of the worker at the door of the building type 3 (docs/rules/boat-builder.md); inferred name, after the manual's boat builder (PDF page 56)"
)]
sealed class BoatBuilderTables : JobTables<BoatBuilder>
{
    /// <inheritdoc />
    public override void Read(byte[] exe, ICollection<(Job Job, object Data)> data)
    {
        ProgramTablesImporter.ExpectStub(
            exe,
            Job,
            ProgramTablesImporter.BoatBuilderHandlerAddress,
            "jumps to the boat builder's handler"
        );
        data.Add(
            (
                Job,
                new FoodHutFigureAdds
                {
                    Walk = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.BoatBuilderWalkAddress),
                    Carrying = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.BoatBuilderCarryingAddress),
                    Work = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.BoatBuilderWorkAddress),
                }
            )
        );
    }
}
