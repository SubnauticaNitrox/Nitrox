using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Helper;

public static class VehicleChildEntityHelper
{
    // we must sync ids of these types when creating vehicles (mainly cyclops)
    private static readonly HashSet<Type> interactiveChildTypes =
    [
        typeof(CyclopsDecoyLoadingTube),
        typeof(CyclopsLightingPanel),
        typeof(CyclopsLocker),
        typeof(CyclopsVehicleStorageTerminalManager),
        typeof(DockedVehicleHandTarget),
        typeof(DockingBayDoor),
        typeof(Fabricator),
        typeof(FireExtinguisherHolder),
        typeof(Openable),
        typeof(SeamothStorageContainer),
        typeof(StorageContainer),
        typeof(SubNameInput),
        typeof(UpgradeConsole),
        typeof(VehicleDockingBay),
        typeof(WeldablePoint)
    ];

    public static void PopulateWithInteractiveChildren(GameObject vehicleObject, NitroxId vehicleId, List<Entity> toPopulate, EntityMetadataManager entityMetadataManager)
    {
        HashSet<GameObject> processedObjects = [];

        foreach (MonoBehaviour monoBehaviour in vehicleObject.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (monoBehaviour is EnergyMixin energyMixin)
            {
                toPopulate.PopulateWithInstalledBattery(energyMixin, vehicleId, vehicleObject, entityMetadataManager);
                continue;
            }

            GameObject childObject = monoBehaviour.gameObject;
            if (childObject == vehicleObject || !interactiveChildTypes.Contains(monoBehaviour.GetType()) || !processedObjects.Add(childObject))
            {
                continue;
            }

            NitroxId id = NitroxEntity.GetIdOrGenerateNew(childObject);
            string relativePath = childObject.GetHierarchyPath(vehicleObject);
            toPopulate.Add(new PathBasedChildEntity(relativePath, id, vehicleId));
        }
    }
}
