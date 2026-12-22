using System.Collections;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.WorldEntities;

public class ReefbackChildEntitySpawner : IWorldEntitySpawner, IWorldEntitySyncSpawner
{
    public IEnumerator SpawnAsync(WorldEntity entity, Optional<GameObject> parent, EntityCell cellRoot, TaskResult<Optional<GameObject>> result)
    {
        if (entity is not ReefbackChildEntity reefbackChildEntity)
        {
            yield break;
        }

        if (!VerifyCanSpawnOrError(reefbackChildEntity, out ReefbackLife parentReefbackLife))
        {
            yield break;
        }

        if (!DefaultWorldEntitySpawner.TryGetCachedPrefab(out GameObject prefab, classId: entity.ClassId))
        {
            TaskResult<GameObject> prefabResult = new();
            yield return DefaultWorldEntitySpawner.RequestPrefab(entity.ClassId, prefabResult);
            if (!prefabResult.Get())
            {
                Log.Error($"Couldn't find a prefab for {nameof(ReefbackChildEntity)} of ClassId {entity.ClassId}");
                yield break;
            }
            prefab = prefabResult.Get();
        }

        GameObject gameObject = GameObjectExtensions.InstantiateWithId(prefab, entity.Id);

        SetupObject(reefbackChildEntity, gameObject, parentReefbackLife);

        result.Set(Optional.Of(gameObject));
    }

    public bool SpawnSync(WorldEntity entity, Optional<GameObject> parent, EntityCell cellRoot, TaskResult<Optional<GameObject>> result)
    {
        if (entity is not ReefbackChildEntity reefbackChildEntity)
        {
            return true;
        }

        if (!VerifyCanSpawnOrError(reefbackChildEntity, out ReefbackLife parentReefbackLife))
        {
            return true;
        }

        if (!DefaultWorldEntitySpawner.TryGetCachedPrefab(out GameObject prefab, classId: entity.ClassId))
        {
            return false;
        }

        GameObject gameObject = GameObjectExtensions.InstantiateWithId(prefab, entity.Id);
        SetupObject(reefbackChildEntity, gameObject, parentReefbackLife);

        result.Set(gameObject);
        return true;
    }

    public bool SpawnsOwnChildren() => false;

    private static bool VerifyCanSpawnOrError(ReefbackChildEntity entity, out ReefbackLife parentReefbackLife)
    {
        if (NitroxEntity.TryGetComponentFrom(entity.ParentId, out parentReefbackLife))
        {
            return true;
        }
        Log.Error($"Could not find a valid parent with {nameof(ReefbackLife)} from Id: {entity.ParentId}");
        return false;
    }

    private static void SetupObject(ReefbackChildEntity entity, GameObject gameObject, ReefbackLife parentReefbackLife)
    {
        Transform transform = gameObject.transform;

        // We don't set the localScale because it is already correct from the prefab but the server doesn't know about it (which doesn't matter)
        Vector3 prefabScale = transform.localScale;
        // Apply local transform as a direct child of the Reefback
        transform.SetParent(parentReefbackLife.transform, false);
        transform.localPosition = entity.Transform.LocalPosition.ToUnity();
        transform.localRotation = entity.Transform.LocalRotation.ToUnity();

        // Positioning from ReefbackLife.SpawnPlants and ReefbackLife.SpawnCreatures
        // Then reparent to the actual corresponding slots' parent while keeping global transform which is now correct
        switch (entity.Type)
        {
            case ReefbackChildEntity.ReefbackChildType.PLANT:
                transform.SetParent(parentReefbackLife.plantSlots[0].parent, true);
                gameObject.AddComponent<ReefbackPlant>();
                break;

            case ReefbackChildEntity.ReefbackChildType.CREATURE:
                transform.SetParent(parentReefbackLife.creatureSlots[0].parent, true);
                gameObject.AddComponent<ReefbackCreature>();
                break;
        }

        transform.localScale = prefabScale;

        // Reefback children have a global position that gives them AbsoluteCellEntity that might differ from
        // their parent's, so just in case we mark them as OutOfCellEntity so server-side Player.CanSee returns true for them
        gameObject.EnsureComponent<OutOfCellEntity>().Init(entity.Id);
    }
}
