using System.Reflection;
using UWE;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Spawns default batteries synchronously when <see cref="EnergyMixin.OnCraftEnd"/> runs so Nitrox can read them immediately
/// when broadcasting newly crafted items and vehicles. Battery ids are assigned in <see cref="EnergyMixin_SpawnBatteryAsync_Patch"/>.
/// </summary>
public sealed partial class EnergyMixin_OnCraftEnd_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((EnergyMixin t) => t.OnCraftEnd(default));

    public static bool Prefix(EnergyMixin __instance)
    {
        // TODO: MapRoomCameraDocking.Start also calls NotifyCraftEnd, so camera batteries spawn locally until scanner rooms are synced.
        try
        {
            // We can Pump the coroutine which contains a PrefabDatabase.GetPrefabAsync because we fill the ScenePrefabDatabase.scenePrefabs
            // in PrefabLoadInitialSyncProcessor so the battery prefabs are already cached
            CoroutineUtils.PumpCoroutine(__instance.SpawnDefaultAsync(__instance.defaultBatteryCharge, DiscardTaskResult<bool>.Instance));
        }
        finally
        {
            __instance.allowedToPlaySounds = true;
        }
        return false;
    }
}
