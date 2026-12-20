using System.Collections;
using Nitrox.Model.Core;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using UWE;
using static NitroxClient.GameLogic.PlayerManager;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PlayerJoinedMultiplayerSessionProcessor(PlayerManager playerManager, Entities entities) : IClientPacketProcessor<PlayerJoinedMultiplayerSession>
{
    private readonly Entities entities = entities;
    private readonly PlayerManager playerManager = playerManager;

    public Task Process(ClientProcessorContext context, PlayerJoinedMultiplayerSession packet)
    {
        CoroutineHost.StartCoroutine(SpawnRemotePlayer(packet.PlayerContext, packet.PlayerEntity));
        return Task.CompletedTask;
    }

    private IEnumerator SpawnRemotePlayer(PlayerContext context, PlayerEntity entity)
    {
        SessionId sessionId = context.SessionId;
        PendingJoin pendingJoin = new();
        playerManager.PendingJoins[sessionId] = pendingJoin;
        try
        {
            yield return new WaitUntil(() => (Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted) ||
                                                pendingJoin.RemovalScheduled);

            if (pendingJoin.RemovalScheduled)
            {
                yield break;
            }

            playerManager.Create(context);
            yield return entities.SpawnEntityAsync(entity, true, true);

            if (pendingJoin.RemovalScheduled)
            {
                playerManager.RemovePlayer(sessionId);
                yield break;
            }

            Log.Info($"{context.PlayerName} joined the game");
            Log.InGame(Language.main.Get("Nitrox_PlayerJoined").Replace("{PLAYER}", context.PlayerName));
        }
        finally
        {
            playerManager.PendingJoins.Remove(sessionId);
        }
    }
}
