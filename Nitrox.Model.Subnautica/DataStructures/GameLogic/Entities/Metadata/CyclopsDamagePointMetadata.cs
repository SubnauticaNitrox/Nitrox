using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable, DataContract]
public class CyclopsDamagePointMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float Health { get; set; }

    [IgnoreConstructor]
    protected CyclopsDamagePointMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public CyclopsDamagePointMetadata(float health)
    {
        Health = health;
    }

    public override string ToString()
    {
        return $"[{nameof(CyclopsDamagePointMetadata)} Health: {Health}]";
    }
}
