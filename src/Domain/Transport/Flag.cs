using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenSettlers.Domain.Transport;

/// <summary>
/// A flag of the player's: the node it stands on and the item of the original's flag table that goes with it, a side for
/// each of the six directions. The flag's position in the <see cref="FlagTable"/> is its slot in the original's flag table
/// (<c>Table70</c>, <c>docs/rules/flags.md</c>); the same number is the link the node holds in the map's resource byte. A
/// slot whose flag was taken down (<c>docs/rules/removal.md</c>) is free until a new flag takes it, and keeps its item.
/// </summary>
/// <remarks>A flag on the node at (<paramref name="x"/>, <paramref name="y"/>) with an empty item.</remarks>
/// <param name="x">The node's column.</param>
/// <param name="y">The node's row.</param>
/// <param name="player">The player the flag belongs to (0 to 3), as <c>Flag_Place</c> (<c>0x4422c5</c>) stores it in byte 3 of the item.</param>
public sealed class Flag(int x, int y, int player = 0)
{
    readonly FlagSide[] _sides = [.. Enumerable.Range(0, Direction.Count).Select(_ => new FlagSide())];
    readonly Request[] _requests = new Request[2];
    readonly WaitingGood[] _places = [.. Enumerable.Range(0, PlaceCount).Select(_ => new WaitingGood())];

    /// <summary>
    /// A flag in the state <paramref name="state"/> holds. Throws <see cref="ArgumentException"/> where the state holds another number of sides, requests,
    /// or places than a flag has.
    /// </summary>
    public Flag(FlagState state)
        : this(state.X, state.Y, state.Player)
    {
        if (
            state.Sides.Length != _sides.Length
            || state.Requests.Length != _requests.Length
            || state.Places.Length != _places.Length
        )
        {
            throw new ArgumentException(
                $"A flag has {_sides.Length} sides, {_requests.Length} requests, and {_places.Length} places, and the state holds {state.Sides.Length}, {state.Requests.Length}, and {state.Places.Length}.",
                nameof(state)
            );
        }

        // The mark of a storage sets the two others, which a storage's switches can have cleared since.
        IsStorage = state.IsStorage;
        AcceptsGoods = state.AcceptsGoods;
        AcceptsSettlers = state.AcceptsSettlers;
        CarrierRequestFailed = state.CarrierRequestFailed;
        NeedsGoodsTurn = state.NeedsGoodsTurn;
        _sides = [.. state.Sides.Select(side => new FlagSide(side))];
        state.Requests.CopyTo(_requests);
        _places = [.. state.Places.Select(place => new WaitingGood(place))];
    }

    /// <summary>The number of places for goods on a flag.</summary>
    public const int PlaceCount = 8;

    /// <summary>The node's column; -1 in a free slot.</summary>
    public int X { get; private set; } = x;

    /// <summary>The node's row; -1 in a free slot.</summary>
    public int Y { get; private set; } = y;

    /// <summary>The player the flag belongs to, written at its placement and changed only by a capture of the building the flag serves.</summary>
    public int Player { get; set; } = player;

    /// <summary>
    /// Whether the flag is a storage's: its keeper marked it with the class bytes <c>+0x42</c> and <c>+0x44</c> (bit 6 of <c>+0x42</c>, which the
    /// requests of the settlers (<c>0x42be63</c>, <c>0x42b455</c>) and the computer player read; <c>docs/rules/storehouse.md</c>, "The keeper"). Setting it writes both marks as the keeper's start and the castle's
    /// placement do (<c>0xc0</c> and <c>0x80</c>): the flag accepts goods and settlers. Clearing it clears them (the take-down, <c>0x4617fd</c>).
    /// Setting it where it is set already changes nothing, so a storage's refusing switch stays.
    /// </summary>
    public bool IsStorage
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            AcceptsGoods = value;
            AcceptsSettlers = value;
        }
    }

    /// <summary>
    /// Whether the storage's flag takes goods (bit 7 of the flag's byte <c>+0x44</c>): the search of a good with no destination
    /// (<c>0x45d3ea</c>) answers the flag of a storage that has it. The storage's goods switch clears it (<c>docs/rules/storehouse.md</c>, "The switches").
    /// </summary>
    public bool AcceptsGoods { get; set; }

    /// <summary>
    /// Whether the storage's flag takes settlers (bit 7 of the flag's byte <c>+0x42</c>): the walk home picks the flag of a storage that has it
    /// (<c>0x45d09b</c>). The storage's settlers switch clears it. The requests of the settlers do not read it: they find a storage by
    /// <see cref="IsStorage"/>.
    /// </summary>
    public bool AcceptsSettlers { get; set; }

    /// <summary>Whether the slot holds no flag.</summary>
    public bool IsFree => X < 0;

    /// <summary>
    /// Whether a request of this flag for a carrier or boatman found none. The retry scan clears it, and while it is
    /// set the flag asks for no further carrier or boatman.
    /// </summary>
    public bool CarrierRequestFailed { get; internal set; }

    /// <summary>Whether goods on the flag still need their turn: a put sets it, a turn clears it, a turn that could not finish sets it again.</summary>
    public bool NeedsGoodsTurn { get; internal set; }

    /// <summary>
    /// The request of the flag in a request word (bytes <c>0x42</c> to <c>0x45</c> of the flag item, <c>docs/rules/construction-materials.md</c>):
    /// none until a building site's placement sets them.
    /// </summary>
    public Request RequestOf(RequestWord word) => _requests[(int)word];

    /// <summary>The flag asks for a class of goods in a request word, at rank 0.</summary>
    public void AskFor(RequestWord word, GoodClass asks) =>
        _requests[(int)word] = new Request { Asks = asks, Rank = 0 };

    /// <summary>The flag asks for nothing more in a request word; the rank stays.</summary>
    public void ClearAsk(RequestWord word) => _requests[(int)word] = _requests[(int)word] with { Asks = null };

    /// <summary>Gives the request of a request word a rank; the class it asks for stays.</summary>
    public void RankRequest(RequestWord word, byte rank) =>
        _requests[(int)word] = _requests[(int)word] with { Rank = rank };

    /// <summary>
    /// A good is on its way to the flag's request: the rank of the request word shifts right by one where bit 0 is set, else it
    /// becomes 0.
    /// </summary>
    public void ServeRequest(RequestWord word)
    {
        var rank = _requests[(int)word].Rank;
        RankRequest(word, (rank & 1) != 0 ? (byte)(rank >> 1) : (byte)0);
    }

    /// <summary>Records whether the flag's request for a carrier found none.</summary>
    public void RecordCarrierRequest(bool failed) => CarrierRequestFailed = failed;

    /// <summary>The retry scan passes the flag: the mark of a failed carrier request is cleared.</summary>
    public void ClearCarrierRetry() => CarrierRequestFailed = false;

    /// <summary>The goods on the flag are due their turn.</summary>
    public void MarkGoodsTurnDue() => NeedsGoodsTurn = true;

    /// <summary>The turn of the goods on the flag has begun: none is due until a put or an unfinished turn sets it again.</summary>
    public void ClearGoodsTurn() => NeedsGoodsTurn = false;

    /// <summary>The whole state of the flag's item as values, which its later turns leave alone.</summary>
    public FlagState State() =>
        new()
        {
            X = X,
            Y = Y,
            Player = Player,
            IsStorage = IsStorage,
            AcceptsGoods = AcceptsGoods,
            AcceptsSettlers = AcceptsSettlers,
            CarrierRequestFailed = CarrierRequestFailed,
            NeedsGoodsTurn = NeedsGoodsTurn,
            Sides = [.. _sides.Select(side => side.State())],
            Requests = [.. _requests],
            Places = [.. _places.Select(place => place.State())],
        };

    /// <summary>The eight places of the flag, for the goods that lie on it.</summary>
    public IReadOnlyList<WaitingGood> Places => _places;

    /// <summary>The side the road in <paramref name="direction"/> leaves the flag by.</summary>
    public FlagSide Side(Direction direction) => _sides[direction];

    /// <summary>The first place that holds no good, or -1 where every place holds one.</summary>
    public int FirstEmptyPlace()
    {
        for (var place = 0; place < _places.Length; place++)
        {
            if (_places[place].IsEmpty)
            {
                return place;
            }
        }

        return -1;
    }

    /// <summary>Takes the flag down: the slot has no node and keeps its item.</summary>
    internal void Release()
    {
        X = -1;
        Y = -1;
    }
}
