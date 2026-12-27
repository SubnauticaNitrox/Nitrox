using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class BatteryMetadataProcessor : EntityMetadataProcessor<BatteryMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, BatteryMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out Battery battery))
        {
            Log.Error($"[{nameof(BatteryMetadataProcessor)}] Could not find {nameof(Battery)} on {gameObject.name}");
            return;
        }

        float previousCharge = battery._charge;
        battery._charge = metadata.Charge;

        if (gameObject.TryGetComponent(out Pickupable pickupable) && pickupable.inventoryItem?.container is StorageSlot)
        {
            bool wasPowered = previousCharge > 0f;
            bool isPowered = metadata.Charge > 0f;
            // The EnergyMixin owning this battery is always the first one encountered when going up the hierarchy from the battery
            if (wasPowered != isPowered && gameObject.GetComponentInParent<EnergyMixin>(true) is EnergyMixin energyMixin)
            {
                using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
                {
                    energyMixin.NotifyPowered(isPowered);
                }
                energyMixin.PlayPowerSound(isPowered);
            }
            return;
        }

        if (gameObject.GetComponentInParent<Charger>(true) is Charger charger && charger.slots != null && charger.equipment != null)
        {
            charger.UpdateVisuals();
        }
    }
}
