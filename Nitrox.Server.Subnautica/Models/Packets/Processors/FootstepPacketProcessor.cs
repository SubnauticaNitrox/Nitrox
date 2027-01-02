using Nitrox.Model.Core;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.GameLogic.FMOD;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class FootstepPacketProcessor(PlayerService playerService, FmodService fmodService) : IAuthPacketProcessor<FootstepPacket>
{
    private readonly FmodService fmodService = fmodService;
    private readonly PlayerService playerService = playerService;
    private float footstepAudioRange; // To modify this value, modify the last value of the event:/player/footstep_precursor_base sound in the SoundWhitelist_Subnautica.csv file

    public async Task Process(AuthProcessorContext context, FootstepPacket footstepPacket)
    {
        if (footstepAudioRange == 0f && fmodService.TryGetSoundData("event:/player/footstep_precursor_base", out SoundData soundData))
        {
            footstepAudioRange = soundData.Radius;
        }

        if (!playerService.TryGet(context.Sender, out PositionProperty? senderPosition) ||
            !playerService.TryGet(context.Sender, out SubRootIdProperty? senderSubRoot))
        {
            return;
        }

        foreach (SessionId player in playerService.GetSessionIds())
        {
            if (player == context.Sender)
            {
                continue;
            }
            if (!playerService.TryGet(player, out PositionProperty? targetPosition))
            {
                continue;
            }
            if (NitroxVector3.Distance(targetPosition.Value, senderPosition.Value) >= footstepAudioRange)
            {
                continue;
            }
            if (playerService.TryGet(player, out SubRootIdProperty? targetSubRoot) && targetSubRoot.Value == senderSubRoot.Value)
            {
                await context.SendAsync(footstepPacket, player);
            }
        }
    }
}
