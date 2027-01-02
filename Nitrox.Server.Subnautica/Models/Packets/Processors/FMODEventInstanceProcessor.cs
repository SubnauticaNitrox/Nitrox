using Nitrox.Model.Core;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.GameLogic.FMOD;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class FMODEventInstanceProcessor(PlayerService playerService, FmodService fmodService, ILogger<FMODEventInstanceProcessor> logger) : IAuthPacketProcessor<FMODEventInstancePacket>
{
    private readonly FmodService fmodService = fmodService;
    private readonly ILogger<FMODEventInstanceProcessor> logger = logger;
    private readonly PlayerService playerService = playerService;

    public async Task Process(AuthProcessorContext context, FMODEventInstancePacket packet)
    {
        if (!fmodService.TryGetSoundData(packet.AssetPath, out SoundData soundData))
        {
            logger.ZLogError($"Whitelist has no item for {packet.AssetPath}.");
            return;
        }

        SubRootIdProperty? senderSubRoot = null;
        if (!soundData.IsGlobal && !playerService.TryGet(context.Sender, out senderSubRoot))
        {
            return;
        }

        foreach (SessionId player in playerService.GetSessionIds())
        {
            if (player == context.Sender || !playerService.TryGet(player, out PositionProperty? position))
            {
                continue;
            }
            float distance = NitroxVector3.Distance(position.Value, packet.Position);
            if (distance >= soundData.Radius)
            {
                continue;
            }
            if (soundData.IsGlobal || (playerService.TryGet(player, out SubRootIdProperty? targetSubRoot) && targetSubRoot.Value == senderSubRoot!.Value))
            {
                packet.Volume = SoundHelper.CalculateVolume(distance, soundData.Radius, packet.Volume);
                await context.SendAsync(packet, player);
            }
        }
    }
}
