using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class BaseNuclearReactorMetadataExtractor : EntityMetadataExtractor<BaseNuclearReactor, PowerSourceMetadata>
{
    public override PowerSourceMetadata Extract(BaseNuclearReactor nuclearReactor)
    {
        // _powerSource is only set in Start
        return new(nuclearReactor.GetComponent<PowerSource>().power, nuclearReactor._toConsume);
    }
}
