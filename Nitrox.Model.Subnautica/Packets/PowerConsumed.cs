using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Asks the player simulating <see cref="PowerOwnerId" /> to pay for something that only happened on the sending client. Sending the charge
///     that is left would overwrite what the simulating client changed meanwhile.
/// </summary>
[Serializable]
public class PowerConsumed : Packet
{
    public NitroxId PowerOwnerId { get; }
    public float Amount { get; }

    public PowerConsumed(NitroxId powerOwnerId, float amount)
    {
        PowerOwnerId = powerOwnerId;
        Amount = amount;
    }
}
