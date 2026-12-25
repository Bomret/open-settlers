using OpenSettlers.Domain;

namespace OpenSettlers.Application.Jobs;

/// <summary>
/// The request of an indoor building for the good or the class of goods it takes in, which the mill, the baker, the pig farmer, the butcher,
/// the sawmiller (logs, counted in the high fill byte), and the mines (class 0, food) make the same way (<c>docs/rules/milling.md</c>,
/// <c>baking.md</c>, <c>pig-farming.md</c>, <c>butchering.md</c>, <c>sawmilling.md</c>, <c>mining.md</c>): the building's handler keeps the rank of
/// the flag's request, and the start routine of the job at the door writes the request. What differs between the jobs stays with each job's
/// rules: the rank base (the mill's reads a player word, the pig farm's another, the baker's and the butcher's are the immediate 0xff), the
/// status bit the work sets (<see cref="Building.AtWork"/>: the miller and the baker only), and the pig farm's turns while the worker is on the way.
/// The rules keep the rank on every turn while the building's request-failed bit holds, where the program writes it only on the turn whose
/// request failed (inferred as unobservable: the written value equals the stored one while the fill is unchanged, and no input class is
/// asked before the worker's first start).
/// </summary>
static class FoodHutRequest
{
    // The most goods the building's fill counts (on site and on the way) before it asks for no more: 0x42e33e (mill), 0x42e3f7 (baker),
    // 0x42e173 (pig farm), 0x42e1f4 (butcher).
    const int StoreFull = 8;

    /// <summary>
    /// Whether the handler keeps the rank of the building's request this turn: the building is no site, and its worker is inside, or the
    /// request it just made found no worker or made one of a settler without a job. Such a request leaves the word at <c>[edi]</c> with bit 6
    /// set, which the handler tests next (<c>docs/rules/construction.md</c>, "What a request leaves"); a request that a waiting settler of the job
    /// answers leaves it clear. The two-input buildings (<see cref="TwoInputRequest"/>) keep their ranks on the same turns.
    /// </summary>
    public static bool KeepsRank(Building hut) =>
        !hut.Constructing && (hut.WorkerInside || hut.RequestFailed || hut.WorkerMade);

    /// <summary>
    /// The rank of the flag's request: <paramref name="rankBase"/> shifted right by the goods the building holds, on site and on the way (the
    /// two nibbles of the fill byte <paramref name="counter"/> names, the one the asked good counts in), and 0 where it holds eight or more.
    /// </summary>
    public static byte RankOf(Building hut, FillCounter counter, byte rankBase)
    {
        var fill = hut.FillOf(counter);
        var held = (fill >> 4) + (fill & 0xf);

        return held < StoreFull ? (byte)(rankBase >> held) : (byte)0;
    }

    /// <summary>Sets the rank of the flag's request for <paramref name="asked"/>, the class bits and the other word as they are.</summary>
    public static void SetRank(SettlerMovement movement, FlagTable flags, Building hut, Good asked, byte rank)
    {
        if (movement.Tables.ClassOfGood(asked) is { } asks)
        {
            SetRank(flags, hut, asks, rank);
        }
    }

    /// <summary>
    /// The write of the start routine where the mode byte is not 0: both request words lose their class and the first word's rank (the second
    /// word's rank stays), and the word of the good's class asks for <paramref name="asked"/> with rank 0.
    /// </summary>
    public static void Ask(SettlerMovement movement, FlagTable flags, Building hut, Good asked)
    {
        if (movement.Tables.ClassOfGood(asked) is { } asks)
        {
            Ask(flags, hut, asks);
        }
        else
        {
            ClearAsks(flags, hut);
        }
    }

    /// <summary>Sets the rank of the flag's request word of <paramref name="asks"/>, the class bits and the other word as they are.</summary>
    public static void SetRank(FlagTable flags, Building hut, GoodClass asks, byte rank) =>
        flags[hut.Flag].RankRequest(asks.Word, rank);

    /// <summary>The write of the start routine where the mode byte is not 0, for a request of <paramref name="asks"/> itself (the mine's class 0).</summary>
    public static void Ask(FlagTable flags, Building hut, GoodClass asks)
    {
        ClearAsks(flags, hut);
        flags[hut.Flag].AskFor(asks.Word, asks);
    }

    static void ClearAsks(FlagTable flags, Building hut)
    {
        var flag = flags[hut.Flag];
        flag.ClearAsk(RequestWord.First);
        flag.ClearAsk(RequestWord.Second);
    }
}
