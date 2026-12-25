using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

[Serializable]
[DataContract]
public class CellRootEntity : WorldEntity
{
    public static readonly string CLASS_ID = "55d7ab35-de97-4d95-af6c-ac8d03bb54ca";

    [IgnoreConstructor]
    protected CellRootEntity()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public CellRootEntity(NitroxVector3 localPosition, NitroxQuaternion localRotation, NitroxVector3 scale, NitroxTechType techType, int level, string classId, bool spawnedByServer, NitroxId id) :
        base(localPosition, localRotation, scale, techType, level, classId, spawnedByServer, id, null) { }

    /// <remarks>Used for deserialization</remarks>
    public CellRootEntity(NitroxTransform transform, int level, string classId, bool spawnedByServer, NitroxId id, NitroxTechType techType, EntityMetadata metadata, NitroxId parentId, List<Entity> childEntities) :
        base(transform, level, classId, spawnedByServer, id, techType, metadata, parentId, childEntities) { }

    public override string ToString()
    {
        return $"[CellRootEntity {base.ToString()}]";
    }
}
