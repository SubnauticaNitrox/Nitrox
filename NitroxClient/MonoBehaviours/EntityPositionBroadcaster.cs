using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.Communication.NetworkingLayer.LiteNetLib;
using NitroxClient.GameLogic;
using UnityEngine;
using static Nitrox.Model.Subnautica.Packets.EntityTransformUpdates;

namespace NitroxClient.MonoBehaviours;

public sealed class EntityPositionBroadcaster : MonoBehaviour
{
    public static EntityPositionBroadcaster Instance;

    /// <summary>
    ///     The time between two broadcasts in seconds.
    /// </summary>
    public static readonly float BROADCAST_INTERVAL = 0.1f;

    /// <summary>
    ///     Set of watched entities that weren't spawned yet.
    /// </summary>
    private readonly HashSet<NitroxId> notSpawnedEntityIds = [];

    /// <summary>
    ///     Dictionary of watched entities that don't follow spline movements.
    /// </summary>
    private readonly Dictionary<NitroxId, GameObject> regularEntities = [];

    /// <summary>
    ///     Dictionary of watched entities that use the <see cref="Locomotion" /> behaviour (which is used by both
    ///     <see cref="SwimBehaviour" /> and its subclass <see cref="WalkBehaviour" />).
    /// </summary>
    private readonly Dictionary<NitroxId, SwimBehaviour> locomotionEntities = [];

    /// <summary>
    ///     Latest registered locomotion updates from <see cref="SwimBehaviour.GoToInternal(Vector3, Vector3, float)" /> and
    ///     <see cref="WalkBehaviour.GoToInternal(Vector3, Vector3, float)" />
    /// </summary>
    private readonly Dictionary<NitroxId, LocomotionUpdate> locomotionUpdatesById = [];

    /// <summary>
    ///     Reusable list of <see cref="EntityTransformUpdate" />s to avoid reallocating a new list at each broadcast.
    /// </summary>
    /// <remarks>
    ///     This only works because <see cref="LiteNetLibClient.Send" /> immediately serializes the list.
    /// </remarks>
    private readonly List<EntityTransformUpdate> updates = new(50);

    private IPacketSender packetSender;
    private SimulationOwnership simulationOwnership;

    private float time;

    public void Awake()
    {
        if (Instance)
        {
            Log.Error($"There's already a {nameof(EntityPositionBroadcaster)} Instance alive, destroying the new one.");
            Destroy(this);
            return;
        }
        Instance = this;

        packetSender = this.Resolve<IPacketSender>();
        simulationOwnership = this.Resolve<SimulationOwnership>();
    }

    public void Update()
    {
        time += Time.deltaTime;

        // Only do on a specific cadence to avoid hammering server
        if (time >= BROADCAST_INTERVAL)
        {
            time = 0;

            ReassignEntitiesToLookups();
            BuildUpdates();

            if (updates.Count > 0)
            {
                packetSender.Send(new EntityTransformUpdates(updates));
            }
        }
    }

    private void BuildUpdates()
    {
        // Avoid any GC allocation
        updates.Clear();

        foreach (KeyValuePair<NitroxId, GameObject> entityPair in regularEntities)
        {
            Transform entityTransform = entityPair.Value.transform;
            updates.Add(new RawTransformUpdate(entityPair.Key, entityTransform.position.ToDto(), entityTransform.rotation.ToDto()));
        }

        // Only send data for entities still simulated by the local player
        foreach (LocomotionUpdate locomotionUpdate in locomotionUpdatesById.Values)
        {
            if (simulationOwnership.HasAnyLockType(locomotionUpdate.Id) && locomotionEntities.TryGetValue(locomotionUpdate.Id, out SwimBehaviour swimBehaviour))
            {
                Transform entityTransform = swimBehaviour.transform;
                locomotionUpdate.Position = entityTransform.position.ToDto();
                locomotionUpdate.Rotation = entityTransform.rotation.ToDto();
                updates.Add(locomotionUpdate);
            }
        }

        locomotionUpdatesById.Clear();
    }

    public void WatchEntity(NitroxId id)
    {
        // The game object may not exist at this very moment (due to being spawned in async). This is OK as we will
        // automatically start sending updates when we finally get it in the world. This behavior will also allow us
        // to resync or respawn entities while still have broadcasting enabled without doing anything extra.

        if (NitroxEntity.TryGetObjectFrom(id, out GameObject entityObject))
        {
            AddEntityToLookup(id, entityObject);
        }
        else
        {
            notSpawnedEntityIds.Add(id);
        }
    }

    private void AddEntityToLookup(NitroxId nitroxId, GameObject entityObject)
    {
        if (entityObject.TryGetComponent(out SwimBehaviour swimBehaviour) && swimBehaviour.enabled)
        {
            locomotionEntities[nitroxId] = swimBehaviour;
            if (TryCreateLocomotionUpdate(nitroxId, entityObject, out LocomotionUpdate initialUpdate))
            {
                locomotionUpdatesById[nitroxId] = initialUpdate;
            }
        }
        else
        {
            regularEntities[nitroxId] = entityObject;
        }

        if (entityObject.TryGetComponent(out RemotelyControlled remotelyControlled))
        {
            Destroy(remotelyControlled);
        }
    }

    /// <summary>
    ///     For each tracked entity, ensures it stays in the right HashSet/Dictionary depending on its state.
    ///     Either the entity has not spawned (<see cref="notSpawnedEntityIds" />) or it uses locomotion (
    ///     <see cref="locomotionEntities" />)
    ///     or in the default case (<see cref="regularEntities" />).
    /// </summary>
    private void ReassignEntitiesToLookups()
    {
        // when fishes die, they're only a corpse and their swim behaviour stops functioning
        locomotionEntities.RemoveWhere(this, static (self, pair) =>
        {
            SwimBehaviour swimBehaviour = pair.Value;
            if (!swimBehaviour)
            {
                self.notSpawnedEntityIds.Add(pair.Key);
                return true;
            }
            if (!swimBehaviour.enabled)
            {
                self.regularEntities[pair.Key] = swimBehaviour.gameObject;
                return true;
            }
            return false;
        });

        regularEntities.RemoveWhere(this, static (self, pair) =>
        {
            if (!pair.Value)
            {
                self.notSpawnedEntityIds.Add(pair.Key);
                return true;
            }
            return false;
        });

        // in case a fish was removed from locomotionEntities (from the above loop), it can be added back in here as a regular entity if required
        // NB: keep this section below the other RemoveWhere sections so it can eventually collect fresh references from the NitroxIds
        notSpawnedEntityIds.RemoveWhere(this, static (self, id) =>
        {
            if (NitroxEntity.TryGetObjectFrom(id, out GameObject entityObject))
            {
                self.AddEntityToLookup(id, entityObject);
                return true;
            }
            return false;
        });
    }

    public void StopWatchingEntity(NitroxId id)
    {
        locomotionEntities.Remove(id);
        regularEntities.Remove(id);
        notSpawnedEntityIds.Remove(id);
    }

    public void ClearNotSpawnedEntities()
    {
        notSpawnedEntityIds.Clear();
    }

    public void RegisterLocomotionChange(NitroxId entityId, GameObject gameObject, Vector3 targetPos, Vector3 targetDir, float velocity)
    {
        if (locomotionEntities.ContainsKey(entityId))
        {
            locomotionUpdatesById[entityId] = new(entityId, gameObject.transform.position.ToDto(), gameObject.transform.rotation.ToDto(), targetPos.ToDto(), targetDir.ToDto(), velocity);
        }
    }

    public void RemoveEntityMovementControl(GameObject gameObject, NitroxId entityId)
    {
        if (gameObject.TryGetComponent(out RemotelyControlled remotelyControlled))
        {
            Destroy(remotelyControlled);
        }
        StopWatchingEntity(entityId);
    }

    /// <summary>
    ///     Notifies the server of the latest known position of this entity if the local player is simulating it.
    /// </summary>
    public void SendLastUpdateAndDropOwnership(GameObject gameObject)
    {
        if (!gameObject.TryGetNitroxId(out NitroxId entityId) || !simulationOwnership.HasAnyLockType(entityId))
        {
            return;
        }

        Transform entityTransform = gameObject.transform;
        EntityTransformUpdate entityTransformUpdate = null;

        if (locomotionEntities.ContainsKey(entityId))
        {
            // Clean up in case there remains an update that wasn't sent yet
            locomotionUpdatesById.Remove(entityId);
            if (TryCreateLocomotionUpdate(entityId, gameObject, out LocomotionUpdate locomotionUpdate))
            {
                entityTransformUpdate = locomotionUpdate;
            }
            else
            {
                entityTransformUpdate = new RawTransformUpdate(entityId, entityTransform.position.ToDto(), entityTransform.rotation.ToDto());
            }
        }
        else if (regularEntities.ContainsKey(entityId))
        {
            entityTransformUpdate = new RawTransformUpdate(entityId, entityTransform.position.ToDto(), entityTransform.rotation.ToDto());
        }

        if (entityTransformUpdate != null)
        {
            packetSender.Send(new LastEntityTransformUpdate(entityTransformUpdate));
        }

        // locally drop simulation
        simulationOwnership.DropSimulationFrom(entityId);
    }

    private static bool TryCreateLocomotionUpdate(NitroxId entityId, GameObject gameObject, out LocomotionUpdate locomotionUpdate)
    {
        Transform entityTransform = gameObject.transform;
        // Check for splineFollowing.enabled because walking creatures disable it; check driving to avoid stale targets when idle
        if (gameObject.TryGetComponent(out SplineFollowing splineFollowing) && splineFollowing.enabled && splineFollowing.driving)
        {
            locomotionUpdate = new LocomotionUpdate(entityId, entityTransform.position.ToDto(), entityTransform.rotation.ToDto(), splineFollowing.targetPosition.ToDto(), splineFollowing.targetDirection.ToDto(), splineFollowing.medianSpeed);
            return true;
        }
        if (gameObject.TryGetComponent(out OnSurfaceMovement onSurfaceMovement) && onSurfaceMovement.enabled && onSurfaceMovement.driving)
        {
            locomotionUpdate = new LocomotionUpdate(entityId, entityTransform.position.ToDto(), entityTransform.rotation.ToDto(), onSurfaceMovement.targetPosition.ToDto(), NitroxVector3.Zero, onSurfaceMovement.currentVelocity);
            return true;
        }

        locomotionUpdate = null;
        return false;
    }
}
