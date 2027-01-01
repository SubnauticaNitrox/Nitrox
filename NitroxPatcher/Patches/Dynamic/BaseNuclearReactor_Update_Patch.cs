using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Lets only the player simulating the base run the reactor, as it also uses up its fuel.
/// </summary>
public sealed partial class BaseNuclearReactor_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BaseNuclearReactor t) => t.Update());

    public static bool Prefix(BaseNuclearReactor __instance)
    {
        return !__instance.IsPowerSimulatedElsewhere();
    }
}
