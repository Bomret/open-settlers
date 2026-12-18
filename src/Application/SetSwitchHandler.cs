using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Simulation;

/// <summary>
/// Sets a storage's switch (<see cref="CommandKind.SetSwitch"/>), as the six buttons of the storage's panel do (<c>0x447956</c> to <c>0x447bf5</c>,
/// <c>docs/rules/storehouse.md</c>, "The switches"): the storage's item and its flag take the bits of the setting, accept (no bit; the flag's
/// byte takes its mark), refuse, or empty out. A switch that refuses or empties settlers out also turns the settlers on their way to the storage's flag
/// back to the choice of a storage (<c>0x4310bd</c>), and a switch that refuses or empties goods out takes the storage's flag away from the goods on their way to it
/// (<c>0x4311e6</c>). It applies to every player by one rule (INV-0020): the building must be the commanding player's.
/// </summary>
public sealed class SetSwitchHandler(
    SettlerMovement movement,
    SettlerTable settlers,
    BuildingTable buildings,
    StorageTable storages,
    FlagTable flags,
    RuleTables tables,
    GameHistory history,
    Causes causes,
    Removal removal
) : ICommandHandler
{
    /// <inheritdoc/>
    public int Kind => CommandKind.SetSwitch;

    /// <inheritdoc/>
    public bool Handle(Command command)
    {
        if (
            command.Switch is not { } which
            || command.Mode is not { } mode
            || movement.BuildingAt(movement.Map.Index(command.X, command.Y)) is not { } building
            || building.Player != command.Player
            || !tables.IsStorage(building.Type)
            || storages.OfBuilding(buildings.SlotOf(building)) is not { } item
        )
        {
            return false;
        }

        var flag = flags[item.FlagSlot];
        if (which == StorageSwitch.Goods)
        {
            item.GoodsSwitch = mode;
            flag.AcceptsGoods = mode == SwitchMode.Accept;
            if (mode != SwitchMode.Accept)
            {
                // 0x4311e6: the goods on their way to the flag lose it and pick a storage again.
                removal.ReleaseCarrierGoods(
                    item.FlagSlot,
                    causes.Command(history.BuildingId(buildings.SlotOf(building)))
                );
            }
        }
        else
        {
            item.SettlersSwitch = mode;
            flag.AcceptsSettlers = mode == SwitchMode.Accept;
            if (mode != SwitchMode.Accept)
            {
                TurnWalkersAway(item.FlagSlot);
            }
        }

        var slot = buildings.SlotOf(building);
        history.RecordBuilding(
            slot,
            EventType.SwitchSet,
            causes.Command(history.BuildingId(slot)),
            $"{(which == StorageSwitch.Goods ? "goods" : "settlers")}={Name(mode)}"
        );

        return true;
    }

    // 0x4310bd: a settler whose target is the flag and who walks, waits in a storage's door, or steps out (state 2, 1, or 15, or 5 and 7 on the way to
    // state 2) with a mode below 0 takes the mode 0xfe and no target: it picks a storage again at its next flag, which the refusing storage no longer is.
    void TurnWalkersAway(int flag)
    {
        foreach (var settler in Enumerable.Range(0, settlers.Count).Select(slot => settlers[slot]))
        {
            if (settler.Activity.GoingTo is ToStorage { Target: { } target } && target == flag)
            {
                settler.Activity = settler.Activity.Redirected(new ToStorage());
            }
        }
    }

    static string Name(SwitchMode mode) =>
        mode switch
        {
            SwitchMode.Accept => "accept",
            SwitchMode.Refuse => "refuse",
            _ => "empty-out",
        };
}
