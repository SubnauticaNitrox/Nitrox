using System.ComponentModel;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.Commands.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Commands;

[RequiresPermission(Perms.ADMIN)]
[Description("Changes a player's gamemode")]
internal sealed class GameModeCommand(PlayerService playerService) : ICommandHandler<SubnauticaGameMode>, ICommandHandler<SubnauticaGameMode, SessionId>
{
    private readonly PlayerService playerService = playerService;

    [RequiresOrigin(CommandOrigin.PLAYER)]
    public async Task Execute(ICommandContext context, SubnauticaGameMode gameMode) => await SetGameModeForSessionIdAsync(context.OriginId, gameMode, context);

    public async Task Execute(ICommandContext context, SubnauticaGameMode gameMode, SessionId target) => await SetGameModeForSessionIdAsync(target, gameMode, context);

    private async Task SetGameModeForSessionIdAsync(SessionId sessionId, SubnauticaGameMode gameMode, ICommandContext context)
    {
        playerService.Get<GameModeProperty>(sessionId).Value = gameMode;
        await context.SendToAllAsync(GameModeChanged.ForPlayer(sessionId, gameMode));
        await context.SendAsync(sessionId, $"GameMode changed to {gameMode}");
        string targetPlayerName = playerService.Get<NameProperty>(sessionId).Value;
        if (sessionId != context.OriginId)
        {
            await context.ReplyAsync($"GameMode of {targetPlayerName} #{sessionId} changed to {gameMode}");
        }
    }
}
