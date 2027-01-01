using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// A craft only happens on the client of the player who clicked, so the one simulating the base, the Cyclops or the Lifepod is asked to pay for it.
/// </summary>
public sealed partial class CrafterLogic_ConsumeEnergy_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method(() => CrafterLogic.ConsumeEnergy(default, default));

    public static bool Prefix(PowerRelay powerRelay, float amount, ref bool __result)
    {
        if (!GameModeUtils.RequiresPower() || !powerRelay || !powerRelay.TryGetPowerOwnerNitroxId(out NitroxId ownerId) ||
            Resolve<SimulationOwnership>().HasAnyLockType(ownerId))
        {
            return true;
        }

        __result = powerRelay.GetPower() >= amount;
        if (__result)
        {
            Resolve<IPacketSender>().Send(new PowerConsumed(ownerId, amount));
        }
        return false;
    }
}
