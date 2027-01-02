using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Core;

namespace Nitrox.Server.Subnautica.Models.PlayerProperties.Connected;

/// <summary>
///     Fake property that just aggregates other properties into an easier to use object for serializing / synchronizing to
///     other players.
/// </summary>
internal sealed class ContextProperty(
    NameProperty nameProperty,
    SessionIdProperty sessionIdProperty,
    IsNewPlayerProperty isNewPlayerProperty,
    SettingsProperty settingsProperty,
    GameObjectIdProperty gameObjectIdProperty,
    IsMutedProperty isMutedProperty,
    GameModeProperty gameModeProperty,
    DrivingVehicleProperty drivingVehicleProperty,
    IntroCinematicModeProperty introCinematicModeProperty,
    AnimationProperty animationProperty) : IConnectedPlayerProperty<PlayerContext, ContextProperty>
{
    public ContextProperty() : this(new NameProperty(), new SessionIdProperty(), new IsNewPlayerProperty(), new SettingsProperty(), new GameObjectIdProperty(), new IsMutedProperty(), new GameModeProperty(new OptionsWrapper<SubnauticaServerOptions>(new())), new DrivingVehicleProperty(), new IntroCinematicModeProperty(), new AnimationProperty())
    {
    }

    public PlayerContext Value
    {
        get => new(nameProperty.Value, sessionIdProperty.Value, gameObjectIdProperty.Value, isNewPlayerProperty.Value, settingsProperty.Value, isMutedProperty.Value, gameModeProperty.Value, drivingVehicleProperty.Value, introCinematicModeProperty.Value,
                   animationProperty.Value);
        [Obsolete("This setter does nothing. Use the setters of the individual properties to change this context.")]
        set
        {
            // Does nothing, should not be used. Can't throw here because "ResetAsync" calls this setter.
        }
    }
}
