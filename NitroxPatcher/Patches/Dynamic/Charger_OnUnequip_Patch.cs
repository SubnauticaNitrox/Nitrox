using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Closes the charger door and UI when a remote player removes the last battery or power cell.
/// </summary>
public sealed partial class Charger_OnUnequip_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Charger t) => t.OnUnequip(default, default));

    public static void Postfix(Charger __instance)
    {
        Charger_OnEquip_Patch.SyncOpenedState(__instance);
    }
}
