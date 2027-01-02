using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Connected;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Broadcasts and stores the animation state of a player
/// </summary>
internal sealed class AnimationChangeEventProcessor(IPlayerPropProvider playerPropProvider) : IAuthPacketProcessor<AnimationChangeEvent>
{
    private readonly IPlayerPropProvider playerPropProvider = playerPropProvider;

    public async Task Process(AuthProcessorContext context, AnimationChangeEvent packet)
    {
        if (!playerPropProvider.TryGet(context.Sender, out AnimationProperty? animationProperty))
        {
            return;
        }

        animationProperty.Value = packet.Animation;
        await context.SendToOthersAsync(packet);
    }
}
