using System.Collections;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Abstract;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.CinematicController;
using NitroxClient.Unity.Helper;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.WorldEntities;

public class VehicleEntitySpawner : EntitySpawner<VehicleEntity>
{
    // Mobile Vehicle Bays are GlobalRootEntities, so they are always spawned regardless of distance.
    // Skip the constructor animation and build bot FX beyond this range since the player won't see them.
    private const float ALLOWED_CONSTRUCTOR_DISTANCE = 100.0f;

    protected override IEnumerator SpawnAsync(VehicleEntity vehicleEntity, TaskResult<Optional<GameObject>> result)
    {
        bool withinConstructorSpawnWindow = (DayNightCycle.main.timePassedAsFloat - vehicleEntity.ConstructionTime) < GetCraftDuration(vehicleEntity.TechType.ToUnity());
        Optional<GameObject> parent = vehicleEntity.ParentId != null ? NitroxEntity.GetObjectFrom(vehicleEntity.ParentId) : Optional.Empty;

        if (withinConstructorSpawnWindow && NitroxEntity.TryGetComponentFrom(vehicleEntity.SpawnerId, out Constructor constructor))
        {
            float distance = (constructor.transform.position - Player.main.transform.position).magnitude;

            if (distance <= ALLOWED_CONSTRUCTOR_DISTANCE)
            {
                yield return SpawnViaConstructor(vehicleEntity, constructor, result);
                yield break;
            }
        }

        yield return SpawnInWorld(vehicleEntity, result, parent);
    }

    protected override bool SpawnsOwnChildren(VehicleEntity entity) => false;

    private static IEnumerator SpawnInWorld(VehicleEntity vehicleEntity, TaskResult<Optional<GameObject>> result, Optional<GameObject> parent)
    {
        TechType techType = vehicleEntity.TechType.ToUnity();
        bool isCyclops = techType == TechType.Cyclops;
        TaskResult<GameObject> gameObjectResult = new();
        yield return InstantiateVehicle(techType, vehicleEntity.Transform.Position.ToUnity(), vehicleEntity.Transform.Rotation.ToUnity(), gameObjectResult);

        GameObject gameObject = gameObjectResult.Get();
        if (!isCyclops && gameObject.TryGetComponent(out Vehicle vehicle))
        {
            vehicle.LazyInitialize();
        }

        AddCinematicControllers(gameObject);

        gameObject.SetActive(true);
        gameObject.SendMessage("StartConstruction", SendMessageOptions.DontRequireReceiver);

        if (isCyclops)
        {
            // Keep registration from SubConsoleCommand.OnSubPrefabLoaded while dropping NotifyCraftEnd
            // (batteries are spawned from the synced child entities instead)
            LargeWorldEntity.Register(gameObject);
        }

        Rigidbody rigidBody = gameObject.RequireComponent<Rigidbody>();
        rigidBody.isKinematic = false;

        yield return Yielders.WaitForEndOfFrame;

        RemoveConstructionAnimations(gameObject);

        yield return Yielders.WaitForEndOfFrame;

        NitroxEntity.SetNewId(gameObject, vehicleEntity.Id);

        if (vehicleEntity.Metadata is CyclopsMetadata cyclopsMetadata && cyclopsMetadata.IsDestroyed)
        {
            // Swap to destroyed look without triggering animations / effects
            gameObject.BroadcastMessage("SwapToDamagedModels");
            gameObject.BroadcastMessage("OnKill");
            gameObject.BroadcastMessage("CyclopsDeathEvent", SendMessageOptions.DontRequireReceiver);
        }

        if (parent.HasValue)
        {
            DockVehicle(gameObject, parent.Value);
        }

        // While spawning a vehicle, we want to make sure that it doesn't free fall as if it was just built by a constructor
        if (gameObject.TryGetComponent(out vehicle))
        {
            vehicle.constructionFallOverride = false;
        }

        result.Set(gameObject);
    }

    private static IEnumerator InstantiateVehicle(TechType techType, Vector3 position, Quaternion rotation, TaskResult<GameObject> result)
    {
        GameObject prefab = null;
        if (techType == TechType.Cyclops)
        {
            LightmappedPrefabs.main.RequestScenePrefab("cyclops", (go) => prefab = go);
            yield return new WaitUntil(() => prefab != null);
        }
        else
        {
            CoroutineTask<GameObject> techPrefabCoroutine = CraftData.GetPrefabForTechTypeAsync(techType, false);
            yield return techPrefabCoroutine;
            prefab = techPrefabCoroutine.GetResult();
        }

        GameObject gameObject = Utils.SpawnPrefabAt(prefab, null, position);
        gameObject.transform.rotation = rotation;
        result.Set(gameObject);
    }

    /// <summary>
    /// Replicates <see cref="ConstructorInput.OnCraftingBeginAsync"/> without local-player side effects (closing the crafting menu, disengaging the constructor,
    /// <see cref="Story.ItemGoalTracker.OnConstruct"/>, or <see cref="CrafterLogic.NotifyCraftEnd"/>).
    /// </summary>
    private static IEnumerator SpawnViaConstructor(VehicleEntity vehicleEntity, Constructor constructor, TaskResult<Optional<GameObject>> result)
    {
        if (!constructor.deployed)
        {
            constructor.Deploy(true);
        }

        TechType techType = vehicleEntity.TechType.ToUnity();
        float craftDuration = GetCraftDuration(techType) - (DayNightCycle.main.timePassedAsFloat - vehicleEntity.ConstructionTime);

        ConstructorInput crafter = constructor.gameObject.RequireComponentInChildren<ConstructorInput>(true);

        Vector3 craftPosition = Vector3.zero;
        Quaternion craftRotation = Quaternion.identity;
        crafter.GetCraftTransform(techType, ref craftPosition, ref craftRotation);

        TaskResult<GameObject> gameObjectResult = new();
        yield return InstantiateVehicle(techType, craftPosition, craftRotation, gameObjectResult);
        GameObject constructedObject = gameObjectResult.Get();

        // Adapted from SubConsoleCommand.OnSubPrefabLoaded and ConstructorInput.OnCraftingBeginAsync (without NotifyCraftEnd)
        if (techType == TechType.Cyclops)
        {
            constructedObject.SetActive(true);
            constructedObject.SendMessage("StartConstruction", SendMessageOptions.DontRequireReceiver);
            FMODUWE.PlayOneShotImpl("event:/tools/constructor/spawn", craftPosition, 1f);
        }

        // Copied from ConstructorInput.OnCraftingBeginAsync. We intentionally drop:
        // - CrafterLogic.NotifyCraftEnd to not spawn local default batteries
        // - Story.ItemGoalTracker.OnConstruct since remote vehicle spawns shouldn't trigger local story goals
        VFXConstructing vfxConstructing = constructedObject.GetComponentInChildren<VFXConstructing>();
        if (vfxConstructing)
        {
            vfxConstructing.timeToConstruct = craftDuration;
            vfxConstructing.StartConstruction();
        }

        if (!constructedObject.GetComponentInChildren<BuildBotPath>())
        {
            new GameObject("ConstructorBeam").AddComponent<TwoPointLine>().Initialize(crafter.beamMaterial, crafter.transform, constructedObject.transform, 0.1f, 1f, craftDuration);
        }
        else
        {
            constructor.SendBuildBots(constructedObject);
        }

        LargeWorldEntity.Register(constructedObject);
        NitroxEntity.SetNewId(constructedObject, vehicleEntity.Id);
        AddCinematicControllers(constructedObject);

        result.Set(constructedObject);
    }

    /// <summary>
    ///   For scene objects like cyclops, PlayerCinematicController Start() will not be called to add Cinematic reference.
    /// </summary>
    private static void AddCinematicControllers(GameObject gameObject)
    {
        if (gameObject.GetComponent<MultiplayerCinematicReference>())
        {
            return;
        }

        PlayerCinematicController[] controllers = gameObject.GetComponentsInChildren<PlayerCinematicController>(true);

        if (controllers.Length == 0)
        {
            return;
        }

        MultiplayerCinematicReference reference = gameObject.AddComponent<MultiplayerCinematicReference>();

        foreach (PlayerCinematicController controller in controllers)
        {
            reference.AddController(controller);
        }
    }

    /// <summary>
    ///  When loading in vehicles, they still briefly have their blue crafting animation playing.  Force them to stop.
    /// </summary>
    private static void RemoveConstructionAnimations(GameObject gameObject)
    {
        VFXConstructing[] vfxConstructions = gameObject.GetComponentsInChildren<VFXConstructing>();

        foreach (VFXConstructing vfxConstructing in vfxConstructions)
        {
            vfxConstructing.EndGracefully();
        }
    }

    private static void DockVehicle(GameObject gameObject, GameObject parent)
    {
        Vehicle vehicle = gameObject.GetComponent<Vehicle>();

        if (!vehicle)
        {
            Log.Error($"Could not find vehicle component on docked vehicle {gameObject.name}");
            return;
        }

        VehicleDockingBay dockingBay = parent.GetComponentInChildren<VehicleDockingBay>(true);

        if (!dockingBay)
        {
            Log.Error($"Could not find VehicleDockingBay component on dock object {parent.name}");
            return;
        }

        dockingBay.DockVehicle(vehicle);
    }

    /// <summary>
    /// Hard coded build times from <see cref="ConstructorInput.Craft"/>.
    /// </summary>
    private static float GetCraftDuration(TechType techType)
    {
        return techType switch
        {
            TechType.Seamoth => 10f,
            TechType.Exosuit => 10f,
            TechType.Cyclops => 20f,
            TechType.RocketBase => 25f,
            _ => 10f,
        };
    }
}
