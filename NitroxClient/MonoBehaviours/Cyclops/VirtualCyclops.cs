using System.Collections;
using System.Collections.Generic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.WorldEntities;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Cyclops;

/// <summary>
/// Script responsible for creating a virtual counterpart of every cyclops, which will always be horizontal and motionless so that simulated movement is always clear.
/// Contains a pawn for each player entering the regular cyclops.
/// </summary>
public partial class VirtualCyclops : MonoBehaviour
{
    public static VirtualCyclops Instance;
    public const string NAME = "VirtualCyclops";

    private readonly Dictionary<string, Openable> virtualOpenableByName = [];
    private readonly Dictionary<string, Openable> realOpenableByName = [];
    private readonly Dictionary<GameObject, GameObject> virtualConstructableByRealGameObject = [];
    public NitroxCyclops Cyclops;
    public Transform axis;

    public static void Initialize()
    {
        CreateVirtualCyclops();
        Multiplayer.OnAfterMultiplayerEnd += Dispose;
    }

    public static void Dispose()
    {
        Destroy(Instance.gameObject);
        Instance = null;
        ClearColliderCache();
        Multiplayer.OnAfterMultiplayerEnd -= Dispose;
    }

    public static IEnumerator InitializeConstructablesCache()
    {
        List<TechType> constructableTechTypes = [];
        CraftData.GetBuilderGroupTech(TechGroup.InteriorModules, constructableTechTypes, true);
        CraftData.GetBuilderGroupTech(TechGroup.Miscellaneous, constructableTechTypes, true);

        TaskResult<GameObject> result = new();
        foreach (TechType techType in constructableTechTypes)
        {
            yield return DefaultWorldEntitySpawner.RequestPrefab(techType, result);
            if (result.value && result.value.GetComponent<Constructable>())
            {
                GetOrCreateColliderTemplate(result.value, techType);
            }
        }
    }

    public void Populate()
    {
        foreach (Constructable constructable in Cyclops.GetComponentsInChildren<Constructable>(true))
        {
            ReplicateConstructable(constructable);
        }

        foreach (Openable openable in Cyclops.GetComponentsInChildren<Openable>(true))
        {
            openable.blocked = false;
            ReplicateOpening(openable, openable.isOpen, openable.animTime);
            realOpenableByName.Add(openable.name, openable);
        }
    }

    public void Depopulate()
    {
        foreach (GameObject virtualObject in virtualConstructableByRealGameObject.Values)
        {
            Destroy(virtualObject);
        }
        virtualConstructableByRealGameObject.Clear();

        foreach (Openable openable in realOpenableByName.Values)
        {
            openable.blocked = false;
        }
        realOpenableByName.Clear();
    }

    public void SetCurrentCyclops(NitroxCyclops nitroxCyclops)
    {
        if (Cyclops)
        {
            Cyclops.Virtual = null;
            Depopulate();
            Cyclops = null;
        }

        Cyclops = nitroxCyclops;
        if (Cyclops)
        {
            Populate();
        }
    }

    public void ReplicateOpening(Openable openable, bool openState, float duration)
    {
        if (virtualOpenableByName.TryGetValue(openable.name, out Openable virtualOpenable))
        {
            using (PacketSuppressor<OpenableStateChanged>.Suppress())
            {
                virtualOpenable.PlayOpenAnimation(openState, duration);
            }
        }
    }

    public void ReplicateBlock(Openable openable, bool blockState)
    {
        if (realOpenableByName.TryGetValue(openable.name, out Openable realOpenable))
        {
            realOpenable.blocked = blockState;
        }
    }

    public void ReplicateConstructable(Constructable constructable)
    {
        if (virtualConstructableByRealGameObject.ContainsKey(constructable.gameObject))
        {
            return;
        }
        GameObject colliderCopy = CreateColliderCopy(constructable.gameObject, constructable.techType, transform);

        virtualConstructableByRealGameObject.Add(constructable.gameObject, colliderCopy);
    }

    public void UnregisterConstructable(GameObject realObject)
    {
        if (virtualConstructableByRealGameObject.TryGetValue(realObject, out GameObject virtualConstructable))
        {
            Destroy(virtualConstructable);
            virtualConstructableByRealGameObject.Remove(realObject);
        }
    }
}
