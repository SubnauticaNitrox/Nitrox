using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata;
using UnityEngine;

namespace NitroxClient.GameLogic.Helper;

public static class BatteryChildEntityHelper
{
    internal static readonly HashSet<TechType> BatteryTechTypes =
    [
        TechType.Battery,
        TechType.LithiumIonBattery,
        TechType.PowerCell,
        TechType.PrecursorIonBattery,
        TechType.PrecursorIonPowerCell,
    ];

    public static bool TryFindEnergyMixin(GameObject parentObject, string energyMixinPath, string storageRootPath, [NotNullWhen(true)] out EnergyMixin? energyMixin)
    {
        if (!parentObject || string.IsNullOrEmpty(storageRootPath))
        {
            energyMixin = null;
            return false;
        }

        // energyMixinPath can be empty
        Transform energyMixinTransform = string.IsNullOrEmpty(energyMixinPath) ? parentObject.transform : parentObject.transform.Find(energyMixinPath);
        Transform storageTransform = parentObject.transform.Find(storageRootPath);
        if (!energyMixinTransform || !storageTransform)
        {
            energyMixin = null;
            return false;
        }

        foreach (EnergyMixin candidate in energyMixinTransform.GetComponents<EnergyMixin>())
        {
            if (candidate.storageRoot && candidate.storageRoot.transform == storageTransform)
            {
                energyMixin = candidate;
                return true;
            }
        }

        energyMixin = null;
        return false;
    }

    public static bool TryBuildInstalledBatteryEntity(EnergyMixin energyMixin, NitroxId parentId, GameObject parentObject, EntityMetadataManager entityMetadataManager, [NotNullWhen(true)] out InstalledBatteryEntity? installedBattery)
    {
        if (energyMixin.battery == null)
        {
            installedBattery = null;
            return false;
        }

        Component battery = (Component)energyMixin.battery;
        if (!battery.TryGetIdOrWarn(out NitroxId batteryId))
        {
            installedBattery = null;
            return false;
        }

        TechType techType = battery.TryGetComponent(out Pickupable pickupable) ? pickupable.GetTechType() : CraftData.GetTechType(battery.gameObject);
        if (techType == TechType.None)
        {
            Log.Warn($"[{nameof(BatteryChildEntityHelper)}] Could not determine TechType for battery {batteryId}, falling back to {energyMixin.defaultBattery}");
            techType = energyMixin.defaultBattery;
        }

        string energyMixinPath = energyMixin.gameObject.GetHierarchyPath(parentObject);
        string storageRootPath = energyMixin.storageRoot.gameObject.GetHierarchyPath(parentObject);
        Optional<EntityMetadata> metadata = entityMetadataManager.Extract(battery.gameObject);
        installedBattery = new InstalledBatteryEntity(energyMixinPath, storageRootPath, batteryId, techType.ToDto(), metadata.OrNull(), parentId, []);
        return true;
    }

    public static void TryPopulateWithInstalledBattery(this IList<Entity> toPopulate, GameObject gameObject, NitroxId parentId, EntityMetadataManager entityMetadataManager)
    {
        if (gameObject.TryGetComponent(out EnergyMixin energyMixin))
        {
            toPopulate.PopulateWithInstalledBattery(energyMixin, parentId, gameObject, entityMetadataManager);
        }
    }

    public static void PopulateWithInstalledBattery(this IList<Entity> toPopulate, EnergyMixin energyMixin, NitroxId parentId, GameObject parentObject, EntityMetadataManager entityMetadataManager)
    {
        if (TryBuildInstalledBatteryEntity(energyMixin, parentId, parentObject, entityMetadataManager, out InstalledBatteryEntity? installedBattery))
        {
            toPopulate.Add(installedBattery);
        }
    }
}
