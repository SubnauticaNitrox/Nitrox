using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class SolarPanelMetadataExtractor : EntityMetadataExtractor<SolarPanel, PowerSourceMetadata>
{
    public override PowerSourceMetadata Extract(SolarPanel solarPanel)
    {
        return new(solarPanel.powerSource.power);
    }
}
