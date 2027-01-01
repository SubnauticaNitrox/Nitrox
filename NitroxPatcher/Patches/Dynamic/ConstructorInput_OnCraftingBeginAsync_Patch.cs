using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Syncs entities crafted from the Mobile Vehicle Bay.
/// </summary>
public sealed partial class ConstructorInput_OnCraftingBeginAsync_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = AccessTools.EnumeratorMoveNext(Reflect.Method((ConstructorInput t) => t.OnCraftingBeginAsync(default, default)));

    /*
     * MODIFIED:
     * CrafterLogic.NotifyCraftEnd(gameObject, techType);
     * ConstructorInput_OnCraftingBeginAsync_Patch.Callback(this, gameObject, techType);      <---- INSERTED LINE
     * ItemGoalTracker.OnConstruct(techType);
     *
     *
     * NB: We need to execute after NotifyCraftEnd which might spawn batteries
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward([
                                                new CodeMatch(OpCodes.Call, ((Action<GameObject, TechType>)CrafterLogic.NotifyCraftEnd).Method)
                                            ])
                                            .Advance(1)
                                            .Insert([
                                                new CodeInstruction(OpCodes.Ldloc_1),
                                                new CodeInstruction(OpCodes.Ldloc_2),
                                                new CodeInstruction(OpCodes.Ldarg_0),
                                                new CodeInstruction(OpCodes.Ldfld, TARGET_METHOD.DeclaringType.GetField("techType", BindingFlags.Instance | BindingFlags.Public)),
                                                new CodeInstruction(OpCodes.Call, ((Action<ConstructorInput, GameObject, TechType>)Callback).Method)
                                            ])
                                            .InstructionEnumeration();
    }

    public static void Callback(ConstructorInput constructor, GameObject constructedObject, TechType techType)
    {
        Resolve<MobileVehicleBay>().BeginCrafting(constructor, constructedObject, techType);
    }
}
