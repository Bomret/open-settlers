using OpenSettlers.Domain;

namespace OpenSettlers.Application.Jobs;

/// <summary>
/// The request of an indoor building that takes in two goods, which the iron smelter, the gold smelter, the toolmaker, and the weaponsmith
/// make the same way (<c>docs/rules/smelting.md</c>): the building's handler keeps the rank of each of the flag's two request words, and the
/// start routine of the job at the door writes both words' classes. Each good is asked in its class's word and counted in the fill byte
/// its catalog entry names (<see cref="RuleTables.FillCounterOf"/>: the low byte, byte 8, or the high byte, byte 9, as delivery counts it);
/// each byte's two nibbles are the goods on site and on the way. What differs between the jobs stays with each job's rules: the goods and the
/// rank each starts from (a player word of the distribution settings, or the immediate 0xff).
/// </summary>
static class TwoInputRequest
{
    // The most goods of one input the fill counts (on site and on the way) before it asks for no more: 0x42df07 and 0x42df6a (smelters).
    const int StoreFull = 8;

    // The fill bytes count the goods on site in their high nibble.
    const int OnSite = 0xf0;
    const int OneOnSite = 0x10;

    /// <summary>Whether the building has a good on site in the fill byte its <paramref name="counter"/> names (the high nibble).</summary>
    public static bool HasOnSite(Building building, FillCounter counter) => (building.FillOf(counter) & OnSite) != 0;

    /// <summary>Takes one good on site out of the fill byte its <paramref name="counter"/> names.</summary>
    public static void TakeOnSite(Building building, FillCounter counter) =>
        building.SetFill(counter, building.FillOf(counter) - OneOnSite);

    /// <summary>
    /// The rank of one input's request: <paramref name="rankBase"/> shifted right by the goods of that input the building holds, on site and
    /// on the way (the two nibbles of the fill byte <paramref name="fill"/>), and 0 where it holds eight or more.
    /// </summary>
    public static byte RankOf(int fill, byte rankBase)
    {
        var held = (fill >> 4) + (fill & 0xf);

        return held < StoreFull ? (byte)(rankBase >> held) : (byte)0;
    }

    /// <summary>
    /// The handler's write of the two ranks (<c>0x42dee1</c> to <c>0x42df6f</c> for the iron smelter): the rank of the flag's request for
    /// <paramref name="first"/> counts the goods of the fill byte its good's catalog entry names and starts from <paramref name="firstBase"/>, the rank of the request for
    /// <paramref name="second"/> those of its own good's byte and starts from <paramref name="secondBase"/>. The class bits stay as they are.
    /// </summary>
    public static void KeepRanks(
        SettlerMovement movement,
        FlagTable flags,
        Building hut,
        Good first,
        byte firstBase,
        Good second,
        byte secondBase
    )
    {
        FoodHutRequest.SetRank(
            movement,
            flags,
            hut,
            first,
            RankOf(hut.FillOf(movement.Tables.FillCounterOf(first)), firstBase)
        );
        FoodHutRequest.SetRank(
            movement,
            flags,
            hut,
            second,
            RankOf(hut.FillOf(movement.Tables.FillCounterOf(second)), secondBase)
        );
    }

    /// <summary>
    /// The write of the start routine where the mode byte is not 0 (<c>0x43d10f</c> to <c>0x43d139</c> for the smelter worker): the flag
    /// asks for <paramref name="first"/> and <paramref name="second"/>, each in the word of its class with rank 0.
    /// </summary>
    public static void Ask(SettlerMovement movement, FlagTable flags, Building hut, Good first, Good second)
    {
        var flag = flags[hut.Flag];
        AskFor(first);
        AskFor(second);

        void AskFor(Good good)
        {
            if (movement.Tables.ClassOfGood(good) is { } asks)
            {
                flag.AskFor(asks.Word, asks);
            }
        }
    }
}
