using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public sealed class UpdateBase : OrderedBuildPacket
{
    public NitroxId BaseId { get; }
    public NitroxId FormerGhostId { get; }
    public BaseData BaseData { get; set;  }
    public Entity BuiltPieceEntity { get; set; }
    public Dictionary<NitroxId, NitroxBaseFace> UpdatedChildren { get; set; }
    public Dictionary<NitroxId, NitroxInt3> UpdatedMoonpools { get; set; }
    public Dictionary<NitroxId, NitroxInt3> UpdatedMapRooms { get; set; }
    public Dictionary<NitroxId, NitroxBaseFace> UpdatedBulkheadDoors { get; set; }
    public (NitroxId, NitroxId) ChildrenTransfer { get; }

    public UpdateBase(NitroxId baseId, NitroxId formerGhostId, BaseData baseData, Entity builtPieceEntity,
                      Dictionary<NitroxId, NitroxBaseFace> updatedChildren, Dictionary<NitroxId, NitroxInt3> updatedMoonpools,
                      Dictionary<NitroxId, NitroxInt3> updatedMapRooms, Dictionary<NitroxId, NitroxBaseFace> updatedBulkheadDoors, (NitroxId, NitroxId) childrenTransfer, int operationId) : base(operationId)
    {
        BaseId = baseId;
        FormerGhostId = formerGhostId;
        BaseData = baseData;
        BuiltPieceEntity = builtPieceEntity;
        UpdatedChildren = updatedChildren;
        UpdatedMoonpools = updatedMoonpools;
        UpdatedMapRooms = updatedMapRooms;
        UpdatedBulkheadDoors = updatedBulkheadDoors;
        ChildrenTransfer = childrenTransfer;
    }

    public void Deflate()
    {
        BaseData = null;
        BuiltPieceEntity = null;
        UpdatedChildren = null;
        UpdatedMoonpools = null;
        UpdatedMapRooms = null;
        UpdatedBulkheadDoors = null;
    }
}
