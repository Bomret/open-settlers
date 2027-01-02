using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Application;

/// <summary>
/// The statistics of the game and its winner (<c>Stats_RecordHistory</c>, <c>0x425cb9</c>, <c>docs/rules/statistics.md</c>): each player's shares of the
/// land, the buildings, and the military strength, their history, and the goods each player made. They are outside <see cref="Game.Digest"/>: no rule reads
/// them, and <see cref="Digest"/> compares them.
/// </summary>
/// <param name="players">The players' blocks: the weights of their buildings, their strength, and their morale.</param>
/// <param name="ownedNodes">The nodes a player owns (<see cref="Territory.OwnedNodes"/>).</param>
/// <param name="clock">The game clock.</param>
/// <param name="goods">The goods of the content set, in the order of its catalog.</param>
public sealed class Statistics(
    PlayerBlocks players,
    Func<int, int> ownedNodes,
    GameClock clock,
    IEnumerable<Good> goods
)
{
    /// <summary>The entries of a share ring.</summary>
    public const int ShareEntries = 112;

    /// <summary>The entries of a production ring.</summary>
    public const int ProductionEntries = 120;

    // The clock units between two share checks (0x425cd3).
    const ushort CheckUnits = 1500;

    // The clock units between two goods turns (the mark +0x210).
    const ushort GoodsUnits = 6000;

    const int Categories = 4;
    const int Spacings = 4;

    // The lowest share that is above three quarters, which the whole percent of exactly three quarters, 74, stays below (0x426809, 0x42687e).
    const int WinningShare = 75;

    // The weights the buildings of all players must reach before a player can win (0x4263ec).
    const uint WinningWeight = 50;

    // The entries of the ring before it that a ring of the spacings 1 to 3 skips between two of its own (0x425d6e, 0x425dc5, 0x425e18).
    static readonly int[] Skipped = [3, 4, 4];

    readonly byte[] _shares = new byte[Territory.Players * Categories * Spacings * ShareEntries];
    readonly int[] _sharePositions = new int[Spacings];
    readonly int[] _shareCountdowns = new int[Spacings - 1];
    ushort _sharesStamp;

    // For each good, the count each player made since the last goods turn (the bytes -0x6e to -0x55), and the players' rings (+0x11c4).
    readonly Dictionary<Good, byte[]> _made = goods.ToDictionary(good => good, _ => new byte[Territory.Players]);
    readonly Dictionary<Good, byte[]> _production = goods.ToDictionary(
        good => good,
        _ => new byte[Territory.Players * ProductionEntries]
    );
    int _productionPosition;
    ushort _goodsStamp;

    /// <summary>
    /// The number of the player who won, or null while none has (the word <c>+0x5e</c>). Once set it stays. A game whose setup names no player beside
    /// the first one starts with that player as its winner (<c>0x42055e</c>), and nothing is declared in it.
    /// </summary>
    public int? Winner { get; private set; } =
        Enumerable.Range(1, Territory.Players - 1).Any(players.HasGameBit) ? null : 0;

    /// <summary>The player's share in percent, as the last share check took it: 0 to 99.</summary>
    public int Share(int player, StatisticsCategory category) =>
        Ring(player, (int)category, (int)StatisticsSpacing.EveryCheck)[
            _sharePositions[(int)StatisticsSpacing.EveryCheck]
        ];

    /// <summary>The player's shares in percent, the oldest entry first. An entry from before the game's start is 0.</summary>
    public IReadOnlyList<byte> Shares(int player, StatisticsCategory category, StatisticsSpacing spacing) =>
        OldestFirst(Ring(player, (int)category, (int)spacing), _sharePositions[(int)spacing]);

    /// <summary>The count of the good the player made in each minute, the oldest first. An entry from before the game's start is 0.</summary>
    public IReadOnlyList<byte> Production(int player, Good good) =>
        OldestFirst(
            _production[good].AsSpan(Territory.CheckPlayer(player) * ProductionEntries, ProductionEntries),
            _productionPosition
        );

    /// <summary>
    /// The FNV-1a 64-bit fingerprint of the whole <see cref="State"/>: two games with the same statistics and the same winner give the same number. It
    /// is the comparison of the statistics, which <see cref="Game.Digest"/> leaves out.
    /// </summary>
    public ulong Digest()
    {
        var hash = Fnv1a.Add(Fnv1a.Offset, (ulong)(Winner ?? -1));
        hash = Fnv1a.Add(Fnv1a.Add(hash, _sharesStamp), _goodsStamp);
        foreach (var position in _sharePositions.Concat(_shareCountdowns).Append(_productionPosition))
        {
            hash = Fnv1a.Add(hash, (ulong)position);
        }

        foreach (var share in _shares)
        {
            hash = Fnv1a.Add(hash, share);
        }

        // By name: the order of the catalog does not change the number.
        foreach (var good in _made.Keys.OrderBy(good => good.Name, StringComparer.Ordinal))
        {
            hash = Fnv1a.Add(hash, Fnv1a.Of(good.Name));
            foreach (var count in _made[good].Concat(_production[good]))
            {
                hash = Fnv1a.Add(hash, count);
            }
        }

        return hash;
    }

    /// <summary>The whole state as values: a copy that the game's later passes leave alone.</summary>
    public StatisticsState State() =>
        new()
        {
            Winner = Winner,
            SharesStamp = _sharesStamp,
            GoodsStamp = _goodsStamp,
            SharePositions = [.. _sharePositions],
            ShareCountdowns = [.. _shareCountdowns],
            ProductionPosition = _productionPosition,
            Shares = [.. _shares],
            Made = _made.ToDictionary(entry => entry.Key, entry => entry.Value.ToImmutableArray()),
            Production = _production.ToDictionary(entry => entry.Key, entry => entry.Value.ToImmutableArray()),
        };

    /// <summary>
    /// Takes back the state <paramref name="state"/> holds, as the loading of a saved game does. Throws <see cref="ArgumentException"/>, changing nothing,
    /// where a ring or a list has another length than this game's, or a good of the game is missing.
    /// </summary>
    internal void Restore(StatisticsState state)
    {
        StateList.Check(state.Shares, _shares.Length, nameof(state.Shares));
        StateList.Check(state.SharePositions, _sharePositions.Length, nameof(state.SharePositions));
        StateList.Check(state.ShareCountdowns, _shareCountdowns.Length, nameof(state.ShareCountdowns));
        foreach (var good in _made.Keys)
        {
            StateList.Check(state.Made.GetValueOrDefault(good, []), _made[good].Length, nameof(state.Made));
            StateList.Check(
                state.Production.GetValueOrDefault(good, []),
                _production[good].Length,
                nameof(state.Production)
            );
        }

        state.Shares.CopyTo(_shares);
        state.SharePositions.CopyTo(_sharePositions);
        state.ShareCountdowns.CopyTo(_shareCountdowns);
        foreach (var good in _made.Keys)
        {
            state.Made[good].CopyTo(_made[good]);
            state.Production[good].CopyTo(_production[good]);
        }

        Winner = state.Winner;
        _sharesStamp = state.SharesStamp;
        _goodsStamp = state.GoodsStamp;
        _productionPosition = state.ProductionPosition;
    }

    /// <summary>A settler of the player made the good (<c>0x43e20d</c>, <c>0x436c22</c>). The count stays at 255 until the next goods turn.</summary>
    internal void CountMade(int player, Good good)
    {
        ref var made = ref _made[good][player];
        if (made < byte.MaxValue)
        {
            made++;
        }
    }

    /// <summary>Runs at the end of a pass: takes the shares and moves the goods made into their rings where they fall due.</summary>
    internal void Record()
    {
        if (ClockUnits.Since(clock.Now, _sharesStamp) >= CheckUnits)
        {
            _sharesStamp += CheckUnits;
            TakeShares();
            DeclareWinner();
        }

        if (ClockUnits.Since(clock.Now, _goodsStamp) >= GoodsUnits)
        {
            _goodsStamp += GoodsUnits;
            MoveGoodsMade();
        }
    }

    // The goods turn: what each player made since the last one goes into the rings, and the counts start again at 0.
    void MoveGoodsMade()
    {
        _productionPosition = (_productionPosition + 1) % ProductionEntries;
        foreach (var (good, made) in _made)
        {
            for (var player = 0; player < Territory.Players; player++)
            {
                _production[good][player * ProductionEntries + _productionPosition] = made[player];
                made[player] = 0;
            }
        }
    }

    // The share check (0x425cde to 0x4260b6): the rings whose turn it is move on, then the shares of each category go into them.
    void TakeShares()
    {
        var moved = MoveShareRings();
        var land = OfEachPlayer(player => (uint)ownedNodes(player));
        var buildings = OfEachPlayer(player => players.Weight[player]);
        var strength = OfEachPlayer(player => ByMorale((uint)players.Strength[player], players.Morale[player]));
        var overall = OfEachPlayer(player => ((land[player] + strength[player]) >> 4) + buildings[player]);
        Write(StatisticsCategory.Land, land, moved);
        Write(StatisticsCategory.Buildings, buildings, moved);
        var scaled = RingsAfterScaling(moved);
        Write(StatisticsCategory.Strength, strength, scaled);
        Write(StatisticsCategory.Overall, overall, scaled);
    }

    // The end of the share check (0x42639a): the first player above three quarters of both the land and the strength.
    void DeclareWinner()
    {
        if (Winner is not null || players.Weight.Aggregate((total, weight) => total + weight) < WinningWeight)
        {
            return;
        }

        for (var player = 0; player < Territory.Players; player++)
        {
            if (
                Share(player, StatisticsCategory.Land) >= WinningShare
                && Share(player, StatisticsCategory.Strength) >= WinningShare
            )
            {
                Winner = player;

                return;
            }
        }
    }

    static uint[] OfEachPlayer(Func<int, uint> value) => [.. Enumerable.Range(0, Territory.Players).Select(value)];

    // Moves the ring of every check on, and each wider ring where the ring before it moved on and its countdown stands at 0, as at the start. Returns how
    // many rings moved on.
    int MoveShareRings()
    {
        for (var ring = 0; ring < Spacings; ring++)
        {
            if (ring > 0)
            {
                if (_shareCountdowns[ring - 1]-- > 0)
                {
                    return ring;
                }

                _shareCountdowns[ring - 1] = Skipped[ring - 1];
            }

            _sharePositions[ring] = (_sharePositions[ring] + 1) % ShareEntries;
        }

        return Spacings;
    }

    // An oddity of the original: Stats_Scale keeps a part of its product (0x4266ac to 0x4266c0) in the word that holds how many rings are to be written. So the
    // strength and the overall value, which are scaled first, go into as many rings as that part says: nearly always all four, where a ring that did not
    // move on has its newest entry written again. The last player with a strength decides, and without one the word stands.
    int RingsAfterScaling(int moved)
    {
        for (var player = Territory.Players - 1; player >= 0; player--)
        {
            var strength = (uint)players.Strength[player] << 6;
            if (strength != 0)
            {
                return Math.Min(Spacings - 1, (int)((ushort)strength * MoraleFactor(players.Morale[player]) >> 16)) + 1;
            }
        }

        return moved;
    }

    static uint MoraleFactor(Morale morale) => ((uint)(ushort)morale.Value >> 1) + 0x800;

    // Stats_Scale (0x426664): the strength times 64, times half the morale and 0x800 as a 16-bit fraction. A strength above 0 stays at least 1.
    static uint ByMorale(uint strength, Morale morale)
    {
        var scaled = (ulong)(strength << 6) * MoraleFactor(morale) >> 16;

        return strength << 6 == 0 ? 0 : Math.Max(1, (uint)scaled);
    }

    // Stats_ComputeShares (0x4266d7): each value in percent of their sum, less the smallest step, so that the whole is 99 and three quarters are 74. The
    // values are halved until their sum fits 16 bits.
    void Write(StatisticsCategory category, uint[] values, int rings)
    {
        var sum = values.Aggregate((total, value) => total + value);
        var halvings = 0;
        while (sum >> halvings >= 0xffff)
        {
            halvings++;
        }

        for (var player = 0; player < Territory.Players; player++)
        {
            var hundredfold = (uint)(ushort)(values[player] >> halvings) * 100;
            var share = hundredfold == 0 ? 0 : (hundredfold - 1) / Math.Max(1, sum >> halvings);
            for (var ring = 0; ring < rings; ring++)
            {
                Ring(player, (int)category, ring)[_sharePositions[ring]] = (byte)share;
            }
        }
    }

    Span<byte> Ring(int player, int category, int spacing) =>
        _shares.AsSpan(
            ((Territory.CheckPlayer(player) * Categories + category) * Spacings + spacing) * ShareEntries,
            ShareEntries
        );

    static byte[] OldestFirst(ReadOnlySpan<byte> ring, int newest) =>
        [.. ring[(newest + 1)..], .. ring[..(newest + 1)]];
}
