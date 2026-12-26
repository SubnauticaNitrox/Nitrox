using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class ReaperLeviathanReleaseVehicle(NitroxId reaperLeviathanId) : Packet
{
    public NitroxId ReaperLeviathanId { get; } = reaperLeviathanId;
}
