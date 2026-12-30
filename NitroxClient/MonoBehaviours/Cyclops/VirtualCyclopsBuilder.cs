using System.Collections.Generic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Cyclops;

public partial class VirtualCyclops
{
    private static readonly Dictionary<TechType, GameObject> cacheColliderCopy = [];

    /// <summary>
    /// Builds a clean physics-only Virtual Cyclops shell directly from the scene prefab without instantiating or activating any gameplay scripts,
    /// audio, renderers, lights, canvases, or child rigidbodies.
    /// </summary>
    public static void CreateVirtualCyclops()
    {
        if (Instance)
        {
            return;
        }

        LightmappedPrefabs.main.RequestScenePrefab("cyclops", (cyclopsPrefab) =>
        {
            Vector3 position = Vector3.up * 500f;
            Quaternion rotation = Quaternion.identity;

            GameObject shell = new(NAME);
            shell.SetActive(false);
            shell.layer = cyclopsPrefab.layer;
            shell.tag = cyclopsPrefab.tag;
            shell.transform.SetPositionAndRotation(position, rotation);
            shell.transform.localScale = cyclopsPrefab.transform.localScale;

            Transform subAxis = cyclopsPrefab.GetComponent<SubRoot>().subAxis;
            Collider[] srcColliders = cyclopsPrefab.GetComponentsInChildren<Collider>(true);
            Openable[] srcOpenables = cyclopsPrefab.GetComponentsInChildren<Openable>(true);

            // 1. Collect only transforms needed by Colliders, Openables (and their rotateTargets), or subAxis.
            HashSet<Transform> selectedTransforms = [];
            AddWithAncestors(subAxis, cyclopsPrefab.transform, selectedTransforms);

            foreach (Collider col in srcColliders)
            {
                AddWithAncestors(col.transform, cyclopsPrefab.transform, selectedTransforms);
            }

            foreach (Openable op in srcOpenables)
            {
                AddWithAncestors(op.transform, cyclopsPrefab.transform, selectedTransforms);
                if (op.rotateTarget)
                {
                    AddWithAncestors(op.rotateTarget.transform, cyclopsPrefab.transform, selectedTransforms);
                }
            }

            // 2. Clone the pruned Transform hierarchy (preserving activeSelf, layer, tag, and local transform).
            Dictionary<Transform, Transform> transformMap = new(selectedTransforms.Count + 1)
            {
                [cyclopsPrefab.transform] = shell.transform
            };
            CloneSelectedChildren(cyclopsPrefab.transform, shell.transform, selectedTransforms, transformMap);

            // 3. Copy Colliders directly (avoids reflection and PhysicMaterial cloning from CopyComponent).
            Dictionary<Collider, Collider> colliderMap = [with(srcColliders.Length)];
            foreach (Collider srcCol in srcColliders)
            {
                GameObject dstGo = transformMap[srcCol.transform].gameObject;
                colliderMap[srcCol] = CopyCollider(srcCol, dstGo);
            }

            // 4. Add VirtualCyclops + frozen kinematic root Rigidbody.
            Instance = shell.AddComponent<VirtualCyclops>();
            Instance.axis = transformMap[subAxis];
            Rigidbody rb = shell.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.constraints = RigidbodyConstraints.FreezeAll;

            // 5. Recreate Openables with remapped references and cleared audio/messages.
            foreach (Openable srcOp in srcOpenables)
            {
                GameObject dstGo = transformMap[srcOp.transform].gameObject;
                Openable dstOp = dstGo.AddComponent<Openable>();
                dstOp.rotateTarget = srcOp.rotateTarget && transformMap.TryGetValue(srcOp.rotateTarget.transform, out Transform rotateTargetTransform) ? rotateTargetTransform.gameObject : dstGo;
                dstOp.openChecker = srcOp.openChecker && colliderMap.TryGetValue(srcOp.openChecker, out Collider openCheckerCollider) ? openCheckerCollider : null;
                dstOp.closeChecker = srcOp.closeChecker && colliderMap.TryGetValue(srcOp.closeChecker, out Collider closeCheckerCollider) ? closeCheckerCollider : null;
                dstOp.rotateAmount = srcOp.rotateAmount;
                dstOp.animTime = srcOp.animTime;
                dstOp.isOpen = srcOp.isOpen;
                dstOp.isLocked = srcOp.isLocked;
                dstOp.canLock = srcOp.canLock;
                // Clear the assets so they don't play
                dstOp.openSound = string.Empty;
                dstOp.closeSound = string.Empty;
                dstOp.cutOpenSound = string.Empty;
                dstOp.messageOnOpen = string.Empty;
                dstOp.enabled = srcOp.enabled;

                Instance.virtualOpenableByName.Add(dstOp.name, dstOp);
            }

            // 6. Activate once so Openable.Start() initializes openedRotation/closedRotation.
            shell.SetActive(true);
        });
    }

    /// <summary>
    /// Creates an empty shell simulating the presence of modules by copying its children containing a collider.
    /// </summary>
    public static GameObject CreateColliderCopy(GameObject realObject, TechType techType, Transform parent = null)
    {
        GameObject template = GetOrCreateColliderTemplate(realObject, techType);
        GameObject copyObject = Instantiate(template, parent, false);
        copyObject.transform.CopyLocals(realObject.transform);
        copyObject.SetActive(true);
        return copyObject;
    }

    private static GameObject GetOrCreateColliderTemplate(GameObject realObject, TechType techType)
    {
        if (cacheColliderCopy.TryGetValue(techType, out GameObject cached))
        {
            return cached;
        }

        // Kept inactive so the cached template stays out of PhysX until instantiated.
        GameObject colliderCopy = new($"{realObject.name}-collidercopy")
        {
            layer = realObject.layer,
            tag = realObject.tag
        };
        colliderCopy.SetActive(false);

        Collider[] srcColliders = realObject.GetComponentsInChildren<Collider>(true);
        HashSet<Transform> selectedTransforms = [];
        foreach (Collider col in srcColliders)
        {
            AddWithAncestors(col.transform, realObject.transform, selectedTransforms);
        }

        Dictionary<Transform, Transform> transformMap = new(selectedTransforms.Count + 1)
        {
            [realObject.transform] = colliderCopy.transform
        };
        CloneSelectedChildren(realObject.transform, colliderCopy.transform, selectedTransforms, transformMap);

        foreach (Collider srcCol in srcColliders)
        {
            CopyCollider(srcCol, transformMap[srcCol.transform].gameObject);
        }

        cacheColliderCopy.Add(techType, colliderCopy);
        return colliderCopy;
    }

    private static void ClearColliderCache()
    {
        foreach (GameObject template in cacheColliderCopy.Values)
        {
            if (template)
            {
                Destroy(template);
            }
        }
        cacheColliderCopy.Clear();
    }

    private static void AddWithAncestors(Transform current, Transform root, HashSet<Transform> selected)
    {
        while (current && current != root && selected.Add(current))
        {
            current = current.parent;
        }
    }

    private static void CloneSelectedChildren(Transform srcParent, Transform dstParent, HashSet<Transform> selected, Dictionary<Transform, Transform> map)
    {
        for (int i = 0; i < srcParent.childCount; i++)
        {
            Transform srcChild = srcParent.GetChild(i);
            if (!selected.Contains(srcChild))
            {
                continue;
            }

            GameObject dstChild = new(srcChild.name)
            {
                layer = srcChild.gameObject.layer,
                tag = srcChild.gameObject.tag
            };
            dstChild.SetActive(srcChild.gameObject.activeSelf);
            dstChild.transform.SetParent(dstParent, false);
            dstChild.transform.CopyLocals(srcChild);

            map[srcChild] = dstChild.transform;
            CloneSelectedChildren(srcChild, dstChild.transform, selected, map);
        }
    }

    private static Collider CopyCollider(Collider src, GameObject dstGo)
    {
        Collider dst = src switch
        {
            BoxCollider b => CopyBox(b, dstGo.AddComponent<BoxCollider>()),
            SphereCollider s => CopySphere(s, dstGo.AddComponent<SphereCollider>()),
            CapsuleCollider c => CopyCapsule(c, dstGo.AddComponent<CapsuleCollider>()),
            MeshCollider m => CopyMesh(m, dstGo.AddComponent<MeshCollider>()),
            _ => (Collider)src.CopyComponent(dstGo)
        };
        dst.enabled = src.enabled;
        dst.isTrigger = src.isTrigger;
        dst.sharedMaterial = src.sharedMaterial;
        dst.contactOffset = src.contactOffset;
        return dst;

        static BoxCollider CopyBox(BoxCollider s, BoxCollider d)
        {
            d.center = s.center;
            d.size = s.size;
            return d;
        }

        static SphereCollider CopySphere(SphereCollider s, SphereCollider d)
        {
            d.center = s.center;
            d.radius = s.radius;
            return d;
        }

        static CapsuleCollider CopyCapsule(CapsuleCollider s, CapsuleCollider d)
        {
            d.center = s.center;
            d.radius = s.radius;
            d.height = s.height;
            d.direction = s.direction;
            return d;
        }

        static MeshCollider CopyMesh(MeshCollider s, MeshCollider d)
        {
            d.cookingOptions = s.cookingOptions;
            d.convex = s.convex;
            d.sharedMesh = s.sharedMesh;
            return d;
        }
    }
}
