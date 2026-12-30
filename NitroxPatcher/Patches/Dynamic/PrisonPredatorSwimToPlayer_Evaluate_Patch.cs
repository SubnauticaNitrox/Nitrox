using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class PrisonPredatorSwimToPlayer_Evaluate_Patch : NitroxPatch, IDynamicPatch
{
    internal static readonly MethodInfo TARGET_METHOD = Reflect.Method((PrisonPredatorSwimToPlayer t) => t.Evaluate(default(Creature), default(float)));

    /// <summary>
    /// Replace all the method with our custom <see cref="EvaluatePriority(PrisonPredatorSwimToPlayer, Creature, float)" />.
    ///
    /// Original method hardcodes Player.main usage and doesn't use any "GameObject" or Target abstraction as in other <see cref="CreatureAction"/>.
    /// So we need to rewrite <see cref="PrisonPredatorSwimToPlayer.Evaluate(Creature, float)"/> to work with <see cref="PrisonPredatorSwimToPlayer.Perform(Creature, float, float)"/>.
    /// </summary>
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        yield return new CodeInstruction(OpCodes.Ldarg_0);
        yield return new CodeInstruction(OpCodes.Ldarg_1);
        yield return new CodeInstruction(OpCodes.Ldarg_2);
        yield return new CodeInstruction(OpCodes.Call, Reflect.Method(() => EvaluatePriority(default, default, default)));
        yield return new CodeInstruction(OpCodes.Ret);
    }

    public static float EvaluatePriority(PrisonPredatorSwimToPlayer instance, Creature creature, float time)
    {
        if (time < instance.timeStopSwim + instance.pauseInterval)
        {
            return 0f;
        }

        // Kept verbatim from vanilla Subnautica's PrisonPredatorSwimToPlayer.Evaluate
        if (time < instance.timeStartSwim + instance.maxDuration)
        {
            return 0f;
        }

        return GetNearestTarget(instance, creature) ? instance.GetEvaluatePriority() : 0f;
    }

    internal static GameObject? GetNearestTarget(PrisonPredatorSwimToPlayer creatureAction, Creature creature)
    {
        return EcoRegionManager.main.FindNearestTarget(
            RemotePlayer.PLAYER_ECO_TARGET_TYPE,
            creatureAction.transform.position,
            ecoTarget => IsTargetValid(creatureAction, creature, ecoTarget),
            maxRings: 2
        )?.GetGameObject();
    }

    private static bool IsTargetValid(PrisonPredatorSwimToPlayer instance, Creature creature, IEcoTarget ecoTarget)
    {
        GameObject target = ecoTarget.GetGameObject();
        if (!target)
        {
            return false;
        }

        if (Player.main && target == Player.main.gameObject && !Player.main.CanBeAttacked())
        {
            return false;
        }

        if (target.TryGetComponent(out RemotePlayerIdentifier remotePlayerIdentifier) && !remotePlayerIdentifier.RemotePlayer.CanBeAttacked())
        {
            return false;
        }

        float distance = Vector3.Distance(target.transform.position, instance.transform.position);
        if (distance > instance.maxDistance || distance < instance.minDistance)
        {
            return false;
        }

        return creature.GetCanSeeObject(target);
    }
}
