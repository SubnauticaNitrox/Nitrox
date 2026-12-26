using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcasts early Reaper Leviathan vehicle releases triggered by electrical or poison damage.
/// </summary>
public sealed partial class ReaperLeviathan_OnTakeDamage_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((ReaperLeviathan t) => t.OnTakeDamage(default));

    public static void Prefix(ReaperLeviathan __instance, DamageInfo damageInfo, out bool __state)
    {
        __state = __instance.holdingVehicle && (damageInfo.type == DamageType.Electrical || damageInfo.type == DamageType.Poison);
    }

    public static void Postfix(ReaperLeviathan __instance, bool __state)
    {
        // Any client can broadcast this for now because receiving duplicate releases is harmless (ignored when not holding a vehicle).
        // Once creature health and damage are synced, this patch and packet can be removed in favor of damage sync triggering the release.
        if (__state && !__instance.holdingVehicle && __instance.TryGetNitroxId(out NitroxId reaperLeviathanId))
        {
            Resolve<IPacketSender>().Send(new ReaperLeviathanReleaseVehicle(reaperLeviathanId));
        }
    }
}
