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

    /// <summary>
    /// Energy made from the fuel in use. Only reactors have it.
    /// </summary>
    [DataMember(Order = 2)]
    public float ToConsume { get; }

    [IgnoreConstructor]
    protected PowerSourceMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public PowerSourceMetadata(float power, float toConsume = 0f)
    {
        Power = power;
        ToConsume = toConsume;
    }

    public override string ToString()
    {
        return $"[{nameof(PowerSourceMetadata)} {nameof(Power)}: {Power}, {nameof(ToConsume)}: {ToConsume}]";
    }
}
