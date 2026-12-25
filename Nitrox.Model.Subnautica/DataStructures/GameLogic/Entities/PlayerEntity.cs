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
public class PlayerEntity : GlobalRootEntity
{
    [IgnoreConstructor]
    protected PlayerEntity()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    /// <remarks>
    ///     Used for deserialization.
    ///     <see cref="WorldEntity.SpawnedByServer" /> is set to true to prevent movement simulation
    /// </remarks>
    public PlayerEntity(NitroxTransform transform,
                        int level,
                        string? classId,
                        bool spawnedByServer,
                        NitroxId id,
                        NitroxTechType techType,
                        EntityMetadata? metadata,
                        NitroxId? parentId,
                        List<Entity> childEntities) :
        base(transform, level, classId, true, id, techType, metadata, parentId, childEntities)
    {
    }

    public override string ToString() => $"[{nameof(PlayerEntity)} {base.ToString()}]";
}
