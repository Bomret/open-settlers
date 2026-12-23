using System.Collections.Generic;

namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;

/// <summary>
/// The knights' tables: for each level (the jobs 22 to 26) the figure adds from the immediates of the level's figure handler
/// (<c>0x4404ab</c> and the four that follow at 0x33 bytes), where the stub of the job must jump to it. A figure byte from 0xc0 takes the
/// high add, one below 0x80 the walk's, and the bytes between the fight add (a call to <c>0x440611</c> first), which <see cref="FightFigureAdds"/>
/// holds with the one add of the dying figure's handler (job 27, <c>0x4405aa</c>).
/// </summary>
[StateName(
    0x46,
    "knight-in-guard-hut",
    "0x43d6e9 sets it when a knight enters a guard hut (type byte 0x2c), 0x43949a draws for its promotion; inferred name, docs/rules/military-buildings.md"
)]
[StateName(
    0x47,
    "knight-in-watchtower",
    "0x43d6e9 sets it when a knight enters a watchtower (type byte 0x54), 0x4394cd draws for its promotion; inferred name, docs/rules/military-buildings.md"
)]
[StateName(
    0x48,
    "knight-in-large-castle",
    "0x43d6e9 sets it when a knight enters any other military type than the guard hut and the watchtower, the large castle among them (the compare chain at 0x43d7e8), 0x439500 draws for its promotion; inferred name, docs/rules/military-buildings.md"
)]
sealed class KnightTables : JobTables<Knight>
{
    /// <inheritdoc />
    public override void Read(byte[] exe, ICollection<(Job Job, object Data)> data)
    {
        // The loser's figure is a job of its own (27), whose handler the stub of the table reaches; it adds one constant to every figure byte.
        ProgramTablesImporter.ExpectStub(
            exe,
            new UnportedJob(ProgramTablesImporter.DyingJob),
            ProgramTablesImporter.DyingHandlerAddress,
            "jumps to the dying figure's handler"
        );
        var dying = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.DyingAddAddress);
        for (var level = 0; level <= Knight.LastLevel; level++)
        {
            var job = new Knight(level);
            var handler = ProgramTablesImporter.KnightHandlerAddress + ProgramTablesImporter.KnightHandlerSize * level;
            ProgramTablesImporter.ExpectStub(exe, job, handler, "jumps to the knight's handler");
            var walk = ProgramTablesImporter.Immediate(exe, handler + ProgramTablesImporter.KnightWalkOffset);
            data.Add(
                (
                    job,
                    new FigureAdds
                    {
                        Walk = walk,
                        Carrying = walk,
                        Cutting = ProgramTablesImporter.Immediate(
                            exe,
                            handler + ProgramTablesImporter.KnightHighOffset
                        ),
                    }
                )
            );
            data.Add(
                (
                    job,
                    new FightFigureAdds
                    {
                        Fight = ProgramTablesImporter.Immediate(exe, handler + ProgramTablesImporter.KnightFightOffset),
                        Dying = dying,
                    }
                )
            );
        }
    }
}
