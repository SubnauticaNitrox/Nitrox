using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Nitrox.Model.Constants;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.MultiplayerSession;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Server.Subnautica.Models.Administration;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.AppEvents.Core;
using Nitrox.Server.Subnautica.Models.Communication;
using Nitrox.Server.Subnautica.Models.PlayerProperties;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Connected;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Core;

namespace Nitrox.Server.Subnautica.Services;

// TODO: This manager should only handle player data. Move connection related state to other managers.
// TODO: Add version number to PlayerData.json
internal sealed partial class PlayerService(
    JsonSerializerOptions jsonOptions,
    SessionManager sessionManager,
    IBan ban,
    IServiceProvider services,
    IOptions<ServerStartOptions> startOptions,
    IOptions<SubnauticaServerOptions> options,
    ILogger<PlayerService> logger)
    : IHostedService, ISessionCleaner, ISaveState, IPlayerPropProvider
{
    public const string PLAYER_PREFERENCES_GROUP_NAME = "PlayerPreferences";
    private readonly IBan ban = ban;
    private readonly JsonSerializerOptions jsonOptions = jsonOptions;
    private readonly TaskCompletionSource loaded = new();
    private readonly ILogger<PlayerService> logger = logger;
    private readonly IOptions<SubnauticaServerOptions> options = options;
    private readonly ThreadSafeDictionary<PeerId, Dictionary<Type, IPlayerProperty>> playerProperties = [];
    private readonly Lock stateLock = new();
    private volatile SessionStates sessionStates = SessionStates.Empty;

    private readonly ThreadSafeDictionary<string, SessionId> reservedPlayerNames = [];

    private readonly IServiceProvider services = services;
    private readonly SessionManager sessionManager = sessionManager;
    private readonly IOptions<ServerStartOptions> startOptions = startOptions;

    /// <summary>
    ///     This value always holds the latest and highest peer id.
    ///     Is used and persisted to avoid peer id conflicts.
    /// </summary>
    private uint latestPeerId;

    public int ConnectedPlayerCount => sessionStates.PeerIds.Count;

    private string FilePath => Path.Combine(startOptions.Value.GetServerSavePath(), "PlayerData.json");

    [GeneratedRegex(NitroxConstants.PLAYER_NAME_VALID_REGEX, RegexOptions.NonBacktracking)]
    private static partial Regex PlayerNameRegex { get; }

    /// <summary>
    ///     True if the player is reserved and authenticated by the server as a valid player.
    /// </summary>
    public PlayerContext? GetPlayerReservation(SessionId sessionId) => sessionStates.Reservations.TryGetValue(sessionId, out PlayerContext? player) ? player : null;

    /// <summary>
    ///     Returns an immutable, lock-free snapshot of the sessions that have been reserved as a valid player.
    /// </summary>
    public ImmutableArray<SessionId> GetSessionIds() => sessionStates.SessionIds;

    public IEnumerable<SessionId> GetSessionsWhereProperty<T>(Func<T, bool> predicate) where T : class, IPlayerProperty
    {
        foreach (SessionId sessionId in GetSessionIds())
        {
            if (TryGet(sessionId, out T? property) && predicate(property))
            {
                yield return sessionId;
            }
        }
    }

    /// <summary>
    ///     Gets sessions that are reserved as valid players, except the excluded session id.
    /// </summary>
    public IEnumerable<SessionId> GetSessionsExcept(SessionId excludedSessionId)
    {
        foreach (SessionId sessionId in GetSessionIds())
        {
            if (sessionId == excludedSessionId)
            {
                continue;
            }
            yield return sessionId;
        }
    }

    public async Task<MultiplayerSessionReservation> ReservePlayerContextAsync(
        SessionId sessionId,
        IPEndPoint endPoint,
        PlayerSettings playerSettings,
        AuthenticationContext authenticationContext)
    {
        if (ban.IsBanned(endPoint.Address))
        {
            MultiplayerSessionReservationState rejectedState = MultiplayerSessionReservationState.REJECTED | MultiplayerSessionReservationState.PLAYER_BANNED;
            return new MultiplayerSessionReservation(sessionId, rejectedState, ban.GetBanRejectionDetail(endPoint.Address));
        }

        if (sessionManager.GetSessionCount() > options.Value.MaxConnections)
        {
            MultiplayerSessionReservationState rejectedState = MultiplayerSessionReservationState.REJECTED | MultiplayerSessionReservationState.SERVER_PLAYER_CAPACITY_REACHED;
            return new MultiplayerSessionReservation(sessionId, rejectedState);
        }

        if (!string.IsNullOrEmpty(options.Value.ServerPassword) && (!authenticationContext.ServerPassword.HasValue || authenticationContext.ServerPassword.Value != options.Value.ServerPassword))
        {
            MultiplayerSessionReservationState rejectedState = MultiplayerSessionReservationState.REJECTED | MultiplayerSessionReservationState.AUTHENTICATION_FAILED;
            return new MultiplayerSessionReservation(sessionId, rejectedState);
        }

        if (!PlayerNameRegex.IsMatch(authenticationContext.Username))
        {
            MultiplayerSessionReservationState rejectedState = MultiplayerSessionReservationState.REJECTED | MultiplayerSessionReservationState.INCORRECT_USERNAME;
            return new MultiplayerSessionReservation(sessionId, rejectedState);
        }

        string playerName = authenticationContext.Username;
        // "Player" is often used to identify the local player and should not be used by any user.
        if (playerName == "Player" || !reservedPlayerNames.TryAdd(playerName, sessionId))
        {
            MultiplayerSessionReservationState rejectedState = MultiplayerSessionReservationState.REJECTED | MultiplayerSessionReservationState.UNIQUE_PLAYER_NAME_CONSTRAINT_VIOLATED;
            return new MultiplayerSessionReservation(sessionId, rejectedState);
        }

        // TODO: Better authentication than player name ...
        PeerId? assignedPlayerIdForSession = await TryGetPeerIdAsync(playerName);
        // If it's a returning player...
        if (assignedPlayerIdForSession.HasValue)
        {
            if (Get<IsPermaDeathProperty>(assignedPlayerIdForSession.Value).Value && options.Value.IsHardcore())
            {
                MultiplayerSessionReservationState rejectedState = MultiplayerSessionReservationState.REJECTED | MultiplayerSessionReservationState.HARDCORE_PLAYER_DEAD;
                return new MultiplayerSessionReservation(sessionId, rejectedState);
            }
        }

        (PeerId assignedPeerId, PlayerContext playerContext) = await CreateOrResetPlayerDataAsync(sessionId, assignedPlayerIdForSession, playerName, playerSettings);
        AddSession(sessionId, assignedPeerId, playerContext);

        return new MultiplayerSessionReservation(sessionId);
    }

    public bool TryGetPlayerByName(string playerName, [NotNullWhen(true)] out SessionId? foundPlayer)
    {
        if (reservedPlayerNames.TryGetValue(playerName, out SessionId result))
        {
            foundPlayer = result;
            return true;
        }
        foundPlayer = null;
        return false;
    }

    public PeerId GetPeerId(SessionId sessionId) => sessionStates.PeerIds[sessionId];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using FileStream stream = File.OpenRead(FilePath);
            using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            JsonElement playersElement = document.RootElement.GetProperty("Players");
            foreach (JsonElement playerElement in playersElement.EnumerateArray())
            {
                IPlayerProperty[] properties;
                await using (AsyncServiceScope scope = services.CreateAsyncScope())
                {
                    properties = scope.ServiceProvider.GetRequiredService<IEnumerable<IPlayerProperty>>().ToArray();
                }
                foreach (IPlayerProperty property in properties)
                {
                    if (property is IConnectedPlayerProperty)
                    {
                        continue;
                    }
                    JsonElement selectedElement = playerElement;
                    if (property.GetGroupName() is { Length: > 0 } groupName && !playerElement.TryGetProperty(groupName, out selectedElement))
                    {
                        continue;
                    }
                    string propertyName = property.GetName();
                    // This allows some properties to not be available. We'll use default values.
                    if (!selectedElement.TryGetProperty(propertyName, out JsonElement jsonProperty))
                    {
                        continue;
                    }
                    property.Value = jsonProperty.Deserialize(property.GetTypeOfValue(), jsonOptions);
                }
                playerProperties[(PeerId)playerElement.GetProperty("Id").GetUInt32()] = properties.ToDictionary(p => p.GetType(), p => p);
            }
            if (playerProperties.Count > 0)
            {
                Interlocked.Exchange(ref latestPeerId, (uint)playerProperties.Keys.Max());
            }
        }
        catch (OperationCanceledException)
        {
            // Ignored - server was requested to stop.
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // No player file yet.
        }
        catch (Exception ex)
        {
            playerProperties.Clear();
            Interlocked.Exchange(ref latestPeerId, 0);
            logger.ZLogError(ex, $"Could not load player list, starting with an empty one");
        }
        finally
        {
            loaded.TrySetResult();
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public T Get<T>(PeerId peerId) where T : class, IPlayerProperty
    {
        loaded.Task.GetAwaiter().GetResult();
        if ((uint)peerId < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(peerId), "Value must be more than zero");
        }
        if (!playerProperties.TryGetValue(peerId, out Dictionary<Type, IPlayerProperty>? properties))
        {
            throw new InvalidOperationException($"Player properties are not yet initialized for {nameof(PeerId)} #{peerId}");
        }
        return (T)properties[typeof(T)];
    }

    public T Get<T>(SessionId sessionId) where T : class, IPlayerProperty
    {
        if ((uint)sessionId < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(sessionId), "Value must be more than zero");
        }
        if (!sessionStates.PeerIds.TryGetValue(sessionId, out PeerId peerId))
        {
            throw new InvalidOperationException($"Player properties are not yet initialized for {nameof(SessionId)} #{sessionId}");
        }
        return Get<T>(peerId);
    }

    public bool TryGet<T>(SessionId sessionId, [NotNullWhen(true)] out T? property) where T : class, IPlayerProperty
    {
        loaded.Task.GetAwaiter().GetResult();
        if (sessionId.IsPlayer &&
            sessionStates.PeerIds.TryGetValue(sessionId, out PeerId peerId) &&
            playerProperties.TryGetValue(peerId, out Dictionary<Type, IPlayerProperty>? properties))
        {
            property = (T)properties[typeof(T)];
            return true;
        }

        property = null;
        return false;
    }

    /// <summary>
    ///     Gets all properties of a given type for all currently connected players.
    /// </summary>
    public IEnumerable<(SessionId SessionId, T Property)> GetAll<T>() where T : class, IPlayerProperty
    {
        loaded.Task.GetAwaiter().GetResult();
        foreach (SessionId sessionId in GetSessionIds())
        {
            if (TryGet(sessionId, out T? property))
            {
                yield return (sessionId, property);
            }
        }
    }

    public int GetCountOfPlayersWithEntity() => GetAll<EntityProperty>().Count(p => p.Property.Value != null);

    /// <summary>
    ///     Sets a property for everyone (offline or online) to the given value.
    /// </summary>
    public async Task SetPropertyForEveryoneAsync<T, TValue>(TValue value) where T : class, IPlayerProperty<TValue>
    {
        await loaded.Task;
        foreach (Dictionary<Type, IPlayerProperty> playerProps in playerProperties.Values)
        {
            playerProps[typeof(T)].Value = value;
        }
    }

    private async Task<(PeerId PeerId, PlayerContext Context)> CreateOrResetPlayerDataAsync(SessionId sessionId, PeerId? existingPeerId, string playerName, PlayerSettings playerSettings)
    {
        await loaded.Task;
        RemoveSession(sessionId);

        PeerId assignedPeerId;
        Dictionary<Type, IPlayerProperty> properties;

        if (existingPeerId.HasValue)
        {
            assignedPeerId = existingPeerId.Value;
            properties = playerProperties[assignedPeerId];
        }
        else
        {
            // Create new persisted record for the player.
            uint newPeerIdNum = Interlocked.Increment(ref latestPeerId);
            assignedPeerId = (PeerId)newPeerIdNum;
            // Initialize new properties for the player record.
            await using AsyncServiceScope scope = services.CreateAsyncScope();
            properties = scope.ServiceProvider.GetRequiredService<IEnumerable<IPlayerProperty>>().ToDictionary(p => p.GetType(), p => p);
            playerProperties[assignedPeerId] = properties;
        }
        logger.ZLogTrace($"Assigned peer id #{assignedPeerId} to session #{sessionId} - IsExistingPeer: {existingPeerId.HasValue}");

        // Always reset "connected player properties" as by design.
        foreach (IPlayerProperty prop in properties.Values)
        {
            if (prop is IConnectedPlayerProperty connectedProp)
            {
                await connectedProp.ResetAsync();
            }
        }

        // These properties are set on connect, so we do that here. Other properties are set later during gameplay, or have a proper default value.
        Get<IsNewPlayerProperty>(assignedPeerId).Value = !existingPeerId.HasValue;
        Get<VisitCountProperty>(assignedPeerId).Increment();
        Get<SessionIdProperty>(assignedPeerId).Value = sessionId;
        Get<NameProperty>(assignedPeerId).Value = playerName;
        Get<IntroCinematicModeProperty>(assignedPeerId).Value = existingPeerId.HasValue ? IntroCinematicMode.COMPLETED : IntroCinematicMode.LOADING;
        Get<SettingsProperty>(assignedPeerId).Value = playerSettings;
        return (assignedPeerId, Get<ContextProperty>(assignedPeerId).Value);
    }

    private async Task<PeerId?> TryGetPeerIdAsync(string playerName)
    {
        await loaded.Task;
        foreach (PeerId peerId in playerProperties.Keys)
        {
            if (Get<NameProperty>(peerId).Value == playerName)
            {
                return peerId;
            }
        }
        return null;
    }

    private void AddSession(SessionId sessionId, PeerId peerId, PlayerContext playerContext)
    {
        lock (stateLock)
        {
            SessionStates current = sessionStates;
            Dictionary<SessionId, PlayerContext> nextReservations = [with(current.Reservations)];
            nextReservations.Add(sessionId, playerContext);
            Dictionary<SessionId, PeerId> nextPeerIds = [with(current.PeerIds)];
            nextPeerIds.Add(sessionId, peerId);
            sessionStates = new SessionStates(nextReservations, nextPeerIds, [.. nextReservations.Keys]);
        }
    }

    private void RemoveSession(SessionId sessionId)
    {
        lock (stateLock)
        {
            SessionStates current = sessionStates;
            if (!current.Reservations.ContainsKey(sessionId))
            {
                return;
            }
            Dictionary<SessionId, PlayerContext> nextReservations = [with(current.Reservations)];
            nextReservations.Remove(sessionId);
            Dictionary<SessionId, PeerId> nextPeerIds = [with(current.PeerIds)];
            nextPeerIds.Remove(sessionId);
            sessionStates = nextReservations.Count == 0 ?
                SessionStates.Empty : new SessionStates(nextReservations, nextPeerIds, [.. nextReservations.Keys]);
        }
    }

    Task IEvent<ISessionCleaner.Args>.OnEventAsync(ISessionCleaner.Args args)
    {
        RemoveSession(args.Session.Id);

        string? playerName = null;
        foreach (KeyValuePair<string, SessionId> pair in reservedPlayerNames)
        {
            if (pair.Value == args.Session.Id)
            {
                playerName = pair.Key;
                break;
            }
        }
        if (playerName != null)
        {
            reservedPlayerNames.Remove(playerName);
            logger.ZLogInformation($"Player '{playerName}' #{args.Session.Id} left the game");
        }
        else
        {
            logger.ZLogInformation($"Session #{args.Session.Id} left the game");
        }

        return Task.CompletedTask;
    }

    async Task IEvent<ISaveState.Args>.OnEventAsync(ISaveState.Args args)
    {
        JsonObject document = [];
        JsonArray players = [];
        foreach (KeyValuePair<PeerId, Dictionary<Type, IPlayerProperty>> keyValuePair in playerProperties)
        {
            JsonObject player = new()
            {
                { "Id", JsonSerializer.SerializeToNode(keyValuePair.Key, jsonOptions) }
            };
            foreach (IGrouping<string, IPlayerProperty> grouping in keyValuePair.Value.Values
                                                                                .Select(p => new
                                                                                {
                                                                                    Prop = p,
                                                                                    Name = p.GetName()
                                                                                })
                                                                                .OrderByDescending(p => p.Name.Contains("Id", StringComparison.Ordinal) || p.Name.Contains("Name", StringComparison.Ordinal))
                                                                                .ThenBy(p => p.Name)
                                                                                .Select(p => p.Prop)
                                                                                .GroupBy(p => p.GetGroupName()))
            {
                JsonObject? group = grouping.Key != "" ? [] : null;
                foreach (IPlayerProperty property in grouping)
                {
                    if (property is IConnectedPlayerProperty)
                    {
                        continue;
                    }

                    JsonObject selectedObj = group ?? player;
                    selectedObj.Add(property.GetName(), JsonSerializer.SerializeToNode(property.Value, jsonOptions));
                }
                if (group != null)
                {
                    player.Add(grouping.Key, group);
                }
            }
            players.Add(player);
        }
        document.Add("Players", players);
        await using FileStream jsonStream = File.Create(FilePath);
        await JsonSerializer.SerializeAsync(jsonStream, document, jsonOptions);
    }

    private sealed record SessionStates(
        Dictionary<SessionId, PlayerContext> Reservations,
        Dictionary<SessionId, PeerId> PeerIds,
        ImmutableArray<SessionId> SessionIds)
    {
        public static readonly SessionStates Empty = new([], [], []);
    }
}
