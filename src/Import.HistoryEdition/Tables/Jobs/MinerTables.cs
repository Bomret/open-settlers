using System.Collections.Generic;

namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;

/// <summary>
/// The miner's tables: his figure adds from the immediates of his handler (<c>0x43fdf5</c>), where the stub of job 9 must jump to it
/// (<c>docs/rules/mining-buildings.md</c>), and his state.
/// </summary>
[StateName(
    0x1d,
    "mines",
    "the start routine 0x43dae0 of job 9 takes it (0x43dc62) after it sets the digging byte of the mine's type; the state is the miner's work; inferred name, docs/rules/mining-buildings.md"
)]
sealed class MinerTables : JobTables<Miner>
{
    /// <inheritdoc />
    public override void Read(byte[] exe, ICollection<(Job Job, object Data)> data)
    {
        ProgramTablesImporter.ExpectStub(
            exe,
            Job,
            ProgramTablesImporter.MinerHandlerAddress,
            "jumps to the miner's handler"
        );
        data.Add(
            (
                Job,
                new MinerFigureAdds
                {
                    Stone = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.MinerStoneAddress),
                    IronOre = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.MinerIronOreAddress),
                    Coal = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.MinerCoalAddress),
                    GoldOre = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.MinerGoldOreAddress),
                    Walk = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.MinerWalkAddress),
                    Work = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.MinerWorkAddress),
                }
            )
        );
    }
}
