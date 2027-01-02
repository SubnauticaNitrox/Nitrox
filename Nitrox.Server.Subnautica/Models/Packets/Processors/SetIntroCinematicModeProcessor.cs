using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Connected;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class SetIntroCinematicModeProcessor(PlayerService playerService, EscapePodManager escapePodManager, ILogger<SetIntroCinematicModeProcessor> logger) : IAuthPacketProcessor<SetIntroCinematicMode>
{
    private readonly PlayerService playerService = playerService;
    private readonly EscapePodManager escapePodManager = escapePodManager;
    private readonly ILogger<SetIntroCinematicModeProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, SetIntroCinematicMode packet)
    {
        if (packet.SessionId != context.Sender)
        {
            logger.ZLogWarning($"Received packet where {nameof(SetIntroCinematicMode.SessionId)} #{packet.SessionId} was not equal to sending {nameof(SetIntroCinematicMode.SessionId)} #{context.Sender}");
            return;
        }

        // Resetting incoming packets just to be safe we don't relay any PartnerId. Server has only authority.
        packet.PartnerId = null;

        // Fetch all properties here in case player drops out...
        if (!playerService.TryGet(context.Sender, out IntroCinematicModeProperty senderIntroProperty))
        {
            return;
        }
        if (!playerService.TryGet(context.Sender, out NameProperty senderNameProperty))
        {
            return;
        }

        senderIntroProperty.Value = packet.Mode;
        await context.SendToOthersAsync(packet);
        logger.ZLogDebug($"IntroCinematicMode set to '{packet.Mode}' for '{senderNameProperty.Value}' #{context.Sender}");

        SessionId[] allWaitingPlayers = playerService.GetSessionsWhereProperty<IntroCinematicModeProperty>(property => property.Value == IntroCinematicMode.WAITING).ToArray();
        if (allWaitingPlayers.Length >= 2)
        {
            SessionId playerA = allWaitingPlayers[0];
            SessionId playerB = allWaitingPlayers[1];
            if (!playerService.TryGet(playerA, out NameProperty playerANameProperty))
            {
                return;
            }
            if (!playerService.TryGet(playerB, out NameProperty playerBNameProperty))
            {
                return;
            }
            if (!playerService.TryGet(playerA, out IntroCinematicModeProperty playerAIntroProperty))
            {
                return;
            }
            if (!playerService.TryGet(playerB, out IntroCinematicModeProperty playerBIntroProperty))
            {
                return;
            }

            logger.ZLogInformation($"Starting IntroCinematic for '{playerANameProperty.Value}' #{playerA} and '{playerBNameProperty.Value}' #{playerB}");
            playerAIntroProperty.Value = playerBIntroProperty.Value = IntroCinematicMode.START;
            await context.SendToAllAsync(new SetIntroCinematicMode(playerA, IntroCinematicMode.START, playerB));
            await context.SendToAllAsync(new SetIntroCinematicMode(playerB, IntroCinematicMode.START, playerA));
            await escapePodManager.SetupIntroSequenceAsync(playerA, playerB);
        }
    }
}
