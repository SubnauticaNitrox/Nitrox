using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Gives every battery spawned through <see cref="EnergyMixin.SpawnBatteryAsync"/> (crafting and time capsules) a NitroxId.
/// </summary>
public sealed partial class EnergyMixin_SpawnBatteryAsync_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = AccessTools.EnumeratorMoveNext(Reflect.Method((EnergyMixin t) => t.SpawnBatteryAsync(default, default, default)));

    /*
     * MODIFIED:
     * component.charge = Mathf.Clamp01(normalizedCharge) * component.capacity;
     * EnergyMixin_SpawnBatteryAsync_Patch.GenerateNitroxId(gameObject);      <---- INSERTED LINE
     * result.Set(gameObject);
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward([
                                                new CodeMatch(OpCodes.Callvirt, Reflect.Property((IBattery t) => t.charge).SetMethod)
                                            ])
                                            .Advance(1)
                                            .Insert([
                                                new CodeInstruction(OpCodes.Ldloc_2),
                                                new CodeInstruction(OpCodes.Call, ((Action<GameObject>)GenerateNitroxId).Method)
                                            ])
                                            .InstructionEnumeration();
    }

    public static void GenerateNitroxId(GameObject gameObject)
    {
        NitroxEntity.GenerateNewId(gameObject);
    }
}
