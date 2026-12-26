using System;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class VehicleUndocking(NitroxId vehicleId, NitroxId dockId, SessionId sessionId, bool isStarting, string launchAnimationName = null) : Packet
{
    public NitroxId VehicleId { get; } = vehicleId;
    public NitroxId DockId { get; } = dockId;
    public SessionId SessionId { get; } = sessionId;
    public bool IsStarting { get; } = isStarting;
    public string LaunchAnimationName { get; } = launchAnimationName;
}
