using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Pickupable_Pickup_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Pickupable p) => p.Pickup(default));

    public static void Prefix(Pickupable __instance)
    {
        if (EnergyMixin_Select_Patch.Running)
        {
            return;
        }
        Resolve<Items>().PickedUpByPlayer(__instance.gameObject, __instance.GetTechType());
    }
}

