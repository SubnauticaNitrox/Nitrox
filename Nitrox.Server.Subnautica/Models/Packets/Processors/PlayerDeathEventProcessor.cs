using Nitrox.Model.Core;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Connected;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class PlayerDeathEventProcessor(PlayerService playerService, IOptions<SubnauticaServerOptions> config) : IAuthPacketProcessor<PlayerDeathEvent>
{
    private readonly PlayerService playerService = playerService;
    private readonly IOptions<SubnauticaServerOptions> options = config;

    public async Task Process(AuthProcessorContext context, PlayerDeathEvent packet)
    {
        if (!playerService.TryGet(context.Sender, out IsPermaDeathProperty isPermaDeathProperty))
        {
            return;
        }
        if (!playerService.TryGet(context.Sender, out CheckpointPositionProperty checkpointPositionProperty))
        {
            return;
        }
        if (!playerService.TryGet(context.Sender, out SubRootIdProperty subRootIdProperty))
        {
            return;
        }
        if (!playerService.TryGet(context.Sender, out CheckpointSubRootIdProperty checkpointSubRootIdProperty))
        {
            return;
        }
        if (!playerService.TryGet(context.Sender, out PermissionsProperty permissionsProperty))
        {
            return;
        }

        if (options.Value.IsHardcore())
        {
            isPermaDeathProperty.Value = true;
            await context.ReplyAsync(new PlayerKicked("Permanent death from hardcore mode"));
        }
        checkpointPositionProperty.Value = packet.DeathPosition;
        checkpointSubRootIdProperty.Value = subRootIdProperty.Value;
        if (permissionsProperty.Value >= Perms.MODERATOR)
        {
            await context.ReplyAsync(new ChatMessage((SessionId)SessionId.SERVER_ID, "You can use /back to go to your death location"));
        }
        await context.SendToOthersAsync(packet);
    }
}
