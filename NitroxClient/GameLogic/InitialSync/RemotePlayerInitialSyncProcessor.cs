using System.Collections.Generic;
using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.GameLogic.InitialSync.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel;

namespace NitroxClient.GameLogic.InitialSync;

/// <summary>
///     Prepares remote player's signal prefab.
///     Registers remote players from <see cref="InitialPlayerSync.OtherPlayers"/> in <see cref="PlayerManager"/>.
/// </summary>
/// <remarks>
///     This must run before global root entity spawning so remote player entities can be spawned and linked to their <see cref="RemotePlayer"/> instances.
/// </remarks>
public sealed class RemotePlayerInitialSyncProcessor : InitialSyncProcessor
{
    private readonly PlayerManager remotePlayerManager;

    public RemotePlayerInitialSyncProcessor(PlayerManager remotePlayerManager, PlayerModelManager playerModelManager)
    {
        this.remotePlayerManager = remotePlayerManager;

        AddStep(playerModelManager.PrepareSignalPrefab);
        AddStep(sync => CreateRemotePlayerContexts(sync.OtherPlayers));
    }

    public void CreateRemotePlayerContexts(List<PlayerContext> otherPlayers)
    {
        foreach (PlayerContext otherPlayer in otherPlayers)
        {
            remotePlayerManager.Create(otherPlayer);
        }
    }
}
