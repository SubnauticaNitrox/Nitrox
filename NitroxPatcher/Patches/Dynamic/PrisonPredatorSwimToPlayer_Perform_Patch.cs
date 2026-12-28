using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class PrisonPredatorSwimToPlayer_Perform_Patch : NitroxPatch, IDynamicPatch
{
    internal static readonly MethodInfo TARGET_METHOD = Reflect.Method((PrisonPredatorSwimToPlayer t) => t.Perform(default, default, default));

    /// <summary>
    /// Replace all the method with our custom <see cref="Perform(PrisonPredatorSwimToPlayer, Creature, float)"/>.
    ///
    /// Original method hardcodes Player.main usage and doesn't use any "GameObject" or Target abstraction as in other <see cref="CreatureAction"/>.
    /// So we need to rewrite <see cref="PrisonPredatorSwimToPlayer.Perform(Creature, float, float)"/> to query the nearest valid player via <see cref="PrisonPredatorSwimToPlayer_Evaluate_Patch.GetNearestTarget"/>.
    /// </summary>
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        yield return new CodeInstruction(OpCodes.Ldarg_0);
        yield return new CodeInstruction(OpCodes.Ldarg_1);
        yield return new CodeInstruction(OpCodes.Ldarg_2);
        yield return new CodeInstruction(OpCodes.Call, Reflect.Method(() => Perform(default, default, default)));
        yield return new CodeInstruction(OpCodes.Ret);
    }

    public static void Perform(PrisonPredatorSwimToPlayer instance, Creature creature, float time)
    {
        if (time <= instance.timeNextSwim)
        {
            return;
        }

        GameObject? target = PrisonPredatorSwimToPlayer_Evaluate_Patch.GetNearestTarget(instance, creature);
        if (target)
        {
            instance.timeNextSwim = time + instance.swimInterval;
            instance.swimBehaviour.SwimTo(target.transform.position, instance.swimVelocity);
        }
    }
}
