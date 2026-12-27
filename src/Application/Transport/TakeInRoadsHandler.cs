namespace OpenSettlers.Application.Transport;

/// <summary>Leads the roads that pass around a flag through it (<see cref="CommandKind.TakeInRoads"/>).</summary>
/// <param name="map">The map.</param>
/// <param name="flags">The flag table.</param>
/// <param name="history">The history.</param>
/// <param name="causes">The causes.</param>
/// <param name="removal">The rules of the roads that change.</param>
public sealed class TakeInRoadsHandler(Map map, FlagTable flags, GameHistory history, Causes causes, Removal removal)
    : ICommandHandler
{
    /// <inheritdoc/>
    public int Kind => CommandKind.TakeInRoads;

    /// <inheritdoc/>
    public bool Handle(Command command)
    {
        var index = map.Index(command.X, command.Y);
        ref var node = ref map.At(index);
        if (!node.FlagMark || node.Owner != Owner.Player(command.Player))
        {
            return false;
        }

        var slot = flags.SlotAt(command.X, command.Y);
        return removal.TakeInPassingRoads(index, slot, causes.Command(history.FlagId(slot)));
    }
}
