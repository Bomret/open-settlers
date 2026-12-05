using System;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// The territory update (<c>Territory_Update</c>, <c>0x45e375</c>, <c>docs/rules/territory.md</c>) and the count of nodes each player owns
/// (<c>+0x112</c> of the player block). Each node's owner lives in the map (<see cref="Node.Owner"/>); the update gives the nodes around a
/// changed node to the player whose castles and occupied military buildings weigh most there.
/// </summary>
/// <remarks>The territory of the game's map, from the buildings of its table, by the weights the rule tables give each type.</remarks>
/// <param name="map">The map whose nodes carry the owners.</param>
/// <param name="buildings">The building table the claims come from.</param>
/// <param name="tables">The rule tables, which give each building type its claim.</param>
public sealed class Territory(Map map, BuildingTable buildings, RuleTables tables)
{
    /// <summary>The players of a game.</summary>
    public const int Players = 4;

    // The nodes the update owns anew: a square of 17 by 17 around the changed node, and a window of 33 by 33 around it in which it
    // looks for claims (a claim reaches 8 nodes, so a building 16 columns away still reaches the square's edge).
    const int Reach = TerritoryClaim.MostRadius;
    const int Side = 2 * Reach + 1;
    const int Window = 2 * Side - 1;

    readonly int[] _owned = new int[Players];

    /// <summary>
    /// What the update does with a node that loses its owner, called with the node's column and row after the node holds no owner and its
    /// old owner's count has fallen (<c>0x45ed5f</c>, <c>docs/rules/territory.md</c>): the removal takes down what the old owner had on
    /// it. Null where nothing stands to be taken down (a test of the update alone).
    /// </summary>
    public Action<int, int>? TakeDownLost { get; set; }

    /// <summary>The number of nodes the player owns, as the update counted them (0 to 3).</summary>
    public int OwnedNodes(int player) => _owned[player];

    /// <summary>
    /// Gives a node that nobody owns to the player and counts it for the player, as the mission start does with the nodes round a second
    /// party's first building (<c>0x41eeeb</c>, <c>docs/rules/military-buildings.md</c>). Returns false and changes nothing where the node
    /// has an owner.
    /// </summary>
    public bool Give(int x, int y, int player)
    {
        ref var node = ref map.At(x, y);
        if (!node.Owner.IsNobody)
        {
            return false;
        }

        node.Owner = Owner.Player(player);
        _owned[player]++;

        return true;
    }

    /// <summary>Takes back a node <see cref="Give"/> gave, where a placement that seeded it was refused.</summary>
    public void TakeBack(int x, int y)
    {
        ref var node = ref map.At(x, y);
        _owned[node.Owner.PlayerNumber]--;
        node.Owner = Owner.Nobody;
    }

    /// <summary>
    /// Whether a building claims territory: a castle from its placement, and a military building once a knight occupies it. A site, a
    /// building that burns, and a military building no knight occupies claim nothing.
    /// </summary>
    public bool Claims(Building building) =>
        !building.IsFree
        && !building.IsDemolishing
        && tables.Catalog.EntryOf(building.Type) is { Claim: not null } entry
        && (entry.KnightRoom == 0 || (!building.Constructing && building.Occupied));

    /// <summary>
    /// Runs the update for a changed node: the claims of every building within reach weigh on the nodes of the square of 17 by 17 around
    /// it, and each of those nodes goes to the player whose weight there is highest, to the lowest-numbered player where two weigh the
    /// same, and to nobody where none weighs. A node that changes hands moves one from the count of its old owner to its new owner's.
    /// A node that loses its owner is first left with none, and <see cref="TakeDownLost"/> takes down what its old owner had on it
    /// (<c>0x45ed5f</c>) before the node takes its new owner, if any.
    /// </summary>
    public void Update(int x, int y)
    {
        var weights = new int[Players, Side, Side];
        foreach (var building in buildings)
        {
            if (!Claims(building))
            {
                continue;
            }

            Claim(weights, building, x, y);
        }

        for (var row = 0; row < Side; row++)
        {
            for (var column = 0; column < Side; column++)
            {
                Assign(weights, row, column, x - Reach + column, y - Reach + row);
            }
        }
    }

    // The building weighs on the square once for each place of the window it stands at: a map of 32 columns holds the window's first
    // and last column in one, as the original's scan of the window sees it.
    void Claim(int[,,] weights, Building building, int x, int y)
    {
        var claim = tables.Catalog.EntryOf(building.Type)!.Claim!;
        var player = building.Player;
        for (var dy = -Window / 2; dy <= Window / 2; dy++)
        {
            if (((y + dy - building.Y) & (map.Size.Height - 1)) != 0)
            {
                continue;
            }

            for (var dx = -Window / 2; dx <= Window / 2; dx++)
            {
                if (((x + dx - building.X) & (map.Size.Width - 1)) == 0)
                {
                    Weigh(weights, claim, player, dx, dy);
                }
            }
        }
    }

    // The claim's weights over the square, the building at (dx, dy) from the changed node.
    static void Weigh(int[,,] weights, TerritoryClaim claim, int player, int dx, int dy)
    {
        for (var row = 0; row < Side; row++)
        {
            for (var column = 0; column < Side; column++)
            {
                var distance = TerritoryClaim.Distance(column - Reach - dx, row - Reach - dy);
                if (distance > claim.Radius)
                {
                    continue;
                }

                var weight = claim.Weights[distance];
                ref var sum = ref weights[player, row, column];
                if (weight == TerritoryClaim.Full)
                {
                    sum = TerritoryClaim.Cap + 1;
                }
                else if (sum <= TerritoryClaim.Cap)
                {
                    sum = Math.Min(sum + weight, TerritoryClaim.Cap);
                }
            }
        }
    }

    void Assign(int[,,] weights, int row, int column, int x, int y)
    {
        var best = 0;
        var owner = Owner.Nobody;
        for (var player = 0; player < Players; player++)
        {
            if (weights[player, row, column] > best)
            {
                best = weights[player, row, column];
                owner = Owner.Player(player);
            }
        }

        ref var node = ref map.At(x, y);
        if (node.Owner == owner)
        {
            return;
        }

        if (!node.Owner.IsNobody)
        {
            _owned[node.Owner.PlayerNumber]--;
            node.Owner = Owner.Nobody;
            TakeDownLost?.Invoke(x, y);
        }

        if (!owner.IsNobody)
        {
            _owned[owner.PlayerNumber]++;
        }

        node.Owner = owner;
    }
}
