using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class SupplyCrateMetadataProcessor : EntityMetadataProcessor<SupplyCrateMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, SupplyCrateMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out SupplyCrate supplyCrate))
        {
            Log.Warn($"[{nameof(SupplyCrateMetadataProcessor)}] No SupplyCrate component found on {gameObject.name}");
            return;
        }

        if (supplyCrate.open == metadata.Open)
        {
            return;
        }

        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            supplyCrate.ToggleOpenState();
        }
    }
}
