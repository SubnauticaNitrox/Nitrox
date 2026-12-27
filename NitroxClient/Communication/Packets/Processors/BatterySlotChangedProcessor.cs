using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class BatterySlotChangedProcessor(Entities entities) : IClientPacketProcessor<BatterySlotChanged>
{
    private readonly Entities entities = entities;

    public Task Process(ClientProcessorContext context, BatterySlotChanged packet)
    {
        // Step 1: Clear the old battery from the slot synchronously so StorageSlot.AllowedToAdd won't reject the replacement.
        if (packet.RemovedBatteryId != null)
        {
            entities.RemoveEntity(packet.RemovedBatteryId);
            DespawnObject(packet.RemovedBatteryId);
        }

        List<Entity> toSpawn = [];
        if (packet.RemovedBattery != null)
        {
            toSpawn.Add(packet.RemovedBattery);
        }

        // Step 2: Remove the newly installed battery from its previous container (typically the sender's inventory).
        if (packet.InstalledBattery != null)
        {
            entities.RemoveEntityHierarchy(packet.InstalledBattery);
            DespawnObject(packet.InstalledBattery.Id);

            if (NitroxEntity.TryGetObjectFrom(packet.OwnerId, out _))
            {
                toSpawn.Add(packet.InstalledBattery);
            }
        }

        // TODO: Handle queued-entity races while Entities.SpawningEntities is true (shared with EntityReparentedProcessor):
        // same-frame insert/unload/swap or an owner still queued/mid-SpawnAsync can leave stale queued entries
        // (or drop InstalledBattery if OwnerId isn't spawned yet).
        if (toSpawn.Count > 0)
        {
            entities.EnqueueEntitiesToSpawn(toSpawn, [], true);
        }

        return Task.CompletedTask;
    }

    private static void DespawnObject(NitroxId id)
    {
        if (NitroxEntity.TryGetObjectFrom(id, out GameObject gameObject))
        {
            if (gameObject.TryGetComponent(out NitroxEntity nitroxEntity))
            {
                nitroxEntity.Remove();
            }
            Entities.DestroyObject(gameObject);
        }
    }
}
