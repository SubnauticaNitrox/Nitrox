using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class FlareMetadataExtractor : EntityMetadataExtractor<Flare, FlareMetadata>
{
    public override FlareMetadata Extract(Flare flare)
    {
        // If the flare is thrown, set its activation time
        if (flare.flareActiveState && Items.PickingUpObject != flare.gameObject)
        {
            // FlareMetadataProcessor takes all the time since the activation off the energy: add it back so only the time from now on counts
            float energy = flare.energyLeft + DayNightCycle.main.timePassedAsFloat - flare.flareActivateTime;
            return new(energy, flare.hasBeenThrown, flare.flareActivateTime);
        }
        return new(flare.energyLeft, flare.hasBeenThrown, null);
    }
}
