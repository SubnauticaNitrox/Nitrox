using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class MobileVehicleBay(Entities entities, SimulationOwnership simulationOwnership)
{
    public static bool TransmitLocalSpawns { get; set; } = true;
    public static GameObject MostRecentlyCrafted { get; set; }

    private readonly Entities entities = entities;
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;

    public void BeginCrafting(ConstructorInput constructor, GameObject constructedObject, TechType techType, float duration)
    {
        MostRecentlyCrafted = constructedObject;

        // Sometimes build templates, such as the cyclops, are already tagged with IDs.  Remove any that exist to retag.
        // TODO: this seems to happen because various patches execute when the cyclops template loads (on game load).
        // This will leave vehicles with NitroxEntity but an empty NitroxId.  We need to chase these down and only call
        // the code paths when the owner has a simulation lock.
        Vehicles.RemoveNitroxEntitiesTagging(constructedObject);

        if (!TransmitLocalSpawns)
        {
            return;
        }

        constructor.constructor.TryGetIdOrWarn(out NitroxId constructorId);

        NitroxId constructedObjectId = NitroxEntity.GenerateNewId(constructedObject);

        VehicleEntity vehicleEntity = Vehicles.BuildVehicleEntity(constructedObject, constructedObjectId, techType, constructorId);

        bool changesPosition = SimulationWhitelist.ShouldSimulateEntityMovement(vehicleEntity);
        simulationOwnership.TakeOwnership(constructedObjectId, SimulationLockType.TRANSIENT, changesPosition);
        entities.BroadcastEntitySpawnedByClient(vehicleEntity, false, true);
        // TODO: Fix remote players treating the SimulationOwnership change on the vehicle (they can't find it) even tho they're still in the
        // process of spawning the said vehicle because it's done over multiple frames, while the SimulationOwnership packet is received
        // right after the spawning started (so the processor won't find its target)
    }
}
