using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class BatterySlotChanged(NitroxId ownerId, string storageRootPath, NitroxId? removedBatteryId, InventoryItemEntity? removedBattery, InstalledBatteryEntity? installedBattery) : Packet
{
    public NitroxId OwnerId { get; } = ownerId;
    public string StorageRootPath { get; } = storageRootPath;
    public NitroxId? RemovedBatteryId { get; } = removedBatteryId;
    public InventoryItemEntity? RemovedBattery { get; } = removedBattery;
    public InstalledBatteryEntity? InstalledBattery { get; } = installedBattery;
}
