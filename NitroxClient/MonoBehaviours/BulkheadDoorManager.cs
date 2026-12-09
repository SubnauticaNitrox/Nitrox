using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// Saves the bulkhead doors NitroxEntity of a <see cref="Base"/> to assign them back after each <see cref="Base.RebuildGeometry"/>.
/// </summary>
/// <remarks>
/// Doors are created by <see cref="Base.BuildCorridorGeometry"/> and have no identity of their own, unlike wreck doors which are spawned from server entities.
/// The game identifies a door by the <see cref="Base.Face"/> it sits on, so we do the same. The face cell is stored relative to the anchor
/// (see <see cref="Base.anchor"/>) so that it stays valid when the base grows.
/// </remarks>
public class BulkheadDoorManager : MonoBehaviour
{
    private Base @base;
    private readonly Dictionary<NitroxBaseFace, BulkheadDoorEntity> doorsByFace = new();
    public BulkheadDoorEntity LatestRegisteredDoor { get; private set; }

    public void Awake()
    {
        if (!TryGetComponent(out @base))
        {
            Log.Error($"Tried adding a {nameof(BulkheadDoorManager)} to a GameObject that isn't a base, deleting it.");
            Destroy(this);
            return;
        }
        @base.onPostRebuildGeometry += OnPostRebuildGeometry;
    }

    public void OnDestroy()
    {
        if (@base)
        {
            @base.onPostRebuildGeometry -= OnPostRebuildGeometry;
        }
    }

    private void OnPostRebuildGeometry(Base _)
    {
        foreach (BulkheadDoorEntity entity in doorsByFace.Values)
        {
            AssignNitroxEntityToDoor(entity);
        }
    }

    /// <param name="gridFace">Face of the door in the base's current grid</param>
    /// <returns>The door's GameObject if it was found</returns>
    public Optional<GameObject> RegisterDoor(Base.Face gridFace, NitroxId doorId)
    {
        @base.TryGetNitroxId(out NitroxId baseId);
        Base.Face anchoredFace = gridFace;
        anchoredFace.cell -= @base.GetAnchor();
        NitroxBaseFace face = anchoredFace.ToDto();

        BulkheadDoorEntity entity = new(doorId, baseId, face, new BulkheadDoorMetadata(IsOpened(face)));
        doorsByFace[face] = entity;
        LatestRegisteredDoor = entity;
        return Optional.OfNullable(AssignNitroxEntityToDoor(entity));
    }

    /// <param name="face">Anchor-relative face of the door</param>
    /// <returns>The id of the removed door, or null if there was none on this face</returns>
    public NitroxId DeregisterDoor(NitroxBaseFace face)
    {
        if (doorsByFace.TryGetValue(face, out BulkheadDoorEntity entity))
        {
            doorsByFace.Remove(face);
            return entity.Id;
        }
        return null;
    }

    /// <summary>
    /// Replaces the registered doors by the provided ones, and applies their state.
    /// </summary>
    public void LoadDoors(IEnumerable<BulkheadDoorEntity> doorEntities)
    {
        doorsByFace.Clear();
        foreach (BulkheadDoorEntity entity in doorEntities)
        {
            doorsByFace[entity.Face] = entity;

            GameObject doorObject = AssignNitroxEntityToDoor(entity);
            if (doorObject && doorObject.TryGetComponent(out BulkheadDoor door) &&
                entity.Metadata is BulkheadDoorMetadata metadata && door.opened != metadata.Opened)
            {
                using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
                {
                    door.SetState(metadata.Opened);
                }
            }
        }
    }

    /// <returns>The registered doors still having a bulkhead on their face, with their current state</returns>
    public List<BulkheadDoorEntity> GetSavedDoors()
    {
        List<BulkheadDoorEntity> savedDoors = doorsByFace.Values.Where(entity => IsBulkhead(entity.Face)).ToList();
        foreach (BulkheadDoorEntity entity in savedDoors)
        {
            entity.Metadata = new BulkheadDoorMetadata(IsOpened(entity.Face));
        }
        return savedDoors;
    }

    private GameObject AssignNitroxEntityToDoor(BulkheadDoorEntity entity)
    {
        Transform faceObject = @base.FindFaceObject(ToBaseFace(entity.Face));
        if (!faceObject || !faceObject.TryGetComponentInChildren(out BulkheadDoor door, true))
        {
            return null;
        }

        NitroxEntity.SetNewId(door.gameObject, entity.Id);
        return door.gameObject;
    }

    private bool IsBulkhead(NitroxBaseFace face) => Base.IsBulkhead(@base.GetFace(ToBaseFace(face)));

    private bool IsOpened(NitroxBaseFace face) => @base.GetFace(ToBaseFace(face)) == Base.FaceType.BulkheadOpened;

    private Base.Face ToBaseFace(NitroxBaseFace face)
    {
        Base.Face baseFace = face.ToUnity();
        baseFace.cell += @base.GetAnchor();
        return baseFace;
    }

    public static void RestoreDoors(IEnumerable<BulkheadDoorEntity> doorEntities, Base @base)
    {
        BulkheadDoorManager manager = @base.gameObject.EnsureComponent<BulkheadDoorManager>();
        manager.LoadDoors(doorEntities);
    }
}
