using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class MobileVehicleBay(Entities entities, SimulationOwnership simulationOwnership, EntityMetadataManager entityMetadataManager)
{
    private readonly Entities entities = entities;
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly EntityMetadataManager entityMetadataManager = entityMetadataManager;

    public void BeginCrafting(ConstructorInput constructor, GameObject constructedObject, TechType techType)
    {
        constructor.constructor.TryGetIdOrWarn(out NitroxId constructorId);
        NitroxId constructedObjectId = NitroxEntity.GenerateNewId(constructedObject);
        VehicleEntity vehicleEntity = Vehicles.BuildVehicleEntity(constructedObject, constructedObjectId, techType, entityMetadataManager, constructorId);

        bool changesPosition = SimulationWhitelist.ShouldSimulateEntityMovement(vehicleEntity);
        simulationOwnership.TakeOwnership(constructedObjectId, SimulationLockType.TRANSIENT, changesPosition);
        entities.BroadcastEntitySpawnedByClient(vehicleEntity, false, true);
    }
}
