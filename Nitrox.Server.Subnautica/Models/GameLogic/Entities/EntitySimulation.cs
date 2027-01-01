using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Connected;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

internal sealed class EntitySimulation(IPacketSender packetSender, EntityRegistry entityRegistry, WorldEntityManager worldEntityManager, SimulationOwnershipData simulationOwnershipData, PlayerService playerService, ILogger<EntitySimulation> logger)
    : ISessionCleaner
{
    private const SimulationLockType DEFAULT_ENTITY_SIMULATION_LOCKTYPE = SimulationLockType.TRANSIENT;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<EntitySimulation> logger = logger;

    private readonly IPacketSender packetSender = packetSender;
    private readonly PlayerService playerService = playerService;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;

    /// <returns>The successfully acquired entities from the provided <paramref name="cell"/>.</returns>
    public IEnumerable<SimulatedEntity> TryAcquireCellEntities(SessionId sessionId, AbsoluteEntityCell cell)
    {
        return TryAcquireEntities(sessionId, worldEntityManager.EnumerateCellEntities(cell), true, true);
    }

    private IEnumerable<SimulatedEntity> TryAcquireEntities(SessionId sessionId, IEnumerable<Entity> entities, bool checkPlayerCanSee, bool propagate)
    {
        foreach (Entity entity in entities)
        {
            if (!SimulationWhitelist.ShouldSimulateEntity(entity))
            {
                continue;
            }

            if (checkPlayerCanSee && !playerService.Get<VisibleCellsProperty>(sessionId).CanSee(entity))
            {
                continue;
            }

            foreach (SimulatedEntity simulatedEntity in TryAcquireEntity(sessionId, entity, propagate))
            {
                yield return simulatedEntity;
            }
        }
    }

    public IEnumerable<SimulatedEntity> TryAcquireEntity(SessionId sessionId, Entity entity, bool propagate, SimulationLockType simulationLockType = DEFAULT_ENTITY_SIMULATION_LOCKTYPE)
    {
        if (!simulationOwnershipData.TryAcquire(entity.Id, sessionId, simulationLockType))
        {
            yield break;
        }

        bool doesEntityMove = entity is WorldEntity worldEntity && SimulationWhitelist.ShouldSimulateEntityMovement(worldEntity);
        yield return new SimulatedEntity(entity.Id, sessionId, doesEntityMove, simulationLockType);

        if (propagate && SimulationWhitelist.ShouldPropagateSimulation(entity))
        {
            foreach (SimulatedEntity simulatedEntity in TryAcquireEntities(sessionId, entity.ChildEntities, false, propagate))
            {
                yield return simulatedEntity;
            }
        }
    }

    /// <returns>The successfully revoked simulated entities from the provided <paramref name="cell"/>.</returns>
    public IEnumerable<WorldEntity> RevokeSimulatedCellEntities(SessionId simulatingSessionId, AbsoluteEntityCell cell)
    {
        return RevokeEntities(simulatingSessionId, worldEntityManager.EnumerateCellEntities(cell), true);
    }

    private IEnumerable<WorldEntity> RevokeEntities(SessionId simulatingSessionId, IEnumerable<WorldEntity> entities, bool checkCanPlayerSee)
    {
        foreach (WorldEntity worldEntity in entities)
        {
            if (checkCanPlayerSee && playerService.Get<VisibleCellsProperty>(simulatingSessionId).CanSee(worldEntity))
            {
                continue;
            }
            if (simulationOwnershipData.RevokeIfOwner(worldEntity.Id, simulatingSessionId))
            {
                yield return worldEntity;
            }

            if (!SimulationWhitelist.ShouldPropagateSimulation(worldEntity))
            {
                continue;
            }

            // PlayerSeeOutOfCell state might remain in a tiny time frame while player unloads cell, so we propagate without checking CanSee
            foreach (WorldEntity childWorldEntity in RevokeEntities(simulatingSessionId, worldEntity.ChildEntities.OfType<WorldEntity>(), false))
            {
                yield return childWorldEntity;
            }
        }
    }

    /// <summary>
    /// Fills <paramref name="ownershipChanges"/> with ownership changes from revoking <paramref name="sessionId"/>'s simulated entities in <paramref name="removedCell"/>.
    /// </summary>
    public void RevokeAndReassignCellEntities(SessionId sessionId, AbsoluteEntityCell removedCell, List<SimulatedEntity> ownershipChanges)
    {
        // Revoke entities before providing them to AssignEntitiesToOtherPlayers, so that they're actually free when ownership is checked again in there
        List<WorldEntity> revokedEntities = [.. RevokeSimulatedCellEntities(sessionId, removedCell)];
        AssignEntitiesToOtherPlayers(sessionId, revokedEntities, ownershipChanges, true);
    }

    public async Task BroadcastSimulationChanges(List<SimulatedEntity> ownershipChanges)
    {
        if (ownershipChanges.Count > 0)
        {
            SimulationOwnershipChange ownershipChange = new(ownershipChanges);
            await packetSender.SendPacketToAllAsync(ownershipChange);
        }
    }

    /// <summary>
    /// Forcefully assign an entity to a player, revoking any previous ownership.
    /// </summary>
    public IEnumerable<SimulatedEntity> AssignEntityToPlayer(WorldEntity worldEntity, SessionId sessionId, bool propagate)
    {
        simulationOwnershipData.ForceAcquire(worldEntity.Id, sessionId, DEFAULT_ENTITY_SIMULATION_LOCKTYPE);
        return TryAcquireEntity(sessionId, worldEntity, propagate);
    }

    public List<SimulatedEntity> AssignGlobalRootEntitiesAndGetData(SessionId sessionId)
    {
        List<SimulatedEntity> simulatedEntities = [];
        foreach (GlobalRootEntity entity in worldEntityManager.GetGlobalRootEntities())
        {
            simulationOwnershipData.TryAcquire(entity.Id, sessionId, SimulationLockType.TRANSIENT);
            if (!simulationOwnershipData.TryGetLock(entity.Id, out SimulationOwnershipData.PlayerLock playerLock))
            {
                continue;
            }
            bool doesEntityMove = SimulationWhitelist.ShouldSimulateEntityMovement(entity);
            SimulatedEntity simulatedEntity = new(entity.Id, playerLock.SessionId, doesEntityMove, playerLock.LockType);
            simulatedEntities.Add(simulatedEntity);
        }
        return simulatedEntities;
    }

    public bool TryAssignEntityToPlayers(IEnumerable<SessionId> sessionIds, Entity entity, bool propagate, [NotNullWhen(true)] out List<SimulatedEntity>? simulatedEntities)
    {
        NitroxId id = entity.Id;

        foreach (SessionId sessionId in sessionIds)
        {
            if (!playerService.TryGet(sessionId, out VisibleCellsProperty? visibleCells) || !visibleCells.CanSee(entity))
            {
                continue;
            }

            simulatedEntities = [.. TryAcquireEntity(sessionId, entity, false)];
            if (simulatedEntities.Count == 0)
            {
                continue;
            }

            if (propagate && SimulationWhitelist.ShouldPropagateSimulation(entity))
            {
                foreach (Entity childEntity in entity.ChildEntities)
                {
                    simulatedEntities.AddRange(TryAcquireEntity(sessionId, childEntity, false));
                }
            }

            logger.ZLogTrace($"Player {(playerService.TryGet(sessionId, out NameProperty? name) ? name.Value : $"#{sessionId}")} has taken over simulating {id}");
            return true;

        }

        simulatedEntities = null;
        return false;
    }

    public bool ShouldSimulateEntityMovement(NitroxId entityId)
    {
        return entityRegistry.TryGetEntityById(entityId, out WorldEntity worldEntity) && SimulationWhitelist.ShouldSimulateEntityMovement(worldEntity);
    }

    public void EntityDestroyed(NitroxId id)
    {
        simulationOwnershipData.RevokeOwnerOfId(id);
    }

    public async Task OnEventAsync(ISessionCleaner.Args args)
    {
        List<SimulatedEntity> ownershipChanges = CalculateSimulationChangesFromPlayerDisconnect(args.Session.Id);
        if (ownershipChanges.Count > 0)
        {
            SimulationOwnershipChange ownershipChange = new(ownershipChanges);
            await packetSender.SendPacketToAllAsync(ownershipChange);
        }
    }

    private List<SimulatedEntity> CalculateSimulationChangesFromPlayerDisconnect(SessionId sessionId)
    {
        List<SimulatedEntity> ownershipChanges = [];

        List<NitroxId> revokedEntityIds = simulationOwnershipData.RevokeAllForOwner(sessionId);
        List<Entity> revokedEntities = entityRegistry.GetEntities(revokedEntityIds);

        AssignEntitiesToOtherPlayers(sessionId, revokedEntities, ownershipChanges, false);

        return ownershipChanges;
    }

    public void AssignEntitiesToOtherPlayers(SessionId oldSessionId, IEnumerable<Entity> entities, List<SimulatedEntity> ownershipChanges, bool propagate)
    {
        // In case the enumerator can be counted (e.g. a list)
        if (entities.TryGetNonEnumeratedCount(out int count))
        {
            ownershipChanges.EnsureCapacity(ownershipChanges.Count + count);
        }

        // TODO: (optional) Find out if ordering the otherPlayers by distance to the previous simulator improves performance (ascending)
        SessionId[] otherPlayers = playerService.GetSessionsExcept(oldSessionId).ToArray();
        foreach (Entity entity in entities)
        {
            // Skip already-reassigned children
            if (propagate && simulationOwnershipData.GetSessionIdForLock(entity.Id) != null)
            {
                continue;
            }

            if (TryAssignEntityToPlayers(otherPlayers, entity, propagate, out List<SimulatedEntity> simulatedEntities))
            {
                ownershipChanges.AddRange(simulatedEntities);
                continue;
            }

            ownershipChanges.Add(new(entity.Id, (SessionId)SessionId.SERVER_ID, false, SimulationLockType.TRANSIENT));
            if (propagate && SimulationWhitelist.ShouldPropagateSimulation(entity))
            {
                foreach (Entity childEntity in entity.ChildEntities)
                {
                    if (simulationOwnershipData.GetSessionIdForLock(childEntity.Id) == null)
                    {
                        ownershipChanges.Add(new(childEntity.Id, (SessionId)SessionId.SERVER_ID, false, SimulationLockType.TRANSIENT));
                    }
                }
            }
        }
    }
}
