using System.Reflection;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Makes the laser cut FX start on the door instead of sweeping from the world origin.
/// </summary>
public sealed partial class LaserCutObject_OnEnable_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((LaserCutObject t) => t.OnEnable());

    public static void Postfix(LaserCutObject __instance)
    {
        // OnEnable runs before the door is moved into place, so the position it cached is wrong.
        // A zero position makes SetCutFxPosition snap to the current cut node instead of lerping to it.
        __instance.matchingNodePos = Vector3.zero;
    }
}
