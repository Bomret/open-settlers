namespace OpenSettlers.Simulation;

/// <summary>
/// Sets a distribution setting (<see cref="CommandKind.SetSetting"/>): the setting <see cref="Command.Setting"/> names takes the slider step
/// <see cref="Command.Value"/> (<c>docs/rules/distribution.md</c>). The change is recorded in the history of the castle where one stands.
/// </summary>
public sealed class SetSettingHandler(
    DistributionSettings settings,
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
        if (command.Setting is not { } setting || command.Value is not { } step || !settings.TrySet(setting, step))
        {
            return false;
        }

        if (castle.Castle is not null)
        {
            // The castle is the first building; the setting is the player's, so the castle's history names it.
            history.RecordBuilding(
                0,
                EventType.SettingSet,
                causes.Command(history.BuildingId(0)),
                $"{setting.Name}={settings.Word(setting)}"
            );
        }

        return true;
    }
}
