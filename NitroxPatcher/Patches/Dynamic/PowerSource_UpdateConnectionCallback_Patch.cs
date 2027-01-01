using System.Collections.Generic;
using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Bases;
using NitroxClient.GameLogic.Spawning.Metadata;
using Mathf = UnityEngine.Mathf;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcasts the power of a source from the player simulating its owner whenever it visibly changed. The game calls this method once a second:
/// in between, a source in use may be emptied and refilled every frame, which the other players would take for a power outage.
/// </summary>
public sealed partial class PowerSource_UpdateConnectionCallback_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PowerSource t) => t.UpdateConnectionCallback());

    private static readonly Dictionary<NitroxId, float> lastBroadcasts = [];

    public static void Postfix(PowerSource __instance)
    {
        // While bases are rebuilt, a source runs for a moment before it gets its stored power back
        if (!__instance.TryGetNitroxId(out NitroxId id) || BuildingHandler.Main.Resyncing)
        {
            return;
        }

        if (__instance.IsPowerSimulatedElsewhere())
        {
            lastBroadcasts.Remove(id);
            return;
        }

        float power = __instance.power;
        if (lastBroadcasts.TryGetValue(id, out float lastPower) && !HasVisiblyChanged())
        {
            return;
        }

        // Extracted from the object because the component with the extractor differs per source
        Optional<EntityMetadata> metadata = Resolve<EntityMetadataManager>().Extract(__instance.gameObject);
        if (metadata.HasValue)
        {
            Resolve<Entities>().BroadcastMetadataUpdate(id, metadata.Value);
            lastBroadcasts[id] = power;
        }

        // Power is mostly shown rounded, and a base is lit by anything above zero
        bool HasVisiblyChanged() => Mathf.RoundToInt(lastPower) != Mathf.RoundToInt(power) || lastPower > 0f != power > 0f;
    }
}
