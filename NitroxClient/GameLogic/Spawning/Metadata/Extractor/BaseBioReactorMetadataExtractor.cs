using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class BaseBioReactorMetadataExtractor : EntityMetadataExtractor<BaseBioReactor, PowerSourceMetadata>
{
    public override PowerSourceMetadata Extract(BaseBioReactor bioReactor)
    {
        // _powerSource is only set in Start
        return new(bioReactor.GetComponent<PowerSource>().power, bioReactor._toConsume);
    }
}
