using System.Diagnostics.CodeAnalysis;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.Extensions;

public static class PowerExtensions
{
    /// <summary>
    /// Returns <c>true</c> with <paramref name="ownerNitroxId"/> being the NitroxId of the entity responsible for the power of <paramref name="component"/>
    /// if it can be found: what its power network ends at (a base, a Cyclops, the Lifepod, else the last transmitter or the lone panel itself).
    /// Else returns <c>false</c>.
    /// </summary>
    public static bool TryGetPowerOwnerNitroxId(this Component component, [NotNullWhen(true)] out NitroxId? ownerNitroxId)
    {
        if (component.TryGetComponentInParent(out PowerRelay relay, true))
        {
            return relay.GetEndpoint().TryGetNitroxId(out ownerNitroxId);
        }

        ownerNitroxId = null;
        return false;
    }

    /// <summary>
    /// Whether another player simulates the entity responsible for the power of <paramref name="component"/>, see <see cref="TryGetPowerOwnerNitroxId"/>.
    /// </summary>
    public static bool IsPowerSimulatedElsewhere(this Component component)
    {
        return component.TryGetPowerOwnerNitroxId(out NitroxId? ownerNitroxId) && !component.Resolve<SimulationOwnership>().HasAnyLockType(ownerNitroxId);
    }
}
