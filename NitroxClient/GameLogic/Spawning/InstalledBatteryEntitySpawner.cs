using System.Collections;
using System.Diagnostics.CodeAnalysis;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Helper;
using NitroxClient.GameLogic.Spawning.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.GameLogic.Spawning.WorldEntities;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning;

public class InstalledBatteryEntitySpawner(EntityMetadataManager entityMetadataManager) : SyncEntitySpawner<InstalledBatteryEntity>
{
    private readonly EntityMetadataManager entityMetadataManager = entityMetadataManager;

    protected override IEnumerator SpawnAsync(InstalledBatteryEntity entity, TaskResult<Optional<GameObject>> result)
    {
        if (!CanSpawn(entity, out EnergyMixin? energyMixin, out string? errorLog))
        {
            Log.Error(errorLog);
            result.Set(Optional.Empty);
            yield break;
        }

        TaskResult<GameObject> prefabResult = new();
        yield return DefaultWorldEntitySpawner.RequestPrefab(entity.TechType.ToUnity(), prefabResult);
        GameObject gameObject = GameObjectExtensions.InstantiateWithId(prefabResult.Get(), entity.Id);

        SetupObject(entity, gameObject, energyMixin);

        result.Set(gameObject);
    }

    protected override bool SpawnSync(InstalledBatteryEntity entity, TaskResult<Optional<GameObject>> result)
    {
        if (!DefaultWorldEntitySpawner.TryGetCachedPrefab(out GameObject prefab, entity.TechType.ToUnity()))
        {
            return false;
        }
        if (!CanSpawn(entity, out EnergyMixin? energyMixin, out string? errorLog))
        {
            Log.Error(errorLog);
            return true;
        }

        GameObject gameObject = GameObjectExtensions.SpawnFromPrefab(prefab, entity.Id);

        SetupObject(entity, gameObject, energyMixin);

        result.Set(gameObject);
        return true;
    }

    protected override bool SpawnsOwnChildren(InstalledBatteryEntity entity) => false;

    private static bool CanSpawn(InstalledBatteryEntity entity, [NotNullWhen(true)] out EnergyMixin? energyMixin, [NotNullWhen(false)] out string? errorLog)
    {
        if (!NitroxEntity.TryGetObjectFrom(entity.ParentId, out GameObject parentObject))
        {
            energyMixin = null;
            errorLog = $"Unable to find parent to install battery {entity}";
            return false;
        }

        if (!BatteryChildEntityHelper.TryFindEnergyMixin(parentObject, entity.EnergyMixinPath, entity.StorageRootPath, out energyMixin))
        {
            errorLog = $"Unable to find EnergyMixin at '{entity.EnergyMixinPath}' for storageRoot '{entity.StorageRootPath}' on parent {parentObject.name} to install battery {entity}";
            return false;
        }

        errorLog = null;
        return true;
    }

    private void SetupObject(InstalledBatteryEntity entity, GameObject gameObject, EnergyMixin energyMixin)
    {
        energyMixin.Initialize();
        energyMixin.RestoreBattery();

        // Apply metadata before AddItem so a 0% battery doesn't fire EnergyMixin.NotifyPowered(true)
        // (fresh prefabs deserialize to full charge in Battery.OnAfterDeserialize).
        // Keep newerMetadataById intact so Entities.OnEntitySpawned doesn't revert to stale entity.Metadata.
        entityMetadataManager.ApplyMetadata(gameObject, entity.Metadata, consumeNewer: false);

        using (PacketSuppressor<EntityReparented>.Suppress())
        using (PacketSuppressor<EntitySpawnedByClient>.Suppress())
        using (PacketSuppressor<EntityDestroyed>.Suppress())
        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            energyMixin.batterySlot.AddItem(new InventoryItem(gameObject.GetComponent<Pickupable>()));
        }
    }
}
