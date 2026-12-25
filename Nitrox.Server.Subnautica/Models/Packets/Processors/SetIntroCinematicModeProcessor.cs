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

        packet.PartnerId = null; // Resetting incoming packets just to be safe we don't relay any PartnerId. Server has only authority.
        playerService.Get<IntroCinematicModeProperty>(context.Sender).Value = packet.Mode;
        await context.SendToOthersAsync(packet);
        logger.ZLogDebug($"IntroCinematicMode set to {packet.Mode} for {playerService.Get<NameProperty>(context.Sender).Value}");

        SessionId[] allWaitingPlayers = playerService.GetSessionsWhereProperty<IntroCinematicModeProperty>(property => property.Value == IntroCinematicMode.WAITING).ToArray();
        if (allWaitingPlayers.Length >= 2)
        {
            SessionId playerA = allWaitingPlayers[0];
            SessionId playerB = allWaitingPlayers[1];

            logger.ZLogInformation($"Starting IntroCinematic for {playerService.Get<NameProperty>(allWaitingPlayers[0]).Value} #{playerA} and {playerService.Get<NameProperty>(allWaitingPlayers[1]).Value} #{playerB}");

            playerService.Get<IntroCinematicModeProperty>(allWaitingPlayers[0]).Value = playerService.Get<IntroCinematicModeProperty>(allWaitingPlayers[1]).Value = IntroCinematicMode.START;

            await context.SendToAllAsync(new SetIntroCinematicMode(playerA, IntroCinematicMode.START, playerB));
            await context.SendToAllAsync(new SetIntroCinematicMode(playerB, IntroCinematicMode.START, playerA));

            await escapePodManager.SetupIntroSequenceAsync(playerA, playerB);
        }
    }
}
