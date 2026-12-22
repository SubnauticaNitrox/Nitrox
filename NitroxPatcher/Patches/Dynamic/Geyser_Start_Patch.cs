using System.Reflection;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Geyser_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Geyser t) => t.Start());

    public static void Postfix(Geyser __instance)
    {
        // Both FX prefabs (xGeyser_Warning, xGeyser_Eruption / xGeyserShort_Eruption) carry an enabled LargeWorldEntity at cellLevel=Near (0),
        // while Geyser sits at cellLevel=Medium (1). Normally their own LargeWorldEntity.Start() calls CellManager.UnregisterEntity(this)
        // (setting enabled = false), but OnEnable() runs synchronously inside Utils.SpawnZeroedAt during Geyser.Start().
        // So if LargeWorldEntityUpdater ticks their slice before their Start() runs, UpdateCell() re-parents them into a Near cell (and
        // LargeWorldEntity_UpdateCell_Patch destroys them when leaving Near range while Geyser is still alive).
        // Disabling them here closes that race immediately after they are spawned.
        if (__instance.warningSmokeEmitter && __instance.warningSmokeEmitter.TryGetComponent(out LargeWorldEntity warningLwe))
        {
            warningLwe.enabled = false;
        }
        if (__instance.eruptionEmitter && __instance.eruptionEmitter.TryGetComponent(out LargeWorldEntity eruptionLwe))
        {
            eruptionLwe.enabled = false;
        }

        // Geyser.Start() schedules InvokeRepeating("Erupt", ...), which NitroxGeyser replaces
        if (__instance.TryGetComponent(out NitroxGeyser _))
        {
            __instance.CancelInvoke(nameof(Geyser.Erupt));
        }
    }
}
