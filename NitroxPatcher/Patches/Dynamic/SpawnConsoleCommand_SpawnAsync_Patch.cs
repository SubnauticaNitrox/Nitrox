using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Syncs "spawn" command.
/// </summary>
public sealed partial class SpawnConsoleCommand_SpawnAsync_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = AccessTools.EnumeratorMoveNext(Reflect.Method((SpawnConsoleCommand t) => t.SpawnAsync(default)));

    /*
     * MODIFIED:
     * GameObject gameObject = global::Utils.CreatePrefab(prefabForTechType, maxDist, i > 0);
     * LargeWorldEntity.Register(gameObject);
     * CrafterLogic.NotifyCraftEnd(gameObject, techType);
     * SpawnConsoleCommand_SpawnAsync_Patch.Callback(gameObject);      <---- INSERTED LINE
     * gameObject.SendMessage("StartConstruction", SendMessageOptions.DontRequireReceiver);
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
                                                new CodeInstruction(OpCodes.Dup),
                                                new CodeInstruction(OpCodes.Call, ((Action<GameObject>)Callback).Method)
                                            ])
                                            .InstructionEnumeration();
    }

    public static void Callback(GameObject gameObject)
    {
        Resolve<NitroxConsole>().Spawn(gameObject);
    }
}
