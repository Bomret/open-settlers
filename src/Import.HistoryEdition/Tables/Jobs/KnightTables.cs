using System.Collections.Generic;

namespace OpenSettlers.Import.HistoryEdition;

/// <summary>
/// The knights' tables: for each level (the jobs 22 to 26) the figure adds from the immediates of the level's figure handler
/// (<c>0x4404ab</c> and the four that follow at 0x33 bytes), where the stub of the job must jump to it. A figure byte from 0xc0 takes the
/// high add and one below 0x80 the walk's; the bytes between (a call to <c>0x440611</c> first) are fight frames, which the engine draws
/// nothing for (M9).
/// </summary>
sealed class KnightTables : JobTables<Knight>
{
    /// <inheritdoc />
    public override void Read(byte[] exe, ICollection<(Job Job, object Data)> data)
    {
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
                        Cutting = ProgramTablesImporter.Immediate(exe, handler + ProgramTablesImporter.KnightHighOffset),
                    }
                )
            );
        }
    }
}
