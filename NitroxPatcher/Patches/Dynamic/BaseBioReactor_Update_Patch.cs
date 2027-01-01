using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Lets only the player simulating the base run the reactor, as it also uses up its fuel.
/// </summary>
public sealed partial class BaseBioReactor_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BaseBioReactor t) => t.Update());

    public static bool Prefix(BaseBioReactor __instance)
    {
        return !__instance.IsPowerSimulatedElsewhere();
    }
}
