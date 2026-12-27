using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic.Helper;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class EntityReparentedProcessor : IClientPacketProcessor<EntityReparented>
{

    public Task Process(ClientProcessorContext context, EntityReparented packet)
    {
        if (!NitroxEntity.TryGetObjectFrom(packet.Id, out GameObject gameObject))
        {
            // In some cases, the affected entity may be pending spawning or out of range.
            // we only require the parent (in this case, the visible entity is undergoing
            // some change that must be shown, and if not is an error).
            return Task.CompletedTask;
        }

        GameObject newParent = NitroxEntity.RequireObjectFrom(packet.NewParentId);

        bool isPickupable = gameObject.TryGetComponent(out Pickupable pickupable);
        if (isPickupable)
        {
            WaterParkItem waterParkItem = pickupable.GetComponent<WaterParkItem>();
            // If the entity is being parented to a WaterPark
            if (newParent.TryGetComponent(out WaterPark waterPark))
            {
                // If the entity is already in a WaterPark
                if (waterParkItem.currentWaterPark)
                {
                    waterParkItem.SetWaterPark(waterPark);
                    return Task.CompletedTask;
                }
                pickupable.SetVisible(false);
                pickupable.Activate(false);
                waterPark.AddItem(pickupable);
                // The reparenting is automatic here so we don't need to continue
                return Task.CompletedTask;
            }
            // If the entity was parented to a WaterPark but is picked up by someone
            if (waterParkItem)
            {
                pickupable.Deactivate();
                waterParkItem.SetWaterPark(null);
            }
        }

        using (PacketSuppressor<EntityReparented>.Suppress())
        {
            if (isPickupable && InventoryContainerHelper.TryGetContainerByOwner(newParent) is { HasValue: true, Value: ItemsContainer container })
            {
                container.UnsafeAdd(new InventoryItem(pickupable));
            }
            else
            {
                gameObject.transform.SetParent(newParent.transform, false);
            }
        }
        return Task.CompletedTask;
    }
}
