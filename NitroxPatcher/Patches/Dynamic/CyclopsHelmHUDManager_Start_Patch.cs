using System.Reflection;
using NitroxClient.MonoBehaviours.Cyclops;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Initializes the Cyclops helm HUD as visible on spawn (including for passengers) and syncs the engine toggle animator once
/// instead of triggering it every frame in <see cref="CyclopsHelmHUDManager.Update"/>.
/// </summary>
public sealed partial class CyclopsHelmHUDManager_Start_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((CyclopsHelmHUDManager t) => t.Start());

    public static void Postfix(CyclopsHelmHUDManager __instance)
    {
        if (__instance.GetComponentInParent<VirtualCyclops>())
        {
            return;
        }

        __instance.hudActive = true;
        __instance.canvasGroup.interactable = __instance.hornObject.activeSelf;

        if (__instance.subLiveMixin.IsAlive())
        {
            __instance.engineToggleAnimator.SetTrigger(__instance.motorMode.engineOn ? "EngineOn" : "EngineOff");
        }
    }
}
