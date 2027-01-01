using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;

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
        if (FiltrationMachine_Spawn_Patch.Running)
        {
            // ItemContainers.BroadcastItemAdd spawns an item with an unknown id in its container
            NitroxEntity.GenerateNewId(__instance.gameObject);
            return;
        }
        Resolve<Items>().PickedUpByPlayer(__instance.gameObject, __instance.GetTechType());
    }
}

