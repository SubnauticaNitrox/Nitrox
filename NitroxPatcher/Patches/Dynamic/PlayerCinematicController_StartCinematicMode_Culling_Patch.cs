using System.Reflection;
using NitroxClient.Unity.Helper;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Captures the animator's original culling mode before <see cref="PlayerCinematicController.StartCinematicMode"/> forces AlwaysAnimate.
/// </summary>
public sealed partial class PlayerCinematicController_StartCinematicMode_Culling_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo targetMethod = Reflect.Method((PlayerCinematicController t) => t.StartCinematicMode(default));

    public static void Prefix(PlayerCinematicController __instance)
    {
        if (!__instance.cinematicModeActive && (__instance.playInVr || !GameOptions.GetVrAnimationMode()))
        {
            AnimatorCullingOverride.Acquire(__instance.animator);
        }
    }
}
