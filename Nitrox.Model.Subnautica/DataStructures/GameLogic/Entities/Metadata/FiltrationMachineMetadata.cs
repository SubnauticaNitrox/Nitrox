using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable]
[DataContract]
public class FiltrationMachineMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float TimeRemainingWater { get; }

    [DataMember(Order = 2)]
    public float TimeRemainingSalt { get; }

    [IgnoreConstructor]
    protected FiltrationMachineMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public FiltrationMachineMetadata(float timeRemainingWater, float timeRemainingSalt)
    {
        TimeRemainingWater = timeRemainingWater;
        TimeRemainingSalt = timeRemainingSalt;
    }

    public override string ToString()
    {
        return $"[{nameof(FiltrationMachineMetadata)} {nameof(TimeRemainingWater)}: {TimeRemainingWater}, {nameof(TimeRemainingSalt)}: {TimeRemainingSalt}]";
    }
}
