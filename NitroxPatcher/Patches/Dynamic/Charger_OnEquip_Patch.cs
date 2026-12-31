using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Opens the charger door and UI when a remote player inserts a battery or power cell.
/// </summary>
public sealed partial class Charger_OnEquip_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Charger t) => t.OnEquip(default, default));

    public static void Postfix(Charger __instance)
    {
        SyncOpenedState(__instance);
    }

    internal static void SyncOpenedState(Charger charger)
    {
        // Don't force any state if the current player has the charger menu open
        if (Inventory.main && Inventory.main.IsUsingStorage(charger.equipment))
        {
            return;
        }

        bool shouldOpen = charger.HasChargables();
        if (charger.opened == shouldOpen)
        {
            return;
        }

        charger.opened = shouldOpen;
        if (!shouldOpen)
        {
            charger.sequence.Reset();
        }
        charger.animator.SetBool(charger.animParamOpen, shouldOpen);
        charger.ToggleUI(shouldOpen);
    }
}
