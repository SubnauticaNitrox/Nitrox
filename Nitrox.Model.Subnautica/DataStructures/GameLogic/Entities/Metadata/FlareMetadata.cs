using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable, DataContract]
public class FlareMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public float EnergyLeft { get; }

    [DataMember(Order = 2)]
    public bool HasBeenThrown { get; }

    [DataMember(Order = 3)]
    public float? FlareActivateTime { get; }

    /// <summary>
    ///     Real time elapsed when <see cref="EnergyLeft" /> was read. Only set for a lit flare.
    /// </summary>
    [DataMember(Order = 4)]
    public double? RealTimeElapsed { get; }

    [IgnoreConstructor]
    protected FlareMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public FlareMetadata(float energyLeft, bool hasBeenThrown, float? flareActivateTime, double? realTimeElapsed)
    {
        EnergyLeft = energyLeft;
        HasBeenThrown = hasBeenThrown;
        FlareActivateTime = flareActivateTime;
        RealTimeElapsed = realTimeElapsed;
    }

    public override string ToString()
    {
        return $"[FlareMetadata EnergyLeft: {EnergyLeft}, HasBeenThrown: {HasBeenThrown}, FlareActivateTime: {FlareActivateTime}, RealTimeElapsed: {RealTimeElapsed}]";
    }
}
