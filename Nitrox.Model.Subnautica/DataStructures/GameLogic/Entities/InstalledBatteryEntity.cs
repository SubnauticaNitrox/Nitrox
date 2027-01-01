using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

[Serializable]
[DataContract]
public class InstalledBatteryEntity : Entity
{
    [DataMember(Order = 1)]
    public string EnergyMixinPath { get; set; }

    [DataMember(Order = 2)]
    public string StorageRootPath { get; set; }

    [IgnoreConstructor]
    protected InstalledBatteryEntity()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    /// <remarks>Used for deserialization</remarks>
    public InstalledBatteryEntity(string energyMixinPath, string storageRootPath, NitroxId id, NitroxTechType techType, EntityMetadata metadata, NitroxId parentId, List<Entity> childEntities)
    {
        EnergyMixinPath = energyMixinPath;
        StorageRootPath = storageRootPath;
        Id = id;
        TechType = techType;
        Metadata = metadata;
        ParentId = parentId;
        ChildEntities = childEntities;
    }

    public override string ToString()
    {
        return $"[{nameof(InstalledBatteryEntity)} {nameof(EnergyMixinPath)}: {EnergyMixinPath}, {nameof(StorageRootPath)}: {StorageRootPath} {base.ToString()}]";
    }
}
