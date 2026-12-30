using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Disables high precision physics because player movements in Cyclops runs in <c>Update()</c> against the static <c>VirtualCyclops</c>,
/// and the real Cyclops carries the parented player smoothly via interpolation.
/// </summary>
/// <remarks>
/// Subnautica enables high precision physics any time the local player is in a moving cyclops and is not piloting it.
/// </remarks>
public sealed partial class Player_RequiresHighPrecisionPhysics_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Player t) => t.RequiresHighPrecisionPhysics());

    public static bool Prefix()
    {
        return false;
    }
}
