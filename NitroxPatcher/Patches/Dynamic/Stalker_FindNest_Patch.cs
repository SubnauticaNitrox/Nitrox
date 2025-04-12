using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Stalker_FindNest_Patch : NitroxPatch, IDynamicPatch
{
    internal static readonly MethodInfo TARGET_METHOD = Reflect.Method((Stalker t) => t.FindNest());

    public static bool Prefix(Stalker __instance)
    {
        if (!__instance.TryGetNitroxId(out NitroxId creatureId))
        {
            return true;
        }

        return Resolve<SimulationOwnership>().HasAnyLockType(creatureId);
    }

    public static void Postfix(Stalker __instance, bool __result)
    {
        // If the original method returned false, we don't want to do anything since leashPosition didn't change
        if (!__result)
        {
            return;
        }

        if (__instance.TryGetNitroxId(out NitroxId creatureId))
        {
            StayAtLeashPositionMetadata metadata = new(__instance.leashPosition.ToDto());
            Resolve<Entities>().BroadcastMetadataUpdate(creatureId, metadata);
        }
    }
}
