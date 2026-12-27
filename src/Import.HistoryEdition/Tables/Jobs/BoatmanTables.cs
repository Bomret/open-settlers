using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Import.HistoryEdition.Tables.Jobs;

/// <summary>
/// The boatman's tables: the adds of his figure handler (<c>0x43f92f</c>), where the stub of job 1 must jump to it, and its
/// table of the goods he rows with.
/// </summary>
sealed class BoatmanTables : JobTables<Boatman>
{
    /// <inheritdoc />
    public override void Read(byte[] exe, ICollection<(Job Job, object Data)> data)
    {
        ProgramTablesImporter.ExpectStub(
            exe,
            Job,
            ProgramTablesImporter.BoatmanHandlerAddress,
            "jumps to the boatman's handler"
        );
        ProgramTablesImporter.Expect(
            exe,
            ProgramTablesImporter.BoatmanCarriedLoadAddress,
            [0x8d, 0x35, .. BitConverter.GetBytes(ProgramTablesImporter.BoatmanCarriedAddress)],
            "loads the words of the goods a boatman rows with"
        );
        var words = ProgramTablesImporter.Slice(
            exe,
            ProgramTablesImporter.BoatmanCarriedAddress,
            2 * RuleTables.CarriedFigureCount
        );
        data.Add(
            (
                Job,
                new BoatmanFigureAdds
                {
                    Land = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.BoatmanLandAddress),
                    Rows = ProgramTablesImporter.Immediate(exe, ProgramTablesImporter.BoatmanRowsAddress),
                    Carried =
                    [
                        .. Enumerable
                            .Range(0, RuleTables.CarriedFigureCount)
                            .Select(good => BitConverter.ToUInt16(words, 2 * good)),
                    ],
                }
            )
        );
    }
}
