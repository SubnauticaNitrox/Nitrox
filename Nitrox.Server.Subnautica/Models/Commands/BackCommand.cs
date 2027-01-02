using System.ComponentModel;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.Administration;
using Nitrox.Server.Subnautica.Models.Commands.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Connected;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Commands;

[RequiresPermission(Perms.MODERATOR)]
[RequiresOrigin(CommandOrigin.PLAYER)]
internal sealed class BackCommand(PlayerService playerService, ITeleport teleporter) : ICommandHandler
{
    private readonly PlayerService playerService = playerService;
    private readonly ITeleport teleporter = teleporter;

    [Description("Teleports you back on your last location")]
    public async Task Execute(ICommandContext context)
    {
        if (!playerService.TryGet(context.OriginId, out CheckpointPositionProperty checkpointPositionProperty))
        {
            return;
        }
        if (!checkpointPositionProperty.Value.HasValue)
        {
            await context.ReplyAsync("No previous location...");
            return;
        }
        if (!playerService.TryGet(context.OriginId, out CheckpointSubRootIdProperty checkpointSubRootIdProperty))
        {
            return;
        }

        await teleporter.TeleportAsync(context.OriginId, checkpointPositionProperty.Value.Value, checkpointSubRootIdProperty.Value);
        await context.ReplyAsync($"Teleported back to {checkpointPositionProperty}");
    }
}
