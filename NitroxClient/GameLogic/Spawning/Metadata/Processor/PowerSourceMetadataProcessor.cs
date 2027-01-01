using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class PowerSourceMetadataProcessor : EntityMetadataProcessor<PowerSourceMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, PowerSourceMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out PowerSource powerSource))
        {
            Log.Error($"[{nameof(PowerSourceMetadataProcessor)}] Could not find {nameof(PowerSource)} on {gameObject.name}");
            return;
        }

        powerSource.power = metadata.Power;

        if (gameObject.TryGetComponent(out BaseBioReactor bioReactor))
        {
            bioReactor._toConsume = metadata.ToConsume;
        }
        else if (gameObject.TryGetComponent(out BaseNuclearReactor nuclearReactor))
        {
            nuclearReactor._toConsume = metadata.ToConsume;
        }
    }
}
