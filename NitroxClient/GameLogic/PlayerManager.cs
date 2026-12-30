using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.GameLogic.FMOD;
using Nitrox.Model.Helper;
using Nitrox.Model.Subnautica.MultiplayerSession;
using NitroxClient.GameLogic.HUD;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel;
using NitroxClient.MonoBehaviours.Discord;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class PlayerManager(PlayerModelManager playerModelManager, PlayerVitalsManager playerVitalsManager, FMODWhitelist fmodWhitelist, TimeManager timeManager)
{
    private readonly PlayerModelManager playerModelManager = playerModelManager;
    private readonly PlayerVitalsManager playerVitalsManager = playerVitalsManager;
    private readonly FMODWhitelist fmodWhitelist = fmodWhitelist;
    private readonly TimeManager timeManager = timeManager;
    private readonly Dictionary<SessionId, RemotePlayer> sessionsById = [];
    private readonly HashSet<GameObject> cachedPlayerObjects = [];
    public readonly Dictionary<SessionId, PendingJoin> PendingJoins = [];

    public OnCreateDelegate OnCreate;
    public OnRemoveDelegate OnRemove;

    public Optional<RemotePlayer> Find(SessionId sessionId)
    {
        sessionsById.TryGetValue(sessionId, out RemotePlayer player);
        return Optional.OfNullable(player);
    }

    public bool TryFind(SessionId sessionId, out RemotePlayer remotePlayer) => sessionsById.TryGetValue(sessionId, out remotePlayer);

    public Optional<RemotePlayer> Find(NitroxId playerNitroxId)
    {
        RemotePlayer remotePlayer = sessionsById.Select(idToPlayer => idToPlayer.Value)
                                               .FirstOrDefault(player => player.PlayerContext.PlayerNitroxId == playerNitroxId);

        return Optional.OfNullable(remotePlayer);
    }

    public IEnumerable<RemotePlayer> GetAll()
    {
        return sessionsById.Values;
    }

    /// <summary>
    /// Returns a reusable set of all active player GameObjects. Callers must not mutate or store the returned set.
    /// </summary>
    public HashSet<GameObject> GetAllPlayerObjects()
    {
        cachedPlayerObjects.Clear();
        foreach (RemotePlayer player in sessionsById.Values)
        {
            if (player.Body)
            {
                cachedPlayerObjects.Add(player.Body);
            }
        }
        if (Player.mainObject)
        {
            cachedPlayerObjects.Add(Player.mainObject);
        }
        return cachedPlayerObjects;
    }

    public RemotePlayer Create(PlayerContext playerContext)
    {
        Validate.NotNull(playerContext);

        // Can happen that player is already known if both join queue & initial sync happen.
        if (sessionsById.TryGetValue(playerContext.SessionId, out RemotePlayer alreadyAddedPlayer))
        {
            return alreadyAddedPlayer;
        }

        RemotePlayer remotePlayer = new(playerContext, playerModelManager, playerVitalsManager, fmodWhitelist, timeManager);

        sessionsById.Add(remotePlayer.SessionId, remotePlayer);
        OnCreate(remotePlayer.SessionId, remotePlayer);

        DiscordClient.UpdatePartySize(GetTotalPlayerCount());

        return remotePlayer;
    }

    public void RemovePlayer(SessionId sessionId)
    {
        playerVitalsManager.RemoveForPlayer(sessionId);
        if (TryFind(sessionId, out RemotePlayer remotePlayer))
        {
            remotePlayer.PlayerDisconnectEvent.Trigger(remotePlayer);
            remotePlayer.Destroy();
            sessionsById.Remove(sessionId);
            OnRemove(sessionId, remotePlayer);

            DiscordClient.UpdatePartySize(GetTotalPlayerCount());
            Log.Info($"{remotePlayer.PlayerName} disconnected");
            Log.InGame(Language.main.Get("Nitrox_PlayerDisconnected").Replace("{PLAYER}", remotePlayer.PlayerName));
        }
    }

    public void SchedulePlayerRemoval(SessionId sessionId)
    {
        if (PendingJoins.TryGetValue(sessionId, out PendingJoin pendingJoin))
        {
            pendingJoin.RemovalScheduled = true;
            return;
        }

        RemovePlayer(sessionId);
    }

    /// <returns>Remote players + You => X + 1</returns>
    public int GetTotalPlayerCount() => sessionsById.Count + 1;

    public delegate void OnCreateDelegate(SessionId sessionId, RemotePlayer remotePlayer);
    public delegate void OnRemoveDelegate(SessionId sessionId, RemotePlayer remotePlayer);
    public class PendingJoin
    {
        public bool RemovalScheduled;
    }
}
