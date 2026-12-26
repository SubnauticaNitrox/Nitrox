using System.Reflection;
using NitroxClient.Unity.Helper;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Restores the animator's original culling mode instead of letting <see cref="PlayerCinematicController.EndCinematicMode"/> force CullCompletely.
/// </summary>
public sealed partial class PlayerCinematicController_EndCinematicMode_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo targetMethod = Reflect.Method((PlayerCinematicController t) => t.EndCinematicMode());

    public static void Prefix(PlayerCinematicController __instance, out bool __state)
    {
        __state = __instance.cinematicModeActive;
    }

    public static void Postfix(PlayerCinematicController __instance, bool __state)
    {
        if (__state)
        {
            AnimatorCullingOverride.Restore(__instance.animator);
        }
    }
}
