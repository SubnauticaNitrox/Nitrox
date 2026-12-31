using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Battery_charge_set_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Property((Battery t) => t.charge).SetMethod;

    public static void Prefix(Battery __instance, out float __state)
    {
        __state = __instance._charge;
    }

    public static void Postfix(Battery __instance, float __state)
    {
        float current = __instance._charge;
        if (current == __state)
        {
            return;
        }

        // Broadcast update once per integer change, or when depleting to exact 0
        if ((CrossedInteger() || HitZero()) && __instance.TryGetNitroxId(out NitroxId id))
        {
            Resolve<Entities>().EntityMetadataChangedThrottled(__instance, id);
        }

        bool CrossedInteger() => (int)__state != (int)current;
        bool HitZero() => current <= 0f && __state > 0f;
    }
}
