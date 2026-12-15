using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// FPSInputModule re-selects the active group with lockMovement=false on every mouse press inside it.
/// Keeps the movement lock of the pause menu, which doesn't pause the game in multiplayer.
/// </summary>
public sealed partial class IngameMenu_OnReselect_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((uGUI_InputGroup t) => t.OnReselect(default(bool)));

    public static void Prefix(uGUI_InputGroup __instance, ref bool lockMovement)
    {
        if (__instance is IngameMenu)
        {
            lockMovement = true;
        }
    }
}
