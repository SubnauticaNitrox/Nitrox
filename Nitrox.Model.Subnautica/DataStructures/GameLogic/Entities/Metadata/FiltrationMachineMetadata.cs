using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable]
[DataContract]
public class FiltrationMachineMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float TimeRemainingWaterSeconds { get; }

    [DataMember(Order = 2)]
    public float TimeRemainingSaltSeconds { get; }

    [IgnoreConstructor]
    protected FiltrationMachineMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public FiltrationMachineMetadata(float timeRemainingWaterSeconds, float timeRemainingSaltSeconds)
    {
        TimeRemainingWaterSeconds = timeRemainingWaterSeconds;
        TimeRemainingSaltSeconds = timeRemainingSaltSeconds;
    }

    public override string ToString()
    {
        return $"[{nameof(FiltrationMachineMetadata)} {nameof(TimeRemainingWaterSeconds)}: {TimeRemainingWaterSeconds}, {nameof(TimeRemainingSaltSeconds)}: {TimeRemainingSaltSeconds}]";
    }
}
