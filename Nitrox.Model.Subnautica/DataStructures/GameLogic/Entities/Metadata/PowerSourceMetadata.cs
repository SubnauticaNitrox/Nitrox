using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable]
[DataContract]
public class PowerSourceMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float Power { get; }

    [IgnoreConstructor]
    protected PowerSourceMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public PowerSourceMetadata(float power)
    {
        Power = power;
    }

    public override string ToString()
    {
        return $"[{nameof(PowerSourceMetadata)} {nameof(Power)}: {Power}]";
    }
}
