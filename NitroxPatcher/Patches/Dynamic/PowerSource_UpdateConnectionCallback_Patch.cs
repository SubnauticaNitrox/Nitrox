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
/// Broadcasts the power of a source from the player simulating its owner whenever it visibly changed, or a reactor used up more of its fuel.
/// The game calls this method once a second: in between, a source in use may be emptied and refilled every frame, which the other players would take for a power outage.
/// </summary>
public sealed partial class PowerSource_UpdateConnectionCallback_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PowerSource t) => t.UpdateConnectionCallback());

    /// <summary>
    /// What a bioreactor makes in 12 seconds. A reactor in use may stay full while its fuel is used up.
    /// </summary>
    private const float FUEL_STEP = 10f;

    private static readonly Dictionary<NitroxId, (float Power, float ToConsume)> lastBroadcasts = [];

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

        // Extracted from the object because the component with the extractor differs per source
        Optional<EntityMetadata> metadata = Resolve<EntityMetadataManager>().Extract(__instance.gameObject);
        if (!metadata.HasValue)
        {
            return;
        }

        float power = __instance.power;
        float toConsume = metadata.Value is PowerSourceMetadata powerSourceMetadata ? powerSourceMetadata.ToConsume : 0f;
        if (lastBroadcasts.TryGetValue(id, out (float Power, float ToConsume) last) && !HasVisiblyChanged() && !HasUsedFuel())
        {
            return;
        }

        Resolve<Entities>().BroadcastMetadataUpdate(id, metadata.Value);
        lastBroadcasts[id] = (power, toConsume);

        // Power is mostly shown rounded, and a base is lit by anything above zero
        bool HasVisiblyChanged() => Mathf.RoundToInt(last.Power) != Mathf.RoundToInt(power) || last.Power > 0f != power > 0f;

        bool HasUsedFuel() => Mathf.Abs(last.ToConsume - toConsume) >= FUEL_STEP;
    }
}
