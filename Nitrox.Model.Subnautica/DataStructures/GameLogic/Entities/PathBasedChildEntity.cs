using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

[Serializable]
[DataContract]
public class PathBasedChildEntity : Entity
{
    [DataMember(Order = 1)]
    public string Path { get; set; }

    [IgnoreConstructor]
    protected PathBasedChildEntity()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    /// <remarks>Used for deserialization</remarks>
    public PathBasedChildEntity(string path, NitroxId id, NitroxTechType techType, EntityMetadata metadata, NitroxId parentId, List<Entity> childEntities)
    {
        Path = path;
        Id = id;
        TechType = techType;
        Metadata = metadata;
        ParentId = parentId;
        ChildEntities = childEntities;
    }

    public PathBasedChildEntity(string path, NitroxId id, NitroxId parentId) : this(path, id, NitroxTechType.None, null, parentId, []) { }

    public override string ToString()
    {
        return $"[{nameof(PathBasedChildEntity)} {nameof(Path)}: {Path} {base.ToString()}]";
    }
}
