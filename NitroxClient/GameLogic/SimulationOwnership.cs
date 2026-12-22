using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class SimulationOwnership(IMultiplayerSession multiplayerSession, IPacketSender packetSender)
{
    private readonly IMultiplayerSession multiplayerSession = multiplayerSession;
    private readonly IPacketSender packetSender = packetSender;
    private readonly Dictionary<NitroxId, SimulationLockType> simulatedIdsByLockType = [];
    private readonly Dictionary<NitroxId, LockRequestBase> lockRequestsById = [];

    private readonly Dictionary<NitroxId, SimulatedEntity> newerSimulationById = [];

    public bool PlayerHasMinLockType(NitroxId id, SimulationLockType lockType)
    {
        if (id != null && simulatedIdsByLockType.TryGetValue(id, out SimulationLockType playerLock))
        {
            return playerLock <= lockType;
        }
        return false;
    }

    public bool HasAnyLockType(NitroxId id)
    {
        return PlayerHasMinLockType(id, SimulationLockType.TRANSIENT);
    }

    public bool HasExclusiveLock(NitroxId id)
    {
        return PlayerHasMinLockType(id, SimulationLockType.EXCLUSIVE);
    }

    public void RequestSimulationLock(NitroxId id, SimulationLockType lockType)
    {
        SimulationOwnershipRequest ownershipRequest = new SimulationOwnershipRequest(multiplayerSession.Reservation.SessionId, id, lockType);
        packetSender.Send(ownershipRequest);
    }

    public void RequestSimulationLock(LockRequestBase lockRequest)
    {
        lockRequestsById[lockRequest.Id] = lockRequest;
        RequestSimulationLock(lockRequest.Id, lockRequest.LockType);
    }

    public void ReceivedSimulationLockResponse(NitroxId id, bool lockAquired, SimulationLockType lockType)
    {
        Log.Info($"Received lock response, id: {id} {lockAquired} {lockType}");

        if (lockAquired)
        {
            SimulateEntity(id, lockType);
            TreatVehicleEntity(id, true, lockType);
        }

        if (lockRequestsById.TryGetValue(id, out LockRequestBase lockRequest))
        {
            lockRequest.LockRequestComplete(id, lockAquired);
            lockRequestsById.Remove(id);
        }
    }

    public void SimulateEntity(NitroxId id, SimulationLockType lockType)
    {
        simulatedIdsByLockType[id] = lockType;
    }

    public void StopSimulatingEntity(NitroxId id)
    {
        simulatedIdsByLockType.Remove(id);
    }

    public void TreatSimulatedEntity(SimulatedEntity simulatedEntity)
    {
        bool isLocalPlayerNewOwner = multiplayerSession.Reservation.SessionId == simulatedEntity.SessionId;
        bool postponedTreatment = newerSimulationById.ContainsKey(simulatedEntity.Id);

        if (isLocalPlayerNewOwner)
        {
            if (postponedTreatment)
            {
                // Replace with the newest grant but still need to wait for it to exist to apply ownership
                newerSimulationById[simulatedEntity.Id] = simulatedEntity;
                return;
            }
            TakeOwnership(simulatedEntity.Id, simulatedEntity.LockType, simulatedEntity.ChangesPosition);
        }
        else
        {
            if (!NitroxEntity.TryGetObjectFrom(simulatedEntity.Id, out GameObject gameObject) || postponedTreatment)
            {
                // Replace with the newest grant in case the entity is still waiting to be spawned
                newerSimulationById[simulatedEntity.Id] = simulatedEntity;
            }

            if (TreatVehicleEntity(simulatedEntity.Id, gameObject, false, simulatedEntity.LockType))
            {
                return;
            }

            if (HasAnyLockType(simulatedEntity.Id))
            {
                // The server has forcibly removed this lock from the client.  This is generally fine for
                // transient locks because it is only broadcasting position.  However, exclusive locks may
                // need additional cleanup (such as a person piloting a vehicle - they need to be kicked out)
                // We can later add a forcibly removed callback but as of right now we have no use-cases for
                // forcibly removing an exclusive lock.  Just log it if it happens....
                if (HasExclusiveLock(simulatedEntity.Id))
                {
                    Log.Warn($"The server has forcibly revoked an exclusive lock on {simulatedEntity.Id}, this may cause undefined behaviour.");
                }

                StopSimulatingEntity(simulatedEntity.Id);
                EntityPositionBroadcaster.Instance.StopWatchingEntity(simulatedEntity.Id);
            }
        }

        // Avoid keeping artifacts of the entity's previous ChangesPosition state
        if (!simulatedEntity.ChangesPosition && NitroxEntity.TryGetComponentFrom(simulatedEntity.Id, out RemotelyControlled remotelyControlled))
        {
            Object.Destroy(remotelyControlled);
        }
    }

    /// <summary>
    /// Call this when the Local player is absolutely sure of taking ownership of an entity.
    /// For example, when spawning an entity, you know it's "yours" so you can take ownership of it.
    /// </summary>
    public void TakeOwnership(NitroxId entityId, SimulationLockType lockType, bool changesPosition)
    {
        if (TreatVehicleEntity(entityId, true, lockType))
        {
            return;
        }

        if (changesPosition)
        {
            EntityPositionBroadcaster.Instance.WatchEntity(entityId);
        }

        SimulateEntity(entityId, lockType);
    }

    public void DropSimulationFrom(NitroxId entityId)
    {
        StopSimulatingEntity(entityId);
        EntityPositionBroadcaster.Instance.StopWatchingEntity(entityId);
        if (!NitroxEntity.TryGetObjectFrom(entityId, out GameObject gameObject))
        {
            return;
        }

        if (gameObject.TryGetComponent(out RemotelyControlled remotelyControlled))
        {
            Object.Destroy(remotelyControlled);
        }
    }

    public bool TryGetLockType(NitroxId nitroxId, out SimulationLockType simulationLockType)
    {
        return simulatedIdsByLockType.TryGetValue(nitroxId, out simulationLockType);
    }

    public bool TreatVehicleEntity(NitroxId entityId, bool isLocalPlayerNewOwner, SimulationLockType simulationLockType)
    {
        return NitroxEntity.TryGetObjectFrom(entityId, out GameObject gameObject) && TreatVehicleEntity(entityId, gameObject, isLocalPlayerNewOwner, simulationLockType);
    }

    public bool TreatVehicleEntity(NitroxId entityId, GameObject gameObject, bool isLocalPlayerNewOwner, SimulationLockType simulationLockType)
    {
        if (!gameObject || !IsVehicle(gameObject))
        {
            return false;
        }

        MovementReplicator movementReplicator = gameObject.GetComponent<MovementReplicator>();
        if (isLocalPlayerNewOwner)
        {
            if (movementReplicator)
            {
                Object.Destroy(movementReplicator);
            }
            MovementBroadcaster.RegisterWatched(gameObject, entityId);
            SimulateEntity(entityId, simulationLockType);
        }
        else
        {
            if (!movementReplicator)
            {
                MovementReplicator.AddReplicatorToObject(gameObject);
            }
            MovementBroadcaster.UnregisterWatched(entityId);
            StopSimulatingEntity(entityId);
        }

        return true;
    }

    public bool IsVehicle(GameObject gameObject)
    {
        if (gameObject.GetComponent<Vehicle>())
        {
            return true;
        }
        if (gameObject.TryGetComponent(out SubRoot subRoot) && !subRoot.isBase)
        {
            return true;
        }

        return false;
    }

    public void RegisterNewerSimulation(NitroxId entityId, SimulatedEntity simulatedEntity)
    {
        newerSimulationById[entityId] = simulatedEntity;
    }

    public void ApplyNewerSimulation(NitroxId nitroxId)
    {
        if (newerSimulationById.TryGetValue(nitroxId, out SimulatedEntity simulatedEntity))
        {
            newerSimulationById.Remove(nitroxId);
            TreatSimulatedEntity(simulatedEntity);
        }
    }

    public void ClearNewerSimulations()
    {
        newerSimulationById.Clear();
    }
}
