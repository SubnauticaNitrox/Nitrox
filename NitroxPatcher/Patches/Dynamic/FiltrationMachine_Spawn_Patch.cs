using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The game picks up new water or salt before putting it into the machine. That pickup must not be broadcast:
/// other players would still be spawning the item in this player's inventory when it is moved into the machine.
/// </summary>
public sealed partial class FiltrationMachine_Spawn_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((FiltrationMachine t) => t.Spawn(default));

    public static bool Running { get; private set; }

    public static void Prefix()
    {
        Running = true;
    }

    public static void Finalizer()
    {
        Running = false;
    }
}
