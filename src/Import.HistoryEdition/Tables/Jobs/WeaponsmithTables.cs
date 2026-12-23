using System.Collections.Generic;

namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;

/// <summary>
/// The weaponsmith's tables: his figure adds from the immediates of his handler (<c>0x44034c</c>), where the stub of job 19 must jump to it
/// (<c>docs/rules/mining-buildings.md</c>), and his state.
/// </summary>
[StateName(
    0x27,
    "makes-weapons",
    "the start routine 0x43d5fd of job 19 takes it (0x43d6d8); the state is the weaponsmith's work; inferred name, docs/rules/mining-buildings.md"
)]
sealed class WeaponsmithTables : JobTables<Weaponsmith>
{
    /// <inheritdoc />
    public override void Read(byte[] exe, ICollection<(Job Job, object Data)> data)
    {
        ProgramTablesImporter.ExpectStub(
            exe,
            Job,
            ProgramTablesImporter.WeaponsmithHandlerAddress,
            "jumps to the weaponsmith's handler"
        );
        data.Add(
            (
                Job,
                new WorkerFigureAdds
                {
                    Walk = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.WeaponsmithWalkAddress),
                    Work = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.WeaponsmithWorkAddress),
                }
            )
        );
    }
}
