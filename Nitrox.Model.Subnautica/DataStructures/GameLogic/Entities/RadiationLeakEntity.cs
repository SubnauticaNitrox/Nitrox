using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

[Serializable, DataContract]
public class RadiationLeakEntity : GlobalRootEntity
{
    [DataMember(Order = 1)]
    public int ObjectIndex { get; set; }

    [IgnoreConstructor]
    protected RadiationLeakEntity()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public RadiationLeakEntity(NitroxId id, int objectIndex, RadiationMetadata metadata)
    {
        Id = id;
        ObjectIndex = objectIndex;
        Metadata = metadata;
        Transform = new();
        // Set to true to prevent movement simulation
        SpawnedByServer = true;
    }

    /// <remarks>
    /// Used for deserialization.
    /// <see cref="WorldEntity.SpawnedByServer"/> is set to true to prevent movement simulation
    /// </remarks>
    public RadiationLeakEntity(int objectIndex, NitroxTransform transform, int level, string classId, bool spawnedByServer, NitroxId id, NitroxTechType techType, EntityMetadata metadata, NitroxId parentId, List<Entity> childEntities) :
        base(transform, level, classId, true, id, techType, metadata, parentId, childEntities)
    {
        ObjectIndex = objectIndex;
    }
}
