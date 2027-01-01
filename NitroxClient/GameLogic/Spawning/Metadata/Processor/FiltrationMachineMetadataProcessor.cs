using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class FiltrationMachineMetadataProcessor : EntityMetadataProcessor<FiltrationMachineMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, FiltrationMachineMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out FiltrationMachine machine))
        {
            Log.Error($"[{nameof(FiltrationMachineMetadataProcessor)}] Could not find a FiltrationMachine on {gameObject.name}");
            return;
        }

        machine.timeRemainingWater = metadata.TimeRemainingWaterSeconds;
        machine.timeRemainingSalt = metadata.TimeRemainingSaltSeconds;
    }
}
