namespace OpenSettlers.Simulation;

/// <summary>
/// Sets a setting (<see cref="CommandKind.SetSetting"/>): the distribution setting <see cref="Command.Setting"/> names takes the slider step
/// <see cref="Command.Value"/> (<c>docs/rules/distribution.md</c>), or the military setting <see cref="Command.Military"/> names takes the
/// value (<c>docs/rules/military-settings.md</c>). A command that names no setting, names both kinds, or holds a value outside the
/// setting's range changes nothing. The change is recorded in the history of the castle where one stands.
/// </summary>
public sealed class SetSettingHandler(
    DistributionSettings settings,
    PlayerBlocks players,
    CastleStock castle,
    GameHistory history,
    Causes causes
) : ICommandHandler
{
    /// <inheritdoc/>
    public int Kind => CommandKind.SetSetting;

    /// <inheritdoc/>
    public bool Handle(Command command)
    {
        if (command.Value is not { } value || (command.Setting is null) == (command.Military is null))
        {
            return false;
        }

        string change;
        if (command.Setting is { } setting)
        {
            if (!settings.TrySet(setting, value))
            {
                return false;
            }

            change = $"{setting.Name}={settings.Word(setting)}";
        }
        else
        {
            var military = command.Military!.Value;
            if (!players.Military[command.Player].TrySet(military, value))
            {
                return false;
            }

            change = $"{military.Name}={value}";
        }

        if (castle.Castle is not null)
        {
            // The castle is the first building; the setting is the player's, so the castle's history names it.
            history.RecordBuilding(0, EventType.SettingSet, causes.Command(history.BuildingId(0)), change);
        }

        return true;
    }
}
