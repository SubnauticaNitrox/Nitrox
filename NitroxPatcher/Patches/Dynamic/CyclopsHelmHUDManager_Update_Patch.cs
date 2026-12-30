using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class CyclopsHelmHUDManager_Update_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((CyclopsHelmHUDManager t) => t.Update());

    /*
     * 1) Fix for #2525: vanilla computes
     *        int num = Mathf.CeilToInt(subRoot.powerRelay.GetPower() / subRoot.powerRelay.GetMaxPower() * 100f);
     *    When all powercells are removed GetMaxPower() returns 0, so 0f / 0f is NaN and
     *    Mathf.CeilToInt(NaN) is int.MinValue, making the HUD read "-2147483648%".
     *    Clamp the result to a minimum of 0 so vanilla's own "{num}%" formatting renders "0%":
     *        int num = Mathf.Max(Mathf.CeilToInt(...), 0);
     * 2) Since hudActive stays true for passengers, replace:
     *        this.canvasGroup.interactable = true;
     *    with:
     *        this.canvasGroup.interactable = this.hornObject.activeSelf;
     *    (hornObject is only active while the local player is piloting).
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions)
            .MatchStartForward(new CodeMatch(OpCodes.Call, Reflect.Method(() => UnityEngine.Mathf.CeilToInt(default(float)))))
            .Advance(1)
            .InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_I4_0))
            .InsertAndAdvance(new CodeInstruction(OpCodes.Call, Reflect.Method(() => UnityEngine.Mathf.Max(default(int), default(int)))))
            .MatchStartForward(
                new CodeMatch(OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Callvirt, Reflect.Property((CanvasGroup t) => t.interactable).GetSetMethod())
            )
            .SetAndAdvance(OpCodes.Ldarg_0, null)
            .InsertAndAdvance(
                new CodeInstruction(OpCodes.Ldfld, Reflect.Field((CyclopsHelmHUDManager t) => t.hornObject)),
                new CodeInstruction(OpCodes.Callvirt, Reflect.Property((GameObject t) => t.activeSelf).GetGetMethod())
            )
            .InstructionEnumeration();
    }
}
