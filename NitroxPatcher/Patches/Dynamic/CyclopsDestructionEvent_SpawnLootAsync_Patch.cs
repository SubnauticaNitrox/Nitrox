using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using NitroxPatcher.PatternMatching;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class CyclopsDestructionEvent_SpawnLootAsync_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = AccessTools.EnumeratorMoveNext(Reflect.Method((CyclopsDestructionEvent t) => t.SpawnLootAsync()));

    // Matches twice, once for scrap metal and once for computer chips
    public static readonly InstructionsPattern PATTERN = new(expectedMatches: 2)
    {
        { Reflect.Method(() => UnityEngine.Object.Instantiate(default(GameObject), default(Vector3), default(Quaternion))), "SpawnObject" }
    };

    public static IEnumerable<CodeInstruction> Transpiler(MethodBase original, IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions)
               .MatchStartForward(new CodeMatch(OpCodes.Switch))
               .InsertAndAdvance(new CodeInstruction(OpCodes.Call, Reflect.Method(() => TrampolineCallback(default))))
               .InstructionEnumeration()
               .InsertAfterMarker(PATTERN, "SpawnObject", [
                    new(OpCodes.Dup),
                    new(OpCodes.Ldloc_1),
                    new(OpCodes.Call, ((Action<GameObject, CyclopsDestructionEvent>)SpawnObjectCallback).Method)
                ]);
    }

    public static void SpawnObjectCallback(GameObject gameObject, CyclopsDestructionEvent __instance)
    {
        NitroxId lootId = NitroxEntity.GenerateNewId(gameObject);

        LargeWorldEntity largeWorldEntity = gameObject.GetComponent<LargeWorldEntity>();
        PrefabIdentifier prefabIdentifier = gameObject.GetComponent<PrefabIdentifier>();
        Pickupable pickupable = gameObject.GetComponent<Pickupable>();

        WorldEntity lootEntity = new(gameObject.transform.ToWorldDto(), (int)largeWorldEntity.cellLevel, prefabIdentifier.classId, false, lootId, pickupable.GetTechType().ToDto(), null, null, []);

        bool changesPosition = SimulationWhitelist.ShouldSimulateEntityMovement(lootEntity);
        Resolve<SimulationOwnership>().TakeOwnership(lootId, SimulationLockType.TRANSIENT, changesPosition);
        Resolve<Entities>().BroadcastEntitySpawnedByClient(lootEntity, false, true);
    }

    public static int TrampolineCallback(int originalIndex)
    {
        // Immediately return from iterator block if called from within CyclopsMetadataProcessor
        return PacketSuppressor<EntitySpawnedByClient>.IsSuppressed ? int.MaxValue : originalIndex;
    }
}
