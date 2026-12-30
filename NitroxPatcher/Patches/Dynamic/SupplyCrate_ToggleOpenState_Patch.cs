using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Synchronizes the open state of supply crates across players.
/// </summary>
public sealed partial class SupplyCrate_ToggleOpenState_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SupplyCrate t) => t.ToggleOpenState());

    public static void Postfix(SupplyCrate __instance)
    {
        if (__instance.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<Entities>().BroadcastMetadataUpdate(id, new SupplyCrateMetadata(__instance.open));
        }
    }
}
