using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class OxygenPipe_PlaceInWorld_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((OxygenPipe t) => t.PlaceInWorld(default));
    public static bool Running { private set; get; }

    public static void Prefix()
    {
        Running = true;
    }

    public static void Postfix(OxygenPipe pipe, bool __result)
    {
        if (__result)
        {
            Resolve<Items>().OxygenPipePlaced(pipe);
        }
    }

    public static void Finalizer()
    {
        Running = false;
    }
}
