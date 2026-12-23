namespace OpenSettlers.Application.Commands;

/// <summary>
/// Sets a setting (<see cref="CommandKind.SetSetting"/>): the distribution setting <see cref="Command.Setting"/> names takes the slider step
/// <see cref="Command.Value"/> (<c>docs/rules/distribution.md</c>), or the military setting <see cref="Command.Military"/> names takes the
/// value (<c>docs/rules/military-settings.md</c>), for the command's player alone. A command that names no setting, names both kinds, or
/// holds a value outside the setting's range changes nothing. The change is recorded in the history of the player's castle where one stands, and
/// in none once it fell.
/// </summary>
public sealed class SetSettingHandler(PlayerBlocks players, StorageTable storages, GameHistory history, Causes causes)
    : ICommandHandler
{
    /// <inheritdoc/>
    public int Kind => CommandKind.SetSetting;

    /// <inheritdoc/>
    public bool Handle(Command command)
    {
        // A distribution setting takes a step or a word, a military setting a value.
        if (
            (command.Setting is null) == (command.Military is null)
            || (command.Value is null) == (command.Word is null)
        )
        {
            return false;
        }

        var value = command.Value ?? 0;
        string change;
        if (command.Setting is { } setting)
        {
            var settings = players.Distribution[command.Player];
            if (!(command.Word is { } word ? settings.TrySetWord(setting, word) : settings.TrySet(setting, value)))
            {
                return false;
            }

            change = $"{setting.Name}={settings.Word(setting)}";
        }
        else
        {
            var military = command.Military!.Value;
            if (command.Word is not null || !players.Military[command.Player].TrySet(military, value))
            {
                return false;
            }

            change = $"{military.Name}={value}";
        }

        if (players.HasCastle(command.Player) && players.FreedCastleItem[command.Player] is null)
        {
            // The setting is the player's, so the history of the player's castle names it. Once the castle fell the player's castle word names a
            // storehouse's item, and the setting is no event of the storehouse.
            var castle = storages.Of(command.Player);
            history.RecordBuilding(
                castle.BuildingSlot,
                EventType.SettingSet,
                causes.Command(history.BuildingId(castle.BuildingSlot)),
                change
            );
        }

        return true;
    }
}
