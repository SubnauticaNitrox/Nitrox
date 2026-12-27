using System;
using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Battery_charge_set_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Property((Battery t) => t.charge).SetMethod;

    public static void Prefix(Battery __instance, out float __state)
    {
        __state = __instance.charge;
    }

    public static void Postfix(Battery __instance, float __state)
    {
        // Broadcast update once per integer change, or when depleting to exact 0
        bool crossedInteger = Math.Abs(Math.Floor(__state) - Math.Floor(__instance.charge)) > 0d;
        bool hitZero = __instance.charge <= 0f && __state > 0f;
        if ((crossedInteger || hitZero) && __instance.TryGetNitroxId(out NitroxId id))
        {
            Resolve<Entities>().EntityMetadataChangedThrottled(__instance, id);
        }
    }
}
